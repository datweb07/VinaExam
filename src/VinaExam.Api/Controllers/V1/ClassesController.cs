using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Lms;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Classes, conflict-checked scheduling, enrollments, attendance, and progress grades.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class ClassesController(ISender sender) : ControllerBase
{
    public sealed record ScheduleSessionRequest(
        Guid ClassroomId,
        DateTimeOffset StartsAt,
        DateTimeOffset EndsAt,
        Guid? SubstituteTeacherId = null,
        string? TopicTitle = null);

    public sealed record ScheduleRecurringRequest(
        Guid ClassroomId,
        DateOnly FirstDate,
        TimeOnly StartTime,
        int DurationMinutes,
        int UtcOffsetMinutes,
        IReadOnlyList<DayOfWeek> DaysOfWeek,
        int TotalSessions,
        Guid? SubstituteTeacherId = null,
        string? TopicTitlePrefix = null);

    public sealed record EnrollRequest(Guid StudentId);

    public sealed record AttendanceBatchRequest(IReadOnlyList<AttendanceItemInput> Entries);

    public sealed record RecordGradeRequest(
        Guid StudentId,
        string Title,
        decimal Score,
        decimal MaxScore,
        decimal Weight,
        string? Comment);

    [HttpGet("classes")]
    [ProducesResponseType<IReadOnlyList<ClassGroupDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassGroupDto>>> GetClasses(
        [FromQuery] Guid? courseId,
        [FromQuery] Guid? teacherId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassesQuery(courseId, teacherId), cancellationToken));

    [HttpPost("classes")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<ClassGroupDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClassGroupDto>> CreateClass(
        [FromBody] CreateClassGroupCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/classes/{created.Id}", created);
    }

    [HttpGet("sessions")]
    [ProducesResponseType<IReadOnlyList<ClassSessionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassSessionDto>>> GetSessions(
        [FromQuery] Guid? classGroupId,
        [FromQuery] Guid? classroomId,
        [FromQuery] Guid? teacherId,
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new GetClassSessionsQuery(classGroupId, classroomId, teacherId, fromUtc, toUtc),
            cancellationToken));

    /// <summary>Schedules a single class session after checking classroom, teacher, and student conflicts.</summary>
    [HttpPost("classes/{classId:guid}/sessions")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<ClassSessionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClassSessionDto>> ScheduleSession(
        Guid classId,
        [FromBody] ScheduleSessionRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new ScheduleClassSessionCommand(
                classId,
                request.ClassroomId,
                request.StartsAt,
                request.EndsAt,
                request.SubstituteTeacherId,
                request.TopicTitle),
            cancellationToken);
        return Created($"/api/v1/sessions/{created.Id}", created);
    }

    /// <summary>Generates and schedules weekly recurring sessions with full conflict detection.</summary>
    [HttpPost("classes/{classId:guid}/sessions/recurring")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<ClassSessionDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IReadOnlyList<ClassSessionDto>>> ScheduleRecurring(
        Guid classId,
        [FromBody] ScheduleRecurringRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new ScheduleRecurringSessionsCommand(
                classId,
                request.ClassroomId,
                request.FirstDate,
                request.StartTime,
                request.DurationMinutes,
                request.UtcOffsetMinutes,
                request.DaysOfWeek,
                request.TotalSessions,
                request.SubstituteTeacherId,
                request.TopicTitlePrefix),
            cancellationToken);
        return Created($"/api/v1/sessions?classGroupId={classId}", created);
    }

    /// <summary>Enrolls a student into a class after checking capacity and student schedule conflicts.</summary>
    [HttpPost("classes/{classId:guid}/enrollments")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<EnrollmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EnrollmentDto>> EnrollStudent(
        Guid classId,
        [FromBody] EnrollRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(new EnrollStudentCommand(classId, request.StudentId), cancellationToken);
        return Created($"/api/v1/classes/{classId}/enrollments/{created.Id}", created);
    }

    /// <summary>Records or updates attendance for a session (assigned Teacher or Admin).</summary>
    [HttpPut("sessions/{sessionId:guid}/attendance")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<AttendanceRecordDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AttendanceRecordDto>>> RecordAttendance(
        Guid sessionId,
        [FromBody] AttendanceBatchRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RecordAttendanceCommand(sessionId, request.Entries), cancellationToken));

    /// <summary>Records a progress grade for a student in a class (assigned Teacher or Admin).</summary>
    [HttpPost("classes/{classId:guid}/grades")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ProgressGradeDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProgressGradeDto>> RecordGrade(
        Guid classId,
        [FromBody] RecordGradeRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new RecordProgressGradeCommand(
                classId,
                request.StudentId,
                request.Title,
                request.Score,
                request.MaxScore,
                request.Weight,
                request.Comment),
            cancellationToken);
        return Created($"/api/v1/classes/{classId}/grades/{created.Id}", created);
    }
}
