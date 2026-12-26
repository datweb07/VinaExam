using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Platform;
using VinaExam.Application.Features.Privacy;
using VinaExam.Application.Features.Tenancy;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Public organization branding lookup and tenant-admin white-label &amp; payment configuration.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/tenants")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class TenantsController(ISender sender) : ControllerBase
{
    [HttpGet("public/{slug}")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    [ConditionalETag]
    [ProducesResponseType<PublicTenantInfoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicTenantInfoDto>> GetPublicBySlug(
        string slug,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(await sender.Send(new GetPublicTenantBySlugQuery(slug), cancellationToken));
    }

    [HttpGet("entitlements")]
    [Authorize]
    [ConditionalETag]
    [ProducesResponseType<TenantEntitlementSnapshot>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<TenantEntitlementSnapshot>> GetEntitlements(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetCurrentEntitlementsQuery(), cancellationToken));

    [HttpGet("settings")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<TenantSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantSettingsDto>> GetSettings(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTenantSettingsQuery(), cancellationToken));

    [HttpPut("settings/branding")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<TenantSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantSettingsDto>> UpdateBranding(
        [FromBody] UpdateTenantBrandingCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpPut("settings/google-login")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<TenantSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantSettingsDto>> UpdateGoogleLogin(
        [FromBody] UpdateTenantGoogleLoginCommand command, CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpPut("settings/payment")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<TenantSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantSettingsDto>> UpdatePaymentConfig(
        [FromBody] UpdateTenantPaymentConfigCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpPut("settings/support-access")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<bool>(StatusCodes.Status200OK)]
    public async Task<ActionResult<bool>> SetSupportAccessOptIn(
        [FromBody] SetTenantSupportAccessOptInCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpPost("legal/accept")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AcceptLegalDocument(
        [FromBody] AcceptLegalDocumentCommand command,
        CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Exports all core organization records as a ZIP archive of UTF-8 JSON datasets.
    /// Remains accessible to Center Admins even when the tenant is Locked (anti-vendor lock-in).
    /// </summary>
    [HttpGet("export-data")]
    [Authorize(Policy = Policies.AdminOnly)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("application/zip")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportTenantData(CancellationToken cancellationToken)
    {
        var export = await sender.Send(new ExportTenantDataQuery(), cancellationToken);
        return File(export.ZipBytes, "application/zip", export.FileName);
    }

    /// <summary>
    /// Allows a Center Admin to open a lightweight support ticket routed to the Platform Admin inbox (ADR-044).
    /// </summary>
    [HttpPost("support-tickets")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<PlatformSupportTicketDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformSupportTicketDto>> CreateSupportTicket(
        [FromBody] CreateTenantSupportTicketCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Support access consent and the legal documents in force, with this center's acceptance of each.</summary>
    [HttpGet("settings/governance")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<TenantGovernanceDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantGovernanceDto>> GetGovernance(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTenantGovernanceQuery(), cancellationToken));

    [HttpGet("support-tickets")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<PlatformSupportTicketDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformSupportTicketDto>>> GetSupportTickets(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTenantSupportTicketsQuery(), cancellationToken));

    [HttpGet("support-tickets/{ticketId:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<PlatformSupportTicketDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlatformSupportTicketDetailDto>> GetSupportTicket(
        Guid ticketId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTenantSupportTicketQuery(ticketId), cancellationToken));

    [HttpPost("support-tickets/{ticketId:guid}/reply")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<PlatformSupportTicketMessageDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlatformSupportTicketMessageDto>> ReplySupportTicket(
        Guid ticketId, [FromBody] SupportTicketReplyBody body, CancellationToken cancellationToken) =>
        StatusCode(
            StatusCodes.Status201Created,
            await sender.Send(new ReplyTenantSupportTicketCommand(ticketId, body.Body), cancellationToken));

    public sealed record SupportTicketReplyBody(string Body);
}
