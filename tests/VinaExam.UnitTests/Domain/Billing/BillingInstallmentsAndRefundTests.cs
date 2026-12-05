using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;

namespace VinaExam.UnitTests.Domain.Billing;

public sealed class BillingInstallmentsAndRefundTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void InvoiceInstallment_GeneratePlan_ExactSumWithRemainderInLastInstallment()
    {
        var plan = InvoiceInstallment.GeneratePlan(
            Guid.NewGuid(),
            totalAmount: 1_000_000m,
            installmentCount: 3,
            firstDueDate: new DateOnly(2027, 1, 15),
            intervalDays: 30);

        plan.Should().HaveCount(3);
        plan.Sum(i => i.Amount).Should().Be(1_000_000m);
        plan[0].Amount.Should().Be(333_333m);
        plan[1].Amount.Should().Be(333_333m);
        plan[2].Amount.Should().Be(333_334m);
        plan[1].DueDate.Should().Be(new DateOnly(2027, 2, 14));
    }

    [Fact]
    public void RefundApprovalRequest_CannotResolveTwice()
    {
        var req = RefundApprovalRequest.Create(Guid.NewGuid(), Guid.NewGuid(), 500_000m, "Student withdrew");
        req.Status.Should().Be(RefundRequestStatus.Pending);

        var adminId = Guid.NewGuid();
        req.Resolve(approve: true, adminId, "Approved per policy", Now);
        req.Status.Should().Be(RefundRequestStatus.Approved);

        var act = () => req.Resolve(false, adminId, "Second attempt", Now.AddMinutes(1));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Invoice_MarkOverdue_OnlyAppliesToUnpaidIssuedOrPartial()
    {
        var inv = Invoice.Create(
            "VEX261206ABC123",
            Guid.NewGuid(),
            null,
            "Tuition",
            2_000_000m,
            0m,
            new DateOnly(2026, 12, 1),
            null,
            Now);

        inv.MarkOverdue();
        inv.Status.Should().Be(InvoiceStatus.Overdue);
    }
}
