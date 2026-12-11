using Google.Apis.Auth;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;

namespace VinaExam.Infrastructure.Auth;

internal sealed class GoogleTokenVerifier(IOptions<GoogleOptions> options) : IGoogleTokenVerifier
{
    public async Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken)
    {
        var clientId = options.Value.ClientId;
        if (!options.Value.IsConfigured || string.IsNullOrWhiteSpace(clientId))
        {
            throw new InvalidOperationException("Google sign-in is not configured.");
        }

        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = [clientId] });
            return new GoogleIdentity(
                payload.Subject,
                payload.Email,
                payload.Name ?? string.Empty,
                payload.EmailVerified,
                payload.Nonce ?? string.Empty);
        }
        catch (InvalidJwtException ex)
        {
            throw new UnauthorizedAccessException("Google ID token is invalid.", ex);
        }
    }
}
