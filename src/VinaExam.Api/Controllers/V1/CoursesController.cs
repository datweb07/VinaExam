using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Lms;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Courses and physical/virtual classrooms.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class CoursesController(ISender sender) : ControllerBase
{
    [HttpGet("courses")]
    [ProducesResponseType<IReadOnlyList<CourseDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CourseDto>>> GetCourses(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetCoursesQuery(), cancellationToken));

    [HttpPost("courses")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<CourseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CourseDto>> CreateCourse(
        [FromBody] CreateCourseCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/courses/{created.Id}", created);
    }

    [HttpGet("classrooms")]
    [ProducesResponseType<IReadOnlyList<ClassroomDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassroomDto>>> GetClassrooms(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassroomsQuery(), cancellationToken));

    [HttpPost("classrooms")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<ClassroomDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClassroomDto>> CreateClassroom(
        [FromBody] CreateClassroomCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/classrooms/{created.Id}", created);
    }
}
