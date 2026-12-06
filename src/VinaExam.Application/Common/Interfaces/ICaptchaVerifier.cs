namespace VinaExam.Application.Common.Interfaces;

/// <summary>Optional CAPTCHA verification abstraction (Turnstile/reCAPTCHA in prod, Fake in dev/tests).</summary>
public interface ICaptchaVerifier
{
    Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default);
}
