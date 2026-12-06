using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Domain.Tenancy;

public sealed class PlatformSubscriptionInvoiceTests
{
    private static Plan CreateProPlan() =>
        Plan.Create(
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
            featuresCsv: "exam.core,lms.core,branding.whitelabel",
            isPopular: true,
            displayOrder: 2,
            explicitId: Plan.ProPlanId);

    [Theory]
    [InlineData("TT GOI PRO SUB2026ABCD1234 CAM ON", "SUB2026ABCD1234")]
    [InlineData("sub2026deadbeef", "SUB2026DEADBEEF")]
    [InlineData("VEX2026DEMO01 hoc phi", null)]
    [InlineData("", null)]
    public void PlatformSubscriptionCodeParser_ExtractsOnlySubCodes(string content, string? expected)
    {
        PlatformSubscriptionCodeParser.Extract(content).Should().Be(expected);
    }

    [Fact]
    public void RecordPayment_HandlesPartialThenFullPayment()
    {
        var now = new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);
        var invoice = PlatformSubscriptionInvoice.Create(
            Guid.NewGuid(),
            "SUB2026AABBCCDD",
            CreateProPlan(),
            PlatformBillingCycle.Monthly,
            499_000m,
            "https://localhost/fake-qr",
            "MB",
            "0000123456",
            "VINAEXAM",
            now.AddHours(48),
            Guid.NewGuid());

        var firstPaid = invoice.RecordPayment(200_000m, "TX-1", "MBBank", "PLAT-SEPAY-TX-1", now);
        firstPaid.Should().BeFalse();
        invoice.Status.Should().Be(PlatformInvoiceStatus.PartiallyPaid);
        invoice.RemainingAmountVnd.Should().Be(299_000m);

        var secondPaid = invoice.RecordPayment(299_000m, "TX-2", "MBBank", "PLAT-SEPAY-TX-2", now.AddMinutes(5));
        secondPaid.Should().BeTrue();
        invoice.Status.Should().Be(PlatformInvoiceStatus.Paid);
        invoice.RemainingAmountVnd.Should().Be(0m);
        invoice.PaidAt.Should().Be(now.AddMinutes(5));
    }

    [Fact]
    public void MarkManualPaid_TransitionsPendingInvoiceToPaidOnce()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var invoice = PlatformSubscriptionInvoice.Create(
            Guid.NewGuid(),
            "SUB202611223344",
            CreateProPlan(),
            PlatformBillingCycle.Yearly,
            4_790_000m,
            "https://localhost/fake-qr",
            "MB",
            "0000123456",
            "VINAEXAM",
            now.AddHours(48),
            Guid.NewGuid());

        invoice.DurationDays.Should().Be(365);

        var adminId = Guid.NewGuid();
        invoice.MarkManualPaid(adminId, "Verified bank slip", now).Should().BeTrue();
        invoice.Status.Should().Be(PlatformInvoiceStatus.Paid);
        invoice.PaidAmountVnd.Should().Be(4_790_000m);

        // Calling again is a no-op (returns false).
        invoice.MarkManualPaid(adminId, "Duplicate", now.AddMinutes(1)).Should().BeFalse();
    }
}
