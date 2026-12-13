using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Operations;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodically executes due <see cref="Domain.Operations.RecurringBillingSchedule"/> entries across active tenants
/// to auto-generate tuition invoices and dispatch reminder notifications/emails idempotently.
/// Protected by a PostgreSQL advisory lock so multi-instance deployments never double-bill.
/// </summary>
internal sealed partial class RecurringBillingWorker(
    IServiceScopeFactory scopeFactory,
    IDistributedLockService distributedLock,
    TimeProvider timeProvider,
    WorkerHeartbeatRegistry heartbeats,
    ILogger<RecurringBillingWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(60);
    private const string AdvisoryLockName = "worker:recurring-billing-sweep";

    [LoggerMessage(Level = LogLevel.Warning, Message = "RecurringBillingWorker encountered an error.")]
    private static partial void LogWorkerError(ILogger logger, Exception ex);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        heartbeats.Register(nameof(RecurringBillingWorker), PollInterval, timeProvider.GetUtcNow());
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepDueSchedulesAsync(stoppingToken);
                heartbeats.RecordBeat(nameof(RecurringBillingWorker), timeProvider.GetUtcNow());
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogWorkerError(logger, ex);
                heartbeats.RecordError(nameof(RecurringBillingWorker), timeProvider.GetUtcNow(), ex.Message);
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

    private async Task SweepDueSchedulesAsync(CancellationToken cancellationToken)
    {
        await using var lockHandle = await distributedLock.TryAcquireAsync(AdvisoryLockName, cancellationToken);
        if (lockHandle is null)
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        List<(Guid Id, string Slug)> activeTenants;
        using (tenantContext.BeginBypassScope("RecurringBillingWorker list active tenants"))
        {
            activeTenants = (await dbContext.Tenants
                .AsNoTracking()
                .Where(t => t.Status == TenantStatus.Active)
                .Select(t => new { t.Id, t.Slug })
                .ToListAsync(cancellationToken))
                .Select(t => (t.Id, t.Slug))
                .ToList();
        }

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        foreach (var (tenantId, slug) in activeTenants)
        {
            tenantContext.SetTenant(tenantId, slug);
            try
            {
                var dueScheduleIds = await dbContext.RecurringBillingSchedules
                    .AsNoTracking()
                    .Where(s => s.IsActive && s.NextRunDate <= today)
                    .Select(s => s.Id)
                    .ToListAsync(cancellationToken);

                foreach (var scheduleId in dueScheduleIds)
                {
                    await sender.Send(new RunRecurringBillingScheduleCommand(scheduleId), cancellationToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogWorkerError(logger, ex);
            }
            finally
            {
                tenantContext.ClearTenant();
            }
        }
    }
}
