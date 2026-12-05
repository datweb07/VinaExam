using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Attempts;
using VinaExam.Domain.Attempts;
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
    ILogger<AutoSubmitExpiredAttemptsWorker> logger) : BackgroundService
{
    private const int BatchSize = 50;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(options.Value.AutoSubmitPollIntervalSeconds);
        using var timer = new PeriodicTimer(interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessExpiredBatchAsync(stoppingToken);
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

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var expiredIds = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.Status == AttemptStatus.InProgress && a.ExpiresAt <= cutoff)
            .OrderBy(a => a.ExpiresAt)
            .Select(a => a.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        if (expiredIds.Count == 0)
        {
            return 0;
        }

        var processed = 0;
        foreach (var attemptId in expiredIds)
        {
            try
            {
                await using var itemScope = scopeFactory.CreateAsyncScope();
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
