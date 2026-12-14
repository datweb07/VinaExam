using System.Security.Cryptography;
using System.Text;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Platform;

namespace VinaExam.Api.Controllers.V1;

/// <summary>
/// Public status page endpoint (zero-cost self-hosted status page, ADR-048)
/// and diagnostics-key-authenticated backup ingestion hook for free GitHub Actions pg_dump cron (ADR-047).
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/public/status")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PublicStatusController(
    ISender sender,
    IOptions<ObservabilityOptions> observabilityOptions) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<PublicStatusPageDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PublicStatusPageDto>> GetPublicStatus(CancellationToken ct) =>
        Ok(await sender.Send(new GetPublicStatusPageQuery(), ct));

    /// <summary>
    /// Allows a free GitHub Actions scheduled pg_dump job to report backup telemetry
    /// using the existing <c>X-Diagnostics-Key</c> secret without needing a SuperAdmin JWT.
    /// </summary>
    [HttpPost("backup-report")]
    [AllowAnonymous]
    [ProducesResponseType<PlatformBackupRecordDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PlatformBackupRecordDto>> ReportBackupFromCi(
        [FromBody] ReportPlatformBackupCommand command,
        CancellationToken ct)
    {
        var expectedKey = observabilityOptions.Value.DiagnosticsApiKey;
        var providedKey = Request.Headers["X-Diagnostics-Key"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(expectedKey)
            || string.IsNullOrWhiteSpace(providedKey)
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedKey),
                Encoding.UTF8.GetBytes(providedKey)))
        {
            return Unauthorized();
        }

        var recorded = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, recorded);
    }
}
