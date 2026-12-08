using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Tenancy;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Public subscription plan catalog (prices, limits, and feature entitlements).</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/plans")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
public sealed class PlansController(ISender sender) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ConditionalETag]
    [ProducesResponseType<IReadOnlyList<PublicPlanDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<IReadOnlyList<PublicPlanDto>>> GetPlans(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "public, max-age=300";
        return Ok(await sender.Send(new GetPublicPlansQuery(), cancellationToken));
    }
}
