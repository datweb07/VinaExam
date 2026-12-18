using System.Globalization;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Platform;

/* ========================================================================== */
/* 4.1 System Health, Worker Heartbeats, Outbox Monitor & Threshold Alerts    */
/* ========================================================================== */

public sealed record PlatformOperationalAlertDto(
    string Code,
    string Severity,
    string Title,
    string Detail);

public sealed record PlatformSystemHealthDto(
    DateTimeOffset CheckedAtUtc,
    bool DatabaseHealthy,
    string EmailProvider,
    int OutboxPendingCount,
    int OutboxFailedCount,
    int OutboxSentLast24Hours,
    int UnmatchedWebhooksCount,
    int NearStorageLimitTenantsCount,
    MetricsSnapshotDto RuntimeMetrics,
    IReadOnlyList<PlatformOperationalAlertDto> Alerts);

public sealed record GetPlatformSystemHealthQuery : IRequest<PlatformSystemHealthDto>;

internal sealed class GetPlatformSystemHealthQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    VinaExamMetrics metrics,
    WorkerHeartbeatRegistry workerHeartbeats,
    TimeProvider timeProvider,
    IOptions<ObservabilityOptions> observabilityOptions,
    IConfiguration configuration) : IRequestHandler<GetPlatformSystemHealthQuery, PlatformSystemHealthDto>
{
    private const int DeadLetterThreshold = 5;

    public async Task<PlatformSystemHealthDto> Handle(
        GetPlatformSystemHealthQuery request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var obs = observabilityOptions.Value;
        var workers = workerHeartbeats.GetSnapshots(
            now,
            obs.WorkerHeartbeatStaleMultiplier,
            obs.WorkerStartupGraceSeconds);
        var metricsSnapshot = metrics.GetSnapshot(now, workers);

        var dbHealthy = true;
        int pendingOutbox = 0, failedOutbox = 0, sent24h = 0, unmatchedWebhooks = 0, nearStorageTenants = 0;

        try
        {
            using (tenantContext.BeginBypassScope("SuperAdmin inspecting platform system health & operational alert thresholds"))
            {
                var cutoff24h = now.AddHours(-24);
                pendingOutbox = await dbContext.OutboxMessages
                    .AsNoTracking()
                    .CountAsync(m => m.ProcessedAt == null && m.Attempts < DeadLetterThreshold, cancellationToken);
                failedOutbox = await dbContext.OutboxMessages
                    .AsNoTracking()
                    .CountAsync(m => m.ProcessedAt == null && m.Attempts >= DeadLetterThreshold, cancellationToken);
                sent24h = await dbContext.OutboxMessages
                    .AsNoTracking()
                    .CountAsync(m => m.ProcessedAt != null && m.ProcessedAt >= cutoff24h, cancellationToken);
                unmatchedWebhooks = await dbContext.PlatformWebhookEvents
                    .AsNoTracking()
                    .CountAsync(w => w.Outcome == PlatformWebhookOutcome.Unmatched || w.Outcome == PlatformWebhookOutcome.AmountMismatch, cancellationToken);
                nearStorageTenants = await dbContext.Tenants
                    .AsNoTracking()
                    .CountAsync(t => t.MaxStorageBytes > 0 && t.StorageUsedBytes * 100 >= t.MaxStorageBytes * 90, cancellationToken);
            }
        }
        catch
        {
            dbHealthy = false;
        }

        var alerts = new List<PlatformOperationalAlertDto>();
        if (!dbHealthy)
        {
            alerts.Add(new("DB_UNREACHABLE", "Critical", "Database health check failed", "Unable to query PostgreSQL."));
        }

        foreach (var w in workers.Where(w => w.IsStale || !string.IsNullOrEmpty(w.LastError)))
        {
            alerts.Add(new(
                "WORKER_UNHEALTHY",
                w.IsStale ? "Critical" : "Warning",
                $"Worker {w.WorkerName}",
                w.IsStale ? "Heartbeat stale - worker may have stalled." : $"Last error: {w.LastError}"));
        }

        if (failedOutbox > 0)
        {
            alerts.Add(new("OUTBOX_DEAD_LETTERS", "Warning", $"{failedOutbox} failed email(s)", "Outbox emails exceeded max retry attempts (5)."));
        }

        if (unmatchedWebhooks > 0)
        {
            alerts.Add(new("UNMATCHED_WEBHOOKS", "Warning", $"{unmatchedWebhooks} unmatched SePay webhook(s)", "Inbound transfers awaiting manual reconciliation."));
        }

        if (nearStorageTenants > 0)
        {
            alerts.Add(new("STORAGE_NEAR_LIMIT", "Warning", $"{nearStorageTenants} tenant(s) ≥ 90% storage", "Review tenant storage quotas or upgrade plans."));
        }

        return new PlatformSystemHealthDto(
            now,
            dbHealthy,
            configuration["Email:Provider"] ?? "Configured",
            pendingOutbox,
            failedOutbox,
            sent24h,
            unmatchedWebhooks,
            nearStorageTenants,
            metricsSnapshot,
            alerts);
    }
}

public sealed record PlatformOutboxEmailDto(
    Guid Id,
    Guid? TenantId,
    string? TenantName,
    string MaskedRecipient,
    string Subject,
    string Status,
    int Attempts,
    string? LastError,
    DateTimeOffset OccurredAt,
    DateTimeOffset? ProcessedAt,
    DateTimeOffset? NextRetryAt);

public sealed record GetPlatformOutboxEmailsQuery(
    string? Status = null,
    Guid? TenantId = null) : IRequest<IReadOnlyList<PlatformOutboxEmailDto>>;

internal sealed class GetPlatformOutboxEmailsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<GetPlatformOutboxEmailsQuery, IReadOnlyList<PlatformOutboxEmailDto>>
{
    public async Task<IReadOnlyList<PlatformOutboxEmailDto>> Handle(
        GetPlatformOutboxEmailsQuery request,
        CancellationToken cancellationToken)
    {
        using (tenantContext.BeginBypassScope("SuperAdmin monitoring platform-wide email outbox queue (recipients masked)"))
        {
            var query = dbContext.OutboxMessages
                .AsNoTracking()
                .Where(m => m.Type == EmailOutboxPayload.OutboxType);

            if (request.TenantId.HasValue)
            {
                query = query.Where(m => m.TenantId == request.TenantId.Value);
            }

            if (string.Equals(request.Status, "Failed", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(m => m.ProcessedAt == null && m.Attempts >= 5);
            }
            else if (string.Equals(request.Status, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(m => m.ProcessedAt == null && m.Attempts < 5);
            }
            else if (string.Equals(request.Status, "Sent", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(m => m.ProcessedAt != null);
            }

            var messages = await query
                .OrderByDescending(m => m.OccurredAt)
                .Take(100)
                .ToListAsync(cancellationToken);

            var tenantIds = messages.Where(m => m.TenantId.HasValue).Select(m => m.TenantId!.Value).Distinct().ToList();
            var tenantNames = tenantIds.Count == 0
                ? new Dictionary<Guid, string>()
                : await dbContext.Tenants
                    .AsNoTracking()
                    .Where(t => tenantIds.Contains(t.Id))
                    .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

            return messages.Select(m =>
            {
                var recipient = "-";
                var subject = "-";
                try
                {
                    var payload = JsonSerializer.Deserialize<EmailOutboxPayload>(m.PayloadJson);
                    if (payload is not null)
                    {
                        recipient = MaskEmail(payload.ToEmail);
                        subject = payload.Subject;
                    }
                }
                catch
                {
                    // Keep fallback values.
                }

                var status = m.ProcessedAt.HasValue
                    ? "Sent"
                    : m.Attempts >= 5
                        ? "Failed"
                        : "Pending";

                return new PlatformOutboxEmailDto(
                    m.Id,
                    m.TenantId,
                    m.TenantId.HasValue ? tenantNames.GetValueOrDefault(m.TenantId.Value) : "Platform",
                    recipient,
                    subject,
                    status,
                    m.Attempts,
                    m.LastError,
                    m.OccurredAt,
                    m.ProcessedAt,
                    m.NextRetryAt);
            }).ToList();
        }
    }

    internal static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "-";
        }

        var parts = email.Trim().Split('@');
        if (parts.Length != 2)
        {
            return "***";
        }

        var local = parts[0];
        var maskedLocal = local.Length <= 2 ? "**" : $"{local[..2]}***";
        return $"{maskedLocal}@{parts[1]}";
    }
}

public sealed record RetryPlatformOutboxEmailCommand(Guid MessageId) : IRequest;

internal sealed class RetryPlatformOutboxEmailCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RetryPlatformOutboxEmailCommand>
{
    public async Task Handle(RetryPlatformOutboxEmailCommand request, CancellationToken cancellationToken)
    {
        using (tenantContext.BeginBypassScope("SuperAdmin retrying failed outbox email"))
        {
            var msg = await dbContext.OutboxMessages
                .SingleOrDefaultAsync(m => m.Id == request.MessageId, cancellationToken)
                ?? throw NotFoundException.For<OutboxMessage>(request.MessageId);

            msg.ResetForRetry();
            dbContext.AuditLogs.Add(AuditLog.Create(
                currentUser.UserId,
                currentUser.Email,
                "PlatformOutboxEmailRetried",
                nameof(OutboxMessage),
                msg.Id.ToString(),
                oldValues: null,
                newValues: JsonSerializer.Serialize(new { msg.Id, msg.TenantId }),
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                timeProvider.GetUtcNow()));

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}

/* ========================================================================== */
/* 4.2 AI Monitoring (TenantAiUsage Aggregates + Estimated Cost + PublicChat) */
/* ========================================================================== */

public sealed record PlatformAiModelBreakdownDto(
    string Model,
    int Requests,
    int FailedRequests,
    long PromptTokens,
    long CompletionTokens,
    decimal EstimatedCostUsd);

public sealed record PlatformAiTenantUsageDto(
    Guid TenantId,
    string TenantName,
    string TenantSlug,
    int RequestsUsed,
    int MonthlyLimit,
    double UtilizationPct,
    long TotalTokens,
    decimal EstimatedCostUsd);

public sealed record PlatformAiMonitoringDto(
    string YearMonth,
    int TotalRequests,
    int SucceededRequests,
    int FailedRequests,
    long TotalPromptTokens,
    long TotalCompletionTokens,
    decimal EstimatedTotalCostUsd,
    bool PublicChatEnabled,
    int PublicChatDailyLimit,
    IReadOnlyList<PlatformAiModelBreakdownDto> ByModel,
    IReadOnlyList<PlatformAiTenantUsageDto> TopTenants);

public sealed record GetPlatformAiMonitoringQuery(string? YearMonth = null) : IRequest<PlatformAiMonitoringDto>;

internal sealed class GetPlatformAiMonitoringQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    IOptions<PublicChatOptions> publicChatOptions,
    TimeProvider timeProvider) : IRequestHandler<GetPlatformAiMonitoringQuery, PlatformAiMonitoringDto>
{
    private const decimal DefaultInputPerMillionUsd = 0.15m;
    private const decimal DefaultOutputPerMillionUsd = 0.60m;

    public async Task<PlatformAiMonitoringDto> Handle(
        GetPlatformAiMonitoringQuery request,
        CancellationToken cancellationToken)
    {
        var yearMonth = string.IsNullOrWhiteSpace(request.YearMonth)
            ? timeProvider.GetUtcNow().ToString("yyyy-MM", CultureInfo.InvariantCulture)
            : request.YearMonth.Trim();

        var settingsMap = await dbContext.PlatformSettings
            .AsNoTracking()
            .ToDictionaryAsync(s => s.Key, s => s.Value, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var publicChatEnabled = settingsMap.TryGetValue(PlatformSettingKeys.PublicChatEnabled, out var enabledStr)
            && bool.TryParse(enabledStr, out var parsedEnabled)
                ? parsedEnabled
                : publicChatOptions.Value.Enabled;

        var publicChatLimit = settingsMap.TryGetValue(PlatformSettingKeys.PublicChatDailyLimit, out var limitStr)
            && int.TryParse(limitStr, out var parsedLimit) && parsedLimit > 0
                ? parsedLimit
                : publicChatOptions.Value.DailyRequestLimit;

        using (tenantContext.BeginBypassScope("SuperAdmin aggregating AI token usage metadata (no prompts/responses)"))
        {
            var rows = await dbContext.TenantAiUsages
                .AsNoTracking()
                .Where(u => u.YearMonth == yearMonth)
                .Select(u => new
                {
                    u.TenantId,
                    u.Model,
                    u.PromptTokens,
                    u.CompletionTokens,
                    u.Succeeded,
                })
                .ToListAsync(cancellationToken);

            var tenants = await dbContext.Tenants
                .AsNoTracking()
                .Select(t => new { t.Id, t.Name, t.Slug, t.PlanId, t.PlanType })
                .ToDictionaryAsync(t => t.Id, cancellationToken);

            var plansById = await dbContext.Plans
                .AsNoTracking()
                .ToDictionaryAsync(p => p.Id, cancellationToken);

            static decimal EstimateUsd(long promptTokens, long completionTokens) =>
                Math.Round(
                    (promptTokens / 1_000_000m) * DefaultInputPerMillionUsd
                    + (completionTokens / 1_000_000m) * DefaultOutputPerMillionUsd,
                    4,
                    MidpointRounding.AwayFromZero);

            var byModel = rows
                .GroupBy(r => string.IsNullOrWhiteSpace(r.Model) ? "default" : r.Model)
                .Select(g =>
                {
                    var p = g.Sum(x => (long)x.PromptTokens);
                    var c = g.Sum(x => (long)x.CompletionTokens);
                    return new PlatformAiModelBreakdownDto(
                        g.Key,
                        g.Count(),
                        g.Count(x => !x.Succeeded),
                        p,
                        c,
                        EstimateUsd(p, c));
                })
                .OrderByDescending(m => m.Requests)
                .ToList();

            var topTenants = rows
                .GroupBy(r => r.TenantId)
                .Select(g =>
                {
                    tenants.TryGetValue(g.Key, out var t);
                    Plan? plan = null;
                    if (t?.PlanId.HasValue == true)
                    {
                        plansById.TryGetValue(t.PlanId.Value, out plan);
                    }

                    var limit = plan?.AiMonthlyRequests ?? 0;
                    var used = g.Count(x => x.Succeeded);
                    var p = g.Sum(x => (long)x.PromptTokens);
                    var c = g.Sum(x => (long)x.CompletionTokens);
                    var pct = limit > 0 ? Math.Round((double)used * 100d / limit, 1) : 0d;

                    return new PlatformAiTenantUsageDto(
                        g.Key,
                        t?.Name ?? g.Key.ToString()[..8],
                        t?.Slug ?? "-",
                        used,
                        limit,
                        pct,
                        p + c,
                        EstimateUsd(p, c));
                })
                .OrderByDescending(x => x.RequestsUsed)
                .Take(25)
                .ToList();

            var totalPrompt = rows.Sum(r => (long)r.PromptTokens);
            var totalCompletion = rows.Sum(r => (long)r.CompletionTokens);

            return new PlatformAiMonitoringDto(
                yearMonth,
                rows.Count,
                rows.Count(r => r.Succeeded),
                rows.Count(r => !r.Succeeded),
                totalPrompt,
                totalCompletion,
                EstimateUsd(totalPrompt, totalCompletion),
                publicChatEnabled,
                publicChatLimit,
                byModel,
                topTenants);
        }
    }
}

/* ========================================================================== */
/* 4.3 Announcements & Maintenance Windows                                    */
/* ========================================================================== */

public sealed record PlatformAnnouncementDto(
    Guid Id,
    string Title,
    string Body,
    PlatformAnnouncementSeverity Severity,
    PlatformAnnouncementTargetScope TargetScope,
    string? TargetValue,
    bool SendEmail,
    bool IsDismissible,
    DateTimeOffset StartsAt,
    DateTimeOffset? ExpiresAt,
    bool IsActive,
    int RecipientsNotifiedCount,
    string CreatedByEmail,
    DateTimeOffset CreatedAt);

public sealed record GetPlatformAnnouncementsQuery : IRequest<IReadOnlyList<PlatformAnnouncementDto>>;

internal sealed class GetPlatformAnnouncementsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformAnnouncementsQuery, IReadOnlyList<PlatformAnnouncementDto>>
{
    public async Task<IReadOnlyList<PlatformAnnouncementDto>> Handle(
        GetPlatformAnnouncementsQuery request,
        CancellationToken cancellationToken) =>
        await dbContext.PlatformAnnouncements
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(100)
            .Select(a => new PlatformAnnouncementDto(
                a.Id,
                a.Title,
                a.Body,
                a.Severity,
                a.TargetScope,
                a.TargetValue,
                a.SendEmail,
                a.IsDismissible,
                a.StartsAt,
                a.ExpiresAt,
                a.IsActive,
                a.RecipientsNotifiedCount,
                a.CreatedByEmail,
                a.CreatedAt))
            .ToListAsync(cancellationToken);
}

public sealed record CreatePlatformAnnouncementCommand(
    string Title,
    string Body,
    PlatformAnnouncementSeverity Severity,
    PlatformAnnouncementTargetScope TargetScope,
    string? TargetValue,
    bool SendEmail,
    bool IsDismissible,
    DateTimeOffset? StartsAt,
    DateTimeOffset? ExpiresAt) : IRequest<PlatformAnnouncementDto>;

internal sealed class CreatePlatformAnnouncementCommandValidator : AbstractValidator<CreatePlatformAnnouncementCommand>
{
    public CreatePlatformAnnouncementCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.TargetScope).IsInEnum();
    }
}

internal sealed class CreatePlatformAnnouncementCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreatePlatformAnnouncementCommand, PlatformAnnouncementDto>
{
    public async Task<PlatformAnnouncementDto> Handle(
        CreatePlatformAnnouncementCommand request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var recipientsNotified = 0;

        PlatformAnnouncement ann;
        using (tenantContext.BeginBypassScope("SuperAdmin broadcasting platform announcement to Center Admin bell notifications and outbox email"))
        {
            var tenants = await dbContext.Tenants.AsNoTracking().ToListAsync(cancellationToken);
            var plansById = await dbContext.Plans.AsNoTracking().ToDictionaryAsync(p => p.Id, cancellationToken);

            var matchedTenantIds = tenants
                .Where(t => MatchesTarget(t, plansById, request.TargetScope, request.TargetValue))
                .Select(t => t.Id)
                .ToHashSet();

            var adminUsers = matchedTenantIds.Count == 0
                ? []
                : await dbContext.Users
                    .AsNoTracking()
                    .Where(u => u.TenantId != null && matchedTenantIds.Contains(u.TenantId.Value) && u.Role == UserRole.Admin && u.IsActive)
                    .Select(u => new { TenantId = u.TenantId!.Value, u.Id, u.Email })
                    .ToListAsync(cancellationToken);

            foreach (var admin in adminUsers)
            {
                dbContext.Notifications.Add(Notification.CreateForTenant(
                    admin.TenantId,
                    admin.Id,
                    NotificationType.System,
                    request.Title.Trim(),
                    request.Body.Trim(),
                    now,
                    linkUrl: "/admin"));
            }

            if (request.SendEmail)
            {
                var safeBody = System.Net.WebUtility.HtmlEncode(request.Body.Trim()).Replace("\n", "<br/>", StringComparison.Ordinal);
                foreach (var email in adminUsers.Select(a => a.Email).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var payload = new EmailOutboxPayload(
                        email,
                        $"[VinaExam Platform] {request.Title.Trim()}",
                        $"<p>{safeBody}</p>");
                    dbContext.OutboxMessages.Add(OutboxMessage.Create(
                        EmailOutboxPayload.OutboxType,
                        JsonSerializer.Serialize(payload),
                        now));
                }
            }

            recipientsNotified = adminUsers.Count;

            ann = PlatformAnnouncement.Create(
                request.Title,
                request.Body,
                request.Severity,
                request.TargetScope,
                request.TargetValue,
                request.SendEmail,
                request.IsDismissible,
                request.StartsAt ?? now,
                request.ExpiresAt,
                recipientsNotified,
                currentUser.Email ?? "superadmin",
                now);

            dbContext.PlatformAnnouncements.Add(ann);
            dbContext.AuditLogs.Add(AuditLog.Create(
                currentUser.UserId,
                currentUser.Email,
                "PlatformAnnouncementCreated",
                nameof(PlatformAnnouncement),
                ann.Id.ToString(),
                oldValues: null,
                newValues: JsonSerializer.Serialize(new { ann.Title, ann.Severity, ann.TargetScope, ann.TargetValue, ann.RecipientsNotifiedCount }),
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new PlatformAnnouncementDto(
            ann.Id,
            ann.Title,
            ann.Body,
            ann.Severity,
            ann.TargetScope,
            ann.TargetValue,
            ann.SendEmail,
            ann.IsDismissible,
            ann.StartsAt,
            ann.ExpiresAt,
            ann.IsActive,
            ann.RecipientsNotifiedCount,
            ann.CreatedByEmail,
            ann.CreatedAt);
    }

    private static bool MatchesTarget(
        Tenant tenant,
        Dictionary<Guid, Plan> plansById,
        PlatformAnnouncementTargetScope scope,
        string? targetValue)
    {
        if (scope == PlatformAnnouncementTargetScope.All || string.IsNullOrWhiteSpace(targetValue))
        {
            return true;
        }

        var val = targetValue.Trim();
        return scope switch
        {
            PlatformAnnouncementTargetScope.Status => string.Equals(tenant.Status.ToString(), val, StringComparison.OrdinalIgnoreCase),
            PlatformAnnouncementTargetScope.Tag => tenant.GetInternalTags().Contains(val, StringComparer.OrdinalIgnoreCase),
            PlatformAnnouncementTargetScope.Plan => tenant.PlanId.HasValue
                && plansById.TryGetValue(tenant.PlanId.Value, out var p)
                && string.Equals(p.Code, val, StringComparison.OrdinalIgnoreCase),
            _ => true,
        };
    }
}

public sealed record SetPlatformAnnouncementActiveCommand(Guid AnnouncementId, bool IsActive) : IRequest;

internal sealed class SetPlatformAnnouncementActiveCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SetPlatformAnnouncementActiveCommand>
{
    public async Task Handle(SetPlatformAnnouncementActiveCommand request, CancellationToken cancellationToken)
    {
        var ann = await dbContext.PlatformAnnouncements
            .SingleOrDefaultAsync(a => a.Id == request.AnnouncementId, cancellationToken)
            ?? throw NotFoundException.For<PlatformAnnouncement>(request.AnnouncementId);

        ann.SetActive(request.IsActive);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            request.IsActive ? "PlatformAnnouncementActivated" : "PlatformAnnouncementDeactivated",
            nameof(PlatformAnnouncement),
            ann.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { ann.IsActive }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record PlatformMaintenanceWindowDto(
    Guid Id,
    MaintenanceScope Scope,
    Guid? TenantId,
    string? TenantName,
    string Message,
    DateTimeOffset StartsAt,
    DateTimeOffset? EstimatedEndsAt,
    bool IsActive,
    string CreatedByEmail,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EndedAt);

public sealed record GetPlatformMaintenanceWindowsQuery : IRequest<IReadOnlyList<PlatformMaintenanceWindowDto>>;

internal sealed class GetPlatformMaintenanceWindowsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformMaintenanceWindowsQuery, IReadOnlyList<PlatformMaintenanceWindowDto>>
{
    public async Task<IReadOnlyList<PlatformMaintenanceWindowDto>> Handle(
        GetPlatformMaintenanceWindowsQuery request,
        CancellationToken cancellationToken)
    {
        var windows = await dbContext.PlatformMaintenanceWindows
            .AsNoTracking()
            .OrderByDescending(m => m.IsActive)
            .ThenByDescending(m => m.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        var tenantIds = windows.Where(w => w.TenantId.HasValue).Select(w => w.TenantId!.Value).Distinct().ToList();
        var tenantNames = tenantIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Tenants
                .AsNoTracking()
                .Where(t => tenantIds.Contains(t.Id))
                .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        return windows.Select(w => new PlatformMaintenanceWindowDto(
            w.Id,
            w.Scope,
            w.TenantId,
            w.TenantId.HasValue ? tenantNames.GetValueOrDefault(w.TenantId.Value) : null,
            w.Message,
            w.StartsAt,
            w.EstimatedEndsAt,
            w.IsActive,
            w.CreatedByEmail,
            w.CreatedAt,
            w.EndedAt)).ToList();
    }
}

public sealed record StartPlatformMaintenanceCommand(
    MaintenanceScope Scope,
    Guid? TenantId,
    string Message,
    DateTimeOffset? EstimatedEndsAt) : IRequest<PlatformMaintenanceWindowDto>;

internal sealed class StartPlatformMaintenanceCommandValidator : AbstractValidator<StartPlatformMaintenanceCommand>
{
    public StartPlatformMaintenanceCommandValidator()
    {
        RuleFor(x => x.Scope).IsInEnum();
        RuleFor(x => x.Message).NotEmpty().MaximumLength(1000);
    }
}

internal sealed class StartPlatformMaintenanceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<StartPlatformMaintenanceCommand, PlatformMaintenanceWindowDto>
{
    public async Task<PlatformMaintenanceWindowDto> Handle(
        StartPlatformMaintenanceCommand request,
        CancellationToken cancellationToken)
    {
        string? tenantName = null;
        if (request.Scope == MaintenanceScope.Tenant)
        {
            var tenant = await dbContext.Tenants
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
                ?? throw NotFoundException.For<Tenant>(request.TenantId ?? Guid.Empty);
            tenantName = tenant.Name;
        }

        var now = timeProvider.GetUtcNow();
        var window = PlatformMaintenanceWindow.Start(
            request.Scope,
            request.TenantId,
            request.Message,
            request.EstimatedEndsAt,
            currentUser.Email ?? "superadmin",
            now);

        dbContext.PlatformMaintenanceWindows.Add(window);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformMaintenanceStarted",
            nameof(PlatformMaintenanceWindow),
            window.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { window.Scope, window.TenantId, window.Message, window.EstimatedEndsAt }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove(CacheKeys.PlatformMaintenance);
        cache.Remove("g:public:status");

        return new PlatformMaintenanceWindowDto(
            window.Id,
            window.Scope,
            window.TenantId,
            tenantName,
            window.Message,
            window.StartsAt,
            window.EstimatedEndsAt,
            window.IsActive,
            window.CreatedByEmail,
            window.CreatedAt,
            window.EndedAt);
    }
}

public sealed record EndPlatformMaintenanceCommand(Guid WindowId) : IRequest;

internal sealed class EndPlatformMaintenanceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<EndPlatformMaintenanceCommand>
{
    public async Task Handle(EndPlatformMaintenanceCommand request, CancellationToken cancellationToken)
    {
        var window = await dbContext.PlatformMaintenanceWindows
            .SingleOrDefaultAsync(m => m.Id == request.WindowId, cancellationToken)
            ?? throw NotFoundException.For<PlatformMaintenanceWindow>(request.WindowId);

        var now = timeProvider.GetUtcNow();
        window.End(now);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformMaintenanceEnded",
            nameof(PlatformMaintenanceWindow),
            window.Id.ToString(),
            oldValues: "{\"IsActive\":true}",
            newValues: "{\"IsActive\":false}",
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove(CacheKeys.PlatformMaintenance);
        cache.Remove("g:public:status");
    }
}

/* ========================================================================== */
/* 4.4 Platform Settings (Non-Secret Runtime Config with Source Tracking)     */
/* ========================================================================== */

public sealed record PlatformSettingItemDto(
    string Key,
    string EffectiveValue,
    string Source,
    string DefaultValue,
    string ValueType,
    DateTimeOffset? UpdatedAt,
    string? UpdatedByEmail);

public sealed record GetPlatformSettingsQuery : IRequest<IReadOnlyList<PlatformSettingItemDto>>;

internal sealed class GetPlatformSettingsQueryHandler(
    IAppDbContext dbContext,
    IOptions<TenantSignupOptions> signupOptions,
    IOptions<PublicChatOptions> publicChatOptions,
    IOptions<GoogleOptions> googleOptions) : IRequestHandler<GetPlatformSettingsQuery, IReadOnlyList<PlatformSettingItemDto>>
{
    public async Task<IReadOnlyList<PlatformSettingItemDto>> Handle(
        GetPlatformSettingsQuery request,
        CancellationToken cancellationToken)
    {
        var dbSettings = await dbContext.PlatformSettings
            .AsNoTracking()
            .ToDictionaryAsync(s => s.Key, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var signup = signupOptions.Value;
        var pubChat = publicChatOptions.Value;
        var google = googleOptions.Value;

        var definitions = new (string Key, string EnvDefault, string ValueType)[]
        {
            (PlatformSettingKeys.DefaultTrialDays, signup.TrialDays.ToString(CultureInfo.InvariantCulture), "int"),
            (PlatformSettingKeys.DataRetentionDays, signup.DataRetentionDays.ToString(CultureInfo.InvariantCulture), "int"),
            (PlatformSettingKeys.PrePurgeWarningDays, "7", "int"),
            (PlatformSettingKeys.SignupAutoApprove, signup.AutoApprove ? "true" : "false", "bool"),
            (PlatformSettingKeys.SignupBlockedEmailDomains, "", "string"),
            (PlatformSettingKeys.DefaultMaxUsers, "200", "int"),
            (PlatformSettingKeys.DefaultMaxStorageMb, "1024", "int"),
            (PlatformSettingKeys.LegalEntityName, "VinaExam Education Technology JSC", "string"),
            (PlatformSettingKeys.LegalEntityTaxCode, "0109999999", "string"),
            (PlatformSettingKeys.LegalEntityAddress, "Ho Chi Minh City, Vietnam", "string"),
            (PlatformSettingKeys.LegalSupportEmail, "billing@vinaexam.vn", "string"),
            (PlatformSettingKeys.AlertRecipientEmails, "", "string"),
            (PlatformSettingKeys.AiModelPricingJson, "{\"default\":{\"inputPer1MUsd\":0.15,\"outputPer1MUsd\":0.60}}", "json"),
            (PlatformSettingKeys.GoogleLoginEnabled, google.Enabled ? "true" : "false", "bool"),
            (PlatformSettingKeys.PublicChatEnabled, pubChat.Enabled ? "true" : "false", "bool"),
            (PlatformSettingKeys.PublicChatDailyLimit, pubChat.DailyRequestLimit.ToString(CultureInfo.InvariantCulture), "int"),
        };

        return definitions.Select(def =>
        {
            if (dbSettings.TryGetValue(def.Key, out var persisted))
            {
                return new PlatformSettingItemDto(
                    def.Key,
                    persisted.Value,
                    Source: "Database",
                    DefaultValue: def.EnvDefault,
                    def.ValueType,
                    persisted.UpdatedAt,
                    persisted.UpdatedByEmail);
            }

            return new PlatformSettingItemDto(
                def.Key,
                def.EnvDefault,
                Source: "Environment",
                DefaultValue: def.EnvDefault,
                def.ValueType,
                UpdatedAt: null,
                UpdatedByEmail: null);
        }).ToList();
    }
}

public sealed record UpsertPlatformSettingsCommand(
    Dictionary<string, string> Settings,
    string? Reason = null) : IRequest<int>;

internal sealed class UpsertPlatformSettingsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<UpsertPlatformSettingsCommand, int>
{
    public async Task<int> Handle(UpsertPlatformSettingsCommand request, CancellationToken cancellationToken)
    {
        if (request.Settings is null || request.Settings.Count == 0)
        {
            return 0;
        }

        foreach (var key in request.Settings.Keys)
        {
            if (!PlatformSettingKeys.AllowedKeys.Contains(key))
            {
                throw new DomainException($"Platform setting key '{key}' is not editable or does not exist.");
            }
        }

        var existing = await dbContext.PlatformSettings
            .ToDictionaryAsync(s => s.Key, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var actor = currentUser.Email ?? "superadmin";
        var oldValues = new Dictionary<string, string?>();
        var newValues = new Dictionary<string, string>();

        foreach (var (rawKey, value) in request.Settings)
        {
            var key = rawKey.Trim().ToLowerInvariant();
            if (existing.TryGetValue(key, out var entity))
            {
                oldValues[key] = entity.Value;
                entity.UpdateValue(value, actor, now);
            }
            else
            {
                oldValues[key] = null;
                dbContext.PlatformSettings.Add(PlatformSetting.Create(key, value, "string", actor, now));
            }

            newValues[key] = value?.Trim() ?? string.Empty;
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformSettingsUpdated",
            nameof(PlatformSetting),
            "global",
            oldValues: JsonSerializer.Serialize(oldValues),
            newValues: JsonSerializer.Serialize(new { Changes = newValues, Reason = request.Reason?.Trim() }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove(CacheKeys.PlatformSettings);
        return newValues.Count;
    }
}
