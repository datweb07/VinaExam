using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Operations;
using VinaExam.Domain.Operations;

namespace VinaExam.Api.Controllers.V1;

/// <summary>
/// Phase 3 Enterprise Admin modules: Admission Leads &amp; Trial pipeline, Granular Staff Permission Sets,
/// Multi-Branch management &amp; comparison, and Recurring Billing schedules.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
[Produces("application/json")]
[Authorize(Policy = Policies.AdminOnly)]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class EnterpriseAdminController(ISender sender) : ControllerBase
{
    // --- 3.1 Admission Leads & Trial Pipeline ---

    [HttpGet("leads")]
    [ProducesResponseType<IReadOnlyList<AdmissionLeadDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdmissionLeadDto>>> GetLeads(
        [FromQuery] LeadStatus? status,
        [FromQuery] Guid? branchId,
        [FromQuery] string? search,
        [FromQuery] bool dueFollowUpOnly = false,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetAdmissionLeadsQuery(status, branchId, search, dueFollowUpOnly), cancellationToken));

    [HttpPost("leads")]
    [ProducesResponseType<object>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateLead(
        [FromBody] CreateAdmissionLeadCommand command,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/leads/{id}", new { id });
    }

    public sealed record UpdateLeadBody(
        LeadStatus Status,
        Guid? InterestedCourseId,
        Guid? TrialClassGroupId,
        DateTimeOffset? TrialScheduledAt,
        Guid? BranchId,
        Guid? AssignedStaffUserId,
        DateTimeOffset? NextFollowUpAt,
        string? Notes,
        string? LostReason);

    [HttpPut("leads/{leadId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateLead(
        Guid leadId,
        [FromBody] UpdateLeadBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new UpdateAdmissionLeadCommand(
                leadId,
                body.Status,
                body.InterestedCourseId,
                body.TrialClassGroupId,
                body.TrialScheduledAt,
                body.BranchId,
                body.AssignedStaffUserId,
                body.NextFollowUpAt,
                body.Notes,
                body.LostReason),
            cancellationToken);
        return NoContent();
    }

    public sealed record ConvertLeadBody(string? EmailOverride = null, Guid? EnrollClassGroupId = null, string? ResetBaseUrl = null);

    [HttpPost("leads/{leadId:guid}/convert")]
    [ProducesResponseType<ConvertLeadResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ConvertLeadResultDto>> ConvertLead(
        Guid leadId,
        [FromBody] ConvertLeadBody? body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new ConvertLeadToStudentCommand(leadId, body?.EmailOverride, body?.EnrollClassGroupId, body?.ResetBaseUrl),
            cancellationToken));

    [HttpDelete("leads/{leadId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteLead(Guid leadId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteAdmissionLeadCommand(leadId), cancellationToken);
        return NoContent();
    }

    // --- 3.2 Granular Staff Permission Sets ---

    [HttpGet("staff-permissions")]
    [ProducesResponseType<StaffPermissionsOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StaffPermissionsOverviewDto>> GetStaffPermissions(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStaffPermissionsOverviewQuery(), cancellationToken));

    [HttpPost("staff-permissions/sets")]
    [ProducesResponseType<object>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreatePermissionSet(
        [FromBody] CreateStaffPermissionSetCommand command,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/staff-permissions/sets/{id}", new { id });
    }

    public sealed record UpdatePermissionSetBody(string Name, IReadOnlyList<string> Permissions, string? Description = null);

    [HttpPut("staff-permissions/sets/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdatePermissionSet(
        Guid id,
        [FromBody] UpdatePermissionSetBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateStaffPermissionSetCommand(id, body.Name, body.Permissions, body.Description), cancellationToken);
        return NoContent();
    }

    [HttpDelete("staff-permissions/sets/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeletePermissionSet(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteStaffPermissionSetCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("staff-permissions/grants")]
    [ProducesResponseType<object>(StatusCodes.Status201Created)]
    public async Task<IActionResult> AssignPermissionGrant(
        [FromBody] AssignUserPermissionGrantCommand command,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/staff-permissions/grants/{id}", new { id });
    }

    [HttpDelete("staff-permissions/grants/{grantId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokePermissionGrant(Guid grantId, CancellationToken cancellationToken)
    {
        await sender.Send(new RevokeUserPermissionGrantCommand(grantId), cancellationToken);
        return NoContent();
    }

    // --- 3.3 Multi-Branch Management & Comparison ---

    [HttpGet("branches")]
    [ProducesResponseType<IReadOnlyList<BranchDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BranchDto>>> GetBranches(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetBranchesQuery(), cancellationToken));

    [HttpPost("branches")]
    [ProducesResponseType<object>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateBranch(
        [FromBody] CreateBranchCommand command,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/branches/{id}", new { id });
    }

    public sealed record UpdateBranchBody(string Name, string? Address, string? Phone, Guid? ManagerUserId, bool IsActive);

    [HttpPut("branches/{branchId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateBranch(
        Guid branchId,
        [FromBody] UpdateBranchBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new UpdateBranchCommand(branchId, body.Name, body.Address, body.Phone, body.ManagerUserId, body.IsActive),
            cancellationToken);
        return NoContent();
    }

    [HttpDelete("branches/{branchId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteBranch(Guid branchId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteBranchCommand(branchId), cancellationToken);
        return NoContent();
    }

    public sealed record AssignBranchBody(Guid? BranchId);

    [HttpPut("classes/{classId:guid}/branch")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AssignClassBranch(
        Guid classId,
        [FromBody] AssignBranchBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new AssignClassToBranchCommand(classId, body.BranchId), cancellationToken);
        return NoContent();
    }

    [HttpGet("branches/comparison")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [ProducesResponseType<IReadOnlyList<BranchComparisonRowDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BranchComparisonRowDto>>> GetBranchComparison(
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetBranchComparisonReportQuery(), cancellationToken));

    // --- 3.4 Recurring Billing Schedules ---

    [HttpGet("recurring-billing")]
    [ProducesResponseType<IReadOnlyList<RecurringBillingScheduleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RecurringBillingScheduleDto>>> GetRecurringSchedules(
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetRecurringBillingSchedulesQuery(), cancellationToken));

    [HttpPost("recurring-billing")]
    [ProducesResponseType<object>(StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateRecurringSchedule(
        [FromBody] CreateRecurringBillingScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/recurring-billing/{id}", new { id });
    }

    public sealed record UpdateRecurringBody(
        string Title,
        decimal AmountVnd,
        int BillingDayOfMonth,
        int DueDaysAfterIssue,
        DateOnly NextRunDate,
        bool AutoSendReminder,
        bool IsActive);

    [HttpPut("recurring-billing/{scheduleId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateRecurringSchedule(
        Guid scheduleId,
        [FromBody] UpdateRecurringBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new UpdateRecurringBillingScheduleCommand(
                scheduleId,
                body.Title,
                body.AmountVnd,
                body.BillingDayOfMonth,
                body.DueDaysAfterIssue,
                body.NextRunDate,
                body.AutoSendReminder,
                body.IsActive),
            cancellationToken);
        return NoContent();
    }

    [HttpDelete("recurring-billing/{scheduleId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteRecurringSchedule(Guid scheduleId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteRecurringBillingScheduleCommand(scheduleId), cancellationToken);
        return NoContent();
    }

    [HttpPost("recurring-billing/{scheduleId:guid}/run-now")]
    [ProducesResponseType<RecurringBillingRunResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RecurringBillingRunResultDto>> RunRecurringNow(
        Guid scheduleId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RunRecurringBillingScheduleCommand(scheduleId), cancellationToken));
}
