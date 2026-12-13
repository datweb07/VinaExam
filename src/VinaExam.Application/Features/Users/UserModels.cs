using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Users;

public sealed record UserDto(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role,
    bool IsActive,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset CreatedAt,
    bool TwoFactorEnabled = false);

public sealed record UserActiveSessionDto(
    Guid Id,
    string? CreatedByIp,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt);
