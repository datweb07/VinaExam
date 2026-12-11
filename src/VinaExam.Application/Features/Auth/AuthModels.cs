using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

public sealed record AuthUserDto(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role,
    string? AvatarUrl = null,
    Guid? TenantId = null,
    string? TenantSlug = null,
    bool HasPassword = true);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    AuthUserDto User);
