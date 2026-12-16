using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Notifications;
using VinaExam.Domain.Notifications;

namespace VinaExam.Api.Controllers.V1;

/// <summary>In-app notifications feed and per-category notification preferences.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/notifications")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class NotificationsController(ISender sender) : ControllerBase
{
    public sealed record UpdatePreferencesRequest(IReadOnlyList<NotificationPreferenceDto> Preferences);

    /// <summary>Returns the current user's notification feed and unread count.</summary>
    [HttpGet]
    [ConditionalETag]
    [ProducesResponseType<NotificationFeedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<NotificationFeedResponse>> GetMine(
        [FromQuery] GetMyNotificationsQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Marks a single notification as read.</summary>
    [HttpPost("{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new MarkNotificationReadCommand(id), cancellationToken);
        return NoContent();
    }

    /// <summary>Marks all unread notifications as read.</summary>
    [HttpPost("read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        await sender.Send(new MarkAllNotificationsReadCommand(), cancellationToken);
        return NoContent();
    }

    /// <summary>Marks all unread notifications of a specific type as read for the authenticated user.</summary>
    [HttpPost("read-by-type/{type}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkTypeRead(NotificationType type, CancellationToken cancellationToken)
    {
        await sender.Send(new MarkNotificationTypeReadCommand(type), cancellationToken);
        return NoContent();
    }

    /// <summary>Gets the user's account-level notification quiet hours.</summary>
    [HttpGet("quiet-hours")]
    [ProducesResponseType<NotificationQuietHoursDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationQuietHoursDto>> GetQuietHours(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetNotificationQuietHoursQuery(), cancellationToken));

    /// <summary>Updates the user's account-level notification quiet hours.</summary>
    [HttpPut("quiet-hours")]
    [ProducesResponseType<NotificationQuietHoursDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<NotificationQuietHoursDto>> UpdateQuietHours(
        [FromBody] UpdateNotificationQuietHoursCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    /// <summary>Gets the user's in-app and email notification preferences.</summary>
    [HttpGet("preferences")]
    [ProducesResponseType<IReadOnlyList<NotificationPreferenceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<NotificationPreferenceDto>>> GetPreferences(
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetNotificationPreferencesQuery(), cancellationToken));

    /// <summary>Updates the user's in-app and email notification preferences.</summary>
    [HttpPut("preferences")]
    [ProducesResponseType<IReadOnlyList<NotificationPreferenceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<NotificationPreferenceDto>>> UpdatePreferences(
        [FromBody] UpdatePreferencesRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new UpdateNotificationPreferencesCommand(request.Preferences), cancellationToken));
}
