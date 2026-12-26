using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.CenterCare;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>Sends the alerts and weekly emails parents switched on for their children.</summary>
internal sealed partial class ChildAlertWorker(
    IServiceScopeFactory scopeFactory,
    IDistributedLockService distributedLock,
    TimeProvider timeProvider,
    WorkerHeartbeatRegistry heartbeats,
    ILogger<ChildAlertWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(30);

    [LoggerMessage(Level = LogLevel.Warning, Message = "ChildAlertWorker encountered an error.")]
    private static partial void LogWorkerError(ILogger logger, Exception ex);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        heartbeats.Register(nameof(ChildAlertWorker), PollInterval, timeProvider.GetUtcNow());
        using var timer = new PeriodicTimer(PollInterval);
        try
        {
            do
            {
                try
                {
                    await SweepAsync(stoppingToken);
                    heartbeats.RecordBeat(nameof(ChildAlertWorker), timeProvider.GetUtcNow());
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogWorkerError(logger, ex);
                    heartbeats.RecordError(nameof(ChildAlertWorker), timeProvider.GetUtcNow(), ex.Message);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    private async Task SweepAsync(CancellationToken cancellationToken)
    {
        await using var handle = await distributedLock.TryAcquireAsync("worker:child-alerts", cancellationToken);
        if (handle is null)
        {
            return;
        }

        List<(Guid Id, string Slug)> tenants;
        using (var scope = scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            using var bypass = scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginBypassScope("ChildAlertWorker list tenants with rules");
            tenants = (await db.Tenants.AsNoTracking()
                .Where(t => t.Status == TenantStatus.Active && db.ChildAlertRules.Any(r => r.TenantId == t.Id))
                .Select(t => new { t.Id, t.Slug })
                .ToListAsync(cancellationToken)).Select(t => (t.Id, t.Slug)).ToList();
        }

        foreach (var (id, slug) in tenants)
        {
            using var scope = scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(id, slug);
            try
            {
                await scope.ServiceProvider.GetRequiredService<ISender>().Send(new RunChildAlertsCommand(), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogWorkerError(logger, ex); // One center must not stop the others.
            }
        }
    }
}
