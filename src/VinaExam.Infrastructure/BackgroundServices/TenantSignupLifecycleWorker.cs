using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Email;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodic platform lifecycle worker that:
/// 1) Expires unverified <see cref="TenantSignupRequest"/> rows older than <c>TenantSignup:PendingExpiryDays</c>.
/// 2) Sends idempotent bitmask-tracked trial reminders (3d, 1d) and locks expired Trial tenants (revoking only non-Admin tokens).
/// 3) Sends paid plan renewal reminders (7d, 3d, 1d) and locks tenants past <c>PlanExpiresAt + GracePeriodDays</c>.
/// 4) Enforces the 30-day data retention policy on locked tenants (7-day pre-purge warning + audited purge unless <c>PreventAutoPurge</c>).
/// </summary>
internal sealed partial class TenantSignupLifecycleWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<TenantSignupOptions> options,
    ICacheService cache,
    TimeProvider timeProvider,
    WorkerHeartbeatRegistry heartbeats,
    ILogger<TenantSignupLifecycleWorker> logger) : BackgroundService
{
    private const int BitTrial3Days = 1;
    private const int BitTrial1Day = 2;
    private const int BitTrialExpired = 4;
    private const int BitPurgeWarning = 8;
    private const int BitRenewal7Days = 16;
    private const int BitRenewal3Days = 32;
    private const int BitRenewal1Day = 64;

    private static readonly TimeSpan PollInterval = TimeSpan.FromHours(1);

    [LoggerMessage(Level = LogLevel.Warning, Message = "TenantSignupLifecycleWorker encountered an error.")]
    private static partial void LogWorkerError(ILogger logger, Exception ex);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        heartbeats.Register(nameof(TenantSignupLifecycleWorker), PollInterval, timeProvider.GetUtcNow());
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunSweepAsync(stoppingToken);
                heartbeats.RecordBeat(nameof(TenantSignupLifecycleWorker), timeProvider.GetUtcNow());
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogWorkerError(logger, ex);
                heartbeats.RecordError(nameof(TenantSignupLifecycleWorker), timeProvider.GetUtcNow(), ex.Message);
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    internal async Task RunSweepAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var distributedLock = scope.ServiceProvider.GetService<IDistributedLockService>();
        IAsyncDisposable? lockHandle = null;
        if (distributedLock is not null)
        {
            lockHandle = await distributedLock.TryAcquireAsync("worker:tenant-signup-lifecycle", cancellationToken);
            if (lockHandle is null)
            {
                return;
            }
        }

        await using (lockHandle)
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            var settings = options.Value;
            var now = timeProvider.GetUtcNow();

            await RunSweepCoreAsync(dbContext, tenantContext, settings, now, cancellationToken);
        }
    }

    private async Task RunSweepCoreAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        TenantSignupOptions settings,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {

        var invalidatedTenants = new List<(Guid Id, string Slug)>();
        await ExpireStaleSignupsAsync(dbContext, settings, now, cancellationToken);
        await ProcessTrialTenantsAsync(dbContext, tenantContext, settings, now, invalidatedTenants, cancellationToken);
        await ProcessPaidPlanRenewalsAsync(dbContext, tenantContext, settings, now, invalidatedTenants, cancellationToken);
        await ProcessLockedTenantRetentionAsync(dbContext, tenantContext, settings, now, invalidatedTenants, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var (tenantId, slug) in invalidatedTenants)
        {
            cache.InvalidateTenantMetadata(tenantId, slug);
        }
    }

    private static async Task ExpireStaleSignupsAsync(
        IAppDbContext dbContext,
        TenantSignupOptions settings,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var expiryCutoff = now.AddDays(-Math.Max(1, settings.PendingExpiryDays));
        var staleSignups = await dbContext.TenantSignupRequests
            .Where(r => r.Status == TenantSignupStatus.PendingEmailVerification && r.CreatedAt <= expiryCutoff)
            .OrderBy(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .Take(50)
            .ToListAsync(cancellationToken);

        foreach (var req in staleSignups)
        {
            req.MarkExpired(now);
            dbContext.TenantSignupStatusHistories.Add(TenantSignupStatusHistory.Create(
                req.Id,
                TenantSignupStatus.PendingEmailVerification,
                TenantSignupStatus.Expired,
                "Auto-expired due to unverified email",
                changedByUserId: null,
                now));
        }
    }

    private static async Task ProcessTrialTenantsAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        TenantSignupOptions settings,
        DateTimeOffset now,
        List<(Guid Id, string Slug)> invalidatedTenants,
        CancellationToken cancellationToken)
    {
        // Filter to ONLY trial tenants expiring within the 3-day action window (or already expired)
        // and sort by earliest TrialEndsAt first so >100 active trials can never starve expired tenants.
        var actionWindowCutoff = now.AddDays(3);
        var trialTenants = await dbContext.Tenants
            .Where(t => t.Status == TenantStatus.Active
                && t.PlanType == TenantPlanType.Trial
                && t.TrialEndsAt != null
                && t.TrialEndsAt <= actionWindowCutoff)
            .OrderBy(t => t.TrialEndsAt)
            .ThenBy(t => t.Id)
            .Take(100)
            .ToListAsync(cancellationToken);

        foreach (var tenant in trialTenants)
        {
            var remaining = tenant.TrialEndsAt!.Value - now;

            if (remaining <= TimeSpan.Zero)
            {
                if (settings.SuspendOnTrialExpired)
                {
                    tenant.Lock("TrialExpired", now);
                    tenant.MarkReminderBit(BitTrialExpired, now);
                    invalidatedTenants.Add((tenant.Id, tenant.Slug));
                    await RevokeNonAdminRefreshTokensAsync(dbContext, tenantContext, tenant.Id, now, "Trial period expired", cancellationToken);

                    EnqueueTenantEmail(dbContext, tenant, TenantEmailTemplates.TenantLockedNotification(tenant, settings.DataRetentionDays), now);

                    dbContext.AuditLogs.Add(AuditLog.Create(
                        userId: null,
                        userEmail: "system",
                        "TenantLocked",
                        nameof(Tenant),
                        tenant.Id.ToString(),
                        oldValues: "{\"Status\":\"Active\"}",
                        newValues: "{\"Status\":\"Locked\",\"Reason\":\"TrialExpired\"}",
                        ipAddress: null,
                        userAgent: null,
                        traceId: null,
                        now));
                }

                continue;
            }

            if (remaining <= TimeSpan.FromDays(1) && !tenant.HasSentReminderBit(BitTrial1Day))
            {
                tenant.MarkReminderBit(BitTrial1Day, now);
                EnqueueTenantEmail(dbContext, tenant, TenantEmailTemplates.TrialExpiringReminder(tenant, 1), now);
            }
            else if (remaining <= TimeSpan.FromDays(3) && !tenant.HasSentReminderBit(BitTrial3Days))
            {
                tenant.MarkReminderBit(BitTrial3Days, now);
                var days = Math.Max(1, (int)Math.Ceiling(remaining.TotalDays));
                EnqueueTenantEmail(dbContext, tenant, TenantEmailTemplates.TrialExpiringReminder(tenant, days), now);
            }
        }
    }

    private static async Task ProcessPaidPlanRenewalsAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        TenantSignupOptions settings,
        DateTimeOffset now,
        List<(Guid Id, string Slug)> invalidatedTenants,
        CancellationToken cancellationToken)
    {
        // Filter to ONLY paid tenants within the 7-day renewal window (or already expired/past grace)
        // and sort by earliest PlanExpiresAt first to prevent batch starvation.
        var renewalWindowCutoff = now.AddDays(7);
        var paidTenants = await dbContext.Tenants
            .Where(t => t.Status == TenantStatus.Active
                && t.PlanType != TenantPlanType.Trial
                && t.PlanExpiresAt != null
                && t.PlanExpiresAt <= renewalWindowCutoff)
            .OrderBy(t => t.PlanExpiresAt)
            .ThenBy(t => t.Id)
            .Take(100)
            .ToListAsync(cancellationToken);

        var graceSpan = TimeSpan.FromDays(Math.Max(0, settings.GracePeriodDays));

        foreach (var tenant in paidTenants)
        {
            var remaining = tenant.PlanExpiresAt!.Value - now;

            if (remaining <= -graceSpan)
            {
                tenant.Lock("SubscriptionExpired", now);
                invalidatedTenants.Add((tenant.Id, tenant.Slug));
                await RevokeNonAdminRefreshTokensAsync(dbContext, tenantContext, tenant.Id, now, "Subscription expired past grace period", cancellationToken);
                EnqueueTenantEmail(dbContext, tenant, TenantEmailTemplates.TenantLockedNotification(tenant, settings.DataRetentionDays), now);

                dbContext.AuditLogs.Add(AuditLog.Create(
                    userId: null,
                    userEmail: "system",
                    "TenantLocked",
                    nameof(Tenant),
                    tenant.Id.ToString(),
                    oldValues: "{\"Status\":\"Active\"}",
                    newValues: "{\"Status\":\"Locked\",\"Reason\":\"SubscriptionExpired\"}",
                    ipAddress: null,
                    userAgent: null,
                    traceId: null,
                    now));
                continue;
            }

            if (remaining > TimeSpan.Zero && remaining <= TimeSpan.FromDays(1) && !tenant.HasSentReminderBit(BitRenewal1Day))
            {
                tenant.MarkReminderBit(BitRenewal1Day, now);
                EnqueueTenantEmail(dbContext, tenant, TenantEmailTemplates.SubscriptionRenewalReminder(tenant, 1), now);
            }
            else if (remaining > TimeSpan.FromDays(1) && remaining <= TimeSpan.FromDays(3) && !tenant.HasSentReminderBit(BitRenewal3Days))
            {
                tenant.MarkReminderBit(BitRenewal3Days, now);
                EnqueueTenantEmail(dbContext, tenant, TenantEmailTemplates.SubscriptionRenewalReminder(tenant, 3), now);
            }
            else if (remaining > TimeSpan.FromDays(3) && remaining <= TimeSpan.FromDays(7) && !tenant.HasSentReminderBit(BitRenewal7Days))
            {
                tenant.MarkReminderBit(BitRenewal7Days, now);
                EnqueueTenantEmail(dbContext, tenant, TenantEmailTemplates.SubscriptionRenewalReminder(tenant, 7), now);
            }
        }
    }

    private static async Task ProcessLockedTenantRetentionAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        TenantSignupOptions settings,
        DateTimeOffset now,
        List<(Guid Id, string Slug)> invalidatedTenants,
        CancellationToken cancellationToken)
    {
        var retentionDays = Math.Max(7, settings.DataRetentionDays);
        // Only tenants within 7 days of purge (or already past retentionDays) need action; oldest LockedAt first.
        var purgeActionCutoff = now.AddDays(-(retentionDays - 7));
        var lockedTenants = await dbContext.Tenants
            .Where(t => t.Status == TenantStatus.Locked
                && t.LockedAt != null
                && !t.PreventAutoPurge
                && t.LockedAt <= purgeActionCutoff)
            .OrderBy(t => t.LockedAt)
            .ThenBy(t => t.Id)
            .Take(50)
            .ToListAsync(cancellationToken);

        foreach (var tenant in lockedTenants)
        {
            var purgeAt = tenant.LockedAt!.Value.AddDays(retentionDays);
            var remaining = purgeAt - now;

            if (remaining <= TimeSpan.Zero)
            {
                // Deactivate operational users & revoke tokens in bulk SQL UPDATEs while keeping audit & ledger intact.
                using (tenantContext.BeginBypassScope("Purge locked tenant past data retention window"))
                {
                    await dbContext.Users
                        .Where(u => u.TenantId == tenant.Id && u.IsActive)
                        .ExecuteUpdateAsync(
                            setters => setters.SetProperty(u => u.IsActive, false),
                            cancellationToken);

                    await dbContext.RefreshTokens
                        .Where(rt => rt.TenantId == tenant.Id && rt.RevokedAt == null)
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(rt => rt.RevokedAt, now)
                                .SetProperty(rt => rt.RevokedReason, "Tenant purged after retention window"),
                            cancellationToken);
                }

                tenant.Suspend();
                invalidatedTenants.Add((tenant.Id, tenant.Slug));

                dbContext.AuditLogs.Add(AuditLog.Create(
                    userId: null,
                    userEmail: "system",
                    "TenantDataPurged",
                    nameof(Tenant),
                    tenant.Id.ToString(),
                    oldValues: "{\"Status\":\"Locked\"}",
                    newValues: $"{{\"Status\":\"Suspended\",\"RetentionDays\":{retentionDays}}}",
                    ipAddress: null,
                    userAgent: null,
                    traceId: null,
                    now));
            }
            else if (remaining <= TimeSpan.FromDays(7) && !tenant.HasSentReminderBit(BitPurgeWarning))
            {
                tenant.MarkReminderBit(BitPurgeWarning, now);
                var days = Math.Max(1, (int)Math.Ceiling(remaining.TotalDays));
                EnqueueTenantEmail(dbContext, tenant, TenantEmailTemplates.DataPurgeWarning(tenant, days), now);
            }
        }
    }

    private static async Task RevokeNonAdminRefreshTokensAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        Guid tenantId,
        DateTimeOffset now,
        string reason,
        CancellationToken cancellationToken)
    {
        using (tenantContext.BeginBypassScope("Revoke non-Admin refresh tokens on tenant lock"))
        {
            await dbContext.RefreshTokens
                .Where(rt => rt.TenantId == tenantId && rt.RevokedAt == null && rt.User.Role != UserRole.Admin)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(rt => rt.RevokedAt, now)
                        .SetProperty(rt => rt.RevokedReason, reason),
                    cancellationToken);
        }
    }

    private static void EnqueueTenantEmail(
        IAppDbContext dbContext,
        Tenant tenant,
        (string Subject, string HtmlBody) template,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(tenant.ContactEmail))
        {
            return;
        }

        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(new EmailOutboxPayload(tenant.ContactEmail, template.Subject, template.HtmlBody)),
            now));
    }
}
