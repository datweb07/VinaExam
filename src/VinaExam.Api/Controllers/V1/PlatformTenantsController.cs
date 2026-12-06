using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaExam.Api.Auth;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.AuditLogs;
using VinaExam.Application.Features.Platform;

namespace VinaExam.Api.Controllers.V1;

/// <summary>SuperAdmin platform-level management for tenants, plan limits, and platform audit logs.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/platform")]
[Authorize(Policy = Policies.SuperAdminOnly)]
[Produces("application/json")]
public sealed class PlatformTenantsController(ISender sender) : ControllerBase
{
    public sealed record SuspendTenantBody(string? Reason);

    public sealed record UpdateLimitsBody(int MaxUsers, long MaxStorageBytes);

    [HttpGet("tenants")]
    [ProducesResponseType<IReadOnlyList<PlatformTenantSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformTenantSummaryDto>>> GetTenants(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformTenantsQuery(), cancellationToken));

    [HttpPost("tenants")]
    [ProducesResponseType<CreateTenantResultDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateTenantResultDto>> CreateTenant(
        [FromBody] CreateTenantCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetTenants), created);
    }

    [HttpPost("tenants/{id:guid}/suspend")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SuspendTenant(
        Guid id,
        [FromBody] SuspendTenantBody? body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SuspendTenantCommand(id, body?.Reason), cancellationToken);
        return NoContent();
    }

    [HttpPost("tenants/{id:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ActivateTenant(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new ActivateTenantCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPut("tenants/{id:guid}/limits")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateLimits(
        Guid id,
        [FromBody] UpdateLimitsBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateTenantLimitsCommand(id, body.MaxUsers, body.MaxStorageBytes), cancellationToken);
        return NoContent();
    }

    [HttpGet("audit-logs")]
    [ProducesResponseType<PagedResult<AuditLogDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetPlatformAuditLogs(
        [FromQuery] GetPlatformAuditLogsQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));
}
