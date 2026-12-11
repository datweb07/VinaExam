using System.Text;
using System.Text.Json;
using VinaExam.Application.Common.Interfaces;

namespace VinaExam.IntegrationTests.Infrastructure;

internal sealed class FakeGoogleTokenVerifier : IGoogleTokenVerifier
{
    public static string Token(GoogleIdentity identity) =>
        "fake-google." + Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(identity));

    public Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken)
    {
        if (!idToken.StartsWith("fake-google.", StringComparison.Ordinal))
            return Task.FromException<GoogleIdentity>(new UnauthorizedAccessException("Unrecognized fake token."));
        try
        {
            var bytes = Convert.FromBase64String(idToken["fake-google.".Length..]);
            return Task.FromResult(JsonSerializer.Deserialize<GoogleIdentity>(Encoding.UTF8.GetString(bytes))
                ?? throw new UnauthorizedAccessException("Invalid fake token."));
        }
        catch (FormatException ex)
        {
            return Task.FromException<GoogleIdentity>(new UnauthorizedAccessException("Invalid fake token.", ex));
        }
    }
}
