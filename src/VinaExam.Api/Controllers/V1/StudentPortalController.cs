using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.StudentPortal;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Student self-service portal endpoints strictly scoped to the authenticated student token.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/students/me")]
[Produces("application/json")]
[Authorize(Policy = Policies.StudentOnly)]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class StudentPortalController(ISender sender) : ControllerBase
{
    /// <summary>Returns live sidebar/bottom-nav badge counts for the currently authenticated student.</summary>
    [HttpGet("nav-badges")]
    [ProducesResponseType<StudentNavBadgesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<StudentNavBadgesDto>> GetNavBadges(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentNavBadgesQuery(), cancellationToken));
}
