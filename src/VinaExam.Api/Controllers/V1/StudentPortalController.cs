using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Practice;
using VinaExam.Application.Features.StudentPortal;
using VinaExam.Domain.Lms;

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

    /// <summary>Returns the student's personal dashboard (metrics, to-dos, classes, recent results, notifications).</summary>
    [HttpGet("dashboard")]
    [ProducesResponseType<StudentDashboardDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentDashboardDto>> GetDashboard(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentDashboardQuery(), cancellationToken));

    /// <summary>Returns first-time onboarding checklist status and organization contact details for the student.</summary>
    [HttpGet("onboarding")]
    [ProducesResponseType<StudentOnboardingStatusDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentOnboardingStatusDto>> GetOnboardingStatus(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentOnboardingStatusQuery(), cancellationToken));

    /// <summary>Searches across the authenticated student's own classes, assignments, unlocked materials, exams, notifications, and invoices (min 2 chars).</summary>
    [HttpGet("search")]
    [ProducesResponseType<StudentGlobalSearchResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentGlobalSearchResultDto>> SearchMyPortal(
        [FromQuery] string? q,
        [FromQuery] int limitPerGroup = 5,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new SearchStudentPortalQuery(q, limitPerGroup), cancellationToken));

    /// <summary>Returns server-paginated exam attempt history for the current student, respecting ResultPolicy.</summary>
    [HttpGet("attempts")]
    [ProducesResponseType<PagedResult<StudentAttemptHistoryItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<StudentAttemptHistoryItemDto>>> GetAttempts(
        [FromQuery] GetStudentAttemptsQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Returns score trends, subject averages, and topic mastery (only for visible/reviewable results).</summary>
    [HttpGet("progress")]
    [ProducesResponseType<StudentProgressDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentProgressDto>> GetProgress(
        [FromQuery] Guid? subjectId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentProgressQuery(subjectId), cancellationToken));

    /// <summary>Returns weighted class grade components and projected final scores for the student's classes.</summary>
    [HttpGet("grades")]
    [ProducesResponseType<IReadOnlyList<StudentClassGradesDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentClassGradesDto>>> GetGrades(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentGradesQuery(), cancellationToken));

    /// <summary>Returns attendance summary by class and session-by-session attendance history.</summary>
    [HttpGet("attendance")]
    [ProducesResponseType<StudentAttendanceOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentAttendanceOverviewDto>> GetAttendance(
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentAttendanceQuery(classGroupId), cancellationToken));

    /// <summary>Returns passed exams eligible for certificates along with public verification codes.</summary>
    [HttpGet("certificates")]
    [ProducesResponseType<IReadOnlyList<StudentCertificateDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentCertificateDto>>> GetCertificates(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentCertificatesQuery(), cancellationToken));

    /// <summary>Returns published report cards for the authenticated student (Draft report cards are never returned).</summary>
    [HttpGet("report-cards")]
    [ProducesResponseType<IReadOnlyList<StudentPublishedReportCardDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentPublishedReportCardDto>>> GetMyReportCards(
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentPublishedReportCardsQuery(classGroupId), cancellationToken));

    /// <summary>Downloads a branded PDF for a published report card belonging to the authenticated student (Pro: certificates.pdf).</summary>
    [HttpGet("report-cards/{reportCardId:guid}/pdf")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("application/pdf")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DownloadMyReportCardPdf(
        Guid reportCardId,
        CancellationToken cancellationToken)
    {
        var pdf = await sender.Send(new DownloadStudentReportCardPdfQuery(reportCardId), cancellationToken);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";
        return File(pdf.Content, "application/pdf", pdf.FileName);
    }

    /// <summary>Returns personal Course Learning Outcomes (CLO) mastery based strictly on published grades/reviewable exams (Pro: analytics.clo_mapping).</summary>
    [HttpGet("learning-outcomes")]
    [ProducesResponseType<StudentLearningOutcomesOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentLearningOutcomesOverviewDto>> GetMyLearningOutcomes(
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentLearningOutcomesQuery(classGroupId), cancellationToken));

    /// <summary>Returns read-only class syllabus / lesson plan when enabled by the teacher (Pro: lms.lesson_plans).</summary>
    [HttpGet("classes/{classId:guid}/lesson-plan")]
    [ProducesResponseType<StudentClassLessonPlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentClassLessonPlanDto>> GetClassLessonPlan(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentClassLessonPlanQuery(classId), cancellationToken));

    /// <summary>Returns pre-exam lobby instructions, personal accommodations, and server time for clock check.</summary>
    [HttpGet("exams/{examId:guid}/lobby")]
    [ProducesResponseType<StudentExamLobbyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentExamLobbyDto>> GetExamLobby(
        Guid examId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentExamLobbyQuery(examId), cancellationToken));

    // --- Phase 4: Safe Practice Mode & Mistake Notebook ---

    public sealed record SubmitPracticeAnswerRequest(
        Guid QuestionId,
        IReadOnlyList<Guid>? SelectedOptionIds = null,
        string? TextAnswer = null);

    public sealed record CompletePracticeSessionRequest(IReadOnlyList<PracticeAnswerItemInput> Answers);

    public sealed record UpdateMistakeNoteRequest(string? PersonalNote, bool IsMastered);

    /// <summary>Starts a safe practice session (Study or MockExam) using only approved, practice-eligible, non-exam-locked questions.</summary>
    [HttpPost("practice/sessions")]
    [EnableRateLimiting(RateLimitSettings.ExamStartSubmitPolicyName)]
    [ProducesResponseType<PracticeSessionPaperDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PracticeSessionPaperDto>> StartPracticeSession(
        [FromBody] StartPracticeSessionCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/students/me/practice/sessions/{created.SessionId}", created);
    }

    /// <summary>Returns the student's practice history and gentle daily streak.</summary>
    [HttpGet("practice/sessions")]
    [ProducesResponseType<StudentPracticeHistoryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentPracticeHistoryDto>> GetPracticeHistory(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentPracticeHistoryQuery(), cancellationToken));

    /// <summary>Checks a single answer immediately in Study practice mode.</summary>
    [HttpPost("practice/sessions/{sessionId:guid}/answer")]
    [ProducesResponseType<PracticeAnswerFeedbackDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PracticeAnswerFeedbackDto>> SubmitPracticeAnswer(
        Guid sessionId,
        [FromBody] SubmitPracticeAnswerRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new SubmitPracticeAnswerCommand(sessionId, request.QuestionId, request.SelectedOptionIds, request.TextAnswer),
            cancellationToken));

    /// <summary>Completes a practice session, grades all answers, updates the mistake notebook, and returns topic breakdown.</summary>
    [HttpPost("practice/sessions/{sessionId:guid}/complete")]
    [ProducesResponseType<PracticeSessionResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PracticeSessionResultDto>> CompletePracticeSession(
        Guid sessionId,
        [FromBody] CompletePracticeSessionRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new CompletePracticeSessionCommand(sessionId, request.Answers), cancellationToken));

    /// <summary>Returns the student's mistake notebook (auto-synced with reviewable exams and practice sessions).</summary>
    [HttpGet("mistakes")]
    [ProducesResponseType<IReadOnlyList<StudentMistakeItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentMistakeItemDto>>> GetMistakes(
        [FromQuery] Guid? subjectId,
        [FromQuery] Guid? topicId,
        [FromQuery] bool? isMastered,
        [FromQuery] bool dueForReviewOnly = false,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetStudentMistakesQuery(subjectId, topicId, isMastered, dueForReviewOnly), cancellationToken));

    /// <summary>Updates personal note or mastered status for a mistake notebook item.</summary>
    [HttpPut("mistakes/{questionId:guid}")]
    [ProducesResponseType<StudentMistakeItemDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentMistakeItemDto>> UpdateMistakeNote(
        Guid questionId,
        [FromBody] UpdateMistakeNoteRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new UpdateMistakeNoteCommand(questionId, request.PersonalNote, request.IsMastered), cancellationToken));

    // --- Phase 5: LMS Depth & Self-Service ---

    public sealed record UpdateMaterialProgressRequest(bool IsCompleted, bool IsFavorite);

    public sealed record SubmitClassFeedbackRequest(int Rating, string? Comment);

    /// <summary>Returns the authenticated student's study groups and teammates (full names only, minor-safe per ADR-051).</summary>
    [HttpGet("study-groups")]
    [ProducesResponseType<IReadOnlyList<StudentStudyGroupDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentStudyGroupDto>>> GetMyStudyGroups(
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentStudyGroupsQuery(classGroupId), cancellationToken));

    /// <summary>Returns occurred session summaries and shared homework (ShareHomeworkWithStudents=true only; redacts teacher remarks and attendance).</summary>
    [HttpGet("homework")]
    [ProducesResponseType<IReadOnlyList<StudentSessionHomeworkDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentSessionHomeworkDto>>> GetMyHomework(
        [FromQuery] Guid? classGroupId,
        [FromQuery] Guid? sessionId,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetStudentHomeworkQuery(classGroupId, sessionId, limit), cancellationToken));

    /// <summary>Returns aggregated assignments across all classes the student is enrolled in.</summary>
    [HttpGet("assignments")]
    [ProducesResponseType<IReadOnlyList<StudentAssignmentItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentAssignmentItemDto>>> GetAllAssignments(
        [FromQuery] Guid? classGroupId,
        [FromQuery] string? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentAllAssignmentsQuery(classGroupId, status), cancellationToken));

    /// <summary>Returns full assignment detail including rubric, late policy, and grade release visibility for the authenticated student.</summary>
    [HttpGet("assignments/{assignmentId:guid}")]
    [ProducesResponseType<StudentAssignmentItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentAssignmentItemDto>> GetAssignmentDetail(
        Guid assignmentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentAssignmentDetailQuery(assignmentId), cancellationToken));

    /// <summary>Uploads a private assignment submission attachment (max 5 files, 10 MB/file, whitelist enforced, tenant storage quota applied).</summary>
    [HttpPost("assignments/{assignmentId:guid}/attachments")]
    [EnableRateLimiting(RateLimitSettings.UploadPolicyName)]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<AssignmentAttachmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AssignmentAttachmentDto>> UploadAssignmentAttachment(
        Guid assignmentId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails { Title = "File is required.", Status = StatusCodes.Status400BadRequest });
        }

        if (file.Length > AssignmentAttachmentValidator.MaxFileSizeBytes)
        {
            return UnprocessableEntity(new ProblemDetails
            {
                Title = "File exceeds the maximum allowed size of 10 MB.",
                Status = StatusCodes.Status422UnprocessableEntity,
                Extensions = { ["errorCode"] = VinaExam.Domain.Common.ErrorCodes.FileTooLarge },
            });
        }

        await using var ms = new MemoryStream((int)file.Length);
        await file.CopyToAsync(ms, cancellationToken);
        var created = await sender.Send(
            new UploadAssignmentAttachmentCommand(
                assignmentId,
                file.FileName,
                file.ContentType ?? "application/octet-stream",
                ms.ToArray()),
            cancellationToken);
        return Created(created.DownloadUrl, created);
    }

    /// <summary>Deletes a student's own assignment attachment before grading.</summary>
    [HttpDelete("assignments/{assignmentId:guid}/attachments/{attachmentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAssignmentAttachment(
        Guid assignmentId,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteAssignmentAttachmentCommand(assignmentId, attachmentId), cancellationToken);
        return NoContent();
    }

    /// <summary>Returns aggregated learning materials across all student classes with personal completion and favorite state.</summary>
    [HttpGet("materials")]
    [ProducesResponseType<IReadOnlyList<StudentMaterialItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentMaterialItemDto>>> GetAllMaterials(
        [FromQuery] Guid? classGroupId,
        [FromQuery] MaterialType? type,
        [FromQuery] bool? favoritesOnly,
        [FromQuery] string? search,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentAllMaterialsQuery(classGroupId, type, favoritesOnly, search), cancellationToken));

    /// <summary>Updates personal completion and favorite status for a learning material.</summary>
    [HttpPut("materials/{materialId:guid}/progress")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateMaterialProgress(
        Guid materialId,
        [FromBody] UpdateMaterialProgressRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateStudentMaterialProgressCommand(materialId, request.IsCompleted, request.IsFavorite), cancellationToken);
        return NoContent();
    }

    /// <summary>Lists the authenticated student's own leave/makeup requests.</summary>
    [HttpGet("leave-requests")]
    [ProducesResponseType<IReadOnlyList<StudentLeaveRequestDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentLeaveRequestDto>>> GetMyLeaveRequests(
        [FromQuery] StudentRequestStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentLeaveRequestsQuery(MyOnly: true, status), cancellationToken));

    /// <summary>Submits a new leave / makeup session request for a class.</summary>
    [HttpPost("leave-requests")]
    [ProducesResponseType<StudentLeaveRequestDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<StudentLeaveRequestDto>> CreateLeaveRequest(
        [FromBody] CreateStudentLeaveRequestCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/students/me/leave-requests/{created.Id}", created);
    }

    /// <summary>Lists open classes in the organization for self-service enrollment discovery.</summary>
    [HttpGet("open-classes")]
    [ProducesResponseType<IReadOnlyList<OpenClassCatalogItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OpenClassCatalogItemDto>>> GetOpenClasses(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetOpenClassesCatalogQuery(), cancellationToken));

    /// <summary>Lists the student's self-service enrollment, hold, and transfer requests.</summary>
    [HttpGet("enrollment-requests")]
    [ProducesResponseType<IReadOnlyList<StudentEnrollmentRequestDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentEnrollmentRequestDto>>> GetMyEnrollmentRequests(
        [FromQuery] StudentRequestStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentEnrollmentRequestsQuery(MyOnly: true, status), cancellationToken));

    /// <summary>Submits a self-service enrollment, hold, or class transfer request for admin approval.</summary>
    [HttpPost("enrollment-requests")]
    [ProducesResponseType<StudentEnrollmentRequestDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<StudentEnrollmentRequestDto>> CreateEnrollmentRequest(
        [FromBody] CreateStudentEnrollmentRequestCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/students/me/enrollment-requests/{created.Id}", created);
    }

    /// <summary>Submits a one-time anonymous class feedback survey (1-5 rating + optional comment).</summary>
    [HttpPost("classes/{classId:guid}/feedback")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SubmitClassFeedback(
        Guid classId,
        [FromBody] SubmitClassFeedbackRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SubmitClassFeedbackSurveyCommand(classId, request.Rating, request.Comment), cancellationToken);
        return NoContent();
    }
}
