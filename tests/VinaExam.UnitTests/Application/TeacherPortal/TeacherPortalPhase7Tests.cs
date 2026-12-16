using System.Reflection;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Common;
using VinaExam.Api.Controllers.V1;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Features.TeacherPortal;

namespace VinaExam.UnitTests.Application.TeacherPortal;

public sealed class TeacherPortalPhase7Tests
{
    [Fact]
    public void TeacherAnalytics_CacheKey_IsolatesByTenantUserClassAndPlanTier()
    {
        var tenantA = Guid.NewGuid();
        var teacher1 = Guid.NewGuid();
        var class1 = Guid.NewGuid();

        var freeKey = CacheKeys.TeacherAnalytics(tenantA, teacher1, class1, hasProAnalytics: false);
        var proKey = CacheKeys.TeacherAnalytics(tenantA, teacher1, class1, hasProAnalytics: true);
        var allClassesKey = CacheKeys.TeacherAnalytics(tenantA, teacher1, null, hasProAnalytics: true);

        freeKey.Should().StartWith($"t:{tenantA:N}:teacher-analytics:");
        freeKey.Should().NotBe(proKey);
        proKey.Should().NotBe(allClassesKey);
    }

    [Fact]
    public void ClassComparisonAnalyticsDto_ContainsZeroStudentPiiFields()
    {
        var props = typeof(ClassComparisonAnalyticsDto).GetProperties().Select(p => p.Name).ToList();
        props.Should().NotContain(n => n.Contains("StudentName", StringComparison.OrdinalIgnoreCase));
        props.Should().NotContain(n => n.Contains("Email", StringComparison.OrdinalIgnoreCase));
        props.Should().NotContain(n => n.Contains("Phone", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ExportTeachingAnalyticsCsv_UsesHeavyExportRateLimitPolicy()
    {
        var method = typeof(TeacherPortalController).GetMethod(nameof(TeacherPortalController.ExportTeachingAnalyticsCsv));
        method.Should().NotBeNull();
        var rl = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
        rl.Should().NotBeNull();
        rl!.PolicyName.Should().Be(RateLimitSettings.HeavyExportPolicyName);
    }
}
