using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.Platform;

public sealed class PlatformPhase3Tests
{
    [Fact]
    public void FeatureCatalog_ValidatesKnownAndUnknownKeys()
    {
        FeatureCatalog.IsValidKey("exam.core").Should().BeTrue();
        FeatureCatalog.IsValidKey("ai.question_gen").Should().BeTrue();
        FeatureCatalog.IsValidKey("unknown.feature").Should().BeFalse();

        var unknown = FeatureCatalog.FindUnknownKeys(["exam.core", "bogus.key", "AI.STUDY_PLAN", "bad"]);
        unknown.Should().Equal("bogus.key", "bad");

        FeatureCatalog.NormalizeCsv(["Exam.Core", "exam.core", " lms.core "]).Should().Be("exam.core,lms.core");
    }

    [Fact]
    public void PlatformCoupon_CalculatesPercentAndFixedDiscountsWithGuards()
    {
        var now = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
        var pctCoupon = PlatformCoupon.Create(
            "YEAR20",
            "20% off annual Pro/Max",
            PlatformDiscountType.Percent,
            discountValue: 20m,
            maxDiscountVnd: 500_000m,
            applicablePlanCodesCsv: "pro,max",
            applicableBillingCycle: PlatformBillingCycle.Yearly,
            validFrom: now.AddDays(-1),
            validUntil: now.AddDays(30),
            maxRedemptions: 100,
            maxRedemptionsPerTenant: 1);

        // 20% of 4,790,000 = 958,000 -> capped at 500,000
        pctCoupon.CalculateDiscountVnd(4_790_000m, "pro", PlatformBillingCycle.Yearly, tenantRedemptions: 0, now)
            .Should().Be(500_000m);

        // Wrong cycle -> throws
        var actWrongCycle = () => pctCoupon.CalculateDiscountVnd(499_000m, "pro", PlatformBillingCycle.Monthly, 0, now);
        actWrongCycle.Should().Throw<VinaExam.Domain.Common.DomainException>();

        // Exceeds per-tenant cap -> throws
        var actCap = () => pctCoupon.CalculateDiscountVnd(4_790_000m, "pro", PlatformBillingCycle.Yearly, tenantRedemptions: 1, now);
        actCap.Should().Throw<VinaExam.Domain.Common.DomainException>();
    }

    [Fact]
    public void PlatformWebhookEvent_MasksBankAccountNumbers()
    {
        PlatformWebhookEvent.MaskAccount("0123456789012").Should().Be("****9012");
        PlatformWebhookEvent.MaskAccount("1234").Should().Be("****");
        PlatformWebhookEvent.MaskAccount(null).Should().BeNull();
    }

    [Fact]
    public void TenantEntitlementOverride_EnforcesFeatureCatalogAndPositiveQuota()
    {
        var now = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
        var tenantId = Guid.NewGuid();

        var ov = TenantEntitlementOverride.Create(
            tenantId,
            EntitlementOverrideType.FeatureEnable,
            "ai.question_gen",
            null,
            "Pilot program",
            now.AddDays(14),
            Guid.NewGuid(),
            "superadmin@vinaexam.vn",
            now);

        ov.IsEffectiveAt(now.AddDays(7)).Should().BeTrue();
        ov.IsEffectiveAt(now.AddDays(15)).Should().BeFalse();

        var badKey = () => TenantEntitlementOverride.Create(
            tenantId,
            EntitlementOverrideType.FeatureEnable,
            "not.in.catalog",
            null,
            "Invalid",
            null,
            null,
            "superadmin",
            now);
        badKey.Should().Throw<VinaExam.Domain.Common.DomainException>();
    }
}
