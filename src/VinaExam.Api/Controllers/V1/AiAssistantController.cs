using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Ai;

namespace VinaExam.Api.Controllers.V1;

/// <summary>
/// Max-plan AI Assistant endpoints backed by the env-configurable real <c>IAiProvider</c> wrapper
/// (OpenRouter, Groq, Gemini, OpenAI, or any OpenAI-compatible API) with monthly per-tenant quota enforcement.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/ai")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class AiAssistantController(ISender sender) : ControllerBase
{
    [HttpGet("quota")]
    [Authorize]
    [ProducesResponseType<AiQuotaStatusDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AiQuotaStatusDto>> GetQuota(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAiQuotaStatusQuery(), cancellationToken));

    [HttpPost("generate-questions")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [EnableRateLimiting(RateLimitSettings.AiPolicyName)]
    [ProducesResponseType<GenerateQuestionsResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<GenerateQuestionsResultDto>> GenerateQuestions(
        [FromBody] GenerateQuestionsWithAiCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpPost("assist-grading")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    [EnableRateLimiting(RateLimitSettings.AiPolicyName)]
    [ProducesResponseType<EssayGradingAssistResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<EssayGradingAssistResultDto>> AssistGrading(
        [FromBody] AssistEssayGradingCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    [HttpPost("study-plan")]
    [Authorize]
    [EnableRateLimiting(RateLimitSettings.AiPolicyName)]
    [ProducesResponseType<StudyPlanResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<StudyPlanResultDto>> GenerateStudyPlan(
        [FromBody] GenerateStudyPlanCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));
}
