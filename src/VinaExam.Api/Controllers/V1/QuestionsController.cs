using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Questions;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Questions;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Question bank CRUD, image attachment upload, and bulk Excel/CSV import.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/questions")]
[Produces("application/json")]
[Authorize(Policy = Policies.TeacherOrAdmin)]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class QuestionsController(ISender sender) : ControllerBase
{
    public sealed record UpdateQuestionRequest(
        Guid TopicId,
        Difficulty Difficulty,
        QuestionType Type,
        string Content,
        string? ImageUrl,
        string? Explanation,
        IReadOnlyList<QuestionOptionInput> Options,
        IReadOnlyList<string>? Tags = null,
        string? MetadataJson = null,
        Guid? PassageId = null,
        bool? IsPracticeEligible = null,
        Guid? FolderId = null,
        QuestionShareScope? ShareScope = null,
        string? AudioUrl = null,
        int? MaxAudioPlays = null);

    public sealed record ApproveQuestionRequest(string? Notes = null);

    public sealed record RejectQuestionRequest(string Reason);

    public sealed record UpdateIssueReportRequest(QuestionIssueStatus Status, string? ResolutionNotes = null);

    /// <summary>Lists questions with pagination and filtering by subject, topic, difficulty, type, and search.</summary>
    [HttpGet]
    [ConditionalETag]
    [ProducesResponseType<PagedResult<QuestionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<PagedResult<QuestionDto>>> GetQuestions(
        [FromQuery] GetQuestionsQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Gets a single question with all options.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<QuestionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetQuestionByIdQuery(id), cancellationToken));

    /// <summary>Creates a question with options.</summary>
    [HttpPost]
    [ProducesResponseType<QuestionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<QuestionDto>> Create(
        [FromBody] CreateQuestionCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id, version = "1" }, created);
    }

    /// <summary>Updates a question (only creator Teacher or Admin).</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<QuestionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionDto>> Update(
        Guid id,
        [FromBody] UpdateQuestionRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await sender.Send(
            new UpdateQuestionCommand(
                id,
                request.TopicId,
                request.Difficulty,
                request.Type,
                request.Content,
                request.ImageUrl,
                request.Explanation,
                request.Options,
                request.Tags,
                request.MetadataJson,
                request.PassageId,
                request.IsPracticeEligible,
                request.FolderId,
                request.ShareScope,
                request.AudioUrl,
                request.MaxAudioPlays),
            cancellationToken);
        return Ok(updated);
    }

    /// <summary>Soft-deletes a question (only creator Teacher or Admin).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteQuestionCommand(id), cancellationToken);
        return NoContent();
    }

    /// <summary>Uploads an image attachment for a question (Local Fake or Cloudinary via config).</summary>
    [HttpPost("{id:guid}/image")]
    [EnableRateLimiting(RateLimitSettings.UploadPolicyName)]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [ProducesResponseType<StoredFileResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<StoredFileResult>> UploadImage(
        Guid id,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "File is required." });
        }

        await using var stream = file.OpenReadStream();
        var result = await sender.Send(
            new UploadQuestionImageCommand(id, stream, file.FileName, file.ContentType),
            cancellationToken);
        return Ok(result);
    }

    /// <summary>Bulk imports questions from an Excel (.xlsx) or CSV (.csv) file into a subject.</summary>
    /// <remarks>
    /// Expected columns: Topic, Difficulty, Type, Content, OptionA, OptionB, OptionC, OptionD, CorrectAnswers, Explanation, ImageUrl.
    /// Validation is atomic: if any row fails, no rows are inserted and the error list is returned.
    /// </remarks>
    [HttpPost("import")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [ProducesResponseType<ImportQuestionsResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ImportQuestionsResult>> Import(
        [FromQuery] Guid subjectId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "Import file is required." });
        }

        await using var stream = file.OpenReadStream();
        var result = await sender.Send(new ImportQuestionsCommand(subjectId, stream, file.FileName), cancellationToken);
        return Ok(result);
    }

    /// <summary>Returns the immutable version history of a question.</summary>
    [HttpGet("{id:guid}/versions")]
    [ProducesResponseType<IReadOnlyList<QuestionVersionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<QuestionVersionDto>>> GetVersions(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetQuestionVersionsQuery(id), cancellationToken));

    /// <summary>Approves a Draft/Rejected question so it can be drawn into published exams (Admin only).</summary>
    [HttpPost("{id:guid}/approve")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Approve(
        Guid id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ApproveQuestionRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        await sender.Send(new ApproveQuestionCommand(id, request?.Notes), cancellationToken);
        return NoContent();
    }

    /// <summary>Rejects a question with feedback notes for the author (Admin only).</summary>
    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reject(
        Guid id,
        [FromBody] RejectQuestionRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new RejectQuestionCommand(id, request.Reason), cancellationToken);
        return NoContent();
    }

    /// <summary>Bulk updates topic, difficulty, tags, approval status, or soft-archives up to 200 questions.</summary>
    [HttpPost("bulk-action")]
    [ProducesResponseType<object>(StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkAction(
        [FromBody] BulkQuestionActionCommand command,
        CancellationToken cancellationToken)
    {
        var affected = await sender.Send(command, cancellationToken);
        return Ok(new { affectedCount = affected });
    }

    /// <summary>Lists student-submitted question issue reports.</summary>
    [HttpGet("issue-reports")]
    [ProducesResponseType<IReadOnlyList<QuestionIssueReportDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QuestionIssueReportDto>>> GetIssueReports(
        [FromQuery] QuestionIssueStatus? status,
        [FromQuery] Guid? examId,
        [FromQuery] Guid? questionId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetQuestionIssueReportsQuery(status, examId, questionId), cancellationToken));

    /// <summary>Updates the status and resolution notes of a question issue report.</summary>
    [HttpPatch("issue-reports/{reportId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateIssueReport(
        Guid reportId,
        [FromBody] UpdateIssueReportRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateQuestionIssueReportCommand(reportId, request.Status, request.ResolutionNotes), cancellationToken);
        return NoContent();
    }

    // --- Phase 5: Folders, Duplicate, Practice Bulk Toggle, Export (Pro), Review Candidates (Pro) ---

    public sealed record UpsertFolderRequest(string Name, Guid? SubjectId = null, Guid? ParentFolderId = null, QuestionShareScope ShareScope = QuestionShareScope.Private);

    public sealed record CheckDuplicatesRequest(Guid SubjectId, string Content);

    public sealed record BulkPracticeRequest(IReadOnlyList<Guid> QuestionIds, bool IsPracticeEligible);

    /// <summary>Lists question folders visible to the authenticated teacher.</summary>
    [HttpGet("folders")]
    [ProducesResponseType<IReadOnlyList<QuestionFolderDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QuestionFolderDto>>> GetFolders(
        [FromQuery] Guid? subjectId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetQuestionFoldersQuery(subjectId), cancellationToken));

    /// <summary>Creates a question folder.</summary>
    [HttpPost("folders")]
    [ProducesResponseType<QuestionFolderDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<QuestionFolderDto>> CreateFolder(
        [FromBody] UpsertFolderRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new UpsertQuestionFolderCommand(null, request.Name, request.SubjectId, request.ParentFolderId, request.ShareScope),
            cancellationToken);
        return Created($"/api/v1/questions/folders/{created.Id}", created);
    }

    /// <summary>Updates a question folder.</summary>
    [HttpPut("folders/{folderId:guid}")]
    [ProducesResponseType<QuestionFolderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<QuestionFolderDto>> UpdateFolder(
        Guid folderId,
        [FromBody] UpsertFolderRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpsertQuestionFolderCommand(folderId, request.Name, request.SubjectId, request.ParentFolderId, request.ShareScope),
            cancellationToken));

    /// <summary>Deletes a question folder (detaching questions safely).</summary>
    [HttpDelete("folders/{folderId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteFolder(Guid folderId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteQuestionFolderCommand(folderId), cancellationToken);
        return NoContent();
    }

    /// <summary>Duplicates a question into a private draft copy.</summary>
    [HttpPost("{id:guid}/duplicate")]
    [ProducesResponseType<QuestionDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<QuestionDto>> Duplicate(Guid id, CancellationToken cancellationToken)
    {
        var copy = await sender.Send(new DuplicateQuestionCommand(id), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = copy.Id, version = "1" }, copy);
    }

    /// <summary>Checks for similar/duplicate questions in the same subject before creating.</summary>
    [HttpPost("check-duplicates")]
    [ProducesResponseType<IReadOnlyList<DuplicateCandidateDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DuplicateCandidateDto>>> CheckDuplicates(
        [FromBody] CheckDuplicatesRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new CheckDuplicateQuestionsQuery(request.SubjectId, request.Content), cancellationToken));

    /// <summary>Bulk toggles IsPracticeEligible and warns if any question belongs to an open exam pool.</summary>
    [HttpPost("bulk-practice")]
    [ProducesResponseType<BulkPracticeToggleResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<BulkPracticeToggleResultDto>> BulkSetPractice(
        [FromBody] BulkPracticeRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new BulkSetPracticeEligibilityCommand(request.QuestionIds, request.IsPracticeEligible), cancellationToken));

    /// <summary>Exports visible questions to CSV (Pro feature: analytics.item_analysis).</summary>
    [HttpGet("export")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] Guid? subjectId,
        CancellationToken cancellationToken)
    {
        var (fileName, bytes) = await sender.Send(new ExportQuestionsCsvQuery(subjectId), cancellationToken);
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    /// <summary>Lists questions flagged for review (open issues, too easy, or too hard; Pro feature).</summary>
    [HttpGet("review-candidates")]
    [ProducesResponseType<IReadOnlyList<QuestionReviewCandidateDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QuestionReviewCandidateDto>>> GetReviewCandidates(
        [FromQuery] Guid? subjectId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetQuestionReviewCandidatesQuery(subjectId), cancellationToken));
}
