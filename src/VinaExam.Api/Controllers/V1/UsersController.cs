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
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<PagedResult<UserDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<UserDto>>> GetUsers(
        [FromQuery] GetUsersQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Gets a user by ID. Admins may view any user; other roles may only view themselves.</summary>
    [HttpGet("{id:guid}")]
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
    [Authorize(Policy = Policies.AdminOnly)]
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
    [Authorize(Policy = Policies.AdminOnly)]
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
    [Authorize(Policy = Policies.AdminOnly)]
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
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Unsuspend(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new UnsuspendUserCommand(id), cancellationToken);
        return NoContent();
    }
}
