using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.AuditLogs;
using VinaExam.Application.Features.Platform;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Api.Controllers.V1;

/// <summary>SuperAdmin platform-level management for tenants, plan limits, and platform audit logs.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/platform")]
[Authorize(Policy = Policies.SuperAdminOnly)]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PlatformTenantsController(ISender sender) : ControllerBase
{
    public sealed record SuspendTenantBody(string? Reason, bool NotifyAdmins = false);

    public sealed record UpdateLimitsBody(int MaxUsers, long MaxStorageBytes, string? Reason = null);

    public sealed record UpdatePlanBody(
        TenantPlanType PlanType,
        DateTimeOffset? TrialEndsAt,
        int MaxUsers,
        long MaxStorageBytes,
        DateTimeOffset? PlanExpiresAt = null,
        string? Reason = null);

    public sealed record ExtendTrialBody(int ExtraDays = 7, string? Reason = null);

    public sealed record PreventPurgeBody(bool PreventAutoPurge, string? Reason = null, DateTimeOffset? ReviewDate = null);

    public sealed record SwitchPlanBody(
        string PlanCode,
        int? DurationDays = null,
        int? OverrideMaxUsers = null,
        long? OverrideMaxStorageBytes = null,
        string? Reason = null);

    public sealed record ApproveSignupBody(
        TenantPlanType PlanType = TenantPlanType.Trial,
        int? TrialDays = null,
        int MaxUsers = 200,
        long MaxStorageBytes = 1_073_741_824L,
        string? PublicBaseUrl = null);

    public sealed record RejectSignupBody(string Reason, string? PublicBaseUrl = null);

    public sealed record CreateOverrideBody(
        EntitlementOverrideType OverrideType,
        string? FeatureKey,
        long? NumericValue,
        string Reason,
        DateTimeOffset? ExpiresAt = null);

    public sealed record UpdateCrmBody(IReadOnlyList<string>? Tags, string? CustomerSuccessOwner);

    public sealed record AddNoteBody(string Content);

    public sealed record NotifyAdminsBody(string Subject, string Message);

    public sealed record ReinviteAdminBody(string Email, string? FullName = null, string? PublicBaseUrl = null);

    public sealed record BulkExtendTrialBody(IReadOnlyList<Guid> TenantIds, int ExtraDays, string? Reason = null);

    public sealed record BulkTagBody(IReadOnlyList<Guid> TenantIds, string Tag);

    public sealed record BulkNotifyBody(IReadOnlyList<Guid> TenantIds, string Subject, string Message);

    [HttpGet("nav-badges")]
    [ProducesResponseType<PlatformNavBadgesDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformNavBadgesDto>> GetNavBadges(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformNavBadgesQuery(), cancellationToken));

    [HttpGet("dashboard")]
    [ProducesResponseType<PlatformDashboardDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformDashboardDto>> GetDashboard(
        [FromQuery] int rangeDays = 30,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetPlatformDashboardQuery(rangeDays), cancellationToken));

    [HttpGet("users/lookup")]
    [ProducesResponseType<IReadOnlyList<PlatformUserLookupMatchDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformUserLookupMatchDto>>> LookupUserByEmail(
        [FromQuery] string email,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new LookupPlatformUserByEmailQuery(email), cancellationToken));

    [HttpGet("tenants")]
    [ProducesResponseType<IReadOnlyList<PlatformTenantSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformTenantSummaryDto>>> GetTenants(
        [FromQuery] string? search = null,
        [FromQuery] TenantStatus? status = null,
        [FromQuery] string? planCode = null,
        [FromQuery] bool expiringSoon = false,
        [FromQuery] bool nearLimit = false,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDesc = false,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(
            new GetPlatformTenantsQuery(search, status, planCode, expiringSoon, nearLimit, sortBy, sortDesc),
            cancellationToken));

    [HttpGet("tenants/export.csv")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportTenantsCsv(
        [FromQuery] string? search = null,
        [FromQuery] TenantStatus? status = null,
        [FromQuery] string? planCode = null,
        [FromQuery] bool expiringSoon = false,
        [FromQuery] bool nearLimit = false,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDesc = false,
        CancellationToken cancellationToken = default)
    {
        var bytes = await sender.Send(
            new ExportPlatformTenantsCsvQuery(search, status, planCode, expiringSoon, nearLimit, sortBy, sortDesc),
            cancellationToken);
        return File(bytes, "text/csv; charset=utf-8", $"vinaexam-tenants-{DateTimeOffset.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet("tenants/{id:guid}")]
    [ProducesResponseType<PlatformTenantProfileDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformTenantProfileDto>> GetTenantProfile(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformTenantProfileQuery(id), cancellationToken));

    /// <summary>Feature use and missing setup steps, counted from existing rows only (N4).</summary>
    [HttpGet("tenants/{id:guid}/adoption")]
    [ProducesResponseType<TenantAdoptionDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantAdoptionDto>> GetTenantAdoption(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTenantAdoptionQuery(id), cancellationToken));

    [HttpGet("tenants/{id:guid}/overrides")]
    [ProducesResponseType<IReadOnlyList<TenantEntitlementOverrideDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TenantEntitlementOverrideDto>>> GetTenantOverrides(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTenantEntitlementOverridesQuery(id), cancellationToken));

    [HttpPost("tenants/{id:guid}/overrides")]
    [ProducesResponseType<TenantEntitlementOverrideDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantEntitlementOverrideDto>> CreateTenantOverride(
        Guid id,
        [FromBody] CreateOverrideBody body,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new CreateTenantEntitlementOverrideCommand(
                id,
                body.OverrideType,
                body.FeatureKey,
                body.NumericValue,
                body.Reason,
                body.ExpiresAt),
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpDelete("tenants/{id:guid}/overrides/{overrideId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeTenantOverride(
        Guid id,
        Guid overrideId,
        [FromQuery] string? reason = null,
        CancellationToken cancellationToken = default)
    {
        await sender.Send(new RevokeTenantEntitlementOverrideCommand(id, overrideId, reason), cancellationToken);
        return NoContent();
    }

    [HttpPut("tenants/{id:guid}/crm")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateTenantCrm(
        Guid id,
        [FromBody] UpdateCrmBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateTenantCrmMetadataCommand(id, body.Tags, body.CustomerSuccessOwner), cancellationToken);
        return NoContent();
    }

    [HttpPost("tenants/{id:guid}/notes")]
    [ProducesResponseType<TenantInternalNoteDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TenantInternalNoteDto>> AddTenantNote(
        Guid id,
        [FromBody] AddNoteBody body,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(new AddTenantInternalNoteCommand(id, body.Content), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpDelete("tenants/{id:guid}/notes/{noteId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTenantNote(
        Guid id,
        Guid noteId,
        CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteTenantInternalNoteCommand(id, noteId), cancellationToken);
        return NoContent();
    }

    [HttpPost("tenants/{id:guid}/notify-admins")]
    [ProducesResponseType<int>(StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> NotifyTenantAdmins(
        Guid id,
        [FromBody] NotifyAdminsBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new NotifyTenantAdminsCommand(id, body.Subject, body.Message), cancellationToken));

    [HttpPost("tenants/{id:guid}/reinvite-admin")]
    [ProducesResponseType<string>(StatusCodes.Status200OK)]
    public async Task<ActionResult<string>> ReinviteTenantAdmin(
        Guid id,
        [FromBody] ReinviteAdminBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ReinviteTenantAdminCommand(id, body.Email, body.FullName, body.PublicBaseUrl), cancellationToken));

    [HttpPost("tenants/bulk/extend-trial")]
    [ProducesResponseType<PlatformBulkOperationResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformBulkOperationResultDto>> BulkExtendTrial(
        [FromBody] BulkExtendTrialBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new BulkExtendTrialCommand(body.TenantIds, body.ExtraDays, body.Reason), cancellationToken));

    [HttpPost("tenants/bulk/tag")]
    [ProducesResponseType<PlatformBulkOperationResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformBulkOperationResultDto>> BulkTagTenants(
        [FromBody] BulkTagBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new BulkTagTenantsCommand(body.TenantIds, body.Tag), cancellationToken));

    [HttpPost("tenants/bulk/notify")]
    [ProducesResponseType<PlatformBulkOperationResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformBulkOperationResultDto>> BulkNotifyTenants(
        [FromBody] BulkNotifyBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new BulkNotifyTenantsCommand(body.TenantIds, body.Subject, body.Message), cancellationToken));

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
        await sender.Send(new SuspendTenantCommand(id, body?.Reason, body?.NotifyAdmins ?? false), cancellationToken);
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
        await sender.Send(new UpdateTenantLimitsCommand(id, body.MaxUsers, body.MaxStorageBytes, body.Reason), cancellationToken);
        return NoContent();
    }

    [HttpPut("tenants/{id:guid}/plan")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdatePlan(
        Guid id,
        [FromBody] UpdatePlanBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new UpdateTenantPlanCommand(
                id,
                body.PlanType,
                body.TrialEndsAt,
                body.MaxUsers,
                body.MaxStorageBytes,
                body.PlanExpiresAt,
                body.Reason),
            cancellationToken);
        return NoContent();
    }

    [HttpPost("tenants/{id:guid}/extend-trial")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ExtendTrial(
        Guid id,
        [FromBody] ExtendTrialBody? body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ExtendTenantTrialCommand(id, body?.ExtraDays ?? 7, body?.Reason), cancellationToken);
        return NoContent();
    }

    [HttpPost("tenants/{id:guid}/unlock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UnlockTenant(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new UnlockTenantCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("tenants/{id:guid}/prevent-purge")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetPreventAutoPurge(
        Guid id,
        [FromBody] PreventPurgeBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new SetTenantPreventAutoPurgeCommand(id, body.PreventAutoPurge, body.Reason, body.ReviewDate),
            cancellationToken);
        return NoContent();
    }

    [HttpPost("tenants/{id:guid}/switch-plan")]
    [ProducesResponseType<SwitchTenantPlanResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SwitchTenantPlanResultDto>> SwitchPlan(
        Guid id,
        [FromBody] SwitchPlanBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new SwitchTenantPlanCommand(
                id,
                body.PlanCode,
                body.DurationDays,
                body.OverrideMaxUsers,
                body.OverrideMaxStorageBytes,
                body.Reason),
            cancellationToken));

    [HttpGet("signups")]
    [ProducesResponseType<TenantSignupListResponseDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantSignupListResponseDto>> GetSignups(
        [FromQuery] TenantSignupStatus? status = null,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetTenantSignupRequestsQuery(status, search), cancellationToken));

    [HttpPost("signups/{id:guid}/approve")]
    [ProducesResponseType<ApproveTenantSignupResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ApproveTenantSignupResultDto>> ApproveSignup(
        Guid id,
        [FromBody] ApproveSignupBody? body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new ApproveTenantSignupCommand(
                id,
                body?.PlanType ?? TenantPlanType.Trial,
                body?.TrialDays,
                body?.MaxUsers ?? 200,
                body?.MaxStorageBytes ?? 1_073_741_824L,
                body?.PublicBaseUrl),
            cancellationToken));

    [HttpPost("signups/{id:guid}/reject")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RejectSignup(
        Guid id,
        [FromBody] RejectSignupBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new RejectTenantSignupCommand(id, body.Reason, body.PublicBaseUrl), cancellationToken);
        return NoContent();
    }

    [HttpPost("signups/{id:guid}/resend-invite")]
    [ProducesResponseType<string>(StatusCodes.Status200OK)]
    public async Task<ActionResult<string>> ResendSignupAdminInvite(
        Guid id,
        [FromQuery] string? publicBaseUrl = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new ResendSignupAdminInviteCommand(id, publicBaseUrl), cancellationToken));

    [HttpGet("audit-logs")]
    [ProducesResponseType<PagedResult<AuditLogDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetPlatformAuditLogs(
        [FromQuery] GetPlatformAuditLogsQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    [HttpGet("audit-logs/export.csv")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportPlatformAuditLogsCsv(
        [FromQuery] Guid? tenantId = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityName = null,
        [FromQuery] string? actorEmail = null,
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        CancellationToken cancellationToken = default)
    {
        var bytes = await sender.Send(
            new ExportPlatformAuditLogsCsvQuery(tenantId, action, entityName, actorEmail, fromUtc, toUtc),
            cancellationToken);
        return File(bytes, "text/csv; charset=utf-8", $"vinaexam-platform-audit-{DateTimeOffset.UtcNow:yyyyMMdd}.csv");
    }
}
