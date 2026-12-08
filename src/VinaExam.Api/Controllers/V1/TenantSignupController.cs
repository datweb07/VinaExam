using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Tenancy;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Public organization signup (outside any tenant) with email verification and anti-abuse protection.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/signup")]
[Produces("application/json")]
public sealed class TenantSignupController(ISender sender) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.RegistrationPolicyName)]
    [ProducesResponseType<SubmitTenantSignupResultDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SubmitTenantSignupResultDto>> Submit(
        [FromBody] SubmitTenantSignupCommand command,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return Accepted(result);
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    [ProducesResponseType<VerifyTenantSignupResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<VerifyTenantSignupResultDto>> VerifyEmail(
        [FromBody] VerifyTenantSignupEmailCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    [ProducesResponseType<string>(StatusCodes.Status200OK)]
    public async Task<ActionResult<string>> ResendVerification(
        [FromBody] ResendSignupVerificationCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));
}
