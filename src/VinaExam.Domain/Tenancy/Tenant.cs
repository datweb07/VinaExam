using System.Text.RegularExpressions;
using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

public enum TenantStatus
{
    Active = 1,
    Suspended = 2,
    Locked = 3,
}

public enum TenantPlanType
{
    Trial = 1,
    Standard = 2,
    Enterprise = 3,
}

/// <summary>
/// Represents an educational center or school renting the platform (multi-tenant root).
/// Global entity: does NOT implement <see cref="ITenantEntity"/>.
/// </summary>
public sealed partial class Tenant : Entity, IAuditableEntity, IAuditLogged
{
    /// <summary>Deterministic ID for the default tenant created by migration for existing data.</summary>
    public static readonly Guid DefaultTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>Well-known slug for the default tenant.</summary>
    public const string DefaultTenantSlug = "default";

    private Tenant()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string Slug { get; private set; } = string.Empty;

    public TenantStatus Status { get; private set; } = TenantStatus.Active;

    public TenantPlanType PlanType { get; private set; } = TenantPlanType.Standard;

    public Guid? PlanId { get; private set; }

    public DateTimeOffset? PlanExpiresAt { get; private set; }

    public DateTimeOffset? TrialEndsAt { get; private set; }

    public DateTimeOffset? TrialReminderSentAt { get; private set; }

    /// <summary>Bitmask of sent lifecycle reminders (1=3d trial, 2=1d trial, 4=expired, 8=pre-purge).</summary>
    public int TrialRemindersSentMask { get; private set; }

    public DateTimeOffset? LockedAt { get; private set; }

    public string? LockReason { get; private set; }

    public bool PreventAutoPurge { get; private set; }

    // Phase 5: Support Access Consent (opt-in by Center Admin; defaults to false) & Legal Hold / Offboarding.
    public bool AllowPlatformSupportAccess { get; private set; }

    public bool LegalHold { get; private set; }

    public string? LegalHoldReason { get; private set; }

    public string? LegalHoldApprovedBy { get; private set; }

    public DateTimeOffset? LegalHoldSetAt { get; private set; }

    public DateTimeOffset? DataExportedBeforePurgeAt { get; private set; }

    // Platform CRM metadata (internal to SuperAdmin operations; never shown to tenant users).
    public string? InternalTagsCsv { get; private set; }

    public string? CustomerSuccessOwner { get; private set; }

    public string? OrganizationType { get; private set; }

    public string? Province { get; private set; }

    public string? Website { get; private set; }

    public string? LogoUrl { get; private set; }

    public string? AccentColor { get; private set; }

    public string Timezone { get; private set; } = "Asia/Ho_Chi_Minh";

    public string DefaultLocale { get; private set; } = "vi";

    public string? ContactEmail { get; private set; }

    public string? ContactPhone { get; private set; }

    public string? FromName { get; private set; }

    // Self-registration settings (configured per tenant, expanded in Phase 17c).
    public bool AllowSelfRegistration { get; private set; }

    public bool AllowGoogleLogin { get; private set; } = true;

    public bool RequireApproval { get; private set; } = true;

    public string AllowedSelfRegRoles { get; private set; } = "Student";

    public string? AllowedEmailDomains { get; private set; }

    // Attendance policy (ADR-052): lock window in days after session end + parent absence notification.
    public int AttendanceEditWindowDays { get; private set; } = 7;

    public bool NotifyParentsOnAbsence { get; private set; } = true;

    // Simple plan limits.
    public int MaxUsers { get; private set; } = 500;

    public long MaxStorageBytes { get; private set; } = 1_073_741_824L; // 1 GB default

    public long StorageUsedBytes { get; private set; }

    // Per-tenant VietQR / SePay payment configuration (secret stored encrypted).
    public string? VietQrBankCode { get; private set; }

    public string? VietQrAccountNumber { get; private set; }

    public string? VietQrAccountName { get; private set; }

    public string? VietQrTemplate { get; private set; }

    [AuditMasked]
    public string? SePayApiKeyEncrypted { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsActive => Status == TenantStatus.Active;

    public static string NormalizeSlug(string slug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        var normalized = slug.Trim().ToLowerInvariant();
        if (!SlugRegex().IsMatch(normalized))
        {
            throw new DomainException("Tenant slug must be 2-64 characters of lowercase letters, digits, or hyphens.");
        }

        return normalized;
    }

    public static Tenant Create(
        string name,
        string slug,
        string? contactEmail = null,
        string? contactPhone = null,
        string timezone = "Asia/Ho_Chi_Minh",
        string defaultLocale = "vi",
        int maxUsers = 500,
        long maxStorageBytes = 1_073_741_824L,
        Guid? explicitId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (maxUsers <= 0)
        {
            throw new DomainException("MaxUsers must be greater than zero.");
        }

        if (maxStorageBytes <= 0)
        {
            throw new DomainException("MaxStorageBytes must be greater than zero.");
        }

        var tenant = new Tenant
        {
            Name = name.Trim(),
            Slug = NormalizeSlug(slug),
            Status = TenantStatus.Active,
            ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim(),
            ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim(),
            Timezone = string.IsNullOrWhiteSpace(timezone) ? "Asia/Ho_Chi_Minh" : timezone.Trim(),
            DefaultLocale = string.Equals(defaultLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi",
            MaxUsers = maxUsers,
            MaxStorageBytes = maxStorageBytes,
        };

        if (explicitId.HasValue && explicitId.Value != Guid.Empty)
        {
            tenant.Id = explicitId.Value;
        }

        return tenant;
    }

    public void UpdateBranding(
        string name,
        string? logoUrl,
        string? accentColor,
        string timezone,
        string defaultLocale,
        string? contactEmail,
        string? contactPhone,
        string? fromName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
        LogoUrl = string.IsNullOrWhiteSpace(logoUrl) ? null : logoUrl.Trim();
        AccentColor = string.IsNullOrWhiteSpace(accentColor) ? null : accentColor.Trim();
        Timezone = string.IsNullOrWhiteSpace(timezone) ? "Asia/Ho_Chi_Minh" : timezone.Trim();
        DefaultLocale = string.Equals(defaultLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";
        ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim();
        ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : contactPhone.Trim();
        FromName = string.IsNullOrWhiteSpace(fromName) ? null : fromName.Trim();
    }

    public void UpdatePaymentConfig(
        string? bankCode,
        string? accountNumber,
        string? accountName,
        string? qrTemplate,
        string? encryptedSePayApiKey)
    {
        VietQrBankCode = string.IsNullOrWhiteSpace(bankCode) ? null : bankCode.Trim().ToUpperInvariant();
        VietQrAccountNumber = string.IsNullOrWhiteSpace(accountNumber) ? null : accountNumber.Trim();
        VietQrAccountName = string.IsNullOrWhiteSpace(accountName) ? null : accountName.Trim();
        VietQrTemplate = string.IsNullOrWhiteSpace(qrTemplate) ? null : qrTemplate.Trim();
        if (encryptedSePayApiKey is not null)
        {
            SePayApiKeyEncrypted = string.IsNullOrWhiteSpace(encryptedSePayApiKey) ? null : encryptedSePayApiKey;
        }
    }

    public void UpdateRegistrationSettings(
        bool allowSelfRegistration,
        bool requireApproval,
        string allowedSelfRegRoles,
        string? allowedEmailDomains)
    {
        AllowSelfRegistration = allowSelfRegistration;
        RequireApproval = requireApproval;
        AllowedSelfRegRoles = string.IsNullOrWhiteSpace(allowedSelfRegRoles) ? "Student" : allowedSelfRegRoles.Trim();
        AllowedEmailDomains = string.IsNullOrWhiteSpace(allowedEmailDomains) ? null : allowedEmailDomains.Trim();
    }

    public void SetGoogleLoginEnabled(bool enabled) => AllowGoogleLogin = enabled;

    public void UpdateAttendancePolicy(int editWindowDays, bool notifyParentsOnAbsence)
    {
        if (editWindowDays is < 1 or > 90)
        {
            throw new DomainException("AttendanceEditWindowDays must be between 1 and 90.");
        }

        AttendanceEditWindowDays = editWindowDays;
        NotifyParentsOnAbsence = notifyParentsOnAbsence;
    }

    public void UpdateLimits(int maxUsers, long maxStorageBytes)
    {
        if (maxUsers <= 0)
        {
            throw new DomainException("MaxUsers must be greater than zero.");
        }

        if (maxStorageBytes <= 0)
        {
            throw new DomainException("MaxStorageBytes must be greater than zero.");
        }

        MaxUsers = maxUsers;
        MaxStorageBytes = maxStorageBytes;
    }

    public void ApplyPlan(
        TenantPlanType planType,
        DateTimeOffset? trialEndsAt,
        int maxUsers,
        long maxStorageBytes,
        DateTimeOffset? planExpiresAt = null)
    {
        UpdateLimits(maxUsers, maxStorageBytes);
        PlanType = planType;
        TrialEndsAt = planType == TenantPlanType.Trial ? trialEndsAt : null;
        if (planType == TenantPlanType.Trial)
        {
            PlanExpiresAt = null;
        }
        else
        {
            TrialReminderSentAt = null;
            if (planExpiresAt.HasValue)
            {
                PlanExpiresAt = planExpiresAt;
            }
        }
    }

    public void SetOrganizationMetadata(string? organizationType, string? province, string? website)
    {
        OrganizationType = string.IsNullOrWhiteSpace(organizationType) ? null : organizationType.Trim();
        Province = string.IsNullOrWhiteSpace(province) ? null : province.Trim();
        Website = string.IsNullOrWhiteSpace(website) ? null : website.Trim();
    }

    public void MarkTrialReminderSent(DateTimeOffset now) => TrialReminderSentAt = now;

    public bool HasSentReminderBit(int bit) => (TrialRemindersSentMask & bit) == bit;

    public void MarkReminderBit(int bit, DateTimeOffset now)
    {
        TrialRemindersSentMask |= bit;
        TrialReminderSentAt = now;
    }

    public void Lock(string reason, DateTimeOffset now)
    {
        Status = TenantStatus.Locked;
        LockedAt ??= now;
        LockReason = string.IsNullOrWhiteSpace(reason) ? "TrialExpired" : reason.Trim();
    }

    public void Unlock(DateTimeOffset? newPlanExpiresAt = null)
    {
        Status = TenantStatus.Active;
        LockedAt = null;
        LockReason = null;
        if (newPlanExpiresAt.HasValue)
        {
            PlanExpiresAt = newPlanExpiresAt;
        }
    }

    public void ExtendTrial(int additionalDays, DateTimeOffset now)
    {
        if (additionalDays <= 0)
        {
            throw new DomainException("Additional trial days must be greater than zero.");
        }

        var baseTime = TrialEndsAt.HasValue && TrialEndsAt.Value > now ? TrialEndsAt.Value : now;
        TrialEndsAt = baseTime.AddDays(additionalDays);
        PlanType = TenantPlanType.Trial;
        TrialRemindersSentMask = 0;
        if (Status == TenantStatus.Locked)
        {
            Unlock();
        }
    }

    public void AssignPaidPlan(
        Guid planId,
        TenantPlanType planType,
        DateTimeOffset expiresAt,
        int maxUsers,
        long maxStorageBytes)
    {
        PlanId = planId;
        PlanType = planType;
        PlanExpiresAt = expiresAt;
        TrialEndsAt = null;
        TrialRemindersSentMask = 0;
        UpdateLimits(maxUsers, maxStorageBytes);
        Unlock();
    }

    /// <summary>
    /// Safely switches this tenant to any catalog <see cref="Plan"/> (upgrade or downgrade).
    /// Non-destructive soft-cap model: existing users, files, branding, payment configs, and AI logs are preserved.
    /// Higher-tier features are paused until upgraded again; new creations are gated by the new plan quotas.
    /// </summary>
    public void SwitchToPlan(
        Plan targetPlan,
        int? durationDays,
        DateTimeOffset now,
        int? overrideMaxUsers = null,
        long? overrideMaxStorageBytes = null)
    {
        ArgumentNullException.ThrowIfNull(targetPlan);

        var effectiveMaxUsers = overrideMaxUsers ?? targetPlan.MaxUsers;
        var effectiveMaxStorage = overrideMaxStorageBytes ?? targetPlan.MaxStorageBytes;
        UpdateLimits(effectiveMaxUsers, effectiveMaxStorage);

        PlanId = targetPlan.Id;
        PlanType = targetPlan.PlanType;
        TrialRemindersSentMask = 0;
        TrialReminderSentAt = null;

        if (targetPlan.PlanType == TenantPlanType.Trial)
        {
            PlanExpiresAt = null;
            var days = durationDays ?? targetPlan.TrialDays;
            TrialEndsAt = days > 0 ? now.AddDays(days) : null;
        }
        else
        {
            TrialEndsAt = null;
            var days = durationDays is > 0 ? durationDays.Value : 30;
            PlanExpiresAt = now.AddDays(days);
        }

        // Automatically restore access if the tenant was Locked due to expiry (never silently unban Suspended).
        if (Status == TenantStatus.Locked)
        {
            Unlock();
        }
    }

    public void SetPreventAutoPurge(bool prevent) => PreventAutoPurge = prevent;

    public void SetAllowPlatformSupportAccess(bool allow) => AllowPlatformSupportAccess = allow;

    public void SetLegalHold(bool enabled, string? reason, string? approvedBy, DateTimeOffset now)
    {
        LegalHold = enabled;
        if (enabled)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(reason);
            LegalHoldReason = reason.Trim();
            LegalHoldApprovedBy = string.IsNullOrWhiteSpace(approvedBy) ? "superadmin" : approvedBy.Trim();
            LegalHoldSetAt = now;
            PreventAutoPurge = true;
        }
        else
        {
            LegalHoldReason = null;
            LegalHoldApprovedBy = null;
            LegalHoldSetAt = null;
        }
    }

    public void MarkDataExportedBeforePurge(DateTimeOffset exportedAt) => DataExportedBeforePurgeAt = exportedAt;

    public IReadOnlyList<string> GetInternalTags() =>
        string.IsNullOrWhiteSpace(InternalTagsCsv)
            ? []
            : InternalTagsCsv
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

    public void UpdateCrmMetadata(IEnumerable<string>? tags, string? customerSuccessOwner)
    {
        if (tags is not null)
        {
            var normalized = tags
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim().ToLowerInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(20)
                .ToList();

            InternalTagsCsv = normalized.Count == 0 ? null : string.Join(',', normalized);
        }

        CustomerSuccessOwner = string.IsNullOrWhiteSpace(customerSuccessOwner)
            ? null
            : customerSuccessOwner.Trim();
    }

    public void AddInternalTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return;
        }

        var current = GetInternalTags().ToList();
        var clean = tag.Trim().ToLowerInvariant();
        if (!current.Contains(clean, StringComparer.OrdinalIgnoreCase))
        {
            current.Add(clean);
            InternalTagsCsv = string.Join(',', current.Take(20));
        }
    }

    /// <summary>Overwrites the counter with the real total of stored files.</summary>
    public void SetStorageUsage(long totalBytes) => StorageUsedBytes = Math.Max(0L, totalBytes);

    public void AddStorageUsage(long deltaBytes)
    {
        StorageUsedBytes = Math.Max(0L, StorageUsedBytes + deltaBytes);
    }

    public void Suspend() => Status = TenantStatus.Suspended;

    public void Activate() => Status = TenantStatus.Active;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,62}[a-z0-9]$", RegexOptions.Compiled)]
    private static partial Regex SlugRegex();
}
