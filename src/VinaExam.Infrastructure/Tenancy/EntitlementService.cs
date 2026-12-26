using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Tenancy;

internal sealed class EntitlementService(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache,
    IOptions<CacheOptions> cacheOptions,
    TimeProvider timeProvider) : IEntitlementService
{
    public async Task<TenantEntitlementSnapshot> GetCurrentEntitlementsAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        return await cache.GetOrCreateAsync(
            CacheKeys.TenantEntitlements(tenantId),
            ct => LoadEntitlementsAsync(tenantId, ct),
            TimeSpan.FromSeconds(cacheOptions.Value.EntitlementsTtlSeconds),
            cancellationToken);
    }

    private async Task<TenantEntitlementSnapshot> LoadEntitlementsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        Plan? plan = null;
        if (tenant.PlanId.HasValue)
        {
            plan = await dbContext.Plans
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == tenant.PlanId.Value, cancellationToken);
        }

        plan ??= await dbContext.Plans
            .AsNoTracking()
            .Where(p => p.PlanType == tenant.PlanType && p.IsActive)
            .OrderBy(p => p.DisplayOrder)
            .FirstOrDefaultAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var expiry = tenant.PlanType == TenantPlanType.Trial ? tenant.TrialEndsAt : tenant.PlanExpiresAt;
        int? daysRemaining = expiry.HasValue
            ? Math.Max(0, (int)Math.Ceiling((expiry.Value - now).TotalDays))
            : null;

        var features = plan is not null
            ? plan.GetFeatureSet()
            : new HashSet<string>(["exam.core", "lms.core", "billing.core"], StringComparer.OrdinalIgnoreCase);

        if (tenant.PlanType is TenantPlanType.Standard or TenantPlanType.Enterprise)
        {
            features.Add("grading.rubrics");
            features.Add("lms.lesson_plans");
            features.Add("lms.teaching_assistants");
            features.Add("analytics.clo_mapping");
        }

        var rollouts = FeatureRollout.Parse(await dbContext.PlatformSettings
            .AsNoTracking()
            .Where(s => s.Key == PlatformSettingKeys.FeatureRollouts)
            .Select(s => s.Value)
            .SingleOrDefaultAsync(cancellationToken));
        features.UnionWith(rollouts.Where(r => r.Value.Includes(r.Key, tenant.Id)).Select(r => r.Key));

        var effectiveMaxUsers = tenant.MaxUsers;
        var effectiveMaxStorage = tenant.MaxStorageBytes;
        var effectiveAiLimit = plan?.AiMonthlyRequests ?? 0;

        var activeOverrides = await dbContext.TenantEntitlementOverrides
            .AsNoTracking()
            .Where(o => o.TenantId == tenant.Id && o.IsActive && (o.ExpiresAt == null || o.ExpiresAt > now))
            .OrderBy(o => o.CreatedAt)
            .ToListAsync(cancellationToken);

        foreach (var ov in activeOverrides)
        {
            switch (ov.OverrideType)
            {
                case EntitlementOverrideType.FeatureEnable when !string.IsNullOrWhiteSpace(ov.FeatureKey):
                    features.Add(ov.FeatureKey);
                    break;
                case EntitlementOverrideType.FeatureDisable when !string.IsNullOrWhiteSpace(ov.FeatureKey):
                    features.Remove(ov.FeatureKey);
                    break;
                case EntitlementOverrideType.MaxUsers when ov.NumericValue is > 0:
                    effectiveMaxUsers = (int)Math.Min(int.MaxValue, ov.NumericValue.Value);
                    break;
                case EntitlementOverrideType.MaxStorageBytes when ov.NumericValue is > 0:
                    effectiveMaxStorage = ov.NumericValue.Value;
                    break;
                case EntitlementOverrideType.AiMonthlyRequests when ov.NumericValue is > 0:
                    effectiveAiLimit = (int)Math.Min(int.MaxValue, ov.NumericValue.Value);
                    break;
            }
        }

        // Switching a feature off beats the plan, the rollout and any override for a single center.
        features.ExceptWith(rollouts.Where(r => r.Value.IsOff).Select(r => r.Key));

        var overrideDtos = activeOverrides
            .Select(o => new ActiveEntitlementOverrideDto(
                o.Id,
                o.OverrideType,
                o.FeatureKey,
                o.NumericValue,
                o.Reason,
                o.ExpiresAt))
            .ToList();

        return new TenantEntitlementSnapshot(
            tenant.Id,
            tenant.Slug,
            tenant.Name,
            tenant.Status,
            tenant.LockReason,
            tenant.LockedAt,
            plan?.Code ?? (tenant.PlanType == TenantPlanType.Trial ? "free" : tenant.PlanType == TenantPlanType.Enterprise ? "max" : "pro"),
            plan?.Name ?? tenant.PlanType.ToString(),
            tenant.PlanType,
            tenant.TrialEndsAt,
            tenant.PlanExpiresAt,
            daysRemaining,
            effectiveMaxUsers,
            effectiveMaxStorage,
            effectiveAiLimit,
            features,
            overrideDtos);
    }

    public async Task<bool> HasFeatureAsync(string featureKey, CancellationToken cancellationToken = default)
    {
        var snapshot = await GetCurrentEntitlementsAsync(cancellationToken);
        return snapshot.Features.Contains(featureKey, StringComparer.OrdinalIgnoreCase);
    }

    public async Task EnsureFeatureAsync(string featureKey, CancellationToken cancellationToken = default)
    {
        var snapshot = await GetCurrentEntitlementsAsync(cancellationToken);
        if (!snapshot.Features.Contains(featureKey, StringComparer.OrdinalIgnoreCase))
        {
            throw new ForbiddenException(
                $"Feature '{featureKey}' requires upgrading your organization plan (current: {snapshot.PlanName}).");
        }
    }

    public async Task<int> GetLimitAsync(string limitKey, CancellationToken cancellationToken = default)
    {
        var snapshot = await GetCurrentEntitlementsAsync(cancellationToken);
        return limitKey.Trim().ToLowerInvariant() switch
        {
            "max-users" => snapshot.MaxUsers,
            "ai.monthly-requests" => snapshot.AiMonthlyRequests,
            _ => 0,
        };
    }
}
