using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Platform;

/// <summary>Live sidebar badge counts for the SuperAdmin platform navigation.</summary>
public sealed record PlatformNavBadgesDto(
    int PendingSignupsCount,
    int PendingInvoicesCount,
    int PurgeQueueCount,
    int SystemAlertsCount,
    int FailedEmailsCount,
    int StaleWorkersCount);

public sealed record GetPlatformNavBadgesQuery : IRequest<PlatformNavBadgesDto>;

internal sealed class GetPlatformNavBadgesQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    WorkerHeartbeatRegistry workerHeartbeats,
    TimeProvider timeProvider,
    IOptions<ObservabilityOptions> observabilityOptions) : IRequestHandler<GetPlatformNavBadgesQuery, PlatformNavBadgesDto>
{
    private const int DeadLetterAttemptThreshold = 5;

    public async Task<PlatformNavBadgesDto> Handle(
        GetPlatformNavBadgesQuery request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var obsOpts = observabilityOptions.Value;
        var workers = workerHeartbeats.GetSnapshots(
            now,
            obsOpts.WorkerHeartbeatStaleMultiplier,
            obsOpts.WorkerStartupGraceSeconds);

        var staleOrErroredWorkers = workers.Count(w => w.IsStale || !string.IsNullOrEmpty(w.LastError));

        using (tenantContext.BeginBypassScope("SuperAdmin querying platform sidebar badge counts (metadata counts only)"))
        {
            var pendingSignups = await dbContext.TenantSignupRequests
                .AsNoTracking()
                .CountAsync(r => r.Status == TenantSignupStatus.PendingApproval, cancellationToken);

            var pendingInvoices = await dbContext.PlatformSubscriptionInvoices
                .AsNoTracking()
                .CountAsync(
                    i => i.Status == PlatformInvoiceStatus.Pending
                        || i.Status == PlatformInvoiceStatus.PartiallyPaid,
                    cancellationToken);

            var purgeQueue = await dbContext.Tenants
                .AsNoTracking()
                .CountAsync(
                    t => t.Status == TenantStatus.Locked && !t.PreventAutoPurge,
                    cancellationToken);

            var failedEmails = await dbContext.OutboxMessages
                .AsNoTracking()
                .CountAsync(
                    m => m.ProcessedAt == null && m.Attempts >= DeadLetterAttemptThreshold,
                    cancellationToken);

            var systemAlerts = staleOrErroredWorkers + (failedEmails > 0 ? 1 : 0);

            return new PlatformNavBadgesDto(
                pendingSignups,
                pendingInvoices,
                purgeQueue,
                systemAlerts,
                failedEmails,
                staleOrErroredWorkers);
        }
    }
}
