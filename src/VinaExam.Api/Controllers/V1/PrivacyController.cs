using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Privacy;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Personal data rights (GDPR / Vietnamese Decree 13/2023/ND-CP): self-export and account PII anonymization.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/privacy")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PrivacyController(ISender sender) : ControllerBase
{
    [HttpGet("my-data")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [ProducesResponseType<PersonalDataExportDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PersonalDataExportDto>> ExportMyData(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ExportMyPersonalDataQuery(), cancellationToken));

    [HttpPost("anonymize-me")]
    [EnableRateLimiting(RateLimitSettings.AuthPolicyName)]
    [ProducesResponseType<AnonymizeMyAccountResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AnonymizeMyAccountResult>> AnonymizeMe(
        [FromBody] AnonymizeMyAccountCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));
}
