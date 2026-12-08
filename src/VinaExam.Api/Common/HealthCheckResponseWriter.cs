using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Users;

namespace VinaExam.Api.Common;

/// <summary>
/// Writes a compact JSON body for health check endpoints.
/// Detailed per-check diagnostics (DB timings, worker heartbeats) are ONLY exposed when the caller
/// presents a valid <c>X-Diagnostics-Key</c> header, is an authenticated SuperAdmin, or is running
/// in a non-Production environment with no key configured.
/// </summary>
internal static class HealthCheckResponseWriter
{
    public const string DiagnosticsKeyHeader = "X-Diagnostics-Key";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        var includeDetails = IsDiagnosticsAuthorized(context);
        if (!includeDetails || report.Entries.Count == 0)
        {
            var minimalBody = new
            {
                status = report.Status.ToString(),
                totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
            };
            return context.Response.WriteAsync(JsonSerializer.Serialize(minimalBody, JsonOptions));
        }

        var detailedBody = new
        {
            status = report.Status.ToString(),
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
            checks = report.Entries.ToDictionary(
                e => e.Key,
                e => new
                {
                    status = e.Value.Status.ToString(),
                    durationMs = Math.Round(e.Value.Duration.TotalMilliseconds, 1),
                    description = e.Value.Description,
                    data = e.Value.Data.Count > 0 ? e.Value.Data : null,
                }),
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(detailedBody, JsonOptions));
    }

    internal static bool IsDiagnosticsAuthorized(HttpContext context, bool allowAnonymousDevFallback = true)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && context.User.IsInRole(nameof(UserRole.SuperAdmin)))
        {
            return true;
        }

        var options = context.RequestServices.GetService<IOptions<ObservabilityOptions>>()?.Value;
        var configuredKey = options?.DiagnosticsApiKey;
        if (!string.IsNullOrWhiteSpace(configuredKey))
        {
            var provided = context.Request.Headers[DiagnosticsKeyHeader].FirstOrDefault();
            return FixedTimeEquals(provided, configuredKey);
        }

        if (!allowAnonymousDevFallback)
        {
            return false;
        }

        var env = context.RequestServices.GetService<IHostEnvironment>();
        return env is not null && !env.IsProduction();
    }

    internal static bool FixedTimeEquals(string? provided, string expected)
    {
        if (string.IsNullOrWhiteSpace(provided))
        {
            return false;
        }

        var providedBytes = Encoding.UTF8.GetBytes(provided.Trim());
        var expectedBytes = Encoding.UTF8.GetBytes(expected.Trim());
        return providedBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}
