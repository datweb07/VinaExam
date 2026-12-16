using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Lms;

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

    // --- Phase 3: Grading Rubrics (Pro), Comment Bank (Free), Grade Change Logs (Free) ---

    public sealed record UpsertRubricRequest(
        string Title,
        string? Description,
        Guid? SubjectId,
        decimal MaxTotalPoints,
        string CriteriaJson,
        bool IsSharedWithTenant = false);

    public sealed record CloneRubricRequest(string? NewTitle = null);

    public sealed record UpsertCommentBankRequest(
        string Title,
        string Content,
        string? Category = null,
        string? TagsCsv = null,
        bool IsSharedWithTenant = false);

    /// <summary>Lists teacher's own and tenant-shared grading rubrics.</summary>
    [HttpGet("rubrics")]
    [ProducesResponseType<IReadOnlyList<GradingRubricDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GradingRubricDto>>> GetRubrics(
        [FromQuery] Guid? subjectId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetGradingRubricsQuery(subjectId), cancellationToken));

    /// <summary>Creates a reusable grading rubric (Pro feature: grading.rubrics).</summary>
    [HttpPost("rubrics")]
    [ProducesResponseType<GradingRubricDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<GradingRubricDto>> CreateRubric(
        [FromBody] UpsertRubricRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateGradingRubricCommand(
                request.Title,
                request.Description,
                request.SubjectId,
                request.MaxTotalPoints,
                request.CriteriaJson,
                request.IsSharedWithTenant),
            cancellationToken);
        return Created($"/api/v1/teachers/me/rubrics/{created.Id}", created);
    }

    /// <summary>Updates a grading rubric owned by the teacher (Pro feature: grading.rubrics).</summary>
    [HttpPut("rubrics/{rubricId:guid}")]
    [ProducesResponseType<GradingRubricDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GradingRubricDto>> UpdateRubric(
        Guid rubricId,
        [FromBody] UpsertRubricRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdateGradingRubricCommand(
                rubricId,
                request.Title,
                request.Description,
                request.SubjectId,
                request.MaxTotalPoints,
                request.CriteriaJson,
                request.IsSharedWithTenant),
            cancellationToken));

    /// <summary>Clones an accessible grading rubric for reuse (Pro feature: grading.rubrics).</summary>
    [HttpPost("rubrics/{rubricId:guid}/clone")]
    [ProducesResponseType<GradingRubricDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<GradingRubricDto>> CloneRubric(
        Guid rubricId,
        [FromBody] CloneRubricRequest? request,
        CancellationToken cancellationToken)
    {
        var cloned = await sender.Send(new CloneGradingRubricCommand(rubricId, request?.NewTitle), cancellationToken);
        return Created($"/api/v1/teachers/me/rubrics/{cloned.Id}", cloned);
    }

    /// <summary>Soft-deletes a grading rubric owned by the teacher (Pro feature: grading.rubrics).</summary>
    [HttpDelete("rubrics/{rubricId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteRubric(Guid rubricId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteGradingRubricCommand(rubricId), cancellationToken);
        return NoContent();
    }

    /// <summary>Lists personal and shared feedback comment bank snippets.</summary>
    [HttpGet("comment-bank")]
    [ProducesResponseType<IReadOnlyList<CommentBankEntryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CommentBankEntryDto>>> GetCommentBank(
        [FromQuery] string? search,
        [FromQuery] string? category,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetCommentBankQuery(search, category), cancellationToken));

    /// <summary>Creates a feedback comment bank snippet.</summary>
    [HttpPost("comment-bank")]
    [ProducesResponseType<CommentBankEntryDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CommentBankEntryDto>> CreateCommentBankEntry(
        [FromBody] UpsertCommentBankRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateCommentBankEntryCommand(
                request.Title,
                request.Content,
                request.Category,
                request.TagsCsv,
                request.IsSharedWithTenant),
            cancellationToken);
        return Created($"/api/v1/teachers/me/comment-bank/{created.Id}", created);
    }

    /// <summary>Updates a personal feedback comment bank snippet.</summary>
    [HttpPut("comment-bank/{entryId:guid}")]
    [ProducesResponseType<CommentBankEntryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CommentBankEntryDto>> UpdateCommentBankEntry(
        Guid entryId,
        [FromBody] UpsertCommentBankRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdateCommentBankEntryCommand(
                entryId,
                request.Title,
                request.Content,
                request.Category,
                request.TagsCsv,
                request.IsSharedWithTenant),
            cancellationToken));

    /// <summary>Deletes a personal feedback comment bank snippet.</summary>
    [HttpDelete("comment-bank/{entryId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCommentBankEntry(Guid entryId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteCommentBankEntryCommand(entryId), cancellationToken);
        return NoContent();
    }

    /// <summary>Returns immutable grade change history filtered by target or student (teacher-scoped).</summary>
    [HttpGet("grade-history")]
    [ProducesResponseType<IReadOnlyList<GradeChangeLogDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GradeChangeLogDto>>> GetGradeHistory(
        [FromQuery] string? targetType,
        [FromQuery] Guid? targetId,
        [FromQuery] Guid? studentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetGradeChangeLogsQuery(targetType, targetId, studentId), cancellationToken));

    // --- Phase 4: Teacher Schedule Requests & My Teaching Hours (ADR-053) ---

    public sealed record CreateScheduleRequestBody(
        Guid ClassSessionId,
        TeacherScheduleRequestType RequestType,
        string Reason,
        Guid? ProposedSubstituteTeacherId = null,
        DateTimeOffset? ProposedMakeupStartsAt = null,
        DateTimeOffset? ProposedMakeupEndsAt = null,
        Guid? ProposedClassroomId = null);

    public sealed record ResolveScheduleRequestBody(
        bool Approve,
        string? AdminNote = null,
        Guid? SubstituteTeacherId = null,
        DateTimeOffset? MakeupStartsAt = null,
        DateTimeOffset? MakeupEndsAt = null,
        Guid? MakeupClassroomId = null);

    /// <summary>Lists the authenticated teacher's leave/reschedule requests.</summary>
    [HttpGet("schedule-requests")]
    [ProducesResponseType<IReadOnlyList<TeacherScheduleRequestDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeacherScheduleRequestDto>>> GetMyScheduleRequests(
        [FromQuery] TeacherScheduleRequestStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTeacherScheduleRequestsQuery(AdminAll: false, status), cancellationToken));

    /// <summary>Submits a teacher leave (with optional substitute) or reschedule/makeup request for Admin review.</summary>
    [HttpPost("schedule-requests")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<object>> CreateScheduleRequest(
        [FromBody] CreateScheduleRequestBody request,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(
            new CreateTeacherScheduleRequestCommand(
                request.ClassSessionId,
                request.RequestType,
                request.Reason,
                request.ProposedSubstituteTeacherId,
                request.ProposedMakeupStartsAt,
                request.ProposedMakeupEndsAt,
                request.ProposedClassroomId),
            cancellationToken);
        return Created($"/api/v1/teachers/me/schedule-requests/{id}", new { id });
    }

    /// <summary>Admin-only queue of all teacher leave/reschedule requests in the tenant.</summary>
    [HttpGet("schedule-requests/admin")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<TeacherScheduleRequestDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeacherScheduleRequestDto>>> GetAdminScheduleRequests(
        [FromQuery] TeacherScheduleRequestStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTeacherScheduleRequestsQuery(AdminAll: true, status), cancellationToken));

    /// <summary>Admin-only approval/rejection of a teacher schedule request (applies substitute/makeup on approval).</summary>
    [HttpPost("schedule-requests/{requestId:guid}/resolve")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResolveScheduleRequest(
        Guid requestId,
        [FromBody] ResolveScheduleRequestBody request,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new ResolveTeacherScheduleRequestCommand(
                requestId,
                request.Approve,
                request.AdminNote,
                request.SubstituteTeacherId,
                request.MakeupStartsAt,
                request.MakeupEndsAt,
                request.MakeupClassroomId),
            cancellationToken);
        return NoContent();
    }

    /// <summary>Read-only monthly teaching session &amp; hour counts for the authenticated teacher (ADR-053: no pay rates or salary).</summary>
    [HttpGet("teaching-hours")]
    [ProducesResponseType<TeacherMonthlyTeachingHoursDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeacherMonthlyTeachingHoursDto>> GetMyTeachingHours(
        [FromQuery] int? year,
        [FromQuery] int? month,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        return Ok(await sender.Send(new GetMyTeachingHoursQuery(year ?? now.Year, month ?? now.Month), cancellationToken));
    }

    // --- Phase 6: At-Risk Students, Author-Only Private Notes (ADR-056), Batch Contact Book, Targeted Alerts & Report Cards (Pro) ---

    public sealed record UpdateAtRiskThresholdsRequest(int AbsenceThreshold, decimal MinScore10);

    public sealed record CreatePrivateNoteRequest(
        Guid StudentId,
        string Content,
        Guid? ClassGroupId = null,
        Guid? ClassSessionId = null,
        string? TagsCsv = null);

    public sealed record UpdatePrivateNoteRequest(string Content, string? TagsCsv = null);

    public sealed record BatchContactBookRequest(
        IReadOnlyList<Guid> StudentIds,
        ContactBookCategory Category,
        string TemplateContent,
        bool VisibleToParent = true);

    public sealed record SendTargetedNotificationRequest(
        string AudienceGroup,
        string Title,
        string Message,
        bool IncludeParents = true,
        decimal? ScoreThreshold = null);

    public sealed record GenerateReportCardsRequest(string PeriodLabel, string? DefaultRemark = null);

    public sealed record UpdateReportCardRemarkRequest(string? TeacherRemark);

    public sealed record PublishReportCardsRequest(string PeriodLabel, IReadOnlyList<Guid>? ReportCardIds = null);

    /// <summary>Lists at-risk students across teacher's classes ranked by severity with explicit reasons (never shown to students/parents).</summary>
    [HttpGet("at-risk-students")]
    [ProducesResponseType<AtRiskOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AtRiskOverviewDto>> GetAtRiskStudents(
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAtRiskStudentsQuery(classGroupId), cancellationToken));

    /// <summary>Configures per-class at-risk absence and score thresholds.</summary>
    [HttpPut("classes/{classGroupId:guid}/at-risk-thresholds")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateAtRiskThresholds(
        Guid classGroupId,
        [FromBody] UpdateAtRiskThresholdsRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateClassAtRiskThresholdsCommand(classGroupId, request.AbsenceThreshold, request.MinScore10), cancellationToken);
        return NoContent();
    }

    /// <summary>Lists private pedagogical notes authored strictly by the current user (ADR-056).</summary>
    [HttpGet("private-notes")]
    [ProducesResponseType<IReadOnlyList<TeacherPrivateNoteDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeacherPrivateNoteDto>>> GetMyPrivateNotes(
        [FromQuery] Guid? studentId,
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMyPrivateNotesQuery(studentId, classGroupId), cancellationToken));

    /// <summary>Creates an author-only private note about a student in teacher's class (ADR-056).</summary>
    [HttpPost("private-notes")]
    [ProducesResponseType<TeacherPrivateNoteDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TeacherPrivateNoteDto>> CreatePrivateNote(
        [FromBody] CreatePrivateNoteRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateTeacherPrivateNoteCommand(request.StudentId, request.Content, request.ClassGroupId, request.ClassSessionId, request.TagsCsv),
            cancellationToken);
        return Created($"/api/v1/teachers/me/private-notes/{created.Id}", created);
    }

    /// <summary>Updates an author-only private note (ADR-056).</summary>
    [HttpPut("private-notes/{noteId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdatePrivateNote(
        Guid noteId,
        [FromBody] UpdatePrivateNoteRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateTeacherPrivateNoteCommand(noteId, request.Content, request.TagsCsv), cancellationToken);
        return NoContent();
    }

    /// <summary>Soft-deletes an author-only private note (ADR-056).</summary>
    [HttpDelete("private-notes/{noteId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeletePrivateNote(Guid noteId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteTeacherPrivateNoteCommand(noteId), cancellationToken);
        return NoContent();
    }

    /// <summary>Creates contact book entries in batch using template variables ({{studentName}}, {{className}}).</summary>
    [HttpPost("classes/{classGroupId:guid}/contact-book/batch")]
    [ProducesResponseType<BatchContactBookResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<BatchContactBookResultDto>> BatchCreateContactBook(
        Guid classGroupId,
        [FromBody] BatchContactBookRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new BatchCreateContactBookCommand(classGroupId, request.StudentIds, request.Category, request.TemplateContent, request.VisibleToParent),
            cancellationToken));

    /// <summary>Previews recipients for a targeted class notification (All / AbsentLastSession / MissingAssignments / LowScore).</summary>
    [HttpGet("classes/{classGroupId:guid}/targeted-notifications/preview")]
    [ProducesResponseType<IReadOnlyList<TargetedRecipientDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TargetedRecipientDto>>> PreviewTargetedRecipients(
        Guid classGroupId,
        [FromQuery] string audienceGroup = "All",
        [FromQuery] decimal? scoreThreshold = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new PreviewTargetedRecipientsQuery(classGroupId, audienceGroup, scoreThreshold), cancellationToken));

    /// <summary>Sends a targeted notification to a filtered group of students and optional linked parents (capped to prevent spam).</summary>
    [HttpPost("classes/{classGroupId:guid}/targeted-notifications")]
    [ProducesResponseType<SendTargetedNotificationResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SendTargetedNotificationResultDto>> SendTargetedNotification(
        Guid classGroupId,
        [FromBody] SendTargetedNotificationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new SendTargetedClassNotificationCommand(
                classGroupId,
                request.AudienceGroup,
                request.Title,
                request.Message,
                request.IncludeParents,
                request.ScoreThreshold),
            cancellationToken));

    /// <summary>Lists student report cards for a class (optionally filtered by period).</summary>
    [HttpGet("classes/{classGroupId:guid}/report-cards")]
    [ProducesResponseType<IReadOnlyList<StudentReportCardDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentReportCardDto>>> GetClassReportCards(
        Guid classGroupId,
        [FromQuery] string? periodLabel,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassReportCardsQuery(classGroupId, periodLabel), cancellationToken));

    /// <summary>Generates or refreshes draft student report cards for a class period (Pro: certificates.pdf).</summary>
    [HttpPost("classes/{classGroupId:guid}/report-cards/generate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> GenerateClassReportCards(
        Guid classGroupId,
        [FromBody] GenerateReportCardsRequest request,
        CancellationToken cancellationToken)
    {
        var count = await sender.Send(new GenerateClassReportCardsCommand(classGroupId, request.PeriodLabel, request.DefaultRemark), cancellationToken);
        return Ok(new { generatedCount = count });
    }

    /// <summary>Updates teacher remark on a student report card (Pro: certificates.pdf).</summary>
    [HttpPut("report-cards/{reportCardId:guid}/remark")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateReportCardRemark(
        Guid reportCardId,
        [FromBody] UpdateReportCardRemarkRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateReportCardRemarkCommand(reportCardId, request.TeacherRemark), cancellationToken);
        return NoContent();
    }

    /// <summary>Publishes draft student report cards in batch and notifies students and linked parents (Pro: certificates.pdf).</summary>
    [HttpPost("classes/{classGroupId:guid}/report-cards/publish")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> PublishClassReportCards(
        Guid classGroupId,
        [FromBody] PublishReportCardsRequest request,
        CancellationToken cancellationToken)
    {
        var published = await sender.Send(new PublishClassReportCardsCommand(classGroupId, request.PeriodLabel, request.ReportCardIds), cancellationToken);
        return Ok(new { publishedCount = published });
    }

    // --- Phase 7: Teaching Analytics (Free core + Pro Topic Mastery & Cross-Class Comparison) ---

    /// <summary>Returns server-aggregated teaching analytics (score distribution, trends, attendance, assignments, Pro topic mastery &amp; cross-class comparison).</summary>
    [HttpGet("analytics")]
    [ProducesResponseType<TeacherTeachingAnalyticsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeacherTeachingAnalyticsDto>> GetTeachingAnalytics(
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTeacherAnalyticsQuery(classGroupId), cancellationToken));

    /// <summary>Exports teacher teaching analytics to CSV.</summary>
    [HttpGet("analytics/csv")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportTeachingAnalyticsCsv(
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken)
    {
        var (fileName, bytes) = await sender.Send(new ExportTeacherAnalyticsCsvQuery(classGroupId), cancellationToken);
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }
}
