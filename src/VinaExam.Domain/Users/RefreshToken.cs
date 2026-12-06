using VinaExam.Domain.Common;

namespace VinaExam.Domain.Users;

/// <summary>
/// Persisted refresh token supporting rotation and reuse detection.
/// Only the SHA-256 hash of the opaque token is stored; raw tokens are returned to the client once.
/// </summary>
public sealed class RefreshToken : Entity, IOptionalTenantEntity
{
    private RefreshToken()
    {
    }

    public Guid? TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public User User { get; private set; } = null!;

    public string TokenHash { get; private set; } = string.Empty;

    /// <summary>
    /// Identifies a rotation chain. If a revoked token is presented again, every active token
    /// in the same family is revoked immediately.
    /// </summary>
    public Guid FamilyId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public string? CreatedByIp { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokedByIp { get; private set; }

    public string? RevokedReason { get; private set; }

    public string? ReplacedByTokenHash { get; private set; }

    public bool IsRevoked => RevokedAt.HasValue;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    public bool IsActive(DateTimeOffset now) => !IsRevoked && !IsExpired(now);

    public static RefreshToken Create(
        Guid userId,
        string tokenHash,
        Guid familyId,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        string? createdByIp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        if (expiresAt <= createdAt)
        {
            throw new DomainException("Refresh token expiration must be after creation time.");
        }

        return new RefreshToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            FamilyId = familyId,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
            CreatedByIp = createdByIp,
        };
    }

    public void Revoke(DateTimeOffset now, string? ipAddress, string reason, string? replacedByTokenHash = null)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAt = now;
        RevokedByIp = ipAddress;
        RevokedReason = reason;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
