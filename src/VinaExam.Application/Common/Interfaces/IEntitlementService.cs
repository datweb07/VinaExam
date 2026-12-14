using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Common.Interfaces;

public sealed record ActiveEntitlementOverrideDto(
    Guid Id,
    EntitlementOverrideType OverrideType,
    string? FeatureKey,
    long? NumericValue,
    string Reason,
    DateTimeOffset? ExpiresAt);

public sealed record TenantEntitlementSnapshot(
    Guid TenantId,
    string TenantSlug,
    string TenantName,
    TenantStatus TenantStatus,
    string? LockReason,
    DateTimeOffset? LockedAt,
    string PlanCode,
    string PlanName,
    TenantPlanType PlanType,
    DateTimeOffset? TrialEndsAt,
    DateTimeOffset? PlanExpiresAt,
    int? DaysRemaining,
    int MaxUsers,
    long MaxStorageBytes,
    int AiMonthlyRequests,
    IReadOnlyCollection<string> Features,
    IReadOnlyList<ActiveEntitlementOverrideDto>? ActiveOverrides = null);

/// <summary>
/// Backend source of truth for subscription plan entitlements and quotas.
/// Frontend UI mirrors these flags; backend policies/handlers enforce them authoritatively.
/// </summary>
public interface IEntitlementService
{
    Task<TenantEntitlementSnapshot> GetCurrentEntitlementsAsync(CancellationToken cancellationToken = default);

    Task<bool> HasFeatureAsync(string featureKey, CancellationToken cancellationToken = default);

    Task EnsureFeatureAsync(string featureKey, CancellationToken cancellationToken = default);

    Task<int> GetLimitAsync(string limitKey, CancellationToken cancellationToken = default);
}
