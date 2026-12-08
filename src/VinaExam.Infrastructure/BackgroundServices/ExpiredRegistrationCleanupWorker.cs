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
        List<(Guid Id, string Slug)> activeTenants;
        using (var scope = scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            activeTenants = (await db.Tenants
                .AsNoTracking()
                .Where(t => t.Status == TenantStatus.Active)
                .Select(t => new { t.Id, t.Slug })
                .ToListAsync(cancellationToken))
                .Select(t => (t.Id, t.Slug))
                .ToList();
        }

        var cutoff = timeProvider.GetUtcNow().Subtract(UnverifiedMaxAge);
        var totalRemoved = 0;

        foreach (var (tenantId, slug) in activeTenants)
        {
            using var scope = scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(tenantId, slug);
            var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

            var expiredUsers = await dbContext.Users
                .Where(u => u.Status == AccountStatus.PendingEmailVerification && u.CreatedAt <= cutoff)
                .Take(50)
                .ToListAsync(cancellationToken);

            if (expiredUsers.Count == 0)
            {
                continue;
            }

            foreach (var user in expiredUsers)
            {
                dbContext.Users.Remove(user); // Converted to SoftDelete by AuditableEntityInterceptor.
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            totalRemoved += expiredUsers.Count;
            LogCleanedUp(logger, expiredUsers.Count, slug);
        }

        return totalRemoved;
    }
}
