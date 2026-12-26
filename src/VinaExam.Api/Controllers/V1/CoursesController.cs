using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Lms;
using VinaExam.Domain.Operations;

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
    [RequireStaffPermission(StaffPermissions.AcademicCatalogManage)]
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
    [RequireStaffPermission(StaffPermissions.AcademicCatalogManage)]
    [ProducesResponseType<ClassroomDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClassroomDto>> CreateClassroom(
        [FromBody] CreateClassroomCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/classrooms/{created.Id}", created);
    }

    public sealed record UpdateCourseBody(string Name, decimal TuitionFee, int TotalSessions, string? Description);

    public sealed record UpdateClassroomBody(string Name, int Capacity, string? Location);

    [HttpPut("courses/{courseId:guid}")]
    [RequireStaffPermission(StaffPermissions.AcademicCatalogManage)]
    [ProducesResponseType<CourseDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CourseDto>> UpdateCourse(
        Guid courseId,
        [FromBody] UpdateCourseBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdateCourseCommand(courseId, body.Name, body.TuitionFee, body.TotalSessions, body.Description),
            cancellationToken));

    [HttpDelete("courses/{courseId:guid}")]
    [RequireStaffPermission(StaffPermissions.AcademicCatalogManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCourse(Guid courseId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteCourseCommand(courseId), cancellationToken);
        return NoContent();
    }

    [HttpPut("classrooms/{classroomId:guid}")]
    [RequireStaffPermission(StaffPermissions.AcademicCatalogManage)]
    [ProducesResponseType<ClassroomDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassroomDto>> UpdateClassroom(
        Guid classroomId,
        [FromBody] UpdateClassroomBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdateClassroomCommand(classroomId, body.Name, body.Capacity, body.Location),
            cancellationToken));

    [HttpDelete("classrooms/{classroomId:guid}")]
    [RequireStaffPermission(StaffPermissions.AcademicCatalogManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteClassroom(Guid classroomId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteClassroomCommand(classroomId), cancellationToken);
        return NoContent();
    }

    /// <summary>Returns teaching workload summary per active teacher (Admin only).</summary>
    [HttpGet("teachers/workload")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<TeacherWorkloadItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeacherWorkloadItemDto>>> GetTeacherWorkload(
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTeacherWorkloadQuery(), cancellationToken));
}
