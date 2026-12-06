using System.Security.Cryptography;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Domain.Onboarding;

/// <summary>
/// One-time email invitation to join a specific tenant with a pre-assigned role (and optional class).
/// Only the SHA-256 hash of the opaque token is stored in the database.
/// </summary>
public sealed class TenantInvitation : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private TenantInvitation()
    {
    }

    public Guid TenantId { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string NormalizedEmail { get; private set; } = string.Empty;

    public string? FullName { get; private set; }

    public UserRole Role { get; private set; }

    public Guid? ClassGroupId { get; private set; }

    [AuditMasked]
    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? AcceptedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public Guid? InvitedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsActive(DateTimeOffset now) =>
        AcceptedAt is null && RevokedAt is null && ExpiresAt > now;

    public static TenantInvitation Create(
        string email,
        string? fullName,
        UserRole role,
        string tokenHash,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        Guid? invitedByUserId,
        Guid? classGroupId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        if (role == UserRole.SuperAdmin)
        {
            throw new DomainException("SuperAdmin cannot be invited into a tenant.");
        }

        if (expiresAt <= now)
        {
            throw new DomainException("Invitation expiration must be in the future.");
        }

        var trimmedEmail = email.Trim();
        return new TenantInvitation
        {
            Email = trimmedEmail,
            NormalizedEmail = User.NormalizeEmail(trimmedEmail),
            FullName = string.IsNullOrWhiteSpace(fullName) ? null : fullName.Trim(),
            Role = role,
            ClassGroupId = classGroupId,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt,
            InvitedByUserId = invitedByUserId,
        };
    }

    public void MarkAccepted(DateTimeOffset now)
    {
        if (AcceptedAt.HasValue)
        {
            throw new DomainException("This invitation has already been accepted.");
        }

        if (RevokedAt.HasValue)
        {
            throw new DomainException("This invitation has been revoked.");
        }

        if (ExpiresAt <= now)
        {
            throw new DomainException("This invitation has expired.");
        }

        AcceptedAt = now;
    }

    public void Revoke(DateTimeOffset now)
    {
        if (AcceptedAt.HasValue)
        {
            throw new DomainException("Cannot revoke an invitation that has already been accepted.");
        }

        RevokedAt ??= now;
    }
}

/// <summary>
/// Shareable class join code created by a teacher/admin with optional expiry, max-uses cap, and revocation.
/// </summary>
public sealed class ClassJoinCode : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private ClassJoinCode()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public DateTimeOffset? ExpiresAt { get; private set; }

    public int? MaxUses { get; private set; }

    public int UsedCount { get; private set; }

    public bool IsRevoked { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool CanUse(DateTimeOffset now) =>
        !IsRevoked
        && (!ExpiresAt.HasValue || ExpiresAt.Value > now)
        && (!MaxUses.HasValue || UsedCount < MaxUses.Value);

    public static string GenerateCode(int length = 8)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(chars);
    }

    public static ClassJoinCode Create(
        Guid classGroupId,
        DateTimeOffset now,
        DateTimeOffset? expiresAt = null,
        int? maxUses = null,
        string? explicitCode = null)
    {
        if (expiresAt.HasValue && expiresAt.Value <= now)
        {
            throw new DomainException("Join code expiration must be in the future.");
        }

        if (maxUses.HasValue && maxUses.Value <= 0)
        {
            throw new DomainException("MaxUses must be greater than zero.");
        }

        var code = string.IsNullOrWhiteSpace(explicitCode)
            ? GenerateCode()
            : explicitCode.Trim().ToUpperInvariant();

        return new ClassJoinCode
        {
            ClassGroupId = classGroupId,
            Code = code,
            ExpiresAt = expiresAt,
            MaxUses = maxUses,
            UsedCount = 0,
            IsRevoked = false,
        };
    }

    public void Redeem(DateTimeOffset now)
    {
        if (!CanUse(now))
        {
            throw new DomainException("This class join code is invalid, expired, revoked, or has reached its usage limit.");
        }

        UsedCount++;
    }

    public void Revoke() => IsRevoked = true;
}

/// <summary>
/// One-time link code issued by a center so a parent can link their account to their child's student profile.
/// </summary>
public sealed class ParentLinkCode : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private ParentLinkCode()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid StudentId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public Guid? UsedByParentId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsActive(DateTimeOffset now) => UsedAt is null && ExpiresAt > now;

    public static ParentLinkCode Create(
        Guid studentId,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        string? explicitCode = null)
    {
        if (expiresAt <= now)
        {
            throw new DomainException("Parent link code expiration must be in the future.");
        }

        var code = string.IsNullOrWhiteSpace(explicitCode)
            ? ClassJoinCode.GenerateCode(8)
            : explicitCode.Trim().ToUpperInvariant();

        return new ParentLinkCode
        {
            StudentId = studentId,
            Code = code,
            ExpiresAt = expiresAt,
        };
    }

    public void MarkUsed(Guid parentId, DateTimeOffset now)
    {
        if (!IsActive(now))
        {
            throw new DomainException("This parent link code is invalid, expired, or has already been used.");
        }

        UsedAt = now;
        UsedByParentId = parentId;
    }
}
