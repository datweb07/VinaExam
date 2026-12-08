using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace VinaExam.Application.Common.Diagnostics;

public sealed record MetricsSnapshotDto(
    DateTimeOffset CapturedAtUtc,
    long ExamSubmissions,
    long AutoExamSubmissions,
    long WebhooksProcessed,
    long WebhooksFailed,
    long RateLimitRejected,
    IReadOnlyDictionary<string, long> RateLimitRejectedByPolicy,
    long EmailsSent,
    long EmailsFailed,
    long OutboundEmailsRateLimited,
    IReadOnlyList<WorkerHeartbeatSnapshot> Workers,
    long CacheHits = 0,
    long CacheMisses = 0);

/// <summary>
/// Application-level operational and business metrics built on <see cref="System.Diagnostics.Metrics"/>
/// (zero external telemetry infrastructure required; compatible with <c>dotnet-counters</c>,
/// <c>GET /api/v1/system/metrics</c>, and OpenTelemetry if added later).
/// </summary>
public sealed class VinaExamMetrics : IDisposable
{
    public const string MeterName = "VinaExam";

    private readonly Meter _meter;
    private readonly Counter<long> _examSubmissions;
    private readonly Histogram<double> _examGradingDurationMs;
    private readonly Counter<long> _webhooksProcessed;
    private readonly Counter<long> _webhooksFailed;
    private readonly Counter<long> _rateLimitRejected;
    private readonly Counter<long> _emailsSent;
    private readonly Counter<long> _emailsFailed;
    private readonly Counter<long> _outboundEmailsRateLimited;
    private readonly Counter<long> _cacheHits;
    private readonly Counter<long> _cacheMisses;
    private readonly ConcurrentDictionary<string, long> _rateLimitRejectedByPolicy = new(StringComparer.Ordinal);

    private long _totalExamSubmissions;
    private long _totalAutoExamSubmissions;
    private long _totalWebhooksProcessed;
    private long _totalWebhooksFailed;
    private long _totalRateLimitRejected;
    private long _totalEmailsSent;
    private long _totalEmailsFailed;
    private long _totalOutboundEmailsRateLimited;
    private long _totalCacheHits;
    private long _totalCacheMisses;

    public VinaExamMetrics()
    {
        _meter = new Meter(MeterName, "1.0.0");
        _examSubmissions = _meter.CreateCounter<long>(
            name: "vinaexam.exam.submissions",
            unit: "{attempt}",
            description: "Total graded exam submissions.");
        _examGradingDurationMs = _meter.CreateHistogram<double>(
            name: "vinaexam.exam.grading_duration_ms",
            unit: "ms",
            description: "Time spent grading an exam attempt.");
        _webhooksProcessed = _meter.CreateCounter<long>(
            name: "vinaexam.webhook.processed",
            unit: "{webhook}",
            description: "Total payment webhooks processed successfully.");
        _webhooksFailed = _meter.CreateCounter<long>(
            name: "vinaexam.webhook.failed",
            unit: "{webhook}",
            description: "Total payment webhooks rejected or failed.");
        _rateLimitRejected = _meter.CreateCounter<long>(
            name: "vinaexam.rate_limit.rejected",
            unit: "{request}",
            description: "Total HTTP requests rejected with 429 Too Many Requests.");
        _emailsSent = _meter.CreateCounter<long>(
            name: "vinaexam.email.sent",
            unit: "{email}",
            description: "Total outbox emails dispatched successfully.");
        _emailsFailed = _meter.CreateCounter<long>(
            name: "vinaexam.email.failed",
            unit: "{email}",
            description: "Total outbox email dispatch failures.");
        _outboundEmailsRateLimited = _meter.CreateCounter<long>(
            name: "vinaexam.email.outbound_rate_limited",
            unit: "{batch}",
            description: "Total outbound email dispatch cycles paused by the SMTP token bucket.");
        _cacheHits = _meter.CreateCounter<long>(
            name: "vinaexam.cache.hits",
            unit: "{lookup}",
            description: "Total in-memory cache hits.");
        _cacheMisses = _meter.CreateCounter<long>(
            name: "vinaexam.cache.misses",
            unit: "{lookup}",
            description: "Total in-memory cache misses requiring a backend load.");
    }

    public long TotalExamSubmissions => Interlocked.Read(ref _totalExamSubmissions);

    public long TotalWebhooksProcessed => Interlocked.Read(ref _totalWebhooksProcessed);

    public long TotalWebhooksFailed => Interlocked.Read(ref _totalWebhooksFailed);

    public long TotalRateLimitRejected => Interlocked.Read(ref _totalRateLimitRejected);

    public long TotalEmailsSent => Interlocked.Read(ref _totalEmailsSent);

    public long TotalEmailsFailed => Interlocked.Read(ref _totalEmailsFailed);

    public long TotalOutboundEmailsRateLimited => Interlocked.Read(ref _totalOutboundEmailsRateLimited);

    public long TotalCacheHits => Interlocked.Read(ref _totalCacheHits);

    public long TotalCacheMisses => Interlocked.Read(ref _totalCacheMisses);

    public IReadOnlyDictionary<string, long> RateLimitRejectedByPolicy => _rateLimitRejectedByPolicy;

    public void RecordExamSubmission(bool autoSubmitted, bool isLate, double gradingDurationMs)
    {
        Interlocked.Increment(ref _totalExamSubmissions);
        if (autoSubmitted)
        {
            Interlocked.Increment(ref _totalAutoExamSubmissions);
        }

        _examSubmissions.Add(
            1,
            new KeyValuePair<string, object?>("auto_submitted", autoSubmitted),
            new KeyValuePair<string, object?>("is_late", isLate));
        _examGradingDurationMs.Record(Math.Max(0, gradingDurationMs));
    }

    public void RecordWebhookResult(string scope, bool succeeded)
    {
        if (succeeded)
        {
            Interlocked.Increment(ref _totalWebhooksProcessed);
            _webhooksProcessed.Add(1, new KeyValuePair<string, object?>("scope", scope));
        }
        else
        {
            Interlocked.Increment(ref _totalWebhooksFailed);
            _webhooksFailed.Add(1, new KeyValuePair<string, object?>("scope", scope));
        }
    }

    public void RecordRateLimitRejected(string policy, string endpoint)
    {
        Interlocked.Increment(ref _totalRateLimitRejected);
        _rateLimitRejectedByPolicy.AddOrUpdate(policy, 1, static (_, current) => current + 1);
        _rateLimitRejected.Add(
            1,
            new KeyValuePair<string, object?>("policy", policy),
            new KeyValuePair<string, object?>("endpoint", endpoint));
    }

    public void RecordEmailDispatched(bool succeeded)
    {
        if (succeeded)
        {
            Interlocked.Increment(ref _totalEmailsSent);
            _emailsSent.Add(1);
        }
        else
        {
            Interlocked.Increment(ref _totalEmailsFailed);
            _emailsFailed.Add(1);
        }
    }

    public void RecordOutboundEmailRateLimited(int deferredCount)
    {
        Interlocked.Increment(ref _totalOutboundEmailsRateLimited);
        _outboundEmailsRateLimited.Add(
            1,
            new KeyValuePair<string, object?>("deferred_count", deferredCount));
    }

    public void RecordCacheHit(string keyPrefix)
    {
        Interlocked.Increment(ref _totalCacheHits);
        _cacheHits.Add(1, new KeyValuePair<string, object?>("prefix", keyPrefix));
    }

    public void RecordCacheMiss(string keyPrefix)
    {
        Interlocked.Increment(ref _totalCacheMisses);
        _cacheMisses.Add(1, new KeyValuePair<string, object?>("prefix", keyPrefix));
    }

    public MetricsSnapshotDto GetSnapshot(DateTimeOffset now, IReadOnlyList<WorkerHeartbeatSnapshot> workers) => new(
        now,
        Interlocked.Read(ref _totalExamSubmissions),
        Interlocked.Read(ref _totalAutoExamSubmissions),
        Interlocked.Read(ref _totalWebhooksProcessed),
        Interlocked.Read(ref _totalWebhooksFailed),
        Interlocked.Read(ref _totalRateLimitRejected),
        new Dictionary<string, long>(_rateLimitRejectedByPolicy, StringComparer.Ordinal),
        Interlocked.Read(ref _totalEmailsSent),
        Interlocked.Read(ref _totalEmailsFailed),
        Interlocked.Read(ref _totalOutboundEmailsRateLimited),
        workers,
        Interlocked.Read(ref _totalCacheHits),
        Interlocked.Read(ref _totalCacheMisses));

    public void Dispose() => _meter.Dispose();
}
