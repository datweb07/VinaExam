using System.Collections.Concurrent;

namespace VinaExam.Application.Common.Diagnostics;

public sealed record WorkerHeartbeatSnapshot(
    string WorkerName,
    TimeSpan ExpectedInterval,
    DateTimeOffset RegisteredAtUtc,
    DateTimeOffset? LastBeatAtUtc,
    long SuccessCount,
    long ErrorCount,
    string? LastError,
    bool IsStale);

/// <summary>
/// Tracks periodic liveness heartbeats for every hosted <c>BackgroundService</c> so <c>/health/ready</c>
/// can detect a silently stalled worker without external monitoring infrastructure.
/// </summary>
public sealed class WorkerHeartbeatRegistry
{
    private readonly ConcurrentDictionary<string, WorkerEntry> _workers = new(StringComparer.Ordinal);

    public void Register(string workerName, TimeSpan expectedInterval, DateTimeOffset nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workerName);
        var interval = expectedInterval > TimeSpan.Zero ? expectedInterval : TimeSpan.FromMinutes(1);
        _workers.AddOrUpdate(
            workerName,
            _ => new WorkerEntry(workerName, interval, nowUtc),
            (_, existing) => existing with { ExpectedInterval = interval });
    }

    public void RecordBeat(string workerName, DateTimeOffset nowUtc)
    {
        _workers.AddOrUpdate(
            workerName,
            _ => new WorkerEntry(workerName, TimeSpan.FromMinutes(1), nowUtc) { LastBeatAtUtc = nowUtc, SuccessCount = 1 },
            (_, existing) => existing with
            {
                LastBeatAtUtc = nowUtc,
                SuccessCount = existing.SuccessCount + 1,
                LastError = null,
            });
    }

    public void RecordError(string workerName, DateTimeOffset nowUtc, string errorMessage)
    {
        var truncated = errorMessage.Length > 300 ? errorMessage[..300] : errorMessage;
        _workers.AddOrUpdate(
            workerName,
            _ => new WorkerEntry(workerName, TimeSpan.FromMinutes(1), nowUtc)
            {
                LastBeatAtUtc = nowUtc,
                ErrorCount = 1,
                LastError = truncated,
            },
            (_, existing) => existing with
            {
                LastBeatAtUtc = nowUtc,
                ErrorCount = existing.ErrorCount + 1,
                LastError = truncated,
            });
    }

    public IReadOnlyList<WorkerHeartbeatSnapshot> GetSnapshots(
        DateTimeOffset nowUtc,
        int staleMultiplier = 3,
        int startupGraceSeconds = 120)
    {
        var multiplier = Math.Max(2, staleMultiplier);
        var grace = TimeSpan.FromSeconds(Math.Max(10, startupGraceSeconds));

        return _workers.Values
            .OrderBy(w => w.WorkerName, StringComparer.Ordinal)
            .Select(w =>
            {
                var maxAllowedSilence = TimeSpan.FromTicks(w.ExpectedInterval.Ticks * multiplier);
                if (maxAllowedSilence < grace)
                {
                    maxAllowedSilence = grace;
                }

                var referenceTime = w.LastBeatAtUtc ?? w.RegisteredAtUtc;
                var isStale = (nowUtc - referenceTime) > maxAllowedSilence;

                return new WorkerHeartbeatSnapshot(
                    w.WorkerName,
                    w.ExpectedInterval,
                    w.RegisteredAtUtc,
                    w.LastBeatAtUtc,
                    w.SuccessCount,
                    w.ErrorCount,
                    w.LastError,
                    isStale);
            })
            .ToList();
    }

    private sealed record WorkerEntry(
        string WorkerName,
        TimeSpan ExpectedInterval,
        DateTimeOffset RegisteredAtUtc)
    {
        public DateTimeOffset? LastBeatAtUtc { get; init; }

        public long SuccessCount { get; init; }

        public long ErrorCount { get; init; }

        public string? LastError { get; init; }
    }
}
