using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Subjects;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Subjects and topics that organize the question bank.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/subjects")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class SubjectsController(ISender sender) : ControllerBase
{
    public sealed record CreateTopicRequest(string Name, string? Description);

    /// <summary>Lists all subjects along with their topics.</summary>
    [HttpGet]
    [ConditionalETag]
    [ProducesResponseType<IReadOnlyList<SubjectDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<IReadOnlyList<SubjectDto>>> GetSubjects(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetSubjectsQuery(), cancellationToken));

    /// <summary>Creates a new subject (Teacher or Admin).</summary>
    [HttpPost]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<SubjectDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SubjectDto>> CreateSubject(
        [FromBody] CreateSubjectCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/subjects/{created.Id}", created);
    }

    /// <summary>Creates a new topic under a subject (Teacher or Admin).</summary>
    [HttpPost("{subjectId:guid}/topics")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [ProducesResponseType<TopicDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TopicDto>> CreateTopic(
        Guid subjectId,
        [FromBody] CreateTopicRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(new CreateTopicCommand(subjectId, request.Name, request.Description), cancellationToken);
        return Created($"/api/v1/subjects/{subjectId}/topics/{created.Id}", created);
    }

    public sealed record UpdateNameDescBody(string Name, string? Description);

    /// <summary>Lists subjects &amp; topics with associated question bank counts (Admin only).</summary>
    [HttpGet("catalog")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<SubjectCatalogItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SubjectCatalogItemDto>>> GetCatalog(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetSubjectCatalogQuery(), cancellationToken));

    [HttpPut("{subjectId:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateSubject(
        Guid subjectId,
        [FromBody] UpdateNameDescBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateSubjectCommand(subjectId, body.Name, body.Description), cancellationToken);
        return NoContent();
    }

    [HttpDelete("{subjectId:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteSubject(Guid subjectId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteSubjectCommand(subjectId), cancellationToken);
        return NoContent();
    }

    [HttpPut("topics/{topicId:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateTopic(
        Guid topicId,
        [FromBody] UpdateNameDescBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateTopicCommand(topicId, body.Name, body.Description), cancellationToken);
        return NoContent();
    }

    [HttpDelete("topics/{topicId:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTopic(Guid topicId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteTopicCommand(topicId), cancellationToken);
        return NoContent();
    }
}
