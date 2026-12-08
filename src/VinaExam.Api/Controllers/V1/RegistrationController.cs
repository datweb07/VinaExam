using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Onboarding;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Optional per-tenant self-registration, email verification, admin approval workflow, and tenant email error queue.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/registration")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class RegistrationController(ISender sender) : ControllerBase
{
    public sealed record VerifyEmailBody(string Token, string? PublicBaseUrl = null);

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.RegistrationPolicyName)]
    [ProducesResponseType<SelfRegisterResultDto>(StatusCodes.Status202Accepted)]
    public async Task<ActionResult<SelfRegisterResultDto>> Register(
        [FromBody] SelfRegisterCommand command,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return Accepted(result);
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    [ProducesResponseType<VerifyEmailResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<VerifyEmailResultDto>> VerifyEmail(
        [FromBody] VerifyEmailBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new VerifyEmailCommand(body.Token, body.PublicBaseUrl), cancellationToken));

    [HttpGet("pending")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<PendingApprovalsResponseDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PendingApprovalsResponseDto>> GetPending(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPendingApprovalsQuery(), cancellationToken));

    [HttpPost("approve")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<int>(StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> Approve(
        [FromBody] ApproveRegistrationsCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpPost("reject")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<int>(StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> Reject(
        [FromBody] RejectRegistrationsCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpGet("settings")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<RegistrationSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RegistrationSettingsDto>> GetSettings(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetRegistrationSettingsQuery(), cancellationToken));

    [HttpPut("settings")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<RegistrationSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RegistrationSettingsDto>> UpdateSettings(
        [FromBody] UpdateRegistrationSettingsCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpGet("failed-emails")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<FailedOutboxEmailDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FailedOutboxEmailDto>>> GetFailedEmails(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetFailedOutboxEmailsQuery(), cancellationToken));

    [HttpPost("failed-emails/{id:guid}/retry")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RetryFailedEmail(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new RetryFailedOutboxEmailCommand(id), cancellationToken);
        return NoContent();
    }
}
