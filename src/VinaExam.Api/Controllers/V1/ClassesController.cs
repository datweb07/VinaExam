using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.Lms;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Operations;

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

    public sealed record AttendanceBatchRequest(IReadOnlyList<AttendanceItemInput> Entries, string? LateEditReason = null);

    public sealed record UnlockAttendanceRequest(int Hours = 24);

    public sealed record BatchGradesRequest(IReadOnlyList<BatchProgressGradeItemInput> Entries);

    public sealed record RecordGradeRequest(
        Guid StudentId,
        string Title,
        decimal Score,
        decimal MaxScore,
        decimal Weight,
        string? Comment);

    [HttpGet("classes")]
    [CenterScope(StaffPermissions.AcademicClassesManage)]
    [ProducesResponseType<IReadOnlyList<ClassGroupDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassGroupDto>>> GetClasses(
        [FromQuery] Guid? courseId,
        [FromQuery] Guid? teacherId,
        [FromQuery] Guid? studentId,
        [FromQuery] Guid? academicTermId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassesQuery(courseId, teacherId, studentId, academicTermId), cancellationToken));

    [HttpPost("classes")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage)]
    [ProducesResponseType<ClassGroupDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClassGroupDto>> CreateClass(
        [FromBody] CreateClassGroupCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/classes/{created.Id}", created);
    }

    // --- School years and terms (A12) ---

    public sealed record AcademicTermBody(string SchoolYear, string Name, DateOnly StartDate, DateOnly EndDate);

    public sealed record ClassTermBody(Guid? AcademicTermId);

    public sealed record TermLockBody(bool IsLocked);

    [HttpGet("academic-terms")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<IReadOnlyList<AcademicTermDto>>> GetTerms(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAcademicTermsQuery(), cancellationToken));

    [HttpPost("academic-terms")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage)]
    public async Task<ActionResult<Guid>> CreateTerm([FromBody] AcademicTermBody body, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new SaveAcademicTermCommand(null, body.SchoolYear, body.Name, body.StartDate, body.EndDate), cancellationToken));

    [HttpPut("academic-terms/{termId:guid}")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage)]
    public async Task<ActionResult<Guid>> UpdateTerm(Guid termId, [FromBody] AcademicTermBody body, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new SaveAcademicTermCommand(termId, body.SchoolYear, body.Name, body.StartDate, body.EndDate), cancellationToken));

    [HttpDelete("academic-terms/{termId:guid}")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage)]
    public async Task<IActionResult> DeleteTerm(Guid termId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteAcademicTermCommand(termId), cancellationToken);
        return NoContent();
    }

    /// <summary>Locks or unlocks the gradebooks of every class in the term. Returns how many classes changed.</summary>
    [HttpPut("academic-terms/{termId:guid}/gradebook-lock")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<int>> SetTermLock(Guid termId, [FromBody] TermLockBody body, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new SetTermGradebookLockCommand(termId, body.IsLocked), cancellationToken));

    [HttpPut("classes/{classId:guid}/academic-term")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage, branchAware: true)]
    public async Task<IActionResult> SetClassTerm(Guid classId, [FromBody] ClassTermBody body, CancellationToken cancellationToken)
    {
        await sender.Send(new SetClassTermCommand(classId, body.AcademicTermId), cancellationToken);
        return NoContent();
    }

    [HttpGet("sessions")]
    [CenterScope(StaffPermissions.AcademicScheduleManage)]
    [ProducesResponseType<IReadOnlyList<ClassSessionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassSessionDto>>> GetSessions(
        [FromQuery] Guid? classGroupId,
        [FromQuery] Guid? classroomId,
        [FromQuery] Guid? teacherId,
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        [FromQuery] Guid? studentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new GetClassSessionsQuery(classGroupId, classroomId, teacherId, fromUtc, toUtc, studentId),
            cancellationToken));

    /// <summary>Schedules a single class session after checking classroom, teacher, and student conflicts.</summary>
    [HttpPost("classes/{classId:guid}/sessions")]
    [RequireStaffPermission(StaffPermissions.AcademicScheduleManage, branchAware: true)]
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
    [RequireStaffPermission(StaffPermissions.AcademicScheduleManage, branchAware: true)]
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

    /// <summary>Lists all enrollments (active, waitlisted, on-hold, dropped, completed) for a class.</summary>
    [HttpGet("classes/{classId:guid}/enrollments")]
    [CenterScope(StaffPermissions.AcademicClassesManage)]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<ClassEnrollmentDetailDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassEnrollmentDetailDto>>> GetClassEnrollments(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassEnrollmentsQuery(classId), cancellationToken));

    /// <summary>Enrolls a student into a class after checking capacity and student schedule conflicts.</summary>
    [HttpPost("classes/{classId:guid}/enrollments")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage, branchAware: true)]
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

    /// <summary>Returns the attendance sheet for a session (roster merged with existing records + lock status).</summary>
    [HttpGet("sessions/{sessionId:guid}/attendance")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<SessionAttendanceSheetDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SessionAttendanceSheetDto>> GetSessionAttendance(
        Guid sessionId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetSessionAttendanceQuery(sessionId), cancellationToken));

    /// <summary>Records or updates attendance for a session (assigned Teacher or Admin, respecting ADR-052 edit window).</summary>
    [HttpPut("sessions/{sessionId:guid}/attendance")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<AttendanceRecordDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AttendanceRecordDto>>> RecordAttendance(
        Guid sessionId,
        [FromBody] AttendanceBatchRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RecordAttendanceCommand(sessionId, request.Entries, request.LateEditReason), cancellationToken));

    /// <summary>Unlocks attendance editing on a past session for a limited window (Admin only, ADR-052).</summary>
    [HttpPost("sessions/{sessionId:guid}/attendance/unlock")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> UnlockSessionAttendance(
        Guid sessionId,
        [FromBody] UnlockAttendanceRequest? request,
        CancellationToken cancellationToken)
    {
        var until = await sender.Send(new UnlockSessionAttendanceCommand(sessionId, request?.Hours ?? 24), cancellationToken);
        return Ok(new { unlockedUntil = until });
    }

    /// <summary>Returns attendance history and per-student attendance rates for a class.</summary>
    [HttpGet("classes/{classId:guid}/attendance/history")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ClassAttendanceHistoryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassAttendanceHistoryDto>> GetClassAttendanceHistory(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassAttendanceHistoryQuery(classId), cancellationToken));

    /// <summary>Lists recorded component progress grades for a class (assigned Teacher or Admin).</summary>
    [HttpGet("classes/{classId:guid}/grades")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<ProgressGradeDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProgressGradeDto>>> GetClassGrades(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassProgressGradesQuery(classId), cancellationToken));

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

    /// <summary>Updates an existing component progress grade (assigned Teacher or Admin, audited).</summary>
    [HttpPut("classes/{classId:guid}/grades/{gradeId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ProgressGradeDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProgressGradeDto>> UpdateGrade(
        Guid classId,
        Guid gradeId,
        [FromBody] RecordGradeRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdateProgressGradeCommand(
                classId,
                gradeId,
                request.Title,
                request.Score,
                request.MaxScore,
                request.Weight,
                request.Comment),
            cancellationToken));

    /// <summary>Batch-records progress grades (e.g., pasted from Excel/CSV) for enrolled students.</summary>
    [HttpPost("classes/{classId:guid}/grades/batch")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<ProgressGradeDto>>(StatusCodes.Status201Created)]
    public async Task<ActionResult<IReadOnlyList<ProgressGradeDto>>> BatchRecordGrades(
        Guid classId,
        [FromBody] BatchGradesRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(new BatchRecordProgressGradesCommand(classId, request.Entries), cancellationToken);
        return Created($"/api/v1/classes/{classId}/grades", created);
    }

    // --- Phase 23 (A4): Class Operations, Session Ops, Holidays, Enrollment Lifecycle, Contact Book & Student 360° ---

    public sealed record UpdateClassRequest(
        string Name,
        Guid TeacherId,
        int MaxStudents,
        DateOnly StartDate,
        DateOnly? EndDate,
        ClassGroupStatus Status);

    public sealed record CancelReasonRequest(string Reason);

    public sealed record RescheduleSessionRequest(
        Guid ClassroomId,
        DateTimeOffset StartsAt,
        DateTimeOffset EndsAt,
        string? Notes = null);

    public sealed record AssignSubstituteRequest(Guid SubstituteTeacherId, string? Notes = null);

    public sealed record CreateMakeupSessionRequest(
        Guid ClassroomId,
        DateTimeOffset StartsAt,
        DateTimeOffset EndsAt,
        Guid? SubstituteTeacherId = null,
        Guid? OriginalSessionId = null,
        string? TopicTitle = null,
        string? Notes = null);

    public sealed record HoldEnrollmentRequest(DateOnly? HoldUntil = null, string? Reason = null);

    public sealed record DropEnrollmentRequest(string? Reason = null);

    public sealed record TransferEnrollmentRequest(Guid TargetClassGroupId, string? Reason = null);

    public sealed record CreateContactBookRequest(
        Guid StudentId,
        ContactBookCategory Category,
        string Content,
        bool VisibleToParent = true);

    /// <summary>Updates a class group's name, assigned teacher, capacity, dates, or status.</summary>
    [HttpPut("classes/{classId:guid}")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage, branchAware: true)]
    [ProducesResponseType<ClassGroupDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassGroupDto>> UpdateClass(
        Guid classId,
        [FromBody] UpdateClassRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdateClassGroupCommand(classId, request.Name, request.TeacherId, request.MaxStudents, request.StartDate, request.EndDate, request.Status),
            cancellationToken));

    /// <summary>Cancels a class, cancels its future sessions, and notifies enrolled students &amp; teacher.</summary>
    [HttpPost("classes/{classId:guid}/cancel")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage, branchAware: true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelClass(
        Guid classId,
        [FromBody] CancelReasonRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new CancelClassGroupCommand(classId, request.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Returns session progress counts (planned, scheduled, completed, cancelled, makeup, remaining).</summary>
    [HttpGet("classes/{classId:guid}/session-progress")]
    [ProducesResponseType<ClassSessionProgressDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassSessionProgressDto>> GetSessionProgress(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassSessionProgressQuery(classId), cancellationToken));

    /// <summary>Reschedules an existing session after checking classroom &amp; teacher conflicts.</summary>
    [HttpPut("sessions/{sessionId:guid}/reschedule")]
    [RequireStaffPermission(StaffPermissions.AcademicScheduleManage, branchAware: true)]
    [ProducesResponseType<ClassSessionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClassSessionDto>> RescheduleSession(
        Guid sessionId,
        [FromBody] RescheduleSessionRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new RescheduleSessionCommand(sessionId, request.ClassroomId, request.StartsAt, request.EndsAt, request.Notes),
            cancellationToken));

    /// <summary>Cancels a single class session with reason and notifies students &amp; teacher.</summary>
    [HttpPost("sessions/{sessionId:guid}/cancel")]
    [RequireStaffPermission(StaffPermissions.AcademicScheduleManage, branchAware: true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelSession(
        Guid sessionId,
        [FromBody] CancelReasonRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new CancelSessionCommand(sessionId, request.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Assigns a substitute teacher to a session after verifying schedule availability.</summary>
    [HttpPost("sessions/{sessionId:guid}/substitute")]
    [RequireStaffPermission(StaffPermissions.AcademicScheduleManage, branchAware: true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignSubstitute(
        Guid sessionId,
        [FromBody] AssignSubstituteRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new AssignSubstituteTeacherCommand(sessionId, request.SubstituteTeacherId, request.Notes), cancellationToken);
        return NoContent();
    }

    /// <summary>Schedules a makeup session for a class after checking conflicts.</summary>
    [HttpPost("classes/{classId:guid}/sessions/makeup")]
    [RequireStaffPermission(StaffPermissions.AcademicScheduleManage, branchAware: true)]
    [ProducesResponseType<ClassSessionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClassSessionDto>> CreateMakeupSession(
        Guid classId,
        [FromBody] CreateMakeupSessionRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateMakeupSessionCommand(
                classId,
                request.ClassroomId,
                request.StartsAt,
                request.EndsAt,
                request.SubstituteTeacherId,
                request.OriginalSessionId,
                request.TopicTitle,
                request.Notes),
            cancellationToken);
        return Created($"/api/v1/sessions/{created.Id}", created);
    }

    /// <summary>Lists tenant holiday dates skipped by recurring schedule generation.</summary>
    [HttpGet("holidays")]
    [ConditionalETag]
    [ProducesResponseType<IReadOnlyList<TenantHolidayDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<IReadOnlyList<TenantHolidayDto>>> GetHolidays(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTenantHolidaysQuery(), cancellationToken));

    /// <summary>Adds a tenant holiday date (Admin only).</summary>
    [HttpPost("holidays")]
    [RequireStaffPermission(StaffPermissions.AcademicScheduleManage)]
    [ProducesResponseType<TenantHolidayDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantHolidayDto>> CreateHoliday(
        [FromBody] CreateTenantHolidayCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/holidays/{created.Id}", created);
    }

    /// <summary>Removes a tenant holiday date (Admin only).</summary>
    [HttpDelete("holidays/{holidayId:guid}")]
    [RequireStaffPermission(StaffPermissions.AcademicScheduleManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteHoliday(Guid holidayId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteTenantHolidayCommand(holidayId), cancellationToken);
        return NoContent();
    }

    /// <summary>Value of the unused tuition, to decide a hold, transfer or refund. Changes nothing.</summary>
    [HttpGet("enrollments/{enrollmentId:guid}/settlement")]
    [RequireStaffPermission(StaffPermissions.FinanceInvoicesRead, branchAware: true)]
    public async Task<ActionResult<EnrollmentSettlementDto>> GetSettlement(
        Guid enrollmentId, [FromQuery] bool chargeExcused = true, CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetEnrollmentSettlementQuery(enrollmentId, chargeExcused), cancellationToken));

    /// <summary>Puts an active student enrollment on hold (bảo lưu).</summary>
    [HttpPost("enrollments/{enrollmentId:guid}/hold")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage, branchAware: true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> HoldEnrollment(
        Guid enrollmentId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] HoldEnrollmentRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        await sender.Send(new HoldEnrollmentCommand(enrollmentId, request?.HoldUntil, request?.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Resumes an on-hold enrollment back to Active after verifying class capacity.</summary>
    [HttpPost("enrollments/{enrollmentId:guid}/resume")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage, branchAware: true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResumeEnrollment(Guid enrollmentId, CancellationToken cancellationToken)
    {
        await sender.Send(new ResumeEnrollmentCommand(enrollmentId), cancellationToken);
        return NoContent();
    }

    /// <summary>Drops a student enrollment with optional reason.</summary>
    [HttpPost("enrollments/{enrollmentId:guid}/drop")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage, branchAware: true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DropEnrollment(
        Guid enrollmentId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] DropEnrollmentRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        await sender.Send(new DropEnrollmentCommand(enrollmentId, request?.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Transfers a student from their current class to another class (checks capacity &amp; notifies student/parents).</summary>
    [HttpPost("enrollments/{enrollmentId:guid}/transfer")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage, branchAware: true)]
    [ProducesResponseType<EnrollmentDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<EnrollmentDto>> TransferEnrollment(
        Guid enrollmentId,
        [FromBody] TransferEnrollmentRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new TransferEnrollmentCommand(enrollmentId, request.TargetClassGroupId, request.Reason), cancellationToken));

    public sealed record MoveStudentsRequest(Guid TargetClassGroupId, IReadOnlyList<Guid> EnrollmentIds, string Reason);

    /// <summary>Moves several students to another class at once, to merge or split classes.</summary>
    [HttpPost("classes/{classId:guid}/move-students")]
    [RequireStaffPermission(StaffPermissions.AcademicClassesManage, branchAware: true)]
    [ProducesResponseType<MoveStudentsResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MoveStudentsResultDto>> MoveStudents(
        Guid classId,
        [FromBody] MoveStudentsRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new MoveStudentsCommand(classId, request.TargetClassGroupId, request.EnrollmentIds, request.Reason), cancellationToken));

    /// <summary>Lists contact book entries (sổ liên lạc) for a class.</summary>
    [HttpGet("classes/{classId:guid}/contact-book")]
    [ProducesResponseType<IReadOnlyList<ContactBookEntryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ContactBookEntryDto>>> GetContactBook(
        Guid classId,
        [FromQuery] Guid? studentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetContactBookEntriesQuery(classId, studentId), cancellationToken));

    /// <summary>Creates a contact book entry and notifies the student &amp; linked parents.</summary>
    [HttpPost("classes/{classId:guid}/contact-book")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ContactBookEntryDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ContactBookEntryDto>> CreateContactBookEntry(
        Guid classId,
        [FromBody] CreateContactBookRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateContactBookEntryCommand(classId, request.StudentId, request.Category, request.Content, request.VisibleToParent),
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Acknowledges a contact book entry (Parent or Student).</summary>
    [HttpPost("contact-book/{entryId:guid}/acknowledge")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AcknowledgeContactBook(Guid entryId, CancellationToken cancellationToken)
    {
        await sender.Send(new AcknowledgeContactBookEntryCommand(entryId), cancellationToken);
        return NoContent();
    }

    /// <summary>Returns a 360-degree student profile summary (enrollments, attendance rate, exam history, contact book).</summary>
    [HttpGet("students/{studentId:guid}/profile")]
    [CenterScope(StaffPermissions.UsersRead)]
    [ProducesResponseType<StudentProfileSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentProfileSummaryDto>> GetStudentProfile(
        Guid studentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentProfileSummaryQuery(studentId), cancellationToken));
}
