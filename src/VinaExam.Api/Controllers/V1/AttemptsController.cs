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

    public sealed record ReportSuspiciousRequest(
        SuspiciousEventType EventType,
        string? Details,
        string? SnapshotDataUrl = null,
        string? CaptureMode = null);

    public sealed record AttachSnapshotRequest(string SnapshotDataUrl, string? CaptureMode = null);

    public sealed record ReportQuestionIssueRequest(string Reason);

    public sealed record HeartbeatRequest(string? SessionToken = null);

    public sealed record ForceSubmitRequest(string Reason, string? IdempotencyKey = null);

    public sealed record ReopenAttemptRequest(int ExtraMinutes, string Reason, string? IdempotencyKey = null);

    public sealed record RecordIncidentRequest(string Note, string? IdempotencyKey = null);

    public sealed record AdjustScoreRequest(decimal ScoreDelta, string Reason, string? IdempotencyKey = null);

    public sealed record ReviewFlagRequest(string? Notes = null);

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

    /// <summary>Records a client-reported suspicious event (tab switch, fullscreen exit) with optional visual evidence snapshot.</summary>
    [HttpPost("attempts/{attemptId:guid}/suspicious-events")]
    [Authorize(Policy = Policies.StudentOnly)]
    [EnableRateLimiting(RateLimitSettings.ExamAutosavePolicyName)]
    [ProducesResponseType<ReportSuspiciousActivityResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ReportSuspiciousActivityResponse>> ReportSuspiciousEvent(
        Guid attemptId,
        [FromBody] ReportSuspiciousRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new ReportSuspiciousActivityCommand(
                attemptId,
                request.EventType,
                request.Details,
                request.SnapshotDataUrl,
                request.CaptureMode),
            cancellationToken));

    /// <summary>Attaches a visual evidence snapshot to an existing server-generated suspicious log (e.g. IP or session change detected during heartbeat).</summary>
    [HttpPost("attempts/{attemptId:guid}/suspicious-events/{logId:guid}/snapshot")]
    [Authorize(Policy = Policies.StudentOnly)]
    [EnableRateLimiting(RateLimitSettings.ExamAutosavePolicyName)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AttachSuspiciousSnapshot(
        Guid attemptId,
        Guid logId,
        [FromBody] AttachSnapshotRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new AttachSuspiciousSnapshotCommand(attemptId, logId, request.SnapshotDataUrl, request.CaptureMode),
            cancellationToken);
        return NoContent();
    }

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

    /// <summary>Records student heartbeat, syncs server remainingSeconds, and detects concurrent sessions or IP/UA changes.</summary>
    [HttpPost("attempts/{attemptId:guid}/heartbeat")]
    [Authorize(Policy = Policies.StudentOnly)]
    [EnableRateLimiting(RateLimitSettings.ExamAutosavePolicyName)]
    [ProducesResponseType<HeartbeatAttemptResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<HeartbeatAttemptResponse>> Heartbeat(
        Guid attemptId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] HeartbeatRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers.UserAgent.ToString();
        return Ok(await sender.Send(new HeartbeatAttemptCommand(attemptId, request?.SessionToken, ip, ua), cancellationToken));
    }

    /// <summary>Proctor force-submits an active attempt immediately (audited + idempotent).</summary>
    [HttpPost("attempts/{attemptId:guid}/interventions/force-submit")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<AttemptInterventionDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AttemptInterventionDto>> ForceSubmit(
        Guid attemptId,
        [FromBody] ForceSubmitRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ForceSubmitAttemptCommand(attemptId, request.Reason, request.IdempotencyKey), cancellationToken));

    /// <summary>Reopens a submitted attempt with extra minutes (audited + idempotent).</summary>
    [HttpPost("attempts/{attemptId:guid}/interventions/reopen")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<AttemptInterventionDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AttemptInterventionDto>> Reopen(
        Guid attemptId,
        [FromBody] ReopenAttemptRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new ReopenAttemptCommand(attemptId, request.ExtraMinutes, request.Reason, request.IdempotencyKey),
            cancellationToken));

    /// <summary>Appends a proctor incident note (e.g. power/network outage) to an attempt.</summary>
    [HttpPost("attempts/{attemptId:guid}/interventions/incident")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<AttemptInterventionDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AttemptInterventionDto>> RecordIncident(
        Guid attemptId,
        [FromBody] RecordIncidentRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RecordAttemptIncidentCommand(attemptId, request.Note, request.IdempotencyKey), cancellationToken));

    /// <summary>Adjusts an attempt's graded score by a positive/negative delta with reason and audit log.</summary>
    [HttpPost("attempts/{attemptId:guid}/interventions/adjust-score")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<AttemptInterventionDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AttemptInterventionDto>> AdjustScore(
        Guid attemptId,
        [FromBody] AdjustScoreRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new AdjustAttemptScoreCommand(attemptId, request.ScoreDelta, request.Reason, request.IdempotencyKey),
            cancellationToken));

    /// <summary>Returns the anti-cheat evidence timeline (suspicious events, interventions, IP/UA, review notes).</summary>
    [HttpGet("attempts/{attemptId:guid}/evidence")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<AttemptEvidenceTimelineDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AttemptEvidenceTimelineDto>> GetEvidence(
        Guid attemptId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAttemptEvidenceTimelineQuery(attemptId), cancellationToken));

    /// <summary>Records an instructor's review conclusion for a flagged attempt.</summary>
    [HttpPost("attempts/{attemptId:guid}/review-flag")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReviewFlag(
        Guid attemptId,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ReviewFlagRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        await sender.Send(new ReviewAttemptFlagCommand(attemptId, request?.Notes), cancellationToken);
        return NoContent();
    }

    /// <summary>Downloads a tenant-branded PDF score certificate with a public verification code.</summary>
    [HttpGet("attempts/{attemptId:guid}/certificate.pdf")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("application/pdf")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DownloadCertificatePdf(
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var (fileName, content) = await sender.Send(new GenerateAttemptCertificatePdfQuery(attemptId, baseUrl), cancellationToken);
        return File(content, "application/pdf", fileName);
    }
}
