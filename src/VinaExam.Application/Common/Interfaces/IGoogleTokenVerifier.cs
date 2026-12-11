namespace VinaExam.Application.Common.Interfaces;

public sealed record GoogleIdentity(string Subject, string Email, string Name, bool EmailVerified, string Nonce);

public interface IGoogleTokenVerifier
{
    Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken);
}
