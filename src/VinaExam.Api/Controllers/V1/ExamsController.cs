using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Analytics;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.TeacherPortal;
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

    /// <summary>Question sheets and answer keys as one PDF, for a test taken on paper.</summary>
    [HttpGet("{id:guid}/print.pdf")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    public async Task<IActionResult> Print(Guid id, [FromQuery] int versions = 1, [FromQuery] int seed = 1, CancellationToken cancellationToken = default)
    {
        var file = await sender.Send(new PrintExamPaperQuery(id, versions, seed), cancellationToken);
        return File(file.Content, "application/pdf", file.FileName);
    }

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

    public sealed record UpdateExamRequest(
        string Title,
        string? Description,
        int DurationMinutes,
        DateTimeOffset? StartsAt,
        DateTimeOffset? EndsAt,
        decimal PassScore,
        bool ShuffleQuestions,
        bool ShuffleOptions,
        IReadOnlyList<ExamMatrixRuleInput>? MatrixRules,
        int MaxAttempts = 1,
        decimal WrongAnswerPenaltyRatio = 0m,
        ResultVisibilityPolicy ResultPolicy = ResultVisibilityPolicy.Immediate,
        bool ShowCorrectAnswers = true,
        string? AccessCode = null,
        Guid? AssignedClassGroupId = null,
        int? LateEntryMinutes = null,
        int CooldownMinutes = 0,
        AttemptScoringMethod ScoringMethod = AttemptScoringMethod.Highest,
        bool IsTemplate = false,
        IReadOnlyList<ExamSectionInput>? Sections = null,
        IReadOnlyList<ExamFixedQuestionInput>? FixedQuestions = null);

    public sealed record DuplicateExamRequest(
        string? NewTitle = null,
        bool AsTemplate = false,
        bool CopyAssignments = false);

    public sealed record SetExamAssignmentsRequest(
        IReadOnlyList<Guid> ClassGroupIds,
        IReadOnlyList<Guid> StudentIds,
        bool NotifyNewStudents = true);

    public sealed record RegradeExamRequest(
        Guid QuestionId,
        RegradeAction Action,
        string Reason,
        IReadOnlyList<Guid>? NewCorrectOptionIds = null,
        string? IdempotencyKey = null);

    /// <summary>Updates an exam. Full edits are allowed while attemptCount == 0; once attempts exist, only safe fields can change.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ExamDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ExamDetailDto>> Update(
        Guid id,
        [FromBody] UpdateExamRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdateExamCommand(
                id,
                request.Title,
                request.Description,
                request.DurationMinutes,
                request.StartsAt,
                request.EndsAt,
                request.PassScore,
                request.ShuffleQuestions,
                request.ShuffleOptions,
                request.MatrixRules,
                request.MaxAttempts,
                request.WrongAnswerPenaltyRatio,
                request.ResultPolicy,
                request.ShowCorrectAnswers,
                request.AccessCode,
                request.AssignedClassGroupId,
                request.LateEntryMinutes,
                request.CooldownMinutes,
                request.ScoringMethod,
                request.IsTemplate,
                request.Sections,
                request.FixedQuestions),
            cancellationToken));

    /// <summary>Parts and hand-picked questions, for the exam editor.</summary>
    [HttpGet("{id:guid}/structure")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ExamStructureDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ExamStructureDto>> GetStructure(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamStructureQuery(id), cancellationToken));

    /// <summary>Unpublishes an exam (only allowed if no attempts exist yet).</summary>
    [HttpPost("{id:guid}/unpublish")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Unpublish(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new UnpublishExamCommand(id), cancellationToken);
        return NoContent();
    }

    /// <summary>Archives an exam (hides from students while preserving historical results).</summary>
    [HttpPost("{id:guid}/archive")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new ArchiveExamCommand(id, Archive: true), cancellationToken);
        return NoContent();
    }

    /// <summary>Restores an archived exam back to active listing.</summary>
    [HttpPost("{id:guid}/unarchive")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Unarchive(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new ArchiveExamCommand(id, Archive: false), cancellationToken);
        return NoContent();
    }

    /// <summary>Soft-deletes an exam (blocked with 422 if attempts already exist - use Archive instead).</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteExamCommand(id), cancellationToken);
        return NoContent();
    }

    /// <summary>Duplicates an exam and its matrix rules into a fresh draft (optionally as a template).</summary>
    [HttpPost("{id:guid}/duplicate")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ExamDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ExamDetailDto>> Duplicate(
        Guid id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] DuplicateExamRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var copy = await sender.Send(
            new DuplicateExamCommand(id, request?.NewTitle, request?.AsTemplate ?? false, request?.CopyAssignments ?? false),
            cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = copy.Id, version = "1" }, copy);
    }

    /// <summary>Lists all classes and individual students assigned to an exam.</summary>
    [HttpGet("{id:guid}/assignments")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<ExamAssignmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExamAssignmentDto>>> GetAssignments(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamAssignmentsQuery(id), cancellationToken));

    /// <summary>Replaces the classes and individual students assigned to an exam, notifying newly assigned students.</summary>
    [HttpPut("{id:guid}/assignments")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<ExamAssignmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExamAssignmentDto>>> SetAssignments(
        Guid id,
        [FromBody] SetExamAssignmentsRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new SetExamAssignmentsCommand(id, request.ClassGroupIds, request.StudentIds, request.NotifyNewStudents),
            cancellationToken));

    /// <summary>Returns the authenticated student's official score (Highest/Latest/Average), remaining attempts, and retake cooldown.</summary>
    [HttpGet("{id:guid}/my-summary")]
    [ProducesResponseType<StudentExamSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentExamSummaryDto>> GetMySummary(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMyExamSummaryQuery(id), cancellationToken));

    /// <summary>
    /// Safely regrades all submitted attempts for a specific question (change correct options, accept multiple, or void &amp; award all).
    /// Idempotent via <c>IdempotencyKey</c> and protected by PostgreSQL <c>xmin</c> concurrency.
    /// </summary>
    [HttpPost("{id:guid}/regrade")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<RegradeRunDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RegradeRunDto>> Regrade(
        Guid id,
        [FromBody] RegradeExamRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new RegradeExamCommand(
                id,
                request.QuestionId,
                request.Action,
                request.Reason,
                request.NewCorrectOptionIds,
                request.IdempotencyKey),
            cancellationToken));

    /// <summary>Lists historical regrade audit runs for an exam.</summary>
    [HttpGet("{id:guid}/regrade-runs")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<RegradeRunDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RegradeRunDto>>> GetRegradeRuns(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamRegradeRunsQuery(id), cancellationToken));

    public sealed record ExtendTimeRequest(
        Guid? AttemptId,
        int ExtraMinutes,
        string Reason,
        string? IdempotencyKey = null);

    /// <summary>
    /// Live exam monitoring dashboard (polling 5-10s with weak ETag, no SignalR).
    /// Returns per-student status, answered progress, remaining seconds, suspicion flags, and heartbeat timestamps.
    /// </summary>
    [HttpGet("{id:guid}/live-monitor")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [EnableRateLimiting(RateLimitSettings.LiveMonitorPolicyName)]
    [ConditionalETag]
    [ProducesResponseType<ExamLiveMonitorDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<ExamLiveMonitorDto>> GetLiveMonitor(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamLiveMonitorQuery(id), cancellationToken));

    /// <summary>Extends exam time for a single InProgress attempt or all active attempts in the exam (audited + idempotent).</summary>
    [HttpPost("{id:guid}/interventions/extend-time")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<AttemptInterventionDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AttemptInterventionDto>> ExtendTime(
        Guid id,
        [FromBody] ExtendTimeRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new ExtendTimeInterventionCommand(id, request.AttemptId, request.ExtraMinutes, request.Reason, request.IdempotencyKey),
            cancellationToken));

    /// <summary>Publishes graded results for all students and linked parents (idempotent).</summary>
    [HttpPost("{id:guid}/publish-results")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<PublishExamResultsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PublishExamResultsResponse>> PublishResults(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new PublishExamResultsCommand(id), cancellationToken));

    // --- Phase 5: Pre-Publish Checklist, Create From Template (Free) & Class Comparison (Pro) ---

    public sealed record CreateFromTemplateRequest(
        string Title,
        DateTimeOffset? StartsAt = null,
        DateTimeOffset? EndsAt = null,
        Guid? AssignedClassGroupId = null);

    /// <summary>Runs pre-publish validation checklist (points, pass score, approved pool, class assignments, schedule conflicts).</summary>
    [HttpGet("{id:guid}/prepublish-checklist")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<ExamPrePublishChecklistDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ExamPrePublishChecklistDto>> GetPrePublishChecklist(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamPrePublishChecklistQuery(id), cancellationToken));

    /// <summary>Creates a new draft exam cloned from an exam template.</summary>
    [HttpPost("from-template/{templateId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<object>> CreateFromTemplate(
        Guid templateId,
        [FromBody] CreateFromTemplateRequest request,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(
            new CreateExamFromTemplateCommand(templateId, request.Title, request.StartsAt, request.EndsAt, request.AssignedClassGroupId),
            cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id, version = "1" }, new { id });
    }

    /// <summary>Compares anonymized exam outcomes across classes assigned to the exam (Pro: analytics.item_analysis).</summary>
    [HttpGet("{id:guid}/class-comparison")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<IReadOnlyList<ExamClassComparisonRowDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ExamClassComparisonRowDto>>> GetClassComparison(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetExamClassComparisonQuery(id), cancellationToken));
}
