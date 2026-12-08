using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Auth;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Authentication &amp; session management (JWT access token + rotating refresh token).</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/auth")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class AuthController(ISender sender) : ControllerBase
{
    /// <summary>Authenticates a user with email/password and returns a JWT + refresh token pair.</summary>
    /// <response code="200">Authentication succeeded.</response>
    /// <response code="400">Validation error.</response>
    /// <response code="401">Invalid credentials, locked account, or inactive user.</response>
    /// <response code="429">Too many login attempts from this IP.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicyName)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> Login(
        [FromBody] LoginCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    /// <summary>Exchanges a valid refresh token for a new access + refresh token pair (rotation).</summary>
    /// <remarks>
    /// Presenting a previously rotated/revoked refresh token triggers reuse detection and revokes
    /// the entire token family immediately.
    /// </remarks>
    /// <response code="200">New token pair issued.</response>
    /// <response code="401">Token invalid, expired, or reuse detected.</response>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicyName)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(
        [FromBody] RefreshTokenCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    /// <summary>Revokes the refresh token family (idempotent).</summary>
    /// <response code="204">Logged out.</response>
    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicyName)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(
        [FromBody] LogoutCommand command,
        CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    /// <summary>Changes the authenticated user's password and revokes all active refresh tokens.</summary>
    /// <response code="204">Password updated.</response>
    /// <response code="401">Not authenticated.</response>
    /// <response code="422">Current password is incorrect.</response>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordCommand command,
        CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    /// <summary>Returns the currently authenticated user's profile.</summary>
    /// <response code="200">Current user info.</response>
    /// <response code="401">Not authenticated.</response>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<AuthUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthUserDto>> Me(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetCurrentUserQuery(), cancellationToken));

    /// <summary>Updates the authenticated user's profile name.</summary>
    [HttpPut("me")]
    [Authorize]
    [ProducesResponseType<AuthUserDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthUserDto>> UpdateProfile(
        [FromBody] UpdateProfileCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    /// <summary>Uploads a profile avatar image for the authenticated user.</summary>
    [HttpPost("me/avatar")]
    [Authorize]
    [EnableRateLimiting(RateLimitSettings.UploadPolicyName)]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [ProducesResponseType<AuthUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthUserDto>> UploadAvatar(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "Avatar file is required." });
        }

        await using var stream = file.OpenReadStream();
        return Ok(await sender.Send(
            new UploadAvatarCommand(stream, file.FileName, file.ContentType),
            cancellationToken));
    }

    /// <summary>Initiates a password reset flow and enqueues a reset email via the transactional outbox.</summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicyName)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordCommand command,
        CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    /// <summary>Resets a user's password using a valid one-time reset token and revokes active sessions.</summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.AuthPolicyName)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordCommand command,
        CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }
}
