using VinaExam.Domain.Common;

namespace VinaExam.Domain.Users;

/// <summary>
/// Application user. Optional passwords are stored as PBKDF2 hashes produced by ASP.NET Core's PasswordHasher;
/// raw passwords never enter the domain model.
/// </summary>
public sealed class User : Entity, IOptionalTenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    public const int MaxFailedLoginAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private User()
    {
    }

    public Guid? TenantId { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string NormalizedEmail { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    public string? AvatarUrl { get; private set; }

    [AuditMasked]
    public string? PasswordHash { get; private set; }

    public UserRole Role { get; private set; }

    public AccountStatus Status { get; private set; } = AccountStatus.Active;

    public string? RejectionReason { get; private set; }

    public bool IsActive { get; private set; } = true;

    public uint Version { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockoutEndAt { get; private set; }

    public bool TwoFactorEnabled { get; private set; }

    [AuditMasked]
    public string? TwoFactorSecretEncrypted { get; private set; }

    [AuditMasked]
    public string? TwoFactorRecoveryCodesHashJson { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static string NormalizeEmail(string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        return email.Trim().ToUpperInvariant();
    }

    public static User Create(string email, string fullName, UserRole role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);

        var trimmedEmail = email.Trim();
        return new User
        {
            Email = trimmedEmail,
            NormalizedEmail = NormalizeEmail(trimmedEmail),
            FullName = fullName.Trim(),
            Role = role,
            Status = AccountStatus.Active,
            IsActive = true,
        };
    }

    public static User CreateSelfRegistered(string email, string fullName, UserRole role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        if (role is UserRole.Admin or UserRole.SuperAdmin)
        {
            throw new DomainException("Self-registration is never permitted for Admin or SuperAdmin roles.");
        }

        var trimmedEmail = email.Trim();
        return new User
        {
            Email = trimmedEmail,
            NormalizedEmail = NormalizeEmail(trimmedEmail),
            FullName = fullName.Trim(),
            Role = role,
            Status = AccountStatus.PendingEmailVerification,
            IsActive = false,
        };
    }

    public AccountStatus VerifyEmail(bool requireApproval)
    {
        if (Status != AccountStatus.PendingEmailVerification)
        {
            throw new DomainException($"Cannot verify email when account status is '{Status}'.");
        }

        Status = requireApproval ? AccountStatus.PendingApproval : AccountStatus.Active;
        IsActive = Status == AccountStatus.Active;
        return Status;
    }

    public void Approve()
    {
        if (Status != AccountStatus.PendingApproval)
        {
            throw new DomainException($"Only accounts in PendingApproval status can be approved (current: '{Status}').");
        }

        Status = AccountStatus.Active;
        IsActive = true;
        RejectionReason = null;
    }

    public void Reject(string reason)
    {
        if (Status != AccountStatus.PendingApproval)
        {
            throw new DomainException($"Only accounts in PendingApproval status can be rejected (current: '{Status}').");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Status = AccountStatus.Rejected;
        IsActive = false;
        RejectionReason = reason.Trim();
    }

    public void Suspend(string? reason = null)
    {
        Status = AccountStatus.Suspended;
        IsActive = false;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            RejectionReason = reason.Trim();
        }
    }

    public void Unsuspend()
    {
        Status = AccountStatus.Active;
        IsActive = true;
        FailedLoginCount = 0;
        LockoutEndAt = null;
        RejectionReason = null;
    }

    public void SetPasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
    }

    public void SetRole(UserRole role) => Role = role;

    public bool IsLockedOut(DateTimeOffset now) =>
        LockoutEndAt.HasValue && LockoutEndAt.Value > now;

    public void RecordSuccessfulLogin(DateTimeOffset now)
    {
        LastLoginAt = now;
        FailedLoginCount = 0;
        LockoutEndAt = null;
    }

    public void RecordFailedLogin(DateTimeOffset now)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedLoginAttempts)
        {
            LockoutEndAt = now.Add(LockoutDuration);
            FailedLoginCount = 0;
        }
    }

    public void UpdateProfile(string fullName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        FullName = fullName.Trim();
    }

    public void SetAvatarUrl(string? avatarUrl)
    {
        AvatarUrl = string.IsNullOrWhiteSpace(avatarUrl) ? null : avatarUrl.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate()
    {
        IsActive = true;
        FailedLoginCount = 0;
        LockoutEndAt = null;
    }

    public void SetPendingTwoFactorSecret(string encryptedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(encryptedSecret);
        TwoFactorSecretEncrypted = encryptedSecret;
    }

    public void EnableTwoFactor(string recoveryCodesHashJson)
    {
        if (string.IsNullOrWhiteSpace(TwoFactorSecretEncrypted))
        {
            throw new DomainException("Two-factor secret must be initialized before enabling 2FA.");
        }

        TwoFactorEnabled = true;
        TwoFactorRecoveryCodesHashJson = recoveryCodesHashJson;
    }

    public void UpdateRecoveryCodesHashJson(string recoveryCodesHashJson) =>
        TwoFactorRecoveryCodesHashJson = recoveryCodesHashJson;

    public void DisableTwoFactor()
    {
        TwoFactorEnabled = false;
        TwoFactorSecretEncrypted = null;
        TwoFactorRecoveryCodesHashJson = null;
    }

    /// <summary>
    /// Irreversibly anonymizes personal identifiable information while preserving referential
    /// integrity for immutable financial ledger entries and exam attempt analytics.
    /// </summary>
    public void AnonymizeForPrivacy(DateTimeOffset now)
    {
        var anonymizedEmail = $"deleted-{Id:N}@anonymized.vinaexam.local";
        Email = anonymizedEmail;
        NormalizedEmail = NormalizeEmail(anonymizedEmail);
        FullName = "Deleted User";
        AvatarUrl = null;
        IsActive = false;
        Status = AccountStatus.Suspended;
        IsDeleted = true;
        DeletedAt = now;
        RejectionReason = "Account anonymized at user request.";
        DisableTwoFactor();
    }
}
