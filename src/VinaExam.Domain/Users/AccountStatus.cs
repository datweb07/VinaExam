using VinaExam.Domain.Common;

namespace VinaExam.Domain.Users;

public enum AccountStatus
{
    PendingEmailVerification = 1,
    PendingApproval = 2,
    Active = 3,
    Rejected = 4,
    Suspended = 5,
}

/// <summary>Audit trail of every account status transition (verification, approval, rejection, suspension).</summary>
public sealed class AccountStatusHistory : Entity, ITenantEntity
{
    private AccountStatusHistory()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public AccountStatus FromStatus { get; private set; }

    public AccountStatus ToStatus { get; private set; }

    public string? Reason { get; private set; }

    public Guid? ChangedByUserId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static AccountStatusHistory Create(
        Guid userId,
        AccountStatus fromStatus,
        AccountStatus toStatus,
        string? reason,
        Guid? changedByUserId,
        DateTimeOffset occurredAt) =>
        new()
        {
            UserId = userId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            ChangedByUserId = changedByUserId,
            OccurredAt = occurredAt,
        };
}

/// <summary>One-time SHA-256 email verification token for self-registered users.</summary>
public sealed class EmailVerificationToken : Entity, ITenantEntity
{
    private EmailVerificationToken()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public bool IsActive(DateTimeOffset now) => UsedAt is null && ExpiresAt > now;

    public static EmailVerificationToken Create(
        Guid userId,
        string tokenHash,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        if (expiresAt <= createdAt)
        {
            throw new DomainException("Verification token expiration must be in the future.");
        }

        return new EmailVerificationToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };
    }

    public void MarkUsed(DateTimeOffset usedAt)
    {
        UsedAt ??= usedAt;
    }
}
