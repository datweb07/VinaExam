using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace VinaExam.Application.Common.Diagnostics;

/// <summary>
/// Application-level operational metrics built on <see cref="System.Diagnostics.Metrics"/>
/// (zero external telemetry infrastructure required; compatible with <c>dotnet-counters</c>,
/// internal diagnostics endpoints, and OpenTelemetry if added later).
/// </summary>
public sealed class VinaExamMetrics : IDisposable
{
    public const string MeterName = "VinaExam";

    private readonly Meter _meter;
    private readonly Counter<long> _rateLimitRejected;
    private readonly Counter<long> _outboundEmailsRateLimited;
    private readonly ConcurrentDictionary<string, long> _rateLimitRejectedByPolicy = new(StringComparer.Ordinal);
    private long _totalRateLimitRejected;
    private long _totalOutboundEmailsRateLimited;

    public VinaExamMetrics()
    {
        _meter = new Meter(MeterName, "1.0.0");
        _rateLimitRejected = _meter.CreateCounter<long>(
            name: "vinaexam.rate_limit.rejected",
            unit: "{request}",
            description: "Total HTTP requests rejected with 429 Too Many Requests.");
        _outboundEmailsRateLimited = _meter.CreateCounter<long>(
            name: "vinaexam.email.outbound_rate_limited",
            unit: "{batch}",
            description: "Total outbound email dispatch cycles paused by the SMTP token bucket.");
    }

    public long TotalRateLimitRejected => Interlocked.Read(ref _totalRateLimitRejected);

    public long TotalOutboundEmailsRateLimited => Interlocked.Read(ref _totalOutboundEmailsRateLimited);

    public IReadOnlyDictionary<string, long> RateLimitRejectedByPolicy => _rateLimitRejectedByPolicy;

    public void RecordRateLimitRejected(string policy, string endpoint)
    {
        Interlocked.Increment(ref _totalRateLimitRejected);
        _rateLimitRejectedByPolicy.AddOrUpdate(policy, 1, static (_, current) => current + 1);
        _rateLimitRejected.Add(
            1,
            new KeyValuePair<string, object?>("policy", policy),
            new KeyValuePair<string, object?>("endpoint", endpoint));
    }

    public void RecordOutboundEmailRateLimited(int deferredCount)
    {
        Interlocked.Increment(ref _totalOutboundEmailsRateLimited);
        _outboundEmailsRateLimited.Add(
            1,
            new KeyValuePair<string, object?>("deferred_count", deferredCount));
    }

    public void Dispose() => _meter.Dispose();
}
