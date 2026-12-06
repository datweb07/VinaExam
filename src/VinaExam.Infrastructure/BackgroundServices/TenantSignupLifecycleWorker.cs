using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Email;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodic platform lifecycle worker that:
/// 1) Expires unverified <see cref="TenantSignupRequest"/> rows older than <c>TenantSignup:PendingExpiryDays</c>.
/// 2) Sends 3-day trial expiration reminder emails to active Trial tenants (idempotent via <c>TrialReminderSentAt</c>).
/// 3) Suspends expired Trial tenants (revoking active refresh tokens) when <c>SuspendOnTrialExpired</c> is enabled.
/// </summary>
internal sealed partial class TenantSignupLifecycleWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<TenantSignupOptions> options,
    TimeProvider timeProvider,
    ILogger<TenantSignupLifecycleWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromHours(1);

    [LoggerMessage(Level = LogLevel.Warning, Message = "TenantSignupLifecycleWorker encountered an error.")]
    private static partial void LogWorkerError(ILogger logger, Exception ex);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunSweepAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogWorkerError(logger, ex);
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
        var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var settings = options.Value;
        var now = timeProvider.GetUtcNow();

        // 1. Expire stale unverified signup requests.
        var expiryCutoff = now.AddDays(-Math.Max(1, settings.PendingExpiryDays));
        var staleSignups = await dbContext.TenantSignupRequests
            .Where(r => r.Status == TenantSignupStatus.PendingEmailVerification && r.CreatedAt <= expiryCutoff)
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

        // 2. Trial expiration reminders (3 days before TrialEndsAt).
        var reminderHorizon = now.AddDays(3);
        var expiringSoonTenants = await dbContext.Tenants
            .Where(t => t.Status == TenantStatus.Active
                && t.PlanType == TenantPlanType.Trial
                && t.TrialEndsAt != null
                && t.TrialEndsAt > now
                && t.TrialEndsAt <= reminderHorizon
                && t.TrialReminderSentAt == null)
            .Take(50)
            .ToListAsync(cancellationToken);

        foreach (var tenant in expiringSoonTenants)
        {
            tenant.MarkTrialReminderSent(now);
            if (!string.IsNullOrWhiteSpace(tenant.ContactEmail))
            {
                var daysRemaining = Math.Max(1, (int)Math.Ceiling((tenant.TrialEndsAt!.Value - now).TotalDays));
                var (subject, html) = TenantEmailTemplates.TrialExpiringReminder(tenant, daysRemaining);
                dbContext.OutboxMessages.Add(OutboxMessage.Create(
                    EmailOutboxPayload.OutboxType,
                    JsonSerializer.Serialize(new EmailOutboxPayload(tenant.ContactEmail, subject, html)),
                    now));
            }
        }

        // 3. Suspend expired Trial tenants if configured.
        if (settings.SuspendOnTrialExpired)
        {
            var expiredTrialTenants = await dbContext.Tenants
                .Where(t => t.Status == TenantStatus.Active
                    && t.PlanType == TenantPlanType.Trial
                    && t.TrialEndsAt != null
                    && t.TrialEndsAt <= now)
                .Take(50)
                .ToListAsync(cancellationToken);

            foreach (var tenant in expiredTrialTenants)
            {
                tenant.Suspend();
                using (tenantContext.BeginBypassScope("Revoke refresh tokens on trial expiration"))
                {
                    var tokens = await dbContext.RefreshTokens
                        .Where(rt => rt.TenantId == tenant.Id && rt.RevokedAt == null)
                        .ToListAsync(cancellationToken);
                    foreach (var rt in tokens)
                    {
                        rt.Revoke(now, ipAddress: null, "Trial period expired");
                    }
                }

                dbContext.AuditLogs.Add(AuditLog.Create(
                    userId: null,
                    userEmail: "system",
                    "TenantTrialExpired",
                    nameof(Tenant),
                    tenant.Id.ToString(),
                    oldValues: "{\"Status\":\"Active\"}",
                    newValues: "{\"Status\":\"Suspended\",\"Reason\":\"Trial expired\"}",
                    ipAddress: null,
                    userAgent: null,
                    traceId: null,
                    now));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
