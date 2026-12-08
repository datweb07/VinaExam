using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Lms;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Parent-student relationship management and parent read-only overview of their children.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/parents")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class ParentPortalController(ISender sender) : ControllerBase
{
    /// <summary>Links a Parent account to a Student account (Admin only).</summary>
    [HttpPost("links")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<Guid>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Guid>> LinkParentStudent(
        [FromBody] LinkParentStudentCommand command,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/parents/links/{id}", id);
    }

    /// <summary>Returns classes, attendance summary, progress grades, and recent exam results for the parent's linked children.</summary>
    [HttpGet("me/children")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<IReadOnlyList<ChildOverviewDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ChildOverviewDto>>> GetMyChildren(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMyChildrenOverviewQuery(), cancellationToken));
}
