using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Infrastructure.Auth;

/// <summary>
/// Development/Test CAPTCHA verifier. Accepts any token (including empty) except the sentinel
/// value <c>fail-captcha</c> so integration tests can verify CAPTCHA rejection deterministically.
/// </summary>
internal sealed class FakeCaptchaVerifier : ICaptchaVerifier
{
    public Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default)
    {
        var isRejected = string.Equals(token?.Trim(), "fail-captcha", StringComparison.OrdinalIgnoreCase);
        return Task.FromResult(!isRejected);
    }
}
