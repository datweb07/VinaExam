using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;

namespace VinaExam.UnitTests.Domain.Billing;

public sealed class TuitionSettlementTests
{
    [Fact]
    public void PaidInFull_ReturnsValueOfUnusedSessions()
    {
        var result = TuitionSettlement.Calculate(2_400_000m, 2_400_000m, 24, 6, 0, chargeExcused: true);
        result.PricePerSession.Should().Be(100_000m);
        result.UsedAmount.Should().Be(600_000m);
        result.Balance.Should().Be(1_800_000m);
    }

    [Fact]
    public void UnpaidStudent_OwesForDeliveredSessions() =>
        TuitionSettlement.Calculate(2_400_000m, 0m, 24, 6, 0, chargeExcused: true).Balance.Should().Be(-600_000m);

    [Fact]
    public void ExcusedAbsences_AreLeftOutOnlyWhenAsked()
    {
        TuitionSettlement.Calculate(1_000_000m, 1_000_000m, 10, 4, 1, chargeExcused: true).ChargedSessions.Should().Be(4);
        TuitionSettlement.Calculate(1_000_000m, 1_000_000m, 10, 4, 1, chargeExcused: false).ChargedSessions.Should().Be(3);
    }

    [Fact]
    public void FinishedCourse_UsesExactlyTheWholeFee_DespiteRounding()
    {
        var result = TuitionSettlement.Calculate(1_000_000m, 1_000_000m, 3, 3, 0, chargeExcused: true);
        result.PricePerSession.Should().Be(333_333m);
        result.UsedAmount.Should().Be(1_000_000m);
        result.Balance.Should().Be(0m);
    }

    [Fact]
    public void ClassWithoutSessions_IsRejected() =>
        FluentActions.Invoking(() => TuitionSettlement.Calculate(1m, 1m, 0, 0, 0, true)).Should().Throw<DomainException>();
}
