using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Domain.Lms;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Parent-student relationship management and parent read-only overview of their children.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/parents")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class ParentPortalController(ISender sender) : ControllerBase
{
    /// <summary>Links a Parent account to a Student account (Admin only).</summary>
    [HttpPost("links")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<Guid>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Guid>> LinkParentStudent(
        [FromBody] LinkParentStudentCommand command,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/parents/links/{id}", id);
    }

    /// <summary>Returns classes, attendance summary, progress grades, and recent exam results for the parent's linked children.</summary>
    [HttpGet("me/children")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<IReadOnlyList<ChildOverviewDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ChildOverviewDto>>> GetMyChildren(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMyChildrenOverviewQuery(), cancellationToken));

    /// <summary>Returns sidebar/bottom-nav badge counts for the authenticated parent.</summary>
    [HttpGet("me/nav-badges")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ParentNavBadgesDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ParentNavBadgesDto>> GetNavBadges(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentNavBadgesQuery(), cancellationToken));

    /// <summary>Returns aggregated family dashboard overview for the authenticated parent.</summary>
    [HttpGet("me/dashboard")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ParentDashboardDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ParentDashboardDto>> GetDashboard(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentDashboardQuery(), cancellationToken));

    /// <summary>Returns detailed attendance records and statistics for linked children (enforcing ShareAttendanceConsent).</summary>
    [HttpGet("me/attendance")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ParentAttendanceOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ParentAttendanceOverviewDto>> GetAttendance(
        [FromQuery] Guid? studentId,
        [FromQuery] Guid? classGroupId,
        [FromQuery] AttendanceStatus? status,
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new GetParentAttendanceQuery(studentId, classGroupId, status, fromUtc, toUtc),
            cancellationToken));

    /// <summary>Lists leave requests for linked children.</summary>
    [HttpGet("me/tuition")]
    [Authorize(Policy = Policies.ParentOnly)]
    public async Task<ActionResult<FamilyTuitionDto>> GetFamilyTuition(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetFamilyTuitionQuery(), cancellationToken));

    /// <summary>Lists leave requests of the linked children.</summary>
    [HttpGet("me/leave-requests")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<IReadOnlyList<StudentLeaveRequestDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentLeaveRequestDto>>> GetLeaveRequests(
        [FromQuery] Guid? studentId,
        [FromQuery] StudentRequestStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentLeaveRequestsQuery(studentId, status), cancellationToken));

    /// <summary>Submits a leave request on behalf of a linked child.</summary>
    [HttpPost("me/leave-requests")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<StudentLeaveRequestDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<StudentLeaveRequestDto>> CreateLeaveRequest(
        [FromBody] CreateParentLeaveRequestCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/parents/me/leave-requests/{created.Id}", created);
    }

    /// <summary>Returns read-only classes, announcements, materials, and assignment progress for linked children.</summary>
    [HttpGet("me/learning")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ParentLearningOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ParentLearningOverviewDto>> GetLearningOverview(
        [FromQuery] Guid? studentId,
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentLearningOverviewQuery(studentId, classGroupId), cancellationToken));

    /// <summary>Returns published exam results for linked children (enforcing ShareGradesConsent and Exam ResultPolicy).</summary>
    [HttpGet("me/exam-results")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ParentExamResultsOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ParentExamResultsOverviewDto>> GetExamResults(
        [FromQuery] Guid? studentId,
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentExamResultsQuery(studentId, classGroupId), cancellationToken));

    /// <summary>Returns published report cards for linked children (enforcing ShareGradesConsent).</summary>
    [HttpGet("me/report-cards")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ParentReportCardsOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ParentReportCardsOverviewDto>> GetReportCards(
        [FromQuery] Guid? studentId,
        [FromQuery] string? period,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentReportCardsQuery(studentId, period), cancellationToken));

    /// <summary>Downloads a published report card PDF (enforcing link, ShareGradesConsent, Published status, and certificates.pdf entitlement).</summary>
    [HttpGet("me/report-cards/{reportCardId:guid}/pdf")]
    [Authorize(Policy = Policies.ParentOnly)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("application/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadReportCardPdf(
        Guid reportCardId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DownloadParentReportCardPdfQuery(reportCardId), cancellationToken);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, no-store";
        return File(result.Content, "application/pdf", result.FileName);
    }

    /// <summary>Returns aggregated Contact Book entries visible to the authenticated parent.</summary>
    [HttpGet("me/contact-book")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<IReadOnlyList<ParentContactBookItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ParentContactBookItemDto>>> GetContactBook(
        [FromQuery] Guid? studentId,
        [FromQuery] Guid? classGroupId,
        [FromQuery] bool unacknowledgedOnly = false,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetParentContactBookQuery(studentId, classGroupId, unacknowledgedOnly), cancellationToken));

    /// <summary>Returns teachers of linked children's enrolled classes that the parent may message.</summary>
    [HttpGet("me/message-recipients")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<IReadOnlyList<ParentMessageRecipientDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ParentMessageRecipientDto>>> GetMessageRecipients(
        [FromQuery] Guid? studentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentMessageRecipientsQuery(studentId), cancellationToken));

    /// <summary>Lists enrollment, hold and transfer requests of the parent's children.</summary>
    [HttpGet("me/enrollment-requests")]
    [Authorize(Policy = Policies.ParentOnly)]
    public async Task<ActionResult<IReadOnlyList<StudentEnrollmentRequestDto>>> GetEnrollmentRequests(
        [FromQuery] Guid? studentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentEnrollmentRequestsQuery(MyOnly: true, Status: null, ChildId: studentId), cancellationToken));

    /// <summary>Sends an enrollment, hold or transfer request on behalf of a linked child.</summary>
    [HttpPost("me/enrollment-requests")]
    [Authorize(Policy = Policies.ParentOnly)]
    public async Task<ActionResult<StudentEnrollmentRequestDto>> CreateEnrollmentRequest(
        [FromBody] CreateStudentEnrollmentRequestCommand command,
        CancellationToken cancellationToken) =>
        Created(string.Empty, await sender.Send(command, cancellationToken));

    /// <summary>Lists classes that are open for enrollment.</summary>
    [HttpGet("me/open-classes")]
    [Authorize(Policy = Policies.ParentOnly)]
    public async Task<ActionResult<IReadOnlyList<OpenClassCatalogItemDto>>> GetOpenClasses(
        [FromQuery] Guid studentId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetOpenClassesCatalogQuery(studentId), cancellationToken));

    /// <summary>Lists parent–teacher message threads scoped to the authenticated Parent, Teacher, or Admin.</summary>
    [HttpGet("messages/threads")]
    [ProducesResponseType<IReadOnlyList<ParentThreadSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ParentThreadSummaryDto>>> GetMessageThreads(
        [FromQuery] Guid? studentId,
        [FromQuery] ParentThreadStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentThreadsQuery(studentId, status), cancellationToken));

    /// <summary>Creates a new parent–teacher message thread for a linked child.</summary>
    [HttpPost("messages/threads")]
    [Authorize(Policy = Policies.ParentOnly)]
    [ProducesResponseType<ParentThreadSummaryDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ParentThreadSummaryDto>> CreateMessageThread(
        [FromBody] CreateParentThreadCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/parents/messages/threads/{created.Id}", created);
    }

    /// <summary>Returns messages in a parent–teacher thread and clears the caller's unread counter.</summary>
    [HttpGet("messages/threads/{threadId:guid}")]
    [ProducesResponseType<ParentThreadDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ParentThreadDetailDto>> GetMessageThreadDetail(
        Guid threadId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetParentThreadDetailQuery(threadId), cancellationToken));

    public sealed record ReplyThreadRequest(string Body, IReadOnlyList<Guid>? FileIds = null);

    /// <summary>Appends a reply to an existing parent–teacher message thread.</summary>
    [HttpPost("messages/threads/{threadId:guid}/replies")]
    [ProducesResponseType<ParentThreadMessageDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ParentThreadMessageDto>> ReplyMessageThread(
        Guid threadId,
        [FromBody] ReplyThreadRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(new ReplyParentThreadCommand(threadId, request.Body, request.FileIds), cancellationToken);
        return Created($"/api/v1/parents/messages/threads/{threadId}", created);
    }

    public sealed record UpdateThreadStatusRequest(ParentThreadStatus Status);

    /// <summary>Updates the status (Open/Resolved/Closed) of a parent–teacher message thread.</summary>
    [HttpPatch("messages/threads/{threadId:guid}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateMessageThreadStatus(
        Guid threadId,
        [FromBody] UpdateThreadStatusRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateParentThreadStatusCommand(threadId, request.Status), cancellationToken);
        return NoContent();
    }
}
