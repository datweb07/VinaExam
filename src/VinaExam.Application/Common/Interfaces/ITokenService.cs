using VinaExam.Domain.Users;

namespace VinaExam.Application.Common.Interfaces;

public sealed record AccessTokenResult(string Token, DateTimeOffset ExpiresAt);

public sealed record GeneratedRefreshToken(string RawToken, string TokenHash, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessTokenResult GenerateAccessToken(User user);

    GeneratedRefreshToken GenerateRefreshToken();

    string HashToken(string rawToken);
}
