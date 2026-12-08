using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Questions;
using VinaExam.Domain.Attempts;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Exam taking lifecycle: start/resume, server timer, autosave, anti-cheat logging, idempotent submit, and results.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class AttemptsController(ISender sender) : ControllerBase
{
    public sealed record StartAttemptRequest(string? AccessCode = null);

    public sealed record SaveAnswersRequest(IReadOnlyList<AnswerItemInput> Answers);

    public sealed record ReportSuspiciousRequest(SuspiciousEventType EventType, string? Details);

    public sealed record ReportQuestionIssueRequest(string Reason);

    /// <summary>
    /// Starts a new exam attempt (server calculates StartedAt and ExpiresAt) or resumes the student's
    /// active InProgress attempt. Safe against concurrent double-click starts.
    /// </summary>
    [HttpPost("exams/{examId:guid}/attempts/start")]
    [Authorize(Policy = Policies.StudentOnly)]
    [EnableRateLimiting(RateLimitSettings.ExamStartSubmitPolicyName)]
    [ProducesResponseType<AttemptPaperDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AttemptPaperDto>> StartOrResume(
        Guid examId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] StartAttemptRequest? request = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new StartExamAttemptCommand(examId, request?.AccessCode), cancellationToken));

    /// <summary>Resumes an active attempt after browser refresh or reconnect, returning fresh RemainingSeconds.</summary>
    [HttpGet("attempts/{attemptId:guid}")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<AttemptPaperDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AttemptPaperDto>> GetActiveAttempt(
        Guid attemptId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetActiveAttemptQuery(attemptId), cancellationToken));

    /// <summary>Autosaves one or more selected answers for an InProgress attempt.</summary>
    [HttpPut("attempts/{attemptId:guid}/answers")]
    [Authorize(Policy = Policies.StudentOnly)]
    [EnableRateLimiting(RateLimitSettings.ExamAutosavePolicyName)]
    [ProducesResponseType<AutosaveResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AutosaveResponse>> SaveAnswers(
        Guid attemptId,
        [FromBody] SaveAnswersRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new SaveAttemptAnswersCommand(attemptId, request.Answers), cancellationToken));

    /// <summary>
    /// Submits and grades an attempt immediately. Idempotent and protected by optimistic concurrency (PostgreSQL <c>xmin</c>),
    /// so duplicate or concurrent submit requests return the same graded result without double-grading.
    /// </summary>
    [HttpPost("attempts/{attemptId:guid}/submit")]
    [Authorize(Policy = Policies.StudentOnly)]
    [EnableRateLimiting(RateLimitSettings.ExamStartSubmitPolicyName)]
    [ProducesResponseType<AttemptResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AttemptResultDto>> Submit(
        Guid attemptId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new SubmitAttemptCommand(attemptId), cancellationToken));

    /// <summary>Records a client-reported suspicious event (tab switch, fullscreen exit) with server timestamp.</summary>
    [HttpPost("attempts/{attemptId:guid}/suspicious-events")]
    [Authorize(Policy = Policies.StudentOnly)]
    [EnableRateLimiting(RateLimitSettings.ExamAutosavePolicyName)]
    [ProducesResponseType<ReportSuspiciousActivityResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ReportSuspiciousActivityResponse>> ReportSuspiciousEvent(
        Guid attemptId,
        [FromBody] ReportSuspiciousRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new ReportSuspiciousActivityCommand(attemptId, request.EventType, request.Details),
            cancellationToken));

    /// <summary>Gets graded results (Student owner, Teacher, or Admin).</summary>
    [HttpGet("attempts/{attemptId:guid}/result")]
    [ProducesResponseType<AttemptResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AttemptResultDto>> GetResult(
        Guid attemptId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAttemptResultQuery(attemptId), cancellationToken));

    /// <summary>Reports an ambiguous or incorrect question from a submitted exam attempt (Student only).</summary>
    [HttpPost("attempts/{attemptId:guid}/questions/{questionId:guid}/report-issue")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<QuestionIssueReportDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<QuestionIssueReportDto>> ReportQuestionIssue(
        Guid attemptId,
        Guid questionId,
        [FromBody] ReportQuestionIssueRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(new ReportQuestionIssueCommand(attemptId, questionId, request.Reason), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
