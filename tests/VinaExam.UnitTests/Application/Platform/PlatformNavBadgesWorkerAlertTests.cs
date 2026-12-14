using VinaExam.Application.Common.Diagnostics;

namespace VinaExam.UnitTests.Application.Platform;

public sealed class PlatformNavBadgesWorkerAlertTests
{
    [Fact]
    public void WorkerHeartbeatSnapshots_FlagsStaleAndErroredWorkersAccurately()
    {
        var registry = new WorkerHeartbeatRegistry();
        var start = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);

        registry.Register("HealthyWorker", TimeSpan.FromMinutes(1), start);
        registry.Register("StaleWorker", TimeSpan.FromMinutes(1), start);
        registry.Register("ErroredWorker", TimeSpan.FromMinutes(1), start);

        var now = start.AddMinutes(10);
        registry.RecordBeat("HealthyWorker", now.AddSeconds(-30));
        registry.RecordError("ErroredWorker", now.AddSeconds(-20), "SMTP timeout");

        var snapshots = registry.GetSnapshots(now, staleMultiplier: 3, startupGraceSeconds: 120);

        snapshots.Should().HaveCount(3);
        snapshots.Single(w => w.WorkerName == "HealthyWorker").IsStale.Should().BeFalse();
        snapshots.Single(w => w.WorkerName == "StaleWorker").IsStale.Should().BeTrue();
        snapshots.Single(w => w.WorkerName == "ErroredWorker").LastError.Should().Be("SMTP timeout");

        var alertWorkers = snapshots.Count(w => w.IsStale || !string.IsNullOrEmpty(w.LastError));
        alertWorkers.Should().Be(2);
    }
}
