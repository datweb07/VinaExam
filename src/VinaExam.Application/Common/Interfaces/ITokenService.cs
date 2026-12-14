using VinaExam.Domain.Users;

namespace VinaExam.Application.Common.Interfaces;

public sealed record AccessTokenResult(string Token, DateTimeOffset ExpiresAt);

public sealed record GeneratedRefreshToken(string RawToken, string TokenHash, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessTokenResult GenerateAccessToken(User user, string? tenantSlug = null);

    AccessTokenResult GenerateSupportAccessToken(
        User targetAdmin,
        string tenantSlug,
        Guid sessionId,
        Guid impersonatorUserId,
        string impersonatorEmail,
        DateTimeOffset expiresAt,
        bool isReadOnly = true);

    GeneratedRefreshToken GenerateRefreshToken();

    string HashToken(string rawToken);
}
