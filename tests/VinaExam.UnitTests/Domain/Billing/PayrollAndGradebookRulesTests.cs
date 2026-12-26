using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Domain.Billing;

public sealed class PayrollAndGradebookRulesTests
{
    [Fact]
    public void Pay_AddsSessionsHoursStudentsAndMakeupBonus()
    {
        var rate = TeacherPayRate.Create(Guid.NewGuid(), 100_000m, 20_000m, new DateOnly(2026, 1, 1), ratePerHour: 50_000m, ratePerStudent: 1_000m);
        rate.CalculatePay(sessions: 4, makeupSessions: 1, hours: 6.5m, attendedStudents: 30).Should().Be(400_000m + 20_000m + 325_000m + 30_000m);
        FluentActions.Invoking(() => rate.Update(0m, 0m, new DateOnly(2026, 1, 1), ratePerHour: -1m)).Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(0, 6.0)]
    [InlineData(1, 8.0)]
    [InlineData(9, 10.0)] // Dropping more grades than there are still leaves the best one.
    public void Average_DropsLowestGrades(int drop, decimal expected) =>
        GradebookCalculator.Average([(2m, 1m), (6m, 1m), (10m, 1m)], drop).Should().Be(expected);

    [Fact]
    public void Average_UsesWeights_AndIsZeroWithoutGrades()
    {
        GradebookCalculator.Average([(10m, 3m), (6m, 1m)], 0).Should().Be(9m);
        GradebookCalculator.Average([], 1).Should().Be(0m);
    }

    [Fact]
    public void Rollout_IsStableAndOnlyGrows()
    {
        var tenants = Enumerable.Range(0, 2000).Select(_ => Guid.NewGuid()).ToList();
        var at20 = tenants.Where(t => new FeatureRollout(20, false).Includes("ai.study_plan", t)).ToHashSet();
        var at50 = tenants.Where(t => new FeatureRollout(50, false).Includes("AI.study_plan", t)).ToHashSet();
        at20.Count.Should().BeInRange(300, 500);
        at20.Should().BeSubsetOf(at50);
        tenants.Should().OnlyContain(t => new FeatureRollout(100, false).Includes("x", t) && !new FeatureRollout(0, false).Includes("x", t));
    }
}
