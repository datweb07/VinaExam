using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.SystemInfo;
using VinaExam.Domain.Common;

namespace VinaExam.Api.Controllers.V1;

/// <summary>System, server-clock, and protected operational diagnostics endpoints.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/system")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class SystemController(
    ISender sender,
    VinaExamMetrics metrics,
    WorkerHeartbeatRegistry workerHeartbeats,
    TimeProvider timeProvider,
    IOptions<ObservabilityOptions> observabilityOptions) : ControllerBase
{
    /// <summary>Gets API name, build version and the authoritative server time (UTC).</summary>
    /// <remarks>
    /// The server clock is the single source of truth for exam timers. Clients may call this
    /// endpoint to estimate their clock skew, but never to decide when an exam ends.
    ///
    /// Sample response:
    ///
    ///     {
    ///       "application": "VinaExam",
    ///       "version": "1.0.0",
    ///       "serverTimeUtc": "2026-12-05T13:10:38.123+00:00"
    ///     }
    /// </remarks>
    /// <response code="200">Runtime information.</response>
    [HttpGet("info")]
    [ProducesResponseType<SystemInfoResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemInfoResponse>> GetInfo(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetSystemInfoQuery(), cancellationToken));

    /// <summary>
    /// Returns in-process operational metrics (<c>System.Diagnostics.Metrics</c>) and background worker heartbeats.
    /// Requires either an authenticated <c>SuperAdmin</c> JWT or a valid <c>X-Diagnostics-Key</c> header.
    /// </summary>
    [HttpGet("metrics")]
    [ProducesResponseType<MetricsSnapshotDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public ActionResult<MetricsSnapshotDto> GetMetrics()
    {
        if (!HealthCheckResponseWriter.IsDiagnosticsAuthorized(HttpContext, allowAnonymousDevFallback: false))
        {
            var isAuthenticated = User.Identity?.IsAuthenticated == true;
            var status = isAuthenticated ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
            var problem = new ProblemDetails
            {
                Status = status,
                Title = isAuthenticated ? "Forbidden." : "Unauthorized.",
                Detail = "SuperAdmin role or a valid X-Diagnostics-Key header is required.",
                Instance = HttpContext.Request.Path,
            };
            problem.Extensions["errorCode"] = isAuthenticated ? ErrorCodes.AuthForbidden : ErrorCodes.AuthUnauthorized;
            problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
            return StatusCode(status, problem);
        }

        var now = timeProvider.GetUtcNow();
        var opts = observabilityOptions.Value;
        var workers = workerHeartbeats.GetSnapshots(
            now,
            opts.WorkerHeartbeatStaleMultiplier,
            opts.WorkerStartupGraceSeconds);
        return Ok(metrics.GetSnapshot(now, workers));
    }
}
