using VinaExam.Domain.Common;

namespace VinaExam.Domain.Users;

/// <summary>
/// One-time password reset token. Only the SHA-256 hash is persisted so a database leak
/// cannot be used to hijack accounts.
/// </summary>
public sealed class PasswordResetToken : Entity, IOptionalTenantEntity
{
    private PasswordResetToken()
    {
    }

    public Guid? TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public bool IsActive(DateTimeOffset now) => UsedAt is null && ExpiresAt > now;

    public static PasswordResetToken Create(
        Guid userId,
        string tokenHash,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        if (expiresAt <= createdAt)
        {
            throw new DomainException("Password reset token expiry must be in the future.");
        }

        return new PasswordResetToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };
    }

    public void MarkUsed(DateTimeOffset usedAt)
    {
        if (UsedAt.HasValue)
        {
            return;
        }

        UsedAt = usedAt;
    }
}
