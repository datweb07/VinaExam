using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Attempts;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Public verification endpoint for score reports and PDF certificates.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/verify")]
[Produces("application/json")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
public sealed class VerifyController(ISender sender) : ControllerBase
{
    /// <summary>Verifies the authenticity of an issued exam score certificate by its verification code.</summary>
    [HttpGet("{code}")]
    [ConditionalETag]
    [ResponseCache(Duration = 60, Location = ResponseCacheLocation.Any)]
    [ProducesResponseType<PublicCertificateVerificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicCertificateVerificationDto>> Verify(
        string code,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new VerifyCertificatePublicQuery(code), cancellationToken));
}
