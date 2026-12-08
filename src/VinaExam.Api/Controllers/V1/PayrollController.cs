using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Billing;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Teacher pay rates and monthly payroll summary computed from taught, substitute, and makeup sessions.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/payroll")]
[Produces("application/json")]
[Authorize(Policy = Policies.AdminOnly)]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PayrollController(ISender sender) : ControllerBase
{
    /// <summary>Lists configured per-session pay rates for teachers.</summary>
    [HttpGet("rates")]
    [ProducesResponseType<IReadOnlyList<TeacherPayRateDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeacherPayRateDto>>> GetRates(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTeacherPayRatesQuery(), cancellationToken));

    /// <summary>Creates or updates a teacher's per-session pay rate and makeup bonus.</summary>
    [HttpPut("rates")]
    [ProducesResponseType<TeacherPayRateDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeacherPayRateDto>> UpsertRate(
        [FromBody] UpsertTeacherPayRateCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    /// <summary>Computes the monthly teacher payroll summary from non-cancelled class sessions.</summary>
    [HttpGet("summary")]
    [ConditionalETag]
    [ProducesResponseType<MonthlyPayrollSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<MonthlyPayrollSummaryDto>> GetMonthlySummary(
        [FromQuery] int year,
        [FromQuery] int month,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMonthlyPayrollSummaryQuery(year, month), cancellationToken));
}
