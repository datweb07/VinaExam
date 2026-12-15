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
    public sealed record CreateAnnouncementRequest(string Title, string Content, bool IsPinned = false);

    public sealed record CreateMaterialRequest(string ChapterName, string Title, MaterialType Type, string Url, string? Description);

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
        DateTimeOffset? GradesPublishedAt = null);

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
            new CreateClassAnnouncementCommand(classId, request.Title, request.Content, request.IsPinned),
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
            new CreateLearningMaterialCommand(classId, request.ChapterName, request.Title, request.Type, request.Url, request.Description),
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
                request.GradesPublishedAt),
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
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<StudentEnrollmentRequestDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentEnrollmentRequestDto>>> GetEnrollmentRequestsQueue(
        [FromQuery] Domain.Lms.StudentRequestStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentEnrollmentRequestsQuery(MyOnly: false, status), cancellationToken));

    [HttpPost("classes/enrollment-requests/{requestId:guid}/resolve")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResolveEnrollmentRequest(
        Guid requestId,
        [FromBody] ResolveStudentRequestBody request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ResolveStudentEnrollmentRequestCommand(requestId, request.Approve, request.ReviewNote), cancellationToken);
        return NoContent();
    }
}
