using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.TeacherPortal;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Teacher workspace portal endpoints strictly scoped to the authenticated teacher token.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/teachers/me")]
[Produces("application/json")]
[Authorize(Policy = Policies.TeacherOrAdmin)]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class TeacherPortalController(ISender sender) : ControllerBase
{
    /// <summary>Returns live sidebar/bottom-nav badge counts for the authenticated teacher (or tenant-wide for Admin).</summary>
    [HttpGet("nav-badges")]
    [ProducesResponseType<TeacherNavBadgesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TeacherNavBadgesDto>> GetNavBadges(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTeacherNavBadgesQuery(), cancellationToken));

    /// <summary>Returns the teacher's operational "Today" dashboard (sessions, queues, live/upcoming exams, class snapshots).</summary>
    [HttpGet("dashboard")]
    [ProducesResponseType<TeacherDashboardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TeacherDashboardDto>> GetDashboard(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTeacherDashboardQuery(), cancellationToken));
}
