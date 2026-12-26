using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Lms;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Class announcements, chapter learning materials, assignments, gradebook, waitlist, and iCal export.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class LmsLearningController(ISender sender) : ControllerBase
{
    public sealed record CreateAnnouncementRequest(
        string Title, string Content, bool IsPinned = false, IReadOnlyList<Guid>? FileIds = null);

    public sealed record CreateMaterialRequest(string ChapterName, string Title, MaterialType Type, string Url, string? Description, IReadOnlyList<Guid>? FileIds = null);

    public sealed record CreateAssignmentRequest(
        string Title,
        string? Description,
        DateTimeOffset DueAt,
        decimal MaxScore,
        bool AllowLateSubmission = true,
        decimal LatePenaltyPercentPerDay = 0m,
        bool AllowResubmission = true,
        Guid? RubricId = null,
        AssignmentGradeReleasePolicy GradeReleasePolicy = AssignmentGradeReleasePolicy.Immediate,
        DateTimeOffset? GradesPublishedAt = null,
        AssignmentSettingsDto? Settings = null);

    public sealed record UpdateAssignmentPolicyRequest(
        DateTimeOffset DueAt,
        decimal MaxScore,
        bool AllowLateSubmission = true,
        decimal LatePenaltyPercentPerDay = 0m,
        bool AllowResubmission = true,
        Guid? RubricId = null,
        AssignmentGradeReleasePolicy GradeReleasePolicy = AssignmentGradeReleasePolicy.Immediate,
        DateTimeOffset? GradesPublishedAt = null);

    public sealed record SubmitAssignmentRequest(string? TextContent, string? FileUrl);

    public sealed record GradeSubmissionRequest(
        decimal Score,
        string? Feedback,
        string? RubricScoresJson = null,
        string? ChangeReason = null,
        bool? PublishImmediately = null);

    public sealed record UpdateWeightsRequest(decimal AttendanceWeight, decimal AssignmentWeight, decimal ExamWeight, decimal ProgressWeight);

    public sealed record WaitlistRequest(Guid StudentId);

    // --- Phase 4: Class Content Edit/Archive/Delete/Clone, Session Logbook & Lesson Plans ---

    public sealed record UpdateAnnouncementRequest(
        string Title,
        string Content,
        bool IsPinned = false,
        DateTimeOffset? ScheduledPublishAt = null,
        string? AttachmentsJson = null,
        IReadOnlyList<Guid>? FileIds = null);

    public sealed record ArchiveToggleRequest(bool Archived);

    public sealed record UpdateMaterialRequest(
        string ChapterName,
        string Title,
        MaterialType Type,
        string Url,
        string? Description,
        int SortOrder = 0,
        DateTimeOffset? UnlockAt = null,
        string? AttachmentsJson = null);

    public sealed record UpdateAssignmentContentRequest(string Title, string? Description, string? AttachmentsJson = null);

    public sealed record CloneClassContentRequest(
        Guid SourceClassGroupId,
        bool IncludeAnnouncements = true,
        bool IncludeMaterials = true,
        bool IncludeAssignments = true,
        bool IncludeLessonPlan = false);

    public sealed record UpsertLogbookRequest(
        string TopicTaught,
        string LessonSummary,
        string? HomeworkAssigned = null,
        string? GeneralRemarks = null,
        bool ShareHomeworkWithStudents = true);

    public sealed record UpsertLessonPlanItemRequest(
        int OrderIndex,
        int SessionNumber,
        string Title,
        string? Objectives = null,
        Guid? LinkedMaterialId = null,
        Guid? LinkedAssignmentId = null);

    public sealed record ToggleCompletedRequest(bool Completed);

    [HttpPut("announcements/{announcementId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateAnnouncement(Guid announcementId, [FromBody] UpdateAnnouncementRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateAnnouncementCommand(announcementId, request.Title, request.Content, request.IsPinned, request.ScheduledPublishAt, request.AttachmentsJson, request.FileIds), cancellationToken);
        return NoContent();
    }

    [HttpPost("announcements/{announcementId:guid}/archive")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ArchiveAnnouncement(Guid announcementId, [FromBody] ArchiveToggleRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new ArchiveAnnouncementCommand(announcementId, request.Archived), cancellationToken);
        return NoContent();
    }

    [HttpDelete("announcements/{announcementId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAnnouncement(Guid announcementId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteAnnouncementCommand(announcementId), cancellationToken);
        return NoContent();
    }

    [HttpPut("materials/{materialId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateMaterial(Guid materialId, [FromBody] UpdateMaterialRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateMaterialCommand(materialId, request.ChapterName, request.Title, request.Type, request.Url, request.Description, request.SortOrder, request.UnlockAt, request.AttachmentsJson), cancellationToken);
        return NoContent();
    }

    [HttpPost("materials/{materialId:guid}/archive")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ArchiveMaterial(Guid materialId, [FromBody] ArchiveToggleRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new ArchiveMaterialCommand(materialId, request.Archived), cancellationToken);
        return NoContent();
    }

    [HttpDelete("materials/{materialId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteMaterial(Guid materialId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteMaterialCommand(materialId), cancellationToken);
        return NoContent();
    }

    [HttpPut("assignments/{assignmentId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateAssignmentContent(Guid assignmentId, [FromBody] UpdateAssignmentContentRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateAssignmentContentCommand(assignmentId, request.Title, request.Description, request.AttachmentsJson), cancellationToken);
        return NoContent();
    }

    [HttpPost("assignments/{assignmentId:guid}/archive")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ArchiveAssignment(Guid assignmentId, [FromBody] ArchiveToggleRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new ArchiveAssignmentCommand(assignmentId, request.Archived), cancellationToken);
        return NoContent();
    }

    [HttpDelete("assignments/{assignmentId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAssignment(Guid assignmentId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteAssignmentCommand(assignmentId), cancellationToken);
        return NoContent();
    }

    [HttpPost("classes/{classId:guid}/clone-content")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<CloneClassContentResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CloneClassContentResultDto>> CloneClassContent(
        Guid classId,
        [FromBody] CloneClassContentRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new CloneClassContentCommand(
                classId,
                request.SourceClassGroupId,
                request.IncludeAnnouncements,
                request.IncludeMaterials,
                request.IncludeAssignments,
                request.IncludeLessonPlan),
            cancellationToken));

    [HttpGet("classes/{classId:guid}/logbook")]
    [ProducesResponseType<IReadOnlyList<SessionLogbookEntryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SessionLogbookEntryDto>>> GetClassLogbook(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassLogbookQuery(classId), cancellationToken));

    [HttpPut("sessions/{sessionId:guid}/logbook")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> UpsertSessionLogbook(
        Guid sessionId,
        [FromBody] UpsertLogbookRequest request,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(
            new UpsertSessionLogbookCommand(
                sessionId,
                request.TopicTaught,
                request.LessonSummary,
                request.HomeworkAssigned,
                request.GeneralRemarks,
                request.ShareHomeworkWithStudents),
            cancellationToken);
        return Ok(new { id });
    }

    public sealed record SetLessonPlanSharingRequest(bool ShareWithStudents);

    [HttpGet("classes/{classId:guid}/lesson-plan")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ClassLessonPlanDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassLessonPlanDto>> GetClassLessonPlan(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassLessonPlanQuery(classId), cancellationToken));

    [HttpPut("classes/{classId:guid}/lesson-plan/sharing")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetLessonPlanSharing(
        Guid classId,
        [FromBody] SetLessonPlanSharingRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SetClassLessonPlanSharingCommand(classId, request.ShareWithStudents), cancellationToken);
        return NoContent();
    }

    [HttpPost("classes/{classId:guid}/lesson-plan")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<LessonPlanItemDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<LessonPlanItemDto>> CreateLessonPlanItem(
        Guid classId,
        [FromBody] UpsertLessonPlanItemRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new UpsertLessonPlanItemCommand(classId, null, request.OrderIndex, request.SessionNumber, request.Title, request.Objectives, request.LinkedMaterialId, request.LinkedAssignmentId),
            cancellationToken);
        return Created($"/api/v1/classes/{classId}/lesson-plan/{created.Id}", created);
    }

    [HttpPut("classes/{classId:guid}/lesson-plan/{itemId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<LessonPlanItemDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<LessonPlanItemDto>> UpdateLessonPlanItem(
        Guid classId,
        Guid itemId,
        [FromBody] UpsertLessonPlanItemRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpsertLessonPlanItemCommand(classId, itemId, request.OrderIndex, request.SessionNumber, request.Title, request.Objectives, request.LinkedMaterialId, request.LinkedAssignmentId),
            cancellationToken));

    [HttpPost("lesson-plan/{itemId:guid}/toggle-completed")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ToggleLessonPlanCompleted(
        Guid itemId,
        [FromBody] ToggleCompletedRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ToggleLessonPlanItemCompletedCommand(itemId, request.Completed), cancellationToken);
        return NoContent();
    }

    [HttpDelete("lesson-plan/{itemId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteLessonPlanItem(Guid itemId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteLessonPlanItemCommand(itemId), cancellationToken);
        return NoContent();
    }

    [HttpGet("classes/{classId:guid}/announcements")]
    [ProducesResponseType<IReadOnlyList<ClassAnnouncementDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassAnnouncementDto>>> GetAnnouncements(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassAnnouncementsQuery(classId), cancellationToken));

    [HttpPost("classes/{classId:guid}/announcements")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ClassAnnouncementDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ClassAnnouncementDto>> CreateAnnouncement(
        Guid classId,
        [FromBody] CreateAnnouncementRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateClassAnnouncementCommand(classId, request.Title, request.Content, request.IsPinned, request.FileIds),
            cancellationToken);
        return Created($"/api/v1/classes/{classId}/announcements/{created.Id}", created);
    }

    [HttpGet("classes/{classId:guid}/materials")]
    [ProducesResponseType<IReadOnlyList<LearningMaterialDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LearningMaterialDto>>> GetMaterials(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetLearningMaterialsQuery(classId), cancellationToken));

    [HttpPost("classes/{classId:guid}/materials")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<LearningMaterialDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<LearningMaterialDto>> CreateMaterial(
        Guid classId,
        [FromBody] CreateMaterialRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateLearningMaterialCommand(classId, request.ChapterName, request.Title, request.Type, request.Url, request.Description, request.FileIds),
            cancellationToken);
        return Created($"/api/v1/classes/{classId}/materials/{created.Id}", created);
    }

    [HttpGet("classes/{classId:guid}/assignments")]
    [ProducesResponseType<IReadOnlyList<AssignmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssignmentDto>>> GetAssignments(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassAssignmentsQuery(classId), cancellationToken));

    [HttpPost("classes/{classId:guid}/assignments")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<AssignmentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AssignmentDto>> CreateAssignment(
        Guid classId,
        [FromBody] CreateAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateAssignmentCommand(
                classId,
                request.Title,
                request.Description,
                request.DueAt,
                request.MaxScore,
                request.AllowLateSubmission,
                request.LatePenaltyPercentPerDay,
                request.AllowResubmission,
                request.RubricId,
                request.GradeReleasePolicy,
                request.GradesPublishedAt,
                request.Settings),
            cancellationToken);
        return Created($"/api/v1/classes/{classId}/assignments/{created.Id}", created);
    }

    [HttpPut("assignments/{assignmentId:guid}/policy")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateAssignmentPolicy(
        Guid assignmentId,
        [FromBody] UpdateAssignmentPolicyRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new UpdateAssignmentPolicyCommand(
                assignmentId,
                request.DueAt,
                request.MaxScore,
                request.AllowLateSubmission,
                request.LatePenaltyPercentPerDay,
                request.AllowResubmission,
                request.RubricId,
                request.GradeReleasePolicy,
                request.GradesPublishedAt),
            cancellationToken);
        return NoContent();
    }

    [HttpPost("assignments/{assignmentId:guid}/publish-grades")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<PublishAssignmentGradesResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PublishAssignmentGradesResultDto>> PublishAssignmentGrades(
        Guid assignmentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new PublishAssignmentGradesCommand(assignmentId), cancellationToken));

    [HttpPost("assignments/{assignmentId:guid}/submissions")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<AssignmentSubmissionDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AssignmentSubmissionDto>> SubmitAssignment(
        Guid assignmentId,
        [FromBody] SubmitAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new SubmitAssignmentCommand(assignmentId, request.TextContent, request.FileUrl),
            cancellationToken);
        return Created($"/api/v1/assignments/{assignmentId}/submissions/{created.Id}", created);
    }

    /// <summary>Streams a private assignment attachment via a short-lived authenticated signed URL.</summary>
    [HttpGet("assignments/attachments/{attachmentId:guid}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadAssignmentAttachment(
        Guid attachmentId,
        [FromQuery] long exp,
        [FromQuery] string sig,
        CancellationToken cancellationToken)
    {
        var file = await sender.Send(
            new DownloadAssignmentAttachmentQuery(attachmentId, exp, sig),
            cancellationToken);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpGet("assignments/{assignmentId:guid}/submissions")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<AssignmentSubmissionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssignmentSubmissionDto>>> GetSubmissions(
        Guid assignmentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAssignmentSubmissionsQuery(assignmentId), cancellationToken));

    [HttpPost("assignments/submissions/{submissionId:guid}/grade")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GradeSubmission(
        Guid submissionId,
        [FromBody] GradeSubmissionRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new GradeAssignmentSubmissionCommand(
                submissionId,
                request.Score,
                request.Feedback,
                request.RubricScoresJson,
                request.ChangeReason,
                request.PublishImmediately),
            cancellationToken);
        return NoContent();
    }

    [HttpGet("classes/{classId:guid}/gradebook")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ClassGradebookDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ClassGradebookDto>> GetGradebook(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassGradebookQuery(classId), cancellationToken));

    [HttpPut("classes/{classId:guid}/gradebook/weights")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<GradebookWeightsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GradebookWeightsDto>> UpdateGradebookWeights(
        Guid classId,
        [FromBody] UpdateWeightsRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdateGradebookWeightsCommand(
                classId,
                request.AttendanceWeight,
                request.AssignmentWeight,
                request.ExamWeight,
                request.ProgressWeight),
            cancellationToken));

    public sealed record GradebookOptionsRequest(int DropLowestAssignments, int DropLowestProgress);

    public sealed record GradebookLockRequest(bool IsLocked);

    public sealed record GradeCellsRequest(IReadOnlyList<GradeCellInput> Cells);

    public sealed record GradeGroupsRequest(
        decimal AttendanceWeight, decimal AssignmentWeight, decimal ExamWeight, decimal ProgressWeight, IReadOnlyList<GradeCategoryInput> Categories);

    public sealed record GradeColumnRequest(string Title, Guid? CategoryId);

    /// <summary>Saves the built-in weights and the grade groups the center added. Together they must add up to 100.</summary>
    [HttpPut("classes/{classId:guid}/gradebook/groups")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveGradeGroups(Guid classId, [FromBody] GradeGroupsRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(
            new SaveGradeGroupsCommand(
                classId, request.AttendanceWeight, request.AssignmentWeight, request.ExamWeight, request.ProgressWeight, request.Categories),
            cancellationToken);
        return NoContent();
    }

    /// <summary>Moves a grade column to a grade group.</summary>
    [HttpPut("classes/{classId:guid}/gradebook/columns")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetGradeColumnCategory(Guid classId, [FromBody] GradeColumnRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new SetGradeColumnCategoryCommand(classId, request.Title, request.CategoryId), cancellationToken);
        return NoContent();
    }

    /// <summary>Sets how many of the lowest grades are left out of each average.</summary>
    [HttpPut("classes/{classId:guid}/gradebook/options")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<GradebookOptionsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GradebookOptionsDto>> UpdateGradebookOptions(
        Guid classId, [FromBody] GradebookOptionsRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new UpdateGradebookOptionsCommand(classId, request.DropLowestAssignments, request.DropLowestProgress), cancellationToken));

    /// <summary>Locks the gradebook at the end of a term. Only an administrator can unlock it.</summary>
    [HttpPut("classes/{classId:guid}/gradebook/lock")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<GradebookOptionsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GradebookOptionsDto>> SetGradebookLock(
        Guid classId, [FromBody] GradebookLockRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new SetGradebookLockCommand(classId, request.IsLocked), cancellationToken));

    /// <summary>Saves grades typed directly into the grade table.</summary>
    [HttpPut("classes/{classId:guid}/grades/cells")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SaveGradeCells(Guid classId, [FromBody] GradeCellsRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new SaveGradeCellsCommand(classId, request.Cells), cancellationToken);
        return NoContent();
    }

    [HttpGet("classes/{classId:guid}/gradebook/csv")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("text/csv")]
    public async Task<IActionResult> ExportGradebookCsv(Guid classId, CancellationToken cancellationToken)
    {
        var (fileName, content) = await sender.Send(new ExportClassGradebookCsvQuery(classId), cancellationToken);
        return File(content, "text/csv; charset=utf-8", fileName);
    }

    [HttpPost("classes/{classId:guid}/waitlist")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<EnrollmentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<EnrollmentDto>> AddToWaitlist(
        Guid classId,
        [FromBody] WaitlistRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(new AddToWaitlistCommand(classId, request.StudentId), cancellationToken);
        return Created($"/api/v1/classes/{classId}/waitlist/{created.Id}", created);
    }

    /// <summary>Exports class sessions as an RFC 5545 iCalendar (.ics) file.</summary>
    [HttpGet("sessions/ical")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("text/calendar")]
    public async Task<IActionResult> ExportICal(
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken)
    {
        var (fileName, content) = await sender.Send(new ExportSessionsICalQuery(classGroupId), cancellationToken);
        return File(content, "text/calendar; charset=utf-8", fileName);
    }

    // --- Phase 5: Class Q&A Discussions & Minimal Staff Approval Queues ---

    public sealed record CreateDiscussionRequest(string? Title, string Content, Guid? ParentPostId = null);

    public sealed record ModerateDiscussionRequest(bool Hide, string? Note);

    public sealed record ResolveStudentRequestBody(bool Approve, string? ReviewNote);

    [HttpGet("classes/{classId:guid}/discussions")]
    [ProducesResponseType<IReadOnlyList<ClassDiscussionPostDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ClassDiscussionPostDto>>> GetDiscussions(
        Guid classId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassDiscussionsQuery(classId), cancellationToken));

    [HttpPost("classes/{classId:guid}/discussions")]
    [ProducesResponseType<ClassDiscussionPostDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ClassDiscussionPostDto>> CreateDiscussion(
        Guid classId,
        [FromBody] CreateDiscussionRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateClassDiscussionPostCommand(classId, request.Title, request.Content, request.ParentPostId),
            cancellationToken);
        return Created($"/api/v1/classes/{classId}/discussions/{created.Id}", created);
    }

    [HttpPost("classes/discussions/{postId:guid}/report")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReportDiscussion(Guid postId, CancellationToken cancellationToken)
    {
        await sender.Send(new ReportDiscussionPostCommand(postId), cancellationToken);
        return NoContent();
    }

    [HttpPost("classes/discussions/{postId:guid}/moderate")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ModerateDiscussion(
        Guid postId,
        [FromBody] ModerateDiscussionRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ModerateDiscussionPostCommand(postId, request.Hide, request.Note), cancellationToken);
        return NoContent();
    }

    [HttpGet("classes/leave-requests")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<StudentLeaveRequestDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentLeaveRequestDto>>> GetLeaveRequestsQueue(
        [FromQuery] Domain.Lms.StudentRequestStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentLeaveRequestsQuery(MyOnly: false, status), cancellationToken));

    [HttpPost("classes/leave-requests/{requestId:guid}/resolve")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResolveLeaveRequest(
        Guid requestId,
        [FromBody] ResolveStudentRequestBody request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ResolveStudentLeaveRequestCommand(requestId, request.Approve, request.ReviewNote), cancellationToken);
        return NoContent();
    }

    [HttpGet("classes/enrollment-requests")]
    [RequireStaffPermission(Domain.Operations.StaffPermissions.AcademicClassesManage, branchAware: true)]
    [ProducesResponseType<IReadOnlyList<StudentEnrollmentRequestDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentEnrollmentRequestDto>>> GetEnrollmentRequestsQueue(
        [FromQuery] Domain.Lms.StudentRequestStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentEnrollmentRequestsQuery(MyOnly: false, status), cancellationToken));

    [HttpPost("classes/enrollment-requests/{requestId:guid}/resolve")]
    [RequireStaffPermission(Domain.Operations.StaffPermissions.AcademicClassesManage, branchAware: true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResolveEnrollmentRequest(
        Guid requestId,
        [FromBody] ResolveStudentRequestBody request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ResolveStudentEnrollmentRequestCommand(requestId, request.Approve, request.ReviewNote), cancellationToken);
        return NoContent();
    }

    // --- Phase 8: Minimal Student/Parent self-service for Online Join (ADR-058), QR Check-In (ADR-059), Conferences (ADR-061) ---

    public sealed record QrCheckInRequest(string Token);

    public sealed record BookConferenceRequest(Guid StudentId, string? ParentNote = null);

    [HttpPost("sessions/{sessionId:guid}/online-join")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<StudentOnlineJoinResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentOnlineJoinResultDto>> JoinOnlineSession(
        Guid sessionId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new StudentJoinOnlineSessionCommand(sessionId), cancellationToken));

    [HttpPost("sessions/qr-check-in")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<StudentQrCheckInResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentQrCheckInResultDto>> StudentQrCheckIn(
        [FromBody] QrCheckInRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new StudentQrCheckInCommand(request.Token), cancellationToken));

    [HttpGet("conferences/available")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<IReadOnlyList<ConferenceSlotDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ConferenceSlotDto>>> GetParentConferenceSlots(
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentAvailableConferenceSlotsQuery(), cancellationToken));

    [HttpPost("conferences/{slotId:guid}/book")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ConferenceSlotDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ConferenceSlotDto>> BookConferenceSlot(
        Guid slotId,
        [FromBody] BookConferenceRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new BookConferenceSlotCommand(slotId, request.StudentId, request.ParentNote), cancellationToken));

    [HttpPost("conferences/{slotId:guid}/cancel")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ConferenceSlotDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ConferenceSlotDto>> CancelParentConferenceBooking(
        Guid slotId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new CancelParentConferenceBookingCommand(slotId), cancellationToken));
}
