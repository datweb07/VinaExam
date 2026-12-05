using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

public sealed record AuthUserDto(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    AuthUserDto User);
