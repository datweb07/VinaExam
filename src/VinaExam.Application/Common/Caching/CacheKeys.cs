using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Application.Common.Caching;

/// <summary>
/// Centralized cache key factory and invalidation helpers.
/// Tenant-scoped keys ALWAYS start with <c>t:{tenantId:N}:</c> to guarantee strict tenant isolation.
/// Global keys start with <c>g:</c> and are reserved strictly for non-tenant catalog/lookup data.
/// </summary>
public static class CacheKeys
{
    public const string PublicPlans = "g:plans:active";

    public const string PlatformMaintenance = "g:platform:maintenance";

    public const string PlatformSettings = "g:platform:settings";

    public static string PlatformDashboard(int rangeDays) =>
        $"g:platform:dashboard:{rangeDays}";

    public static string TenantSlugResolution(string slug) =>
        $"g:tenant-slug:{NormalizeSlug(slug)}";

    public static string TenantPublicBranding(string slug) =>
        $"g:tenant-public:{NormalizeSlug(slug)}";

    public static string TenantPrefix(Guid tenantId) =>
        $"t:{tenantId:N}:";

    public static string TenantLockStatus(Guid tenantId) =>
        $"t:{tenantId:N}:lock-status";

    public static string TenantEntitlements(Guid tenantId) =>
        $"t:{tenantId:N}:entitlements";

    public static string TenantVietQr(Guid tenantId) =>
        $"t:{tenantId:N}:vietqr";

    public static string TenantSubjects(Guid tenantId) =>
        $"t:{tenantId:N}:subjects";

    public static string TenantFinancialSummary(Guid tenantId) =>
        $"t:{tenantId:N}:financial-summary";

    public static string TeacherDashboard(Guid tenantId, Guid userId) =>
        $"t:{tenantId:N}:teacher-dashboard:{userId:N}";

    public static string TeacherAnalytics(Guid tenantId, Guid userId, Guid? classGroupId, bool hasProAnalytics) =>
        $"t:{tenantId:N}:teacher-analytics:{userId:N}:{(classGroupId.HasValue ? classGroupId.Value.ToString("N") : "all")}:{(hasProAnalytics ? "pro" : "free")}";

    public static string ClosedExamStatsPrefix(Guid tenantId, Guid examId) =>
        $"t:{tenantId:N}:exam-stats:{examId:N}:";

    public static string ClosedExamStatistics(Guid tenantId, Guid examId, int topLeaderboard) =>
        $"t:{tenantId:N}:exam-stats:{examId:N}:summary:{topLeaderboard}";

    public static string ClosedExamQuestionAnalytics(Guid tenantId, Guid examId) =>
        $"t:{tenantId:N}:exam-stats:{examId:N}:questions";

    public static string ClosedExamItemAnalysis(Guid tenantId, Guid examId) =>
        $"t:{tenantId:N}:exam-stats:{examId:N}:items";

    /// <summary>
    /// Invalidates every cached metadata entry tied to a tenant (lock status, entitlements,
    /// VietQR config, and optional slug-based resolution/branding lookups).
    /// </summary>
    public static void InvalidateTenantMetadata(this ICacheService cache, Guid tenantId, string? slug = null)
    {
        ArgumentNullException.ThrowIfNull(cache);

        cache.Remove(TenantLockStatus(tenantId));
        cache.Remove(TenantEntitlements(tenantId));
        cache.Remove(TenantVietQr(tenantId));

        if (!string.IsNullOrWhiteSpace(slug))
        {
            cache.Remove(TenantSlugResolution(slug));
            cache.Remove(TenantPublicBranding(slug));
        }
    }

    public static void InvalidateTenantSubjects(this ICacheService cache, Guid tenantId)
    {
        ArgumentNullException.ThrowIfNull(cache);
        cache.Remove(TenantSubjects(tenantId));
    }

    public static void InvalidateTenantFinancialSummary(this ICacheService cache, Guid tenantId)
    {
        ArgumentNullException.ThrowIfNull(cache);
        cache.Remove(TenantFinancialSummary(tenantId));
    }

    public static void InvalidateClosedExamStats(this ICacheService cache, Guid tenantId, Guid examId)
    {
        ArgumentNullException.ThrowIfNull(cache);
        cache.RemoveByPrefix(ClosedExamStatsPrefix(tenantId, examId));
    }

    private static string NormalizeSlug(string slug) =>
        slug.Trim().ToLowerInvariant();
}
