using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Options;

namespace VinaExam.Infrastructure.Health;

/// <summary>
/// Readiness health check verifying that all registered background workers have reported a heartbeat
/// within <c>ExpectedInterval * WorkerHeartbeatStaleMultiplier</c> (after the initial startup grace window).
/// </summary>
internal sealed class WorkerHeartbeatHealthCheck(
    WorkerHeartbeatRegistry registry,
    TimeProvider timeProvider,
    IOptions<ObservabilityOptions> options) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var opts = options.Value;
        var snapshots = registry.GetSnapshots(
            timeProvider.GetUtcNow(),
            opts.WorkerHeartbeatStaleMultiplier,
            opts.WorkerStartupGraceSeconds);

        var data = snapshots.ToDictionary(
            s => s.WorkerName,
            object (s) => new
            {
                lastBeatAtUtc = s.LastBeatAtUtc,
                expectedIntervalSeconds = (int)s.ExpectedInterval.TotalSeconds,
                successCount = s.SuccessCount,
                errorCount = s.ErrorCount,
                isStale = s.IsStale,
            },
            StringComparer.Ordinal);

        var staleWorkers = snapshots.Where(s => s.IsStale).Select(s => s.WorkerName).ToList();
        if (staleWorkers.Count > 0)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"Stale background worker(s): {string.Join(", ", staleWorkers)}",
                data: data));
        }

        return Task.FromResult(HealthCheckResult.Healthy(
            $"{snapshots.Count} background worker(s) active.",
            data: data));
    }
}
