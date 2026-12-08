using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Admin;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Admin maintenance tools: viewing and restoring soft-deleted records.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin")]
[Produces("application/json")]
[Authorize(Policy = Policies.AdminOnly)]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class AdminController(ISender sender) : ControllerBase
{
    /// <summary>Lists soft-deleted records for a given entity type (Users, Questions, Exams, Courses, Classes).</summary>
    [HttpGet("deleted-records")]
    [ProducesResponseType<IReadOnlyList<DeletedRecordDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DeletedRecordDto>>> GetDeletedRecords(
        [FromQuery] string entityType = "Questions",
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetDeletedRecordsQuery(entityType), cancellationToken));

    /// <summary>Restores a soft-deleted record and records an audit log entry.</summary>
    [HttpPost("deleted-records/{entityType}/{id:guid}/restore")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RestoreDeletedRecord(
        string entityType,
        Guid id,
        CancellationToken cancellationToken)
    {
        await sender.Send(new RestoreDeletedRecordCommand(entityType, id), cancellationToken);
        return NoContent();
    }
}
