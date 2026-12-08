using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Questions;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Reading passages and listening stimuli that group related child questions together.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/passages")]
[Produces("application/json")]
[Authorize(Policy = Policies.TeacherOrAdmin)]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PassagesController(ISender sender) : ControllerBase
{
    public sealed record UpdatePassageRequest(
        Guid TopicId,
        string Title,
        string Content,
        string? AudioUrl = null,
        string? ImageUrl = null);

    /// <summary>Lists question passages optionally filtered by subject or topic.</summary>
    [HttpGet]
    [ConditionalETag]
    [ProducesResponseType<IReadOnlyList<QuestionPassageDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<IReadOnlyList<QuestionPassageDto>>> GetPassages(
        [FromQuery] Guid? subjectId,
        [FromQuery] Guid? topicId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPassagesQuery(subjectId, topicId), cancellationToken));

    /// <summary>Creates a new reading/audio passage group.</summary>
    [HttpPost]
    [ProducesResponseType<QuestionPassageDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<QuestionPassageDto>> Create(
        [FromBody] CreatePassageCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetPassages), new { subjectId = created.SubjectId, version = "1" }, created);
    }

    /// <summary>Updates an existing passage group.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<QuestionPassageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<QuestionPassageDto>> Update(
        Guid id,
        [FromBody] UpdatePassageRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdatePassageCommand(id, request.TopicId, request.Title, request.Content, request.AudioUrl, request.ImageUrl),
            cancellationToken));

    /// <summary>Soft-deletes a passage group (child questions remain intact with PassageId = null).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeletePassageCommand(id), cancellationToken);
        return NoContent();
    }
}
