using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodically soft-deletes unverified self-registered accounts (<see cref="AccountStatus.PendingEmailVerification"/>)
/// older than 48 hours so abandoned registrations do not consume email slots or clutter the database.
/// </summary>
internal sealed partial class ExpiredRegistrationCleanupWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    WorkerHeartbeatRegistry heartbeats,
    ILogger<ExpiredRegistrationCleanupWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan UnverifiedMaxAge = TimeSpan.FromHours(48);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cleaned up {Count} expired unverified registration(s) for tenant {Slug}.")]
    private static partial void LogCleanedUp(ILogger logger, int count, string slug);

    [LoggerMessage(Level = LogLevel.Warning, Message = "ExpiredRegistrationCleanupWorker encountered an error.")]
    private static partial void LogWorkerError(ILogger logger, Exception ex);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        heartbeats.Register(nameof(ExpiredRegistrationCleanupWorker), PollInterval, timeProvider.GetUtcNow());
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupExpiredAsync(stoppingToken);
                heartbeats.RecordBeat(nameof(ExpiredRegistrationCleanupWorker), timeProvider.GetUtcNow());
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogWorkerError(logger, ex);
                heartbeats.RecordError(nameof(ExpiredRegistrationCleanupWorker), timeProvider.GetUtcNow(), ex.Message);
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

    internal async Task<int> CleanupExpiredAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var cutoff = now.Subtract(UnverifiedMaxAge);

        // Bulk SQL UPDATE across all active tenants (eliminates N+1 tenant loops & loading tracked entities).
        using var scope = scopeFactory.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        int totalRemoved;
        using (tenantContext.BeginBypassScope("ExpiredRegistrationCleanupWorker bulk soft-delete unverified accounts"))
        {
            var activeTenantIds = dbContext.Tenants
                .AsNoTracking()
                .Where(t => t.Status == TenantStatus.Active)
                .Select(t => (Guid?)t.Id);

            totalRemoved = await dbContext.Users
                .Where(u => u.TenantId != null
                    && activeTenantIds.Contains(u.TenantId)
                    && u.Status == AccountStatus.PendingEmailVerification
                    && u.CreatedAt <= cutoff)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(u => u.IsDeleted, true)
                        .SetProperty(u => u.DeletedAt, now)
                        .SetProperty(u => u.UpdatedAt, now),
                    cancellationToken);
        }

        if (totalRemoved > 0)
        {
            LogCleanedUp(logger, totalRemoved, "all-active");
        }

        return totalRemoved;
    }
}
