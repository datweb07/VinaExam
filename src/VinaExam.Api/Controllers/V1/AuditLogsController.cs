using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.AuditLogs;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Read-only access to the immutable audit trail (Admin only).</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/audit-logs")]
[Produces("application/json")]
[Authorize(Policy = Policies.AdminOnly)]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class AuditLogsController(ISender sender) : ControllerBase
{
    /// <summary>Queries audit logs with pagination and optional filters.</summary>
    [HttpGet]
    [ConditionalETag]
    [ProducesResponseType<PagedResult<AuditLogDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAuditLogs(
        [FromQuery] GetAuditLogsQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));
}
