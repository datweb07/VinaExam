using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

/// <summary>Well-known non-secret platform runtime configuration keys (secrets remain strictly in environment / secret store).</summary>
public static class PlatformSettingKeys
{
    public const string DefaultTrialDays = "signup.default_trial_days";
    public const string DataRetentionDays = "retention.days_after_lock";
    public const string PrePurgeWarningDays = "retention.pre_purge_warning_days";
    public const string SignupAutoApprove = "signup.auto_approve";
    public const string SignupBlockedEmailDomains = "signup.blocked_email_domains";
    public const string DefaultMaxUsers = "tenant.default_max_users";
    public const string DefaultMaxStorageMb = "tenant.default_max_storage_mb";
    public const string LegalEntityName = "legal.entity_name";
    public const string LegalEntityTaxCode = "legal.tax_code";
    public const string LegalEntityAddress = "legal.address";
    public const string LegalSupportEmail = "legal.support_email";
    public const string AlertRecipientEmails = "alerts.recipient_emails";
    public const string AiModelPricingJson = "ai.model_pricing_json";
    public const string GoogleLoginEnabled = "auth.google_login_enabled";
    public const string PublicChatEnabled = "public_chat.enabled";
    public const string PublicChatDailyLimit = "public_chat.daily_request_limit";

    /// <summary>Written only by the feature rollout screen, so it is not among the freely editable keys.</summary>
    public const string FeatureRollouts = "features.rollouts";

    public static readonly HashSet<string> AllowedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        DefaultTrialDays,
        DataRetentionDays,
        PrePurgeWarningDays,
        SignupAutoApprove,
        SignupBlockedEmailDomains,
        DefaultMaxUsers,
        DefaultMaxStorageMb,
        LegalEntityName,
        LegalEntityTaxCode,
        LegalEntityAddress,
        LegalSupportEmail,
        AlertRecipientEmails,
        AiModelPricingJson,
        GoogleLoginEnabled,
        PublicChatEnabled,
        PublicChatDailyLimit,
    };
}

/// <summary>Global non-secret platform setting persisted in database, overriding env defaults at runtime.</summary>
public sealed class PlatformSetting : Entity
{
    private PlatformSetting()
    {
    }

    public string Key { get; private set; } = string.Empty;

    public string Value { get; private set; } = string.Empty;

    public string ValueType { get; private set; } = "string";

    public DateTimeOffset UpdatedAt { get; private set; }

    public string UpdatedByEmail { get; private set; } = string.Empty;

    public static PlatformSetting Create(string key, string value, string valueType, string updatedByEmail, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return new PlatformSetting
        {
            Key = key.Trim().ToLowerInvariant(),
            Value = value?.Trim() ?? string.Empty,
            ValueType = string.IsNullOrWhiteSpace(valueType) ? "string" : valueType.Trim(),
            UpdatedByEmail = string.IsNullOrWhiteSpace(updatedByEmail) ? "superadmin" : updatedByEmail.Trim(),
            UpdatedAt = now,
        };
    }

    public void UpdateValue(string value, string updatedByEmail, DateTimeOffset now)
    {
        Value = value?.Trim() ?? string.Empty;
        UpdatedByEmail = string.IsNullOrWhiteSpace(updatedByEmail) ? "superadmin" : updatedByEmail.Trim();
        UpdatedAt = now;
    }
}

public enum PlatformAnnouncementSeverity
{
    Info = 1,
    Warning = 2,
    Critical = 3,
}

public enum PlatformAnnouncementTargetScope
{
    All = 1,
    Plan = 2,
    Status = 3,
    Tag = 4,
}

/// <summary>Platform-wide announcement broadcast to Center Admins (in-app banner + optional email).</summary>
public sealed class PlatformAnnouncement : Entity
{
    private PlatformAnnouncement()
    {
    }

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public PlatformAnnouncementSeverity Severity { get; private set; } = PlatformAnnouncementSeverity.Info;

    public PlatformAnnouncementTargetScope TargetScope { get; private set; } = PlatformAnnouncementTargetScope.All;

    public string? TargetValue { get; private set; }

    public bool SendEmail { get; private set; }

    public bool IsDismissible { get; private set; } = true;

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public bool IsActive { get; private set; } = true;

    public int RecipientsNotifiedCount { get; private set; }

    public string CreatedByEmail { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static PlatformAnnouncement Create(
        string title,
        string body,
        PlatformAnnouncementSeverity severity,
        PlatformAnnouncementTargetScope targetScope,
        string? targetValue,
        bool sendEmail,
        bool isDismissible,
        DateTimeOffset startsAt,
        DateTimeOffset? expiresAt,
        int recipientsNotifiedCount,
        string createdByEmail,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);

        return new PlatformAnnouncement
        {
            Title = title.Trim(),
            Body = body.Trim(),
            Severity = severity,
            TargetScope = targetScope,
            TargetValue = string.IsNullOrWhiteSpace(targetValue) ? null : targetValue.Trim(),
            SendEmail = sendEmail,
            IsDismissible = isDismissible,
            StartsAt = startsAt,
            ExpiresAt = expiresAt,
            IsActive = true,
            RecipientsNotifiedCount = recipientsNotifiedCount,
            CreatedByEmail = string.IsNullOrWhiteSpace(createdByEmail) ? "superadmin" : createdByEmail.Trim(),
            CreatedAt = now,
        };
    }

    public void SetActive(bool active) => IsActive = active;
}

public enum MaintenanceScope
{
    Global = 1,
    Tenant = 2,
}

/// <summary>
/// Platform or per-tenant maintenance window. During maintenance, SuperAdmin remains allowed and
/// in-progress exam submissions/autosaves/heartbeats are exempt so active exams are never disrupted (ADR-038).
/// </summary>
public sealed class PlatformMaintenanceWindow : Entity
{
    private PlatformMaintenanceWindow()
    {
    }

    public MaintenanceScope Scope { get; private set; } = MaintenanceScope.Global;

    public Guid? TenantId { get; private set; }

    public string Message { get; private set; } = string.Empty;

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset? EstimatedEndsAt { get; private set; }

    public bool IsActive { get; private set; } = true;

    public string CreatedByEmail { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public static PlatformMaintenanceWindow Start(
        MaintenanceScope scope,
        Guid? tenantId,
        string message,
        DateTimeOffset? estimatedEndsAt,
        string createdByEmail,
        DateTimeOffset now)
    {
        if (scope == MaintenanceScope.Tenant && (!tenantId.HasValue || tenantId.Value == Guid.Empty))
        {
            throw new DomainException("TenantId is required for tenant-scoped maintenance.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return new PlatformMaintenanceWindow
        {
            Scope = scope,
            TenantId = scope == MaintenanceScope.Global ? null : tenantId,
            Message = message.Trim(),
            StartsAt = now,
            EstimatedEndsAt = estimatedEndsAt,
            IsActive = true,
            CreatedByEmail = string.IsNullOrWhiteSpace(createdByEmail) ? "superadmin" : createdByEmail.Trim(),
            CreatedAt = now,
        };
    }

    public void End(DateTimeOffset now)
    {
        IsActive = false;
        EndedAt = now;
    }
}
