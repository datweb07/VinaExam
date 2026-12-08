using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Options;
using VinaExam.Infrastructure.Caching;

namespace VinaExam.UnitTests.Infrastructure.Caching;

public sealed class MemoryCacheServiceTests
{
    [Fact]
    public async Task GetOrCreateAsync_UnderConcurrentStampede_ExecutesFactoryOnlyOnce()
    {
        using var metrics = new VinaExamMetrics();
        using var cache = new MemoryCacheService(Options.Create(new CacheOptions()), metrics);
        var factoryCalls = 0;

        var tasks = Enumerable.Range(0, 32).Select(_ =>
            cache.GetOrCreateAsync(
                CacheKeys.PublicPlans,
                async ct =>
                {
                    Interlocked.Increment(ref factoryCalls);
                    await Task.Delay(40, ct);
                    return "plans-snapshot";
                },
                TimeSpan.FromMinutes(5)));

        var results = await Task.WhenAll(tasks);

        factoryCalls.Should().Be(1);
        results.Should().AllBeEquivalentTo("plans-snapshot");
        metrics.TotalCacheMisses.Should().Be(1);
        metrics.TotalCacheHits.Should().Be(31);
    }

    [Fact]
    public async Task GetOrCreateAsync_WhenDisabled_AlwaysInvokesFactory()
    {
        using var metrics = new VinaExamMetrics();
        using var cache = new MemoryCacheService(Options.Create(new CacheOptions { Enabled = false }), metrics);
        var calls = 0;

        var first = await cache.GetOrCreateAsync("g:plans:active", _ => Task.FromResult(++calls), TimeSpan.FromMinutes(5));
        var second = await cache.GetOrCreateAsync("g:plans:active", _ => Task.FromResult(++calls), TimeSpan.FromMinutes(5));

        first.Should().Be(1);
        second.Should().Be(2);
    }

    [Fact]
    public async Task RemoveByPrefix_InvalidatesOnlyTargetTenant_WithoutAffectingOtherTenants()
    {
        using var metrics = new VinaExamMetrics();
        using var cache = new MemoryCacheService(Options.Create(new CacheOptions()), metrics);
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var examId = Guid.NewGuid();

        await cache.GetOrCreateAsync(CacheKeys.ClosedExamStatistics(tenantA, examId, 20), _ => Task.FromResult("A-stats"), TimeSpan.FromMinutes(5));
        await cache.GetOrCreateAsync(CacheKeys.ClosedExamQuestionAnalytics(tenantA, examId), _ => Task.FromResult("A-qa"), TimeSpan.FromMinutes(5));
        await cache.GetOrCreateAsync(CacheKeys.ClosedExamStatistics(tenantB, examId, 20), _ => Task.FromResult("B-stats"), TimeSpan.FromMinutes(5));

        cache.InvalidateClosedExamStats(tenantA, examId);

        cache.TryGetValue<string>(CacheKeys.ClosedExamStatistics(tenantA, examId, 20), out _).Should().BeFalse();
        cache.TryGetValue<string>(CacheKeys.ClosedExamQuestionAnalytics(tenantA, examId), out _).Should().BeFalse();
        cache.TryGetValue<string>(CacheKeys.ClosedExamStatistics(tenantB, examId, 20), out var bVal).Should().BeTrue();
        bVal.Should().Be("B-stats");
    }

    [Fact]
    public async Task GetOrCreateAsync_DoesNotCacheNullValues()
    {
        using var metrics = new VinaExamMetrics();
        using var cache = new MemoryCacheService(Options.Create(new CacheOptions()), metrics);
        var calls = 0;

        var first = await cache.GetOrCreateAsync<string?>(
            CacheKeys.TenantSlugResolution("missing-center"),
            _ =>
            {
                calls++;
                return Task.FromResult<string?>(null);
            },
            TimeSpan.FromMinutes(5));

        var second = await cache.GetOrCreateAsync<string?>(
            CacheKeys.TenantSlugResolution("missing-center"),
            _ =>
            {
                calls++;
                return Task.FromResult<string?>("now-created");
            },
            TimeSpan.FromMinutes(5));

        first.Should().BeNull();
        second.Should().Be("now-created");
        calls.Should().Be(2);
    }

    [Fact]
    public void CacheKeys_AllTenantKeys_IncludeTenantIdNamespacePrefix()
    {
        var tenantId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var examId = Guid.NewGuid();
        var expectedPrefix = $"t:{tenantId:N}:";

        string[] tenantKeys =
        [
            CacheKeys.TenantLockStatus(tenantId),
            CacheKeys.TenantEntitlements(tenantId),
            CacheKeys.TenantVietQr(tenantId),
            CacheKeys.TenantSubjects(tenantId),
            CacheKeys.TenantFinancialSummary(tenantId),
            CacheKeys.ClosedExamStatistics(tenantId, examId, 20),
            CacheKeys.ClosedExamQuestionAnalytics(tenantId, examId),
            CacheKeys.ClosedExamItemAnalysis(tenantId, examId),
        ];

        tenantKeys.Should().AllSatisfy(k => k.Should().StartWith(expectedPrefix));
    }
}
