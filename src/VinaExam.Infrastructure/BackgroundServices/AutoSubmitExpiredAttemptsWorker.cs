using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Attempts;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Tenancy;
using VinaExam.Infrastructure.Persistence;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodically scans for expired <see cref="ExamAttempt"/> records that students did not submit
/// within <c>ExpiresAt + GracePeriodSeconds</c> and grades/closes them automatically.
/// </summary>
internal sealed partial class AutoSubmitExpiredAttemptsWorker(
    IServiceScopeFactory scopeFactory,
    IDistributedLockService distributedLock,
    TimeProvider timeProvider,
    IOptions<ExamAttemptOptions> options,
    WorkerHeartbeatRegistry heartbeats,
    ILogger<AutoSubmitExpiredAttemptsWorker> logger) : BackgroundService
{
    private const int BatchSize = 50;
    private const string AdvisoryLockName = "worker:auto-submit-expired-attempts";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(options.Value.AutoSubmitPollIntervalSeconds);
        heartbeats.Register(nameof(AutoSubmitExpiredAttemptsWorker), interval, timeProvider.GetUtcNow());
        using var timer = new PeriodicTimer(interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessExpiredBatchAsync(stoppingToken);
                heartbeats.RecordBeat(nameof(AutoSubmitExpiredAttemptsWorker), timeProvider.GetUtcNow());
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogWorkerError(logger, ex);
                heartbeats.RecordError(nameof(AutoSubmitExpiredAttemptsWorker), timeProvider.GetUtcNow(), ex.Message);
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    internal async Task<int> ProcessExpiredBatchAsync(CancellationToken cancellationToken)
    {
        await using var lockHandle = await distributedLock.TryAcquireAsync(AdvisoryLockName, cancellationToken);
        if (lockHandle is null)
        {
            return 0;
        }

        var cutoff = timeProvider.GetUtcNow().AddSeconds(-options.Value.GracePeriodSeconds);

        // Single indexed cross-tenant lookup instead of N empty per-tenant queries on every poll tick.
        List<(Guid AttemptId, Guid TenantId, string TenantSlug)> expiredTargets;
        await using (var scanScope = scopeFactory.CreateAsyncScope())
        {
            var tenantContext = scanScope.ServiceProvider.GetRequiredService<ITenantContext>();
            var db = scanScope.ServiceProvider.GetRequiredService<AppDbContext>();

            using (tenantContext.BeginBypassScope("AutoSubmitExpiredAttemptsWorker scan expired attempts across active tenants"))
            {
                expiredTargets = (await (
                    from a in db.ExamAttempts.AsNoTracking()
                    join t in db.Tenants.AsNoTracking() on a.TenantId equals t.Id
                    where t.Status == TenantStatus.Active
                        && a.Status == AttemptStatus.InProgress
                        && a.ExpiresAt <= cutoff
                    orderby a.ExpiresAt, a.Id
                    select new { a.Id, a.TenantId, t.Slug })
                    .Take(BatchSize)
                    .ToListAsync(cancellationToken))
                    .Select(x => (x.Id, x.TenantId, x.Slug))
                    .ToList();
            }
        }

        if (expiredTargets.Count == 0)
        {
            return 0;
        }

        var processed = 0;
        foreach (var (attemptId, tenantId, tenantSlug) in expiredTargets)
        {
            try
            {
                await using var itemScope = scopeFactory.CreateAsyncScope();
                itemScope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(tenantId, tenantSlug);
                var sender = itemScope.ServiceProvider.GetRequiredService<ISender>();
                await sender.Send(new AutoSubmitAttemptCommand(attemptId), cancellationToken);
                processed++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogAttemptAutoSubmitFailed(logger, attemptId, ex);
            }
        }

        if (processed > 0)
        {
            LogAutoSubmittedCount(logger, processed);
        }

        return processed;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Auto-submitted {Count} expired exam attempt(s)")]
    private static partial void LogAutoSubmittedCount(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to auto-submit exam attempt {AttemptId}")]
    private static partial void LogAttemptAutoSubmitFailed(ILogger logger, Guid attemptId, Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled error in AutoSubmitExpiredAttemptsWorker")]
    private static partial void LogWorkerError(ILogger logger, Exception ex);
}
