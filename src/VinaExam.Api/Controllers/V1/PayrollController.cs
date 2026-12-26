using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Billing;
using VinaExam.Domain.Operations;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Teacher pay rates and monthly payroll summary computed from taught, substitute, and makeup sessions.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/payroll")]
[Produces("application/json")]
[Authorize(Policy = Policies.AdminOnly)] // Actions marked RequireStaffPermission are open to delegated staff as well.
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PayrollController(ISender sender) : ControllerBase
{
    /// <summary>Lists configured per-session pay rates for teachers.</summary>
    [HttpGet("rates")]
    [RequireStaffPermission(StaffPermissions.FinancePayrollManage)]
    [ProducesResponseType<IReadOnlyList<TeacherPayRateDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeacherPayRateDto>>> GetRates(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTeacherPayRatesQuery(), cancellationToken));

    /// <summary>Creates or updates a teacher's per-session pay rate and makeup bonus.</summary>
    [HttpPut("rates")]
    [RequireStaffPermission(StaffPermissions.FinancePayrollManage)]
    [ProducesResponseType<TeacherPayRateDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeacherPayRateDto>> UpsertRate(
        [FromBody] UpsertTeacherPayRateCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    /// <summary>Computes the monthly teacher payroll summary from non-cancelled class sessions.</summary>
    [HttpGet("summary")]
    [RequireStaffPermission(StaffPermissions.FinancePayrollManage)]
    [ConditionalETag]
    [ProducesResponseType<MonthlyPayrollSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<MonthlyPayrollSummaryDto>> GetMonthlySummary(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMonthlyPayrollSummaryQuery(year, month), cancellationToken));

    /// <summary>Adds an allowance (positive) or a deduction (negative) for a teacher in one month.</summary>
    [HttpPost("adjustments")]
    [RequireStaffPermission(StaffPermissions.FinancePayrollManage)]
    [ProducesResponseType<PayrollAdjustmentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PayrollAdjustmentDto>> AddAdjustment(
        [FromBody] AddPayrollAdjustmentCommand command,
        CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await sender.Send(command, cancellationToken));

    [HttpDelete("adjustments/{id:guid}")]
    [RequireStaffPermission(StaffPermissions.FinancePayrollManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAdjustment(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeletePayrollAdjustmentCommand(id), cancellationToken);
        return NoContent();
    }

    /// <summary>Freezes the figures of a finished month.</summary>
    [HttpPost("periods/{year:int}/{month:int}/close")]
    [RequireStaffPermission(StaffPermissions.FinancePayrollManage)]
    [ProducesResponseType<MonthlyPayrollSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MonthlyPayrollSummaryDto>> CloseMonth(int year, int month, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ClosePayrollMonthCommand(year, month), cancellationToken));

    /// <summary>Reopens a closed month. Only an administrator can do this.</summary>
    [HttpPost("periods/{year:int}/{month:int}/reopen")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReopenMonth(int year, int month, CancellationToken cancellationToken)
    {
        await sender.Send(new ReopenPayrollMonthCommand(year, month), cancellationToken);
        return NoContent();
    }

    [HttpGet("periods/{year:int}/{month:int}/payslips/{teacherId:guid}.pdf")]
    [RequireStaffPermission(StaffPermissions.FinancePayrollManage)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("application/pdf")]
    public async Task<IActionResult> GetPayslip(int year, int month, Guid teacherId, CancellationToken cancellationToken)
    {
        var file = await sender.Send(new GetPayslipQuery(teacherId, year, month), cancellationToken);
        return File(file.Content, "application/pdf", file.FileName);
    }
}
