using System.ComponentModel.DataAnnotations;

namespace VinaExam.Application.Common.Options;

/// <summary>
/// Bounded in-memory caching configuration (<c>Caching</c> section).
/// Designed for a single API instance on Render (512 MB RAM); the thin <c>ICacheService</c>
/// abstraction allows swapping in Redis if horizontal scale-out is needed later (see ADR-027).
/// </summary>
public sealed class CacheOptions
{
    public const string SectionName = "Caching";

    public bool Enabled { get; set; } = true;

    /// <summary>Maximum number of cache entries retained in IMemoryCache (each entry has Size = 1).</summary>
    [Range(100, 1_000_000)]
    public long SizeLimit { get; set; } = 10_000;

    [Range(5, 3600)]
    public int TenantResolutionTtlSeconds { get; set; } = 60;

    [Range(5, 3600)]
    public int TenantLockStatusTtlSeconds { get; set; } = 30;

    [Range(5, 3600)]
    public int PublicTenantTtlSeconds { get; set; } = 300;

    [Range(5, 7200)]
    public int PublicPlansTtlSeconds { get; set; } = 900;

    [Range(5, 3600)]
    public int EntitlementsTtlSeconds { get; set; } = 60;

    [Range(5, 3600)]
    public int SubjectsTtlSeconds { get; set; } = 300;

    [Range(5, 3600)]
    public int FinancialSummaryTtlSeconds { get; set; } = 30;

    [Range(5, 7200)]
    public int ClosedExamStatsTtlSeconds { get; set; } = 300;

    [Range(5, 3600)]
    public int TenantVietQrTtlSeconds { get; set; } = 300;
}
