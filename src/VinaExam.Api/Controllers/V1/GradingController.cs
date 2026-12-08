using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Grading;
using VinaExam.Domain.Attempts;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Manual essay grading queue, student grade appeals, and anti-cheat attempt reviews.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class GradingController(ISender sender) : ControllerBase
{
    public sealed record GradeManualRequest(decimal Score, string? Comment);

    public sealed record SubmitAppealRequest(Guid AttemptId, Guid? QuestionId, string Reason);

    public sealed record ResolveAppealRequest(bool Approve, decimal? AdjustedScore, string? TeacherResponse);

    public sealed record ReviewAttemptRequest(string? Notes);

    /// <summary>Lists essay/manual-grading queue items along with pending and graded counters.</summary>
    [HttpGet("grading/queue")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ManualGradingQueueResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ManualGradingQueueResponse>> GetQueue(
        [FromQuery] Guid? examId,
        [FromQuery] bool includeGraded = false,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetManualGradingQueueQuery(examId, includeGraded), cancellationToken));

    /// <summary>Grades a manually graded answer, recalculates the attempt score, and writes an audit log.</summary>
    [HttpPost("grading/answers/{answerId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GradeManualAnswer(
        Guid answerId,
        [FromBody] GradeManualRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new GradeManualAnswerCommand(answerId, request.Score, request.Comment), cancellationToken);
        return NoContent();
    }

    /// <summary>Submits a student grade appeal for a submitted attempt.</summary>
    [HttpPost("appeals")]
    [Authorize(Policy = Policies.StudentOnly)]
    [ProducesResponseType<GradeAppealDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<GradeAppealDto>> SubmitAppeal(
        [FromBody] SubmitAppealRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new SubmitGradeAppealCommand(request.AttemptId, request.QuestionId, request.Reason),
            cancellationToken);
        return Created($"/api/v1/appeals/{created.Id}", created);
    }

    /// <summary>Lists grade appeals (Students see their own; Teachers/Admins see all).</summary>
    [HttpGet("appeals")]
    [ProducesResponseType<IReadOnlyList<GradeAppealDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GradeAppealDto>>> GetAppeals(
        [FromQuery] AppealStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetGradeAppealsQuery(status), cancellationToken));

    /// <summary>Resolves (approves or rejects) a pending grade appeal with optional score adjustment.</summary>
    [HttpPost("appeals/{id:guid}/resolve")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResolveAppeal(
        Guid id,
        [FromBody] ResolveAppealRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new ResolveGradeAppealCommand(id, request.Approve, request.AdjustedScore, request.TeacherResponse),
            cancellationToken);
        return NoContent();
    }

    /// <summary>Lists attempts flagged or having suspicious activity sorted by suspicion score.</summary>
    [HttpGet("attempts/flagged")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<FlaggedAttemptDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FlaggedAttemptDto>>> GetFlaggedAttempts(
        [FromQuery] Guid? examId,
        [FromQuery] bool onlyUnreviewed = false,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetFlaggedAttemptsQuery(examId, onlyUnreviewed), cancellationToken));

    /// <summary>Marks a flagged attempt as reviewed with optional teacher explanation/notes.</summary>
    [HttpPost("attempts/{attemptId:guid}/review")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReviewFlaggedAttempt(
        Guid attemptId,
        [FromBody] ReviewAttemptRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ReviewFlaggedAttemptCommand(attemptId, request.Notes), cancellationToken);
        return NoContent();
    }
}
