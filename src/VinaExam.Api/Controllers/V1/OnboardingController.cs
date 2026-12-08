using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Onboarding;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Tenant user onboarding: email invitations, class join codes, and parent link codes.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/onboarding")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class OnboardingController(ISender sender) : ControllerBase
{
    public sealed record CreateJoinCodeBody(int? ExpiresInDays = 14, int? MaxUses = null);

    public sealed record RedeemCodeBody(string Code);

    [HttpGet("invitations")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<TenantInvitationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TenantInvitationDto>>> GetInvitations(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetInvitationsQuery(), cancellationToken));

    [HttpPost("invitations")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<TenantInvitationDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantInvitationDto>> CreateInvitation(
        [FromBody] CreateInvitationCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetInvitations), created);
    }

    [HttpPost("invitations/{id:guid}/revoke")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeInvitation(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new RevokeInvitationCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("invitations/accept")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.RegistrationPolicyName)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> AcceptInvitation(
        [FromBody] AcceptInvitationCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpGet("classes/{classGroupId:guid}/join-codes")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<ClassJoinCodeDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassJoinCodeDto>>> GetClassJoinCodes(
        Guid classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassJoinCodesQuery(classGroupId), cancellationToken));

    [HttpPost("classes/{classGroupId:guid}/join-codes")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ClassJoinCodeDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ClassJoinCodeDto>> CreateClassJoinCode(
        Guid classGroupId,
        [FromBody] CreateJoinCodeBody? body,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateClassJoinCodeCommand(classGroupId, body?.ExpiresInDays ?? 14, body?.MaxUses),
            cancellationToken);
        return CreatedAtAction(nameof(GetClassJoinCodes), new { classGroupId }, created);
    }

    [HttpPost("join-codes/{id:guid}/revoke")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeClassJoinCode(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new RevokeClassJoinCodeCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("join-class")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<JoinClassResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<JoinClassResultDto>> JoinClass(
        [FromBody] RedeemCodeBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RedeemClassJoinCodeCommand(body.Code), cancellationToken));

    [HttpPost("students/{studentId:guid}/parent-link-code")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ParentLinkCodeDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ParentLinkCodeDto>> CreateParentLinkCode(
        Guid studentId,
        [FromQuery] int expiresInDays = 7,
        CancellationToken cancellationToken = default)
    {
        var created = await sender.Send(new CreateParentLinkCodeCommand(studentId, expiresInDays), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("parent-link")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ParentLinkResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ParentLinkResultDto>> RedeemParentLink(
        [FromBody] RedeemCodeBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RedeemParentLinkCodeCommand(body.Code), cancellationToken));
}
