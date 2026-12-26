using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Lms;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Assignment settings, exceptions, hand-in history, private conversation and bulk download.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/assignments/{assignmentId:guid}")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class AssignmentWorkflowController(ISender sender) : ControllerBase
{
    public sealed record SaveWorkflowRequest(
        string Title,
        string? Description,
        DateTimeOffset DueAt,
        decimal MaxScore,
        bool AllowLateSubmission,
        decimal LatePenaltyPercentPerDay,
        bool AllowResubmission,
        AssignmentSettingsDto Settings,
        IReadOnlyList<Guid>? FileIds);

    public sealed record OverrideRequest(
        Guid? StudentId, Guid? StudyGroupId, DateTimeOffset? DueAt, DateTimeOffset? CutoffAt, int ExtraSubmissions = 0);

    public sealed record CommentRequest(string Body);

    public sealed record ReturnedFilesRequest(IReadOnlyList<Guid> FileIds);

    [HttpGet("workflow")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<AssignmentWorkflowDto>> GetWorkflow(Guid assignmentId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAssignmentWorkflowQuery(assignmentId), cancellationToken));

    [HttpPut("workflow")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<IActionResult> SaveWorkflow(
        Guid assignmentId, [FromBody] SaveWorkflowRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(
            new SaveAssignmentWorkflowCommand(
                assignmentId, request.Title, request.Description, request.DueAt, request.MaxScore, request.AllowLateSubmission,
                request.LatePenaltyPercentPerDay, request.AllowResubmission, request.Settings, request.FileIds ?? []),
            cancellationToken);
        return NoContent();
    }

    [HttpPut("overrides")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<IActionResult> SaveOverride(
        Guid assignmentId, [FromBody] OverrideRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(
            new SaveAssignmentOverrideCommand(
                assignmentId, request.StudentId, request.StudyGroupId, request.DueAt, request.CutoffAt, request.ExtraSubmissions),
            cancellationToken);
        return NoContent();
    }

    [HttpDelete("overrides/{overrideId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<IActionResult> DeleteOverride(Guid assignmentId, Guid overrideId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteAssignmentOverrideCommand(assignmentId, overrideId), cancellationToken);
        return NoContent();
    }

    [HttpGet("work/{studentId:guid}")]
    public async Task<ActionResult<StudentWorkDto>> GetWork(Guid assignmentId, Guid studentId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentWorkQuery(assignmentId, studentId), cancellationToken));

    [HttpPost("work/{studentId:guid}/comments")]
    public async Task<IActionResult> AddComment(
        Guid assignmentId, Guid studentId, [FromBody] CommentRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new AddSubmissionCommentCommand(assignmentId, studentId, request.Body), cancellationToken);
        return NoContent();
    }

    [HttpPut("work/{studentId:guid}/returned-files")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<IActionResult> SetReturnedFiles(
        Guid assignmentId, Guid studentId, [FromBody] ReturnedFilesRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new SetReturnedFilesCommand(assignmentId, studentId, request.FileIds), cancellationToken);
        return NoContent();
    }

    [HttpGet("submissions.zip")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [Produces("application/zip")]
    public async Task<IActionResult> DownloadSubmissions(Guid assignmentId, CancellationToken cancellationToken)
    {
        var file = await sender.Send(new DownloadSubmissionsQuery(assignmentId), cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
