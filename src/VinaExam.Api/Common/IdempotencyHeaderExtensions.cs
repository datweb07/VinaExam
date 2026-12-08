namespace VinaExam.Api.Common;

/// <summary>
/// Extracts standard <c>Idempotency-Key</c> (or <c>X-Idempotency-Key</c>) HTTP request headers
/// as a fallback when clients do not supply an idempotency key inside the JSON payload.
/// </summary>
internal static class IdempotencyHeaderExtensions
{
    public static string? ResolveIdempotencyKey(this HttpRequest request, string? bodyKey)
    {
        if (!string.IsNullOrWhiteSpace(bodyKey))
        {
            return bodyKey.Trim();
        }

        if (request.Headers.TryGetValue("Idempotency-Key", out var standardKey)
            && !string.IsNullOrWhiteSpace(standardKey.ToString()))
        {
            return standardKey.ToString().Trim();
        }

        if (request.Headers.TryGetValue("X-Idempotency-Key", out var legacyKey)
            && !string.IsNullOrWhiteSpace(legacyKey.ToString()))
        {
            return legacyKey.ToString().Trim();
        }

        return null;
    }
}
