using System.Globalization;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.PublicAssistant;
using VinaExam.Domain.Common;

namespace VinaExam.Api.Controllers.V1;

/// <summary>
/// Anonymous public landing-page AI assistant endpoint, isolated from tenant context and
/// protected by IP-based rate limiting, per-IP daily quota, global daily cost ceiling, and Origin check.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/public/assistant")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.PublicChatPolicyName)]
public sealed class PublicAssistantController(
    ISender sender,
    IPublicChatQuotaTracker quotaTracker) : ControllerBase
{
    [HttpPost("chat")]
    [AllowAnonymous]
    [ProducesResponseType<PublicAssistantChatResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PublicAssistantChatResultDto>> Chat(
        [FromBody] PublicAssistantChatCommand command,
        CancellationToken cancellationToken)
    {
        var corsSettings = HttpContext.RequestServices.GetRequiredService<IOptions<CorsSettings>>().Value;
        var rl = HttpContext.RequestServices.GetRequiredService<IOptions<RateLimitSettings>>().Value;

        // Basic browser Origin check: when an Origin header is present, require it to match configured CORS origins or same host.
        var origin = Request.Headers.Origin.FirstOrDefault()?.Trim();
        if (!string.IsNullOrWhiteSpace(origin) && !IsAllowedOrigin(origin, corsSettings))
        {
            throw new ForbiddenException("Origin is not allowed for public assistant chat.", ErrorCodes.AuthForbidden);
        }

        if (rl.Enabled)
        {
            var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            if (!quotaTracker.TryConsumePerIpDaily(remoteIp, rl.PublicChatDailyLimitPerIp, out var retryAfterSeconds))
            {
                Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);
                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many requests.",
                    Detail = "Daily message limit reached for this IP address. Please try again tomorrow or contact us via Zalo.",
                    Instance = Request.Path,
                };
                problem.Extensions["errorCode"] = ErrorCodes.RateLimitExceeded;
                problem.Extensions["policy"] = RateLimitSettings.PublicChatPolicyName;
                problem.Extensions["retryAfterSeconds"] = retryAfterSeconds;
                problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
                return new ObjectResult(problem)
                {
                    StatusCode = StatusCodes.Status429TooManyRequests,
                    ContentTypes = { "application/problem+json" },
                };
            }
        }

        var result = await sender.Send(command, cancellationToken);
        return Ok(result);
    }

    private bool IsAllowedOrigin(string origin, CorsSettings corsSettings)
    {
        var allowed = corsSettings.AllowedOrigins;
        if (allowed.Any(a => string.Equals(a.TrimEnd('/'), origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        // Also allow exact same-origin requests (scheme + host[:port]).
        if (Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
        {
            var currentHost = Request.Host;
            if (string.Equals(originUri.Host, currentHost.Host, StringComparison.OrdinalIgnoreCase)
                && (!currentHost.Port.HasValue || originUri.Port == currentHost.Port.Value))
            {
                return true;
            }
        }

        return false;
    }
}
