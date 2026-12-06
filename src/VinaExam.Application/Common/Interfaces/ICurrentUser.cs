using VinaExam.Domain.Users;

namespace VinaExam.Application.Common.Interfaces;

/// <summary>Represents the caller of the current request (HTTP user or background worker).</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    Guid? TenantId { get; }

    string? TenantSlug { get; }

    string? Email { get; }

    UserRole? Role { get; }

    bool IsAuthenticated { get; }

    string? IpAddress { get; }

    string? UserAgent { get; }

    string? TraceId { get; }
}
