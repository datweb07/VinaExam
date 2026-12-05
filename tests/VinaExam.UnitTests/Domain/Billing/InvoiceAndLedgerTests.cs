using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;

namespace VinaExam.UnitTests.Domain.Billing;

public sealed class InvoiceAndLedgerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Lifecycle_Charge_Discount_PartialPayments_Refund_MaintainsLedgerBalanceInvariant()
    {
        var invoice = Invoice.Create(
            "VEX261205ABC123",
            Guid.NewGuid(),
            null,
            "IELTS Tuition",
            originalAmount: 4_500_000m,
            initialDiscountAmount: 500_000m,
            dueDate: new DateOnly(2026, 12, 20),
            createdByUserId: null,
            Now);

        invoice.NetAmount.Should().Be(4_000_000m);
        invoice.BalanceDue.Should().Be(4_000_000m);
        invoice.Status.Should().Be(InvoiceStatus.Issued);
        invoice.LedgerEntries.Sum(l => l.SignedAmount).Should().Be(4_000_000m);

        // Partial payment 1: 1,500,000
        invoice.RecordPayment(1_500_000m, "TX-1", "Installment 1", null, Now.AddHours(1));
        invoice.Status.Should().Be(InvoiceStatus.PartiallyPaid);
        invoice.BalanceDue.Should().Be(2_500_000m);
        invoice.LedgerEntries.Sum(l => l.SignedAmount).Should().Be(2_500_000m);

        // Additional scholarship discount: 500,000 -> remaining 2,000,000
        invoice.ApplyDiscount(500_000m, "Scholarship", null, Now.AddHours(2));
        invoice.BalanceDue.Should().Be(2_000_000m);
        invoice.LedgerEntries.Sum(l => l.SignedAmount).Should().Be(2_000_000m);

        // Final payment: 2,000,000 -> Paid, ledger sum = 0
        invoice.RecordPayment(2_000_000m, "TX-2", "Installment 2", null, Now.AddHours(3));
        invoice.Status.Should().Be(InvoiceStatus.Paid);
        invoice.BalanceDue.Should().Be(0m);
        invoice.LedgerEntries.Sum(l => l.SignedAmount).Should().Be(0m);

        // Full refund of 3,500,000 -> Refunded
        invoice.RecordRefund(3_500_000m, "REF-1", "Course withdrawal", null, Now.AddDays(1));
        invoice.Status.Should().Be(InvoiceStatus.Refunded);
        invoice.NetPaid.Should().Be(0m);
        invoice.LedgerEntries.Should().HaveCount(6); // Charge + InitDiscount + Pay1 + Disc2 + Pay2 + Refund
    }

    [Fact]
    public void RecordRefund_ExceedingPaidAmount_ThrowsDomainException()
    {
        var invoice = Invoice.Create("VEX261205XYZ999", Guid.NewGuid(), null, "Course", 1_000_000m, 0m, new DateOnly(2026, 12, 20), null, Now);
        invoice.RecordPayment(400_000m, "TX-1", null, null, Now.AddMinutes(5));

        var act = () => invoice.RecordRefund(500_000m, null, "Too much", null, Now.AddMinutes(10));

        act.Should().Throw<DomainException>().WithMessage("*exceeds refundable paid balance*");
    }

    [Theory]
    [InlineData("NGUYEN VAN A chuyen khoan VEX2026DEMO01 hoc phi", "VEX2026DEMO01")]
    [InlineData("thanh toan vex261205a1b2c3", "VEX261205A1B2C3")]
    [InlineData("Chuyen khoan khong ghi ma hoa don", null)]
    public void InvoiceCodeParser_ExtractsInvoiceCodeCaseInsensitively(string memo, string? expected) =>
        InvoiceCodeParser.Extract(memo).Should().Be(expected);
}
