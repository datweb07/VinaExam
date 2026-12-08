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
            tenant.MaxUsers,
            tenant.MaxStorageBytes,
            plan?.AiMonthlyRequests ?? 0,
            features);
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
