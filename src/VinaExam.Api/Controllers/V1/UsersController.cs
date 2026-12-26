using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Onboarding;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Operations;

namespace VinaExam.Api.Controllers.V1;

/// <summary>User management (Admin) and profile access (resource-owner authorization).</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/users")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class UsersController(
    ISender sender,
    IAuthorizationService authorizationService) : ControllerBase
{
    /// <summary>Lists users with pagination, filtering, and sorting (Admin only).</summary>
    [HttpGet]
    [RequireStaffPermission(StaffPermissions.UsersRead)]
    [ProducesResponseType<PagedResult<UserDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<UserDto>>> GetUsers(
        [FromQuery] GetUsersQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Gets a user by ID. Admins may view any user; other roles may only view themselves.</summary>
    [HttpGet("{id:guid}")]
    [CenterScope(StaffPermissions.UsersRead)]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var authResult = await authorizationService.AuthorizeAsync(
            User,
            new OwnedResource(id),
            new ResourceOwnerRequirement());

        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        return Ok(await sender.Send(new GetUserByIdQuery(id), cancellationToken));
    }

    /// <summary>Creates a new user account (Admin only).</summary>
    [HttpPost]
    [RequireStaffPermission(StaffPermissions.UsersManage)]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Create(
        [FromBody] CreateUserCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id, version = "1" }, created);
    }

    /// <summary>Bulk imports users from a CSV file (columns: Email,FullName,Password,Role). Respects tenant plan limits and optional bulk email invitations.</summary>
    [HttpPost("import")]
    [RequireStaffPermission(StaffPermissions.UsersManage)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [ProducesResponseType<ImportUsersResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ImportUsersResult>> ImportCsv(
        IFormFile file,
        [FromQuery] bool sendInvitations = false,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "CSV file is required." });
        }

        await using var stream = file.OpenReadStream();
        return Ok(await sender.Send(new ImportUsersCsvCommand(stream, sendInvitations), cancellationToken));
    }

    public sealed record SuspendUserBody(string? Reason);

    /// <summary>Suspends a user in the current tenant, revoking all active refresh tokens immediately.</summary>
    [HttpPost("{id:guid}/suspend")]
    [RequireStaffPermission(StaffPermissions.UsersManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Suspend(
        Guid id,
        [FromBody] SuspendUserBody? body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SuspendUserCommand(id, body?.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Reactivates a suspended user in the current tenant.</summary>
    [HttpPost("{id:guid}/unsuspend")]
    [RequireStaffPermission(StaffPermissions.UsersManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Unsuspend(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new UnsuspendUserCommand(id), cancellationToken);
        return NoContent();
    }

    // --- Phase 2.1: Full Admin User Management ---

    public sealed record UpdateUserBody(string FullName);

    public sealed record ChangeRoleBody(Domain.Users.UserRole NewRole, string Reason);

    public sealed record AdminResetPasswordBody(string? ResetBaseUrl = null);

    public sealed record ReasonBody(string Reason);

    /// <summary>Updates a user's profile fields (Admin only).</summary>
    [HttpPut("{id:guid}")]
    [RequireStaffPermission(StaffPermissions.UsersManage)]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> UpdateUser(
        Guid id,
        [FromBody] UpdateUserBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new UpdateUserProfileByAdminCommand(id, body.FullName), cancellationToken));

    /// <summary>Changes a user's role. Prevents demoting sole active Admin and revokes Google links when promoting to Admin.</summary>
    [HttpPost("{id:guid}/role")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> ChangeRole(
        Guid id,
        [FromBody] ChangeRoleBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ChangeUserRoleCommand(id, body.NewRole, body.Reason), cancellationToken));

    /// <summary>Sends a password reset email link to the user via Outbox (never exposes raw passwords).</summary>
    [HttpPost("{id:guid}/reset-password")]
    [RequireStaffPermission(StaffPermissions.UsersManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SendPasswordReset(
        Guid id,
        [FromBody] AdminResetPasswordBody? body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new AdminSendPasswordResetCommand(id, body?.ResetBaseUrl), cancellationToken);
        return NoContent();
    }

    /// <summary>Forces a user to log out from all devices by revoking all active refresh tokens.</summary>
    [HttpPost("{id:guid}/force-logout")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<object>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ForceLogout(Guid id, CancellationToken cancellationToken)
    {
        var revoked = await sender.Send(new ForceLogoutUserCommand(id), cancellationToken);
        return Ok(new { userId = id, revokedSessions = revoked });
    }

    /// <summary>Disables 2FA on behalf of a user who lost their authenticator device (requires reason &amp; audit).</summary>
    [HttpPost("{id:guid}/disable-2fa")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DisableTwoFactor(
        Guid id,
        [FromBody] ReasonBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new AdminDisableUserTwoFactorCommand(id, body.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Soft-deletes a user (restorable via Recycle Bin). Blocks sole Admin or users with unsettled accounting data.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SoftDelete(
        Guid id,
        [FromBody] ReasonBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SoftDeleteUserCommand(id, body.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Lists active refresh sessions for a user (Admin only).</summary>
    [HttpGet("{id:guid}/sessions")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<UserActiveSessionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserActiveSessionDto>>> GetUserSessions(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetUserActiveSessionsQuery(id), cancellationToken));

    /// <summary>Revokes a specific active session for a user (Admin only).</summary>
    [HttpDelete("{id:guid}/sessions/{sessionId:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeUserSession(
        Guid id,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        await sender.Send(new AdminRevokeUserSessionCommand(id, sessionId), cancellationToken);
        return NoContent();
    }

    /// <summary>Executes bulk actions (Suspend, Unsuspend, EnrollToClass) on selected users (Admin only).</summary>
    [HttpPost("bulk-action")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<BulkUserActionResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<BulkUserActionResultDto>> BulkAction(
        [FromBody] BulkUserActionCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));
}
