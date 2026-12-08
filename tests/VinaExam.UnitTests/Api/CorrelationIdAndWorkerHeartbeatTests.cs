using Microsoft.Extensions.Time.Testing;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Diagnostics;

namespace VinaExam.UnitTests.Api;

public sealed class CorrelationIdAndWorkerHeartbeatTests
{
    [Theory]
    [InlineData("req-12345")]
    [InlineData("abc_DEF.09-xyz")]
    [InlineData("4f8c9a12b6e4401fb9c23f7a1c02e9d1")]
    public void IsValidCorrelationId_AcceptsSafeAsciiTokens(string value) =>
        CorrelationIdMiddleware.IsValidCorrelationId(value).Should().BeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("has space")]
    [InlineData("bad\r\ninjected")]
    [InlineData("path/traversal")]
    [InlineData("<script>alert(1)</script>")]
    public void IsValidCorrelationId_RejectsUnsafeOrMalformedValues(string? value) =>
        CorrelationIdMiddleware.IsValidCorrelationId(value).Should().BeFalse();

    [Fact]
    public void IsValidCorrelationId_RejectsOversizedValue() =>
        CorrelationIdMiddleware.IsValidCorrelationId(new string('a', CorrelationIdMiddleware.MaxLength + 1)).Should().BeFalse();

    [Fact]
    public void WorkerHeartbeatRegistry_FlagsWorkerStale_OnlyAfterSilenceExceedsThreshold()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
        var registry = new WorkerHeartbeatRegistry();

        registry.Register("OutboxEmailWorker", TimeSpan.FromSeconds(10), clock.GetUtcNow());

        // Within startup grace period (120s) -> not stale.
        registry.GetSnapshots(clock.GetUtcNow(), staleMultiplier: 3, startupGraceSeconds: 120)
            .Should().ContainSingle(s => s.WorkerName == "OutboxEmailWorker" && !s.IsStale);

        // Record a beat at t=+30s.
        clock.Advance(TimeSpan.FromSeconds(30));
        registry.RecordBeat("OutboxEmailWorker", clock.GetUtcNow());
        var healthy = registry.GetSnapshots(clock.GetUtcNow(), staleMultiplier: 3, startupGraceSeconds: 120)[0];
        healthy.IsStale.Should().BeFalse();
        healthy.SuccessCount.Should().Be(1);

        // Advance past max(10s * 3, 120s) = 120s -> becomes stale.
        clock.Advance(TimeSpan.FromSeconds(121));
        var stale = registry.GetSnapshots(clock.GetUtcNow(), staleMultiplier: 3, startupGraceSeconds: 120)[0];
        stale.IsStale.Should().BeTrue();

        // Recording an error updates error counter & refreshes liveness timestamp.
        registry.RecordError("OutboxEmailWorker", clock.GetUtcNow(), "SMTP timeout");
        var afterErr = registry.GetSnapshots(clock.GetUtcNow(), staleMultiplier: 3, startupGraceSeconds: 120)[0];
        afterErr.ErrorCount.Should().Be(1);
        afterErr.LastError.Should().Be("SMTP timeout");
        afterErr.IsStale.Should().BeFalse();
    }
}
