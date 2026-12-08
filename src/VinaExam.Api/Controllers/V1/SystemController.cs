using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Common;
using VinaExam.Application.Features.SystemInfo;

namespace VinaExam.Api.Controllers.V1;

/// <summary>System / diagnostic endpoints.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/system")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class SystemController(ISender sender) : ControllerBase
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
}
