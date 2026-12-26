using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Admin;
using VinaExam.Domain.Operations;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Admin maintenance tools: viewing and restoring soft-deleted records.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class AdminController(ISender sender) : ControllerBase
{
    /// <summary>Lists soft-deleted records for a given entity type (Users, Questions, Exams, Courses, Classes).</summary>
    [HttpGet("deleted-records")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<DeletedRecordDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DeletedRecordDto>>> GetDeletedRecords(
        [FromQuery] string entityType = "Questions",
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetDeletedRecordsQuery(entityType), cancellationToken));

    /// <summary>Restores a soft-deleted record and records an audit log entry.</summary>
    [HttpPost("deleted-records/{entityType}/{id:guid}/restore")]
    [Authorize(Policy = Policies.AdminOnly)]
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

    // --- Sample data for a new center (N8) ---

    [HttpGet("demo-data")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<DemoDataStatusDto>> GetDemoData(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetDemoDataStatusQuery(), cancellationToken));

    [HttpPost("demo-data")]
    [Authorize(Policy = Policies.AdminOnly)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    public async Task<ActionResult<int>> CreateDemoData(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new CreateDemoDataCommand(), cancellationToken));

    /// <summary>Deletes the sample data for good. Refused as a whole when real records use it.</summary>
    [HttpDelete("demo-data")]
    [Authorize(Policy = Policies.AdminOnly)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    public async Task<ActionResult<int>> DeleteDemoData(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new DeleteDemoDataCommand(), cancellationToken));

    // --- Phase 2.3: Real Operational Dashboard & Reports ---

    /// <summary>Returns real-time operational KPIs, action queues, today's sessions, and upcoming exams.</summary>
    [HttpGet("dashboard")]
    [RequireStaffPermission(StaffPermissions.ReportsRead)]
    [ProducesResponseType<AdminDashboardDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminDashboardDto>> GetDashboard(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAdminDashboardQuery(), cancellationToken));

    /// <summary>Returns aggregated operational reports (class fill, attendance, high absence, exam performance, enrollment trend).</summary>
    [HttpGet("reports/operations")]
    [RequireStaffPermission(StaffPermissions.ReportsRead)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [ProducesResponseType<AdminOperationsReportDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminOperationsReportDto>> GetOperationsReport(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] Guid? classGroupId,
        [FromQuery] Guid? academicTermId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAdminOperationsReportQuery(fromDate, toDate, classGroupId, academicTermId), cancellationToken));

    // --- Phase 2.4: Center-wide Broadcast Announcements & Email Outbox ---

    /// <summary>Broadcasts an in-app (and optional email) announcement to All, ByRole, ByClass, or OverdueDebtors.</summary>
    [HttpPost("announcements/broadcast")]
    [RequireStaffPermission(StaffPermissions.AnnouncementsSend)]
    [ProducesResponseType<object>(StatusCodes.Status200OK)]
    public async Task<IActionResult> BroadcastAnnouncement(
        [FromBody] BroadcastAnnouncementCommand command,
        CancellationToken cancellationToken)
    {
        var count = await sender.Send(command, cancellationToken);
        return Ok(new { recipientCount = count });
    }

    /// <summary>Lists recent tenant outbox email delivery logs (Sent / Pending / Failed).</summary>
    [HttpGet("emails/outbox")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<OutboxEmailItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OutboxEmailItemDto>>> GetEmailOutbox(
        [FromQuery] string? status,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetEmailOutboxQuery(status, limit), cancellationToken));

    /// <summary>Re-queues a failed outbox email for immediate retry.</summary>
    [HttpPost("emails/outbox/{id:guid}/retry")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RetryOutboxEmail(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new RetryOutboxEmailCommand(id), cancellationToken);
        return NoContent();
    }

    // --- Phase 2.5: Admin Exam Monitoring Overview ---

    /// <summary>Returns center-wide exam monitoring overview and moderation queue counts.</summary>
    [HttpGet("exams/overview")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<AdminExamsOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminExamsOverviewDto>> GetExamsOverview(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAdminExamsOverviewQuery(), cancellationToken));
}
