using VinaExam.Application.Features.Platform;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.Platform;

public sealed class PlatformPhase1FeaturesTests
{
    [Fact]
    public void CsvHelper_EscapesFormulasAndQuotesSafely()
    {
        PlatformCsvHelper.Escape("=CMD|' /C calc'!A0").Should().Be("'=CMD|' /C calc'!A0");
        PlatformCsvHelper.Escape("+1+2").Should().Be("'+1+2");
        PlatformCsvHelper.Escape("-100").Should().Be("'-100");
        PlatformCsvHelper.Escape("@SUM(A1:A2)").Should().Be("'@SUM(A1:A2)");
        PlatformCsvHelper.Escape("Center, \"A\"").Should().Be("\"Center, \"\"A\"\"\"");
        PlatformCsvHelper.Escape("Normal Name").Should().Be("Normal Name");
    }

    [Fact]
    public void TenantApplyPlan_SetsPlanExpiresAtForPaidPlans_AndClearsForTrial()
    {
        var tenant = Tenant.Create("Alpha Center", "alpha");
        var expiry = new DateTimeOffset(2027, 6, 1, 0, 0, 0, TimeSpan.Zero);

        tenant.ApplyPlan(TenantPlanType.Standard, trialEndsAt: null, maxUsers: 300, maxStorageBytes: 2_000_000_000L, planExpiresAt: expiry);
        tenant.PlanType.Should().Be(TenantPlanType.Standard);
        tenant.PlanExpiresAt.Should().Be(expiry);
        tenant.TrialEndsAt.Should().BeNull();

        var trialEnd = new DateTimeOffset(2027, 1, 15, 0, 0, 0, TimeSpan.Zero);
        tenant.ApplyPlan(TenantPlanType.Trial, trialEndsAt: trialEnd, maxUsers: 50, maxStorageBytes: 500_000_000L);
        tenant.PlanType.Should().Be(TenantPlanType.Trial);
        tenant.TrialEndsAt.Should().Be(trialEnd);
        tenant.PlanExpiresAt.Should().BeNull();
    }

    [Fact]
    public void PlatformInvoice_MarkManualPaid_RecordsBankRefAndIdempotencyKey()
    {
        var plan = Plan.Create("pro", "Pro", TenantPlanType.Standard, 499_000m, 4_790_000m, 19m, 182m, 7, 500, 10_737_418_240L, 0, "exam.core", true, 2);
        var now = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
        var invoice = PlatformSubscriptionInvoice.Create(
            Guid.NewGuid(),
            "SUB261214ABCD",
            plan,
            PlatformBillingCycle.Monthly,
            499_000m,
            "https://img.vietqr.io/test.png",
            "VCB",
            "1234567890",
            "VINAEXAM",
            now.AddHours(48),
            requestedByUserId: null);

        var changed = invoice.MarkManualPaid(
            Guid.NewGuid(),
            "Bank statement matched",
            now,
            bankTransactionRef: "FT26348123456",
            idempotencyKey: "PLAT-MANUAL-key1");

        changed.Should().BeTrue();
        invoice.Status.Should().Be(PlatformInvoiceStatus.Paid);
        invoice.ExternalTransactionId.Should().Be("FT26348123456");
        invoice.IdempotencyKey.Should().Be("PLAT-MANUAL-key1");
        invoice.Notes.Should().Be("Bank statement matched");

        // Second call is idempotent (no-op).
        invoice.MarkManualPaid(Guid.NewGuid(), "Duplicate", now.AddMinutes(1)).Should().BeFalse();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(30, true)]
    [InlineData(90, true)]
    [InlineData(91, false)]
    public void ExtendTrialValidator_EnforcesRange1To90Days(int days, bool expectedValid)
    {
        var validator = new ExtendTenantTrialCommandValidator();
        var result = validator.Validate(new ExtendTenantTrialCommand(Guid.NewGuid(), days, "Customer requested extension"));
        result.IsValid.Should().Be(expectedValid);
    }
}
