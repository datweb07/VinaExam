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

/// <summary>SuperAdmin management for subscription plan catalog and authoritative feature catalog.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/platform/plans")]
[Authorize(Policy = Policies.SuperAdminOnly)]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PlatformPlansController(ISender sender) : ControllerBase
{
    public sealed record SetPlanActiveBody(bool IsActive, string? Reason = null);

    public sealed record UpdatePlanCatalogBody(
        string Name,
        TenantPlanType PlanType,
        decimal MonthlyPriceVnd,
        decimal YearlyPriceVnd,
        decimal MonthlyPriceUsd,
        decimal YearlyPriceUsd,
        int TrialDays,
        int MaxUsers,
        long MaxStorageBytes,
        int AiMonthlyRequests,
        IReadOnlyList<string> Features,
        bool IsPopular,
        bool IsActive,
        int DisplayOrder,
        bool ApplyLimitsToExistingTenants = false,
        string? Reason = null);

    [HttpGet("feature-catalog")]
    [ProducesResponseType<IReadOnlyList<FeatureDefinition>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FeatureDefinition>>> GetFeatureCatalog(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetFeatureCatalogQuery(), cancellationToken));

    public sealed record FeatureRolloutBody(int Percent, bool IsOff, string Reason);

    /// <summary>Features opened to a share of centers or switched off for everyone.</summary>
    [HttpGet("feature-rollouts")]
    [ProducesResponseType<IReadOnlyList<FeatureRolloutDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FeatureRolloutDto>>> GetFeatureRollouts(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetFeatureRolloutsQuery(), cancellationToken));

    [HttpPut("feature-rollouts/{featureKey}")]
    [ProducesResponseType<FeatureRolloutDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FeatureRolloutDto>> SetFeatureRollout(
        string featureKey,
        [FromBody] FeatureRolloutBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new SetFeatureRolloutCommand(featureKey, body.Percent, body.IsOff, body.Reason), cancellationToken));

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlatformPlanAdminDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformPlanAdminDto>>> GetPlans(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformPlansQuery(), cancellationToken));

    [HttpGet("{id:guid}/impact")]
    [ProducesResponseType<IReadOnlyList<PlanAffectedTenantDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlanAffectedTenantDto>>> GetPlanImpact(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlanImpactPreviewQuery(id), cancellationToken));

    [HttpPost]
    [ProducesResponseType<PlatformPlanAdminDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformPlanAdminDto>> CreatePlan(
        [FromBody] CreatePlatformPlanCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<PlatformPlanAdminDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformPlanAdminDto>> UpdatePlan(
        Guid id,
        [FromBody] UpdatePlanCatalogBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdatePlatformPlanCommand(
                id,
                body.Name,
                body.PlanType,
                body.MonthlyPriceVnd,
                body.YearlyPriceVnd,
                body.MonthlyPriceUsd,
                body.YearlyPriceUsd,
                body.TrialDays,
                body.MaxUsers,
                body.MaxStorageBytes,
                body.AiMonthlyRequests,
                body.Features,
                body.IsPopular,
                body.IsActive,
                body.DisplayOrder,
                body.ApplyLimitsToExistingTenants,
                body.Reason),
            cancellationToken));

    [HttpPost("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetPlanActive(
        Guid id,
        [FromBody] SetPlanActiveBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SetPlatformPlanActiveCommand(id, body.IsActive, body.Reason), cancellationToken);
        return NoContent();
    }
}
