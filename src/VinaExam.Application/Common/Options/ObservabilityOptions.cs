using System.ComponentModel.DataAnnotations;

namespace VinaExam.Application.Common.Options;

/// <summary>
/// Lightweight observability, slow-operation threshold, compression, and internal diagnostics settings.
/// </summary>
public sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    /// <summary>HTTP requests slower than this threshold (ms) are elevated to Warning logs.</summary>
    [Range(50, 60000)]
    public int SlowRequestThresholdMs { get; init; } = 500;

    /// <summary>SQL commands slower than this threshold (ms) emit a structured Warning log (without parameter values).</summary>
    [Range(20, 60000)]
    public int SlowQueryThresholdMs { get; init; } = 200;

    /// <summary>
    /// Shared secret sent via <c>X-Diagnostics-Key</c> header to authorize detailed <c>/health/ready</c>
    /// diagnostics and <c>GET /api/v1/system/metrics</c>. Leave empty only in local Development/Testing.
    /// </summary>
    public string DiagnosticsApiKey { get; init; } = string.Empty;

    /// <summary>
    /// Multiplier applied to each background worker's poll interval before its heartbeat is considered stale.
    /// </summary>
    [Range(2, 20)]
    public int WorkerHeartbeatStaleMultiplier { get; init; } = 3;

    /// <summary>Grace period after application boot before workers without a first beat are flagged stale.</summary>
    [Range(10, 600)]
    public int WorkerStartupGraceSeconds { get; init; } = 120;

    /// <summary>
    /// Enables Brotli/Gzip compression over HTTPS when TLS terminates directly on Kestrel.
    /// Disabled by default as a BREACH mitigation; reverse proxies (Render/Nginx) terminate TLS ahead of HTTP Kestrel.
    /// </summary>
    public bool EnableHttpsCompression { get; init; }
}
