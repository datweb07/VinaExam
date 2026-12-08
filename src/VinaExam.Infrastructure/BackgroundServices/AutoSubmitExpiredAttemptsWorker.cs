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
    TimeProvider timeProvider,
    IOptions<ExamAttemptOptions> options,
    WorkerHeartbeatRegistry heartbeats,
    ILogger<AutoSubmitExpiredAttemptsWorker> logger) : BackgroundService
{
    private const int BatchSize = 50;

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
        var cutoff = timeProvider.GetUtcNow().AddSeconds(-options.Value.GracePeriodSeconds);

        List<(Guid Id, string Slug)> activeTenants;
        await using (var tenantScope = scopeFactory.CreateAsyncScope())
        {
            var db = tenantScope.ServiceProvider.GetRequiredService<AppDbContext>();
            activeTenants = (await db.Tenants
                .AsNoTracking()
                .Where(t => t.Status == TenantStatus.Active)
                .Select(t => new { t.Id, t.Slug })
                .ToListAsync(cancellationToken))
                .Select(t => (t.Id, t.Slug))
                .ToList();
        }

        var processed = 0;
        foreach (var (tenantId, tenantSlug) in activeTenants)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            tenantContext.SetTenant(tenantId, tenantSlug);
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var expiredIds = await dbContext.ExamAttempts
                .AsNoTracking()
                .Where(a => a.Status == AttemptStatus.InProgress && a.ExpiresAt <= cutoff)
                .OrderBy(a => a.ExpiresAt)
                .Select(a => a.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            foreach (var attemptId in expiredIds)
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
