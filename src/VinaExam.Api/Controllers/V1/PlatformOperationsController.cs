using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Platform;

namespace VinaExam.Api.Controllers.V1;

/// <summary>SuperAdmin platform operations: system health, outbox email monitor, AI monitoring, announcements, maintenance, and settings.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/platform/operations")]
[Authorize(Policy = Policies.SuperAdminOnly)]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PlatformOperationsController(ISender sender) : ControllerBase
{
    public sealed record SetAnnouncementActiveBody(bool IsActive);

    public sealed record UpsertSettingsBody(Dictionary<string, string> Settings, string? Reason = null);

    [HttpGet("system-health")]
    [ProducesResponseType<PlatformSystemHealthDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformSystemHealthDto>> GetSystemHealth(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformSystemHealthQuery(), cancellationToken));

    [HttpGet("outbox")]
    [ProducesResponseType<IReadOnlyList<PlatformOutboxEmailDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformOutboxEmailDto>>> GetOutboxEmails(
        [FromQuery] string? status = null,
        [FromQuery] Guid? tenantId = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetPlatformOutboxEmailsQuery(status, tenantId), cancellationToken));

    [HttpPost("outbox/{id:guid}/retry")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RetryOutboxEmail(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new RetryPlatformOutboxEmailCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpGet("ai-monitoring")]
    [ProducesResponseType<PlatformAiMonitoringDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformAiMonitoringDto>> GetAiMonitoring(
        [FromQuery] string? yearMonth = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetPlatformAiMonitoringQuery(yearMonth), cancellationToken));

    [HttpGet("announcements")]
    [ProducesResponseType<IReadOnlyList<PlatformAnnouncementDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformAnnouncementDto>>> GetAnnouncements(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformAnnouncementsQuery(), cancellationToken));

    [HttpPost("announcements")]
    [ProducesResponseType<PlatformAnnouncementDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformAnnouncementDto>> CreateAnnouncement(
        [FromBody] CreatePlatformAnnouncementCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("announcements/{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetAnnouncementActive(
        Guid id,
        [FromBody] SetAnnouncementActiveBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SetPlatformAnnouncementActiveCommand(id, body.IsActive), cancellationToken);
        return NoContent();
    }

    [HttpGet("maintenance")]
    [ProducesResponseType<IReadOnlyList<PlatformMaintenanceWindowDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformMaintenanceWindowDto>>> GetMaintenanceWindows(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformMaintenanceWindowsQuery(), cancellationToken));

    [HttpPost("maintenance")]
    [ProducesResponseType<PlatformMaintenanceWindowDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformMaintenanceWindowDto>> StartMaintenance(
        [FromBody] StartPlatformMaintenanceCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("maintenance/{id:guid}/end")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> EndMaintenance(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new EndPlatformMaintenanceCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpGet("settings")]
    [ProducesResponseType<IReadOnlyList<PlatformSettingItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformSettingItemDto>>> GetSettings(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformSettingsQuery(), cancellationToken));

    [HttpPut("settings")]
    [ProducesResponseType<int>(StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> UpsertSettings(
        [FromBody] UpsertSettingsBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new UpsertPlatformSettingsCommand(body.Settings, body.Reason), cancellationToken));
}
