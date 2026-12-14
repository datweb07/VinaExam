using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

public enum EntitlementOverrideType
{
    FeatureEnable = 1,
    FeatureDisable = 2,
    MaxUsers = 3,
    MaxStorageBytes = 4,
    AiMonthlyRequests = 5,
}

/// <summary>
/// Per-tenant entitlement override (temporary feature flag or quota boost) managed by SuperAdmin.
/// Global entity: audited and evaluated by <c>EntitlementService</c>.
/// </summary>
public sealed class TenantEntitlementOverride : Entity
{
    private TenantEntitlementOverride()
    {
    }

    public Guid TenantId { get; private set; }

    public EntitlementOverrideType OverrideType { get; private set; }

    public string? FeatureKey { get; private set; }

    public long? NumericValue { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public DateTimeOffset? ExpiresAt { get; private set; }

    public bool IsActive { get; private set; } = true;

    public Guid? CreatedByUserId { get; private set; }

    public string CreatedByEmail { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsEffectiveAt(DateTimeOffset now) =>
        IsActive && (!ExpiresAt.HasValue || ExpiresAt.Value > now);

    public static TenantEntitlementOverride Create(
        Guid tenantId,
        EntitlementOverrideType overrideType,
        string? featureKey,
        long? numericValue,
        string reason,
        DateTimeOffset? expiresAt,
        Guid? createdByUserId,
        string createdByEmail,
        DateTimeOffset now)
    {
        if (tenantId == Guid.Empty)
        {
            throw new DomainException("TenantId is required.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (overrideType is EntitlementOverrideType.FeatureEnable or EntitlementOverrideType.FeatureDisable)
        {
            if (string.IsNullOrWhiteSpace(featureKey) || !FeatureCatalog.IsValidKey(featureKey))
            {
                throw new DomainException($"Unknown or invalid feature key '{featureKey}'.");
            }
        }
        else
        {
            if (!numericValue.HasValue || numericValue.Value <= 0)
            {
                throw new DomainException("Quota override requires a positive numeric value.");
            }
        }

        return new TenantEntitlementOverride
        {
            TenantId = tenantId,
            OverrideType = overrideType,
            FeatureKey = string.IsNullOrWhiteSpace(featureKey) ? null : featureKey.Trim().ToLowerInvariant(),
            NumericValue = numericValue,
            Reason = reason.Trim(),
            ExpiresAt = expiresAt,
            IsActive = true,
            CreatedByUserId = createdByUserId,
            CreatedByEmail = string.IsNullOrWhiteSpace(createdByEmail) ? "superadmin" : createdByEmail.Trim(),
            CreatedAt = now,
        };
    }

    public void Revoke(DateTimeOffset now)
    {
        IsActive = false;
        RevokedAt = now;
    }
}
