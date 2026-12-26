using VinaExam.Domain.Users;

namespace VinaExam.Application.Common.Interfaces;

/// <summary>Represents the caller of the current request (HTTP user or background worker).</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    Guid? TenantId { get; }

    string? TenantSlug { get; }

    string? Email { get; }

    /// <summary>
    /// Role used for data access. A staff member allowed by a permission set acts as Admin for that one request.
    /// </summary>
    UserRole? Role { get; }

    /// <summary>True when the caller is not a center administrator but acts through a permission set.</summary>
    bool IsDelegatedStaff => false;

    /// <summary>Branches a delegated staff member is limited to; null means no limit.</summary>
    IReadOnlyList<Guid>? BranchScope => null;

    bool IsAuthenticated { get; }

    string? IpAddress { get; }

    string? UserAgent { get; }

    string? TraceId { get; }
}
