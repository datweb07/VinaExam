using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Platform;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Api.Controllers.V1;

/// <summary>
/// SuperAdmin Phase 6 endpoints: Partners/Referrals, Support Inbox, Custom Domains,
/// Retention Cohorts, Backup/Restore Drills, and Status Page Incident Management.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/platform/growth")]
[Authorize(Policy = Policies.SuperAdminOnly)]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PlatformGrowthController(ISender sender) : ControllerBase
{
    public sealed record UpdatePartnerBody(string Name, string ContactEmail, decimal CommissionPercent, bool IsActive, string? Notes);

    public sealed record UpdateCommissionStatusBody(PartnerCommissionStatus Status, string? Note);

    public sealed record ReplyTicketBody(string Body, bool IsInternalNote = false);

    public sealed record UpdateTicketBody(SupportTicketStatus Status, SupportTicketPriority Priority, string? AssignedToEmail);

    public sealed record VerifyDomainBody(bool ForceManualVerify = false);

    public sealed record RevokeDomainBody(string Reason);

    public sealed record UpdateIncidentBody(StatusIncidentState State, string Message, bool IsPublic = true);

    // 6.1 Partners & Commissions
    [HttpGet("partners")]
    [ProducesResponseType<IReadOnlyList<PlatformPartnerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformPartnerDto>>> GetPartners(CancellationToken ct) =>
        Ok(await sender.Send(new GetPlatformPartnersQuery(), ct));

    [HttpPost("partners")]
    [ProducesResponseType<PlatformPartnerDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformPartnerDto>> CreatePartner(
        [FromBody] CreatePlatformPartnerCommand command,
        CancellationToken ct)
    {
        var created = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("partners/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdatePartner(Guid id, [FromBody] UpdatePartnerBody body, CancellationToken ct)
    {
        await sender.Send(new UpdatePlatformPartnerCommand(id, body.Name, body.ContactEmail, body.CommissionPercent, body.IsActive, body.Notes), ct);
        return NoContent();
    }

    [HttpGet("commissions")]
    [ProducesResponseType<IReadOnlyList<PartnerCommissionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PartnerCommissionDto>>> GetCommissions(
        [FromQuery] Guid? partnerId = null,
        CancellationToken ct = default) =>
        Ok(await sender.Send(new GetPartnerCommissionsQuery(partnerId), ct));

    [HttpPost("commissions")]
    [ProducesResponseType<PartnerCommissionDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PartnerCommissionDto>> RecordCommission(
        [FromBody] RecordPartnerCommissionCommand command,
        CancellationToken ct)
    {
        var created = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("commissions/{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateCommissionStatus(Guid id, [FromBody] UpdateCommissionStatusBody body, CancellationToken ct)
    {
        await sender.Send(new UpdatePartnerCommissionStatusCommand(id, body.Status, body.Note), ct);
        return NoContent();
    }

    // 6.2 Support Inbox
    [HttpGet("tickets")]
    [ProducesResponseType<IReadOnlyList<PlatformSupportTicketDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformSupportTicketDto>>> GetTickets(
        [FromQuery] SupportTicketStatus? status = null,
        [FromQuery] Guid? tenantId = null,
        CancellationToken ct = default) =>
        Ok(await sender.Send(new GetPlatformSupportTicketsQuery(status, tenantId), ct));

    [HttpGet("tickets/{id:guid}")]
    [ProducesResponseType<PlatformSupportTicketDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformSupportTicketDetailDto>> GetTicketDetail(Guid id, CancellationToken ct) =>
        Ok(await sender.Send(new GetPlatformSupportTicketDetailQuery(id), ct));

    [HttpPost("tickets")]
    [ProducesResponseType<PlatformSupportTicketDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformSupportTicketDto>> CreateTicket(
        [FromBody] CreatePlatformSupportTicketCommand command,
        CancellationToken ct)
    {
        var created = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("tickets/{id:guid}/reply")]
    [ProducesResponseType<PlatformSupportTicketMessageDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformSupportTicketMessageDto>> ReplyTicket(
        Guid id,
        [FromBody] ReplyTicketBody body,
        CancellationToken ct)
    {
        var msg = await sender.Send(new ReplyPlatformSupportTicketCommand(id, body.Body, body.IsInternalNote), ct);
        return StatusCode(StatusCodes.Status201Created, msg);
    }

    [HttpPut("tickets/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateTicket(Guid id, [FromBody] UpdateTicketBody body, CancellationToken ct)
    {
        await sender.Send(new UpdatePlatformSupportTicketCommand(id, body.Status, body.Priority, body.AssignedToEmail), ct);
        return NoContent();
    }

    // 6.3 Custom Domains
    [HttpGet("domains")]
    [ProducesResponseType<IReadOnlyList<TenantCustomDomainDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TenantCustomDomainDto>>> GetDomains(
        [FromQuery] Guid? tenantId = null,
        CancellationToken ct = default) =>
        Ok(await sender.Send(new GetTenantCustomDomainsQuery(tenantId), ct));

    [HttpPost("domains")]
    [ProducesResponseType<TenantCustomDomainDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantCustomDomainDto>> RegisterDomain(
        [FromBody] RegisterTenantCustomDomainCommand command,
        CancellationToken ct)
    {
        var created = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("domains/{id:guid}/verify")]
    [ProducesResponseType<TenantCustomDomainDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantCustomDomainDto>> VerifyDomain(
        Guid id,
        [FromBody] VerifyDomainBody? body,
        CancellationToken ct) =>
        Ok(await sender.Send(new VerifyTenantCustomDomainCommand(id, body?.ForceManualVerify ?? false), ct));

    [HttpPost("domains/{id:guid}/revoke")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeDomain(Guid id, [FromBody] RevokeDomainBody body, CancellationToken ct)
    {
        await sender.Send(new RevokeTenantCustomDomainCommand(id, body.Reason), ct);
        return NoContent();
    }

    // 6.4 Retention Cohorts
    [HttpGet("cohorts")]
    [ProducesResponseType<PlatformRetentionCohortsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformRetentionCohortsDto>> GetCohorts(
        [FromQuery] int months = 6,
        CancellationToken ct = default) =>
        Ok(await sender.Send(new GetPlatformRetentionCohortsQuery(months), ct));

    // 6.5 Backups & Restore Drills
    [HttpGet("backups")]
    [ProducesResponseType<PlatformBackupsOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformBackupsOverviewDto>> GetBackups(CancellationToken ct) =>
        Ok(await sender.Send(new GetPlatformBackupsAndDrillsQuery(), ct));

    [HttpPost("backups/report")]
    [ProducesResponseType<PlatformBackupRecordDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformBackupRecordDto>> ReportBackup(
        [FromBody] ReportPlatformBackupCommand command,
        CancellationToken ct)
    {
        var rec = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, rec);
    }

    [HttpPost("backups/restore-drills")]
    [ProducesResponseType<PlatformRestoreDrillLogDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformRestoreDrillLogDto>> RecordRestoreDrill(
        [FromBody] RecordRestoreDrillCommand command,
        CancellationToken ct)
    {
        var drill = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, drill);
    }

    // 6.6 Status Incidents Management
    [HttpGet("status-incidents")]
    [ProducesResponseType<IReadOnlyList<PlatformStatusIncidentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformStatusIncidentDto>>> GetStatusIncidents(CancellationToken ct) =>
        Ok(await sender.Send(new GetPlatformStatusIncidentsQuery(), ct));

    [HttpPost("status-incidents")]
    [ProducesResponseType<PlatformStatusIncidentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformStatusIncidentDto>> CreateStatusIncident(
        [FromBody] CreatePlatformStatusIncidentCommand command,
        CancellationToken ct)
    {
        var created = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("status-incidents/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateStatusIncident(
        Guid id,
        [FromBody] UpdateIncidentBody body,
        CancellationToken ct)
    {
        await sender.Send(new UpdatePlatformStatusIncidentCommand(id, body.State, body.Message, body.IsPublic), ct);
        return NoContent();
    }
}
