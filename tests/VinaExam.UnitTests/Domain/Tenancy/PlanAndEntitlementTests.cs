using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Domain.Tenancy;

public sealed class PlanAndEntitlementTests
{
    [Fact]
    public void Plan_HasFeature_IsCaseInsensitiveAndTrimsWhitespace()
    {
        var plan = Plan.Create(
            code: "pro",
            name: "Pro",
            planType: TenantPlanType.Standard,
            monthlyPriceVnd: 499_000m,
            yearlyPriceVnd: 4_790_000m,
            monthlyPriceUsd: 19m,
            yearlyPriceUsd: 182m,
            trialDays: 7,
            maxUsers: 500,
            maxStorageBytes: 10_737_418_240L,
            aiMonthlyRequests: 0,
            featuresCsv: "exam.core, lms.core, branding.whitelabel",
            isPopular: true,
            displayOrder: 2);

        plan.HasFeature("branding.whitelabel").Should().BeTrue();
        plan.HasFeature("  BRANDING.WHITELABEL ").Should().BeTrue();
        plan.HasFeature("ai.question_gen").Should().BeFalse();
        plan.HasFeature("").Should().BeFalse();
    }

    [Fact]
    public void Tenant_LockAndUnlock_TransitionsStatusAndClearsLockMetadata()
    {
        var tenant = Tenant.Create("Trial Center", "trial-center");
        var lockedAt = new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);

        tenant.Lock("TrialExpired", lockedAt);
        tenant.Status.Should().Be(TenantStatus.Locked);
        tenant.IsActive.Should().BeFalse();
        tenant.LockReason.Should().Be("TrialExpired");
        tenant.LockedAt.Should().Be(lockedAt);

        tenant.Unlock();
        tenant.Status.Should().Be(TenantStatus.Active);
        tenant.IsActive.Should().BeTrue();
        tenant.LockReason.Should().BeNull();
        tenant.LockedAt.Should().BeNull();
    }

    [Fact]
    public void Tenant_ExtendTrial_UnlocksLockedTenantAndResetsReminderMask()
    {
        var now = new DateTimeOffset(2026, 6, 10, 0, 0, 0, TimeSpan.Zero);
        var tenant = Tenant.Create("Trial Academy", "trial-academy");
        tenant.ApplyPlan(TenantPlanType.Trial, now.AddDays(-1), 50, 536_870_912L);
        tenant.MarkReminderBit(1, now.AddDays(-3));
        tenant.MarkReminderBit(2, now.AddDays(-2));
        tenant.Lock("TrialExpired", now.AddDays(-1));

        tenant.ExtendTrial(7, now);

        tenant.Status.Should().Be(TenantStatus.Active);
        tenant.LockReason.Should().BeNull();
        tenant.LockedAt.Should().BeNull();
        tenant.TrialEndsAt.Should().Be(now.AddDays(7));
        tenant.TrialRemindersSentMask.Should().Be(0);
    }

    [Fact]
    public void Tenant_ReminderBitmask_IsIdempotentAcrossBits()
    {
        var now = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var tenant = Tenant.Create("Bitmask Center", "bitmask-center");

        tenant.HasSentReminderBit(1).Should().BeFalse();
        tenant.MarkReminderBit(1, now);
        tenant.HasSentReminderBit(1).Should().BeTrue();
        tenant.HasSentReminderBit(2).Should().BeFalse();

        tenant.MarkReminderBit(2, now.AddDays(1));
        tenant.HasSentReminderBit(1).Should().BeTrue();
        tenant.HasSentReminderBit(2).Should().BeTrue();
        tenant.TrialRemindersSentMask.Should().Be(3);
    }

    [Fact]
    public void Tenant_SetPreventAutoPurge_TogglesFlag()
    {
        var tenant = Tenant.Create("Keep Data Center", "keep-data-center");
        tenant.PreventAutoPurge.Should().BeFalse();

        tenant.SetPreventAutoPurge(true);
        tenant.PreventAutoPurge.Should().BeTrue();

        tenant.SetPreventAutoPurge(false);
        tenant.PreventAutoPurge.Should().BeFalse();
    }

    [Fact]
    public void Tenant_SwitchToPlan_DowngradeFromMaxToFreeAndReUpgrade_PreservesDataAndUnlocksSafely()
    {
        var now = new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero);
        var freePlan = Plan.Create("free", "Free", TenantPlanType.Trial, 0m, 0m, 0m, 0m, 7, 50, 536_870_912L, 0, "exam.core,lms.core", false, 1, Plan.FreePlanId);
        var maxPlan = Plan.Create("max", "Max", TenantPlanType.Enterprise, 1_290_000m, 12_384_000m, 49m, 470m, 7, 5000, 107_374_182_400L, 500, "exam.core,lms.core,branding.whitelabel,ai.question_gen", false, 3, Plan.MaxPlanId);

        var tenant = Tenant.Create("Horizon Center", "horizon-center");
        tenant.UpdateBranding("Horizon Center", "https://cdn/logo.png", "#0f766e", "Asia/Ho_Chi_Minh", "vi", "hi@horizon.vn", "0909", "Horizon");
        tenant.AddStorageUsage(2_000_000_000L); // 2 GB already stored on Max plan

        // 1. Upgrade to Max (30 days)
        tenant.SwitchToPlan(maxPlan, durationDays: 30, now);
        tenant.PlanId.Should().Be(Plan.MaxPlanId);
        tenant.PlanType.Should().Be(TenantPlanType.Enterprise);
        tenant.PlanExpiresAt.Should().Be(now.AddDays(30));
        tenant.TrialEndsAt.Should().BeNull();
        tenant.MaxUsers.Should().Be(5000);

        // 2. Downgrade Max -> Free (7-day trial): existing branding & 2GB storage MUST remain intact (soft-cap)
        tenant.SwitchToPlan(freePlan, durationDays: 7, now.AddDays(5));
        tenant.PlanId.Should().Be(Plan.FreePlanId);
        tenant.PlanType.Should().Be(TenantPlanType.Trial);
        tenant.PlanExpiresAt.Should().BeNull();
        tenant.TrialEndsAt.Should().Be(now.AddDays(12));
        tenant.MaxUsers.Should().Be(50);
        tenant.MaxStorageBytes.Should().Be(536_870_912L);
        tenant.StorageUsedBytes.Should().Be(2_000_000_000L);
        tenant.LogoUrl.Should().Be("https://cdn/logo.png");
        tenant.AccentColor.Should().Be("#0f766e");

        // 3. Even if Locked later, re-upgrading to Max restores Active status & full quotas cleanly
        tenant.Lock("TrialExpired", now.AddDays(13));
        tenant.SwitchToPlan(maxPlan, durationDays: 365, now.AddDays(14));
        tenant.Status.Should().Be(TenantStatus.Active);
        tenant.LockReason.Should().BeNull();
        tenant.PlanId.Should().Be(Plan.MaxPlanId);
        tenant.PlanExpiresAt.Should().Be(now.AddDays(379));
        tenant.MaxUsers.Should().Be(5000);
        tenant.StorageUsedBytes.Should().Be(2_000_000_000L);
    }
}
