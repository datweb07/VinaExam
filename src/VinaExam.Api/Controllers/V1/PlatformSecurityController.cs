using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Platform;

namespace VinaExam.Api.Controllers.V1;

/// <summary>
/// SuperAdmin security, compliance, impersonation support access, admin lifecycle,
/// data retention queue, legal versioning, and tamper-evident audit chain endpoints.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/platform/security")]
[Authorize(Policy = Policies.SuperAdminOnly)]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PlatformSecurityController(ISender sender) : ControllerBase
{
    public sealed record ElevateSessionBody(string Reason);

    public sealed record RevokeSessionBody(string? Reason = null);

    public sealed record SetAdminStatusBody(bool IsActive, string? Reason = null);

    public sealed record ResolveEventBody(string ResolutionNote);

    public sealed record LegalHoldBody(bool Enabled, string? Reason = null, string? ApprovedBy = null);

    public sealed record MarkExportedBody(string? Note = null);

    public sealed record ExecutePurgeBody(string ConfirmSlug, string Reason);

    // 5.1 Support Access (Impersonation)
    [HttpGet("support-sessions")]
    [ProducesResponseType<IReadOnlyList<SupportAccessSessionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SupportAccessSessionDto>>> GetSupportSessions(
        [FromQuery] Guid? tenantId = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetSupportAccessSessionsQuery(tenantId), cancellationToken));

    [HttpPost("support-sessions")]
    [ProducesResponseType<StartSupportAccessResultDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<StartSupportAccessResultDto>> StartSupportSession(
        [FromBody] StartSupportAccessSessionCommand command,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("support-sessions/{id:guid}/elevate")]
    [ProducesResponseType<SupportAccessSessionDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SupportAccessSessionDto>> ElevateSupportSession(
        Guid id,
        [FromBody] ElevateSessionBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ElevateSupportAccessSessionCommand(id, body.Reason), cancellationToken));

    [HttpPost("support-sessions/{id:guid}/revoke")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeSupportSession(
        Guid id,
        [FromBody] RevokeSessionBody? body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new RevokeSupportAccessSessionCommand(id, body?.Reason), cancellationToken);
        return NoContent();
    }

    [HttpPost("support-sessions/revoke-all")]
    [ProducesResponseType<int>(StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> RevokeAllSupportSessions(
        [FromBody] RevokeSessionBody? body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RevokeAllSupportAccessSessionsCommand(body?.Reason), cancellationToken));

    // 5.2 Platform Admins
    [HttpGet("admins")]
    [ProducesResponseType<IReadOnlyList<PlatformAdminAccountDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformAdminAccountDto>>> GetPlatformAdmins(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformAdminsQuery(), cancellationToken));

    [HttpPost("admins")]
    [ProducesResponseType<PlatformAdminAccountDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformAdminAccountDto>> CreatePlatformAdmin(
        [FromBody] CreatePlatformAdminCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("admins/{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetPlatformAdminStatus(
        Guid id,
        [FromBody] SetAdminStatusBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SetPlatformAdminStatusCommand(id, body.IsActive, body.Reason), cancellationToken);
        return NoContent();
    }

    // 5.3 Security Center
    [HttpGet("events")]
    [ProducesResponseType<IReadOnlyList<PlatformSecurityEventDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformSecurityEventDto>>> GetSecurityEvents(
        [FromQuery] bool unresolvedOnly = false,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetPlatformSecurityEventsQuery(unresolvedOnly), cancellationToken));

    [HttpPost("events/{auditLogId:guid}/resolve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResolveSecurityEvent(
        Guid auditLogId,
        [FromBody] ResolveEventBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ResolvePlatformSecurityEventCommand(auditLogId, body.ResolutionNote), cancellationToken);
        return NoContent();
    }

    [HttpPost("emergency-lock-tenant")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> EmergencyLockTenant(
        [FromBody] EmergencyLockTenantCommand command,
        CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    [HttpPost("revoke-user-sessions")]
    [ProducesResponseType<int>(StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> RevokeUserSessions(
        [FromBody] RevokePlatformUserSessionsCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    // 5.4 Data Lifecycle Queue & Offboarding
    [HttpGet("data-queue")]
    [ProducesResponseType<PlatformDataQueueResponseDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformDataQueueResponseDto>> GetDataQueue(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformDataQueueQuery(), cancellationToken));

    [HttpPost("data-queue/{tenantId:guid}/legal-hold")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetLegalHold(
        Guid tenantId,
        [FromBody] LegalHoldBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SetTenantLegalHoldCommand(tenantId, body.Enabled, body.Reason, body.ApprovedBy), cancellationToken);
        return NoContent();
    }

    [HttpPost("data-queue/{tenantId:guid}/mark-exported")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkDataExported(
        Guid tenantId,
        [FromBody] MarkExportedBody? body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new MarkTenantDataExportedCommand(tenantId, body?.Note), cancellationToken);
        return NoContent();
    }

    [HttpPost("data-queue/{tenantId:guid}/execute-purge")]
    [ProducesResponseType<string>(StatusCodes.Status200OK)]
    public async Task<ActionResult<string>> ExecuteOffboardingPurge(
        Guid tenantId,
        [FromBody] ExecutePurgeBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ExecuteTenantOffboardingPurgeCommand(tenantId, body.ConfirmSlug, body.Reason), cancellationToken));

    // 5.5 Legal Documents & Consents
    [HttpGet("legal/versions")]
    [ProducesResponseType<IReadOnlyList<LegalDocumentVersionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LegalDocumentVersionDto>>> GetLegalVersions(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetLegalDocumentVersionsQuery(), cancellationToken));

    [HttpPost("legal/versions")]
    [ProducesResponseType<LegalDocumentVersionDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<LegalDocumentVersionDto>> PublishLegalVersion(
        [FromBody] PublishLegalDocumentVersionCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("legal/compliance")]
    [ProducesResponseType<IReadOnlyList<TenantLegalComplianceRowDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TenantLegalComplianceRowDto>>> GetLegalCompliance(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetLegalComplianceReportQuery(), cancellationToken));

    // 5.6 Tamper-Evident Audit Chain v2
    [HttpGet("audit-chain")]
    [ProducesResponseType<IReadOnlyList<PlatformAuditChainEntryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformAuditChainEntryDto>>> GetAuditChain(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformAuditChainQuery(), cancellationToken));

    [HttpGet("audit-chain/verify")]
    [ProducesResponseType<PlatformAuditChainVerificationDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformAuditChainVerificationDto>> VerifyAuditChain(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new VerifyPlatformAuditChainQuery(), cancellationToken));
}
