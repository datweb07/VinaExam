using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaExam.Application.Features.Tenancy;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Public organization lookup for tenant-branded login and registration pages.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/tenants")]
[Produces("application/json")]
public sealed class TenantsController(ISender sender) : ControllerBase
{
    [HttpGet("public/{slug}")]
    [AllowAnonymous]
    [ProducesResponseType<PublicTenantInfoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicTenantInfoDto>> GetPublicBySlug(
        string slug,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPublicTenantBySlugQuery(slug), cancellationToken));
}
