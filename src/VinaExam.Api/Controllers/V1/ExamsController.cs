using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Analytics;
using VinaExam.Application.Features.Exams;
using VinaExam.Domain.Exams;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Exam definitions, matrix configuration, publishing, and seeded paper preview.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/exams")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class ExamsController(ISender sender) : ControllerBase
{
    /// <summary>Lists exams (Students/Parents only see published exams).</summary>
    [HttpGet]
    [ConditionalETag]
    [ProducesResponseType<PagedResult<ExamSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<PagedResult<ExamSummaryDto>>> GetExams(
        [FromQuery] GetExamsQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Gets exam details including its matrix rules.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ExamDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExamDetailDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamByIdQuery(id), cancellationToken));

    /// <summary>Creates a new exam with matrix rules (Teacher or Admin).</summary>
    [HttpPost]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ExamDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ExamDetailDto>> Create(
        [FromBody] CreateExamCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id, version = "1" }, created);
    }

    /// <summary>
    /// Validates that the question bank satisfies every matrix rule and publishes the exam.
    /// </summary>
    [HttpPost("{id:guid}/publish")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new PublishExamCommand(id), cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Previews a randomly generated exam paper according to the exam matrix (Teacher or Admin).
    /// Pass the returned <c>seed</c> again to reproduce the exact same paper and option order.
    /// </summary>
    [HttpGet("{id:guid}/preview")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<GeneratedExamPaper>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<GeneratedExamPaper>> Preview(
        Guid id,
        [FromQuery] int? seed,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new PreviewGeneratedExamQuery(id, seed), cancellationToken));

    /// <summary>
    /// Returns score statistics (mean, median, min/max, pass rate, 10-bucket histogram, leaderboard) for an exam.
    /// </summary>
    [HttpGet("{id:guid}/statistics")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ConditionalETag]
    [ProducesResponseType<ExamStatisticsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExamStatisticsDto>> GetStatistics(
        Guid id,
        [FromQuery] int topLeaderboard = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetExamStatisticsQuery(id, topLeaderboard), cancellationToken));

    public sealed record UpsertAccommodationRequest(
        Guid StudentId,
        int ExtraMinutes,
        int ExtraAttempts,
        string? Reason);

    /// <summary>
    /// Returns per-question accuracy and difficulty assessment (TooEasy &gt;= 90%, TooHard &lt;= 25%) via SQL GroupBy.
    /// </summary>
    [HttpGet("{id:guid}/question-analytics")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ConditionalETag]
    [ProducesResponseType<ExamQuestionAnalyticsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExamQuestionAnalyticsDto>> GetQuestionAnalytics(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamQuestionAnalyticsQuery(id), cancellationToken));

    /// <summary>
    /// Returns psychometric item analysis (Difficulty Index p, Discrimination Index D, and ShouldReview flag).
    /// </summary>
    [HttpGet("{id:guid}/item-analysis")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ConditionalETag]
    [ProducesResponseType<ExamItemAnalysisDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<ExamItemAnalysisDto>> GetItemAnalysis(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamItemAnalysisQuery(id), cancellationToken));

    /// <summary>Exports submitted exam results as a UTF-8 CSV report.</summary>
    [HttpGet("{id:guid}/report/csv")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("text/csv")]
    public async Task<IActionResult> ExportReportCsv(Guid id, CancellationToken cancellationToken)
    {
        var (fileName, content) = await sender.Send(new ExportExamReportCsvQuery(id), cancellationToken);
        return File(content, "text/csv; charset=utf-8", fileName);
    }

    /// <summary>Lists per-student accommodations (extra time / attempts) for an exam.</summary>
    [HttpGet("{id:guid}/accommodations")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<ExamAccommodationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExamAccommodationDto>>> GetAccommodations(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamAccommodationsQuery(id), cancellationToken));

    /// <summary>Creates or updates an accommodation for a specific student on an exam.</summary>
    [HttpPut("{id:guid}/accommodations")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ExamAccommodationDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ExamAccommodationDto>> UpsertAccommodation(
        Guid id,
        [FromBody] UpsertAccommodationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpsertExamAccommodationCommand(
                id,
                request.StudentId,
                request.ExtraMinutes,
                request.ExtraAttempts,
                request.Reason),
            cancellationToken));

    /// <summary>Removes a student's accommodation from an exam.</summary>
    [HttpDelete("{id:guid}/accommodations/{studentId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAccommodation(
        Guid id,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteExamAccommodationCommand(id, studentId), cancellationToken);
        return NoContent();
    }
}
