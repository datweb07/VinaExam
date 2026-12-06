using VinaExam.Domain.Common;

namespace VinaExam.Domain.Users;

/// <summary>
/// Application user. Passwords are stored as PBKDF2 hashes produced by ASP.NET Core's PasswordHasher;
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
    public string PasswordHash { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public bool IsActive { get; private set; } = true;

    public DateTimeOffset? LastLoginAt { get; private set; }

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockoutEndAt { get; private set; }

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
            IsActive = true,
        };
    }

    public void SetPasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
    }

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
}
