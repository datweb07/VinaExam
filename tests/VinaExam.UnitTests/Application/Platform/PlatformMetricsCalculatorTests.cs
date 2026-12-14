using VinaExam.Application.Features.Platform;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.Platform;

public sealed class PlatformMetricsCalculatorTests
{
    [Fact]
    public void MonthlyRecurringVnd_NormalizesYearlyCycleByTwelve()
    {
        PlatformMetricsCalculator.ComputeMonthlyRecurringVnd(499_000m, 4_790_000m, isYearlyCycle: false)
            .Should().Be(499_000m);

        PlatformMetricsCalculator.ComputeMonthlyRecurringVnd(499_000m, 4_790_000m, isYearlyCycle: true)
            .Should().Be(399_167m);
    }

    [Fact]
    public void ArpaAndPercentage_HandleZeroDenominatorsGracefully()
    {
        PlatformMetricsCalculator.ComputeArpaVnd(1_000_000m, 0).Should().Be(0m);
        PlatformMetricsCalculator.ComputeArpaVnd(1_000_000m, 4).Should().Be(250_000m);

        PlatformMetricsCalculator.ComputePercentage(5, 0).Should().Be(0d);
        PlatformMetricsCalculator.ComputePercentage(3, 8).Should().Be(37.5d);
    }

    [Fact]
    public void TenantHealthScore_ComputesTransparentExplainableTiers()
    {
        var healthy = PlatformMetricsCalculator.ComputeTenantHealthScore(
            TenantStatus.Active,
            totalUsers: 20,
            activeUsers30d: 12,
            exams30d: 4,
            attempts30d: 25,
            hasPendingOverdueInvoice: false);
        healthy.Score.Should().Be(100);
        healthy.Tier.Should().Be("Healthy");
        healthy.Factors.Should().HaveCount(4);

        var watch = PlatformMetricsCalculator.ComputeTenantHealthScore(
            TenantStatus.Active,
            totalUsers: 20,
            activeUsers30d: 3,
            exams30d: 1,
            attempts30d: 2,
            hasPendingOverdueInvoice: true);
        watch.Score.Should().Be(54);
        watch.Tier.Should().Be("Watch");

        var atRisk = PlatformMetricsCalculator.ComputeTenantHealthScore(
            TenantStatus.Locked,
            totalUsers: 10,
            activeUsers30d: 0,
            exams30d: 0,
            attempts30d: 0,
            hasPendingOverdueInvoice: true);
        atRisk.Score.Should().Be(5);
        atRisk.Tier.Should().Be("AtRisk");
    }

    [Fact]
    public void TenantCrmMetadata_NormalizesAndDeduplicatesTags()
    {
        var tenant = Tenant.Create("Zenith Center", "zenith");
        tenant.UpdateCrmMetadata(["VIP", " ielts ", "vip", ""], "cs@vinaexam.vn");
        tenant.GetInternalTags().Should().Equal("vip", "ielts");
        tenant.CustomerSuccessOwner.Should().Be("cs@vinaexam.vn");

        tenant.AddInternalTag("At-Risk");
        tenant.AddInternalTag("vip");
        tenant.GetInternalTags().Should().Equal("vip", "ielts", "at-risk");
    }
}
