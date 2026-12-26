using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests.Domain;

public sealed class V3CompletionRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FinalScore_AddsTheGradeGroups() =>
        GradebookCalculator.ComputeFinalScore(10m, 8m, 6m, 4m, 10m, 20m, 30m, 20m, [(9m, 15m), (5m, 5m)]).Should().Be(6.8m);

    [Theory]
    [InlineData(9.9, null)]
    [InlineData(10, 10)]
    [InlineData(49.9, 10)]
    [InlineData(50, 50)]
    [InlineData(100, 80)]
    public void PlacementBand_TakesTheHighestOneReached(double percent, int? expected)
    {
        PlacementBand[] bands = [Band(50), Band(10), Band(80)];
        PlacementBand.Match(bands, (decimal)percent)?.MinPercent.Should().Be(expected);
        (PlacementBand.Match(bands, (decimal)percent) is null).Should().Be(expected is null);
    }

    private static PlacementBand Band(int minPercent) => PlacementBand.Create(Guid.NewGuid(), minPercent, Guid.NewGuid());

    [Fact]
    public void PlacementTest_StartsOnce_AndNeverAfterItWasRevokedOrExpired()
    {
        var test = PlacementTest.Create(Guid.NewGuid(), Guid.NewGuid(), "hash", Now.AddDays(1));
        test.Start("{}", 10, Now);
        ((Action)(() => test.Start("{}", 10, Now))).Should().Throw<DomainException>();
        test.IsRunning(Now.AddMinutes(10).AddSeconds(PlacementTest.GraceSeconds)).Should().BeTrue();
        test.NeedsClosing(Now.AddMinutes(12)).Should().BeTrue();
        ((Action)(() => test.SaveAnswers("[]", Now.AddMinutes(12)))).Should().Throw<DomainException>();
        test.Revoke(Now.AddMinutes(1));
        test.IsRunning(Now.AddMinutes(2)).Should().BeFalse();
        test.NeedsClosing(Now.AddMinutes(12)).Should().BeFalse();

        var expired = PlacementTest.Create(Guid.NewGuid(), Guid.NewGuid(), "hash", Now);
        ((Action)(() => expired.Start("{}", 10, Now.AddSeconds(1)))).Should().Throw<DomainException>();
    }

    [Fact]
    public void ExamStructure_RefusesLooseQuestions_EmptyParts_AndRepeats()
    {
        var topic = Guid.NewGuid();
        var question = Guid.NewGuid();
        var exam = Exam.Create(Guid.NewGuid(), "Đề", 30, 1m, Guid.NewGuid(), [], allowEmptyMatrix: true);
        ExamSectionInput[] two = [new("A", null), new("B", null)];
        Action Set(ExamSectionInput[] sections, ExamFixedQuestionInput[] picked, ExamMatrixRuleInput[] rules) => () => exam.SetStructure(sections, picked, rules);

        Set(two, [new(question, 1m, null)], []).Should().Throw<DomainException>("a question without a part");
        Set(two, [new(question, 1m, 0)], []).Should().Throw<DomainException>("part B is empty");
        Set([], [new(question, 1m, 0)], []).Should().Throw<DomainException>("there are no parts");
        Set([], [new(question, 1m, null), new(question, 1m, null)], []).Should().Throw<DomainException>("picked twice");
        Set(two, [new(question, 1m, 0)], [new(topic, Difficulty.Easy, 3, 2m, 1)]).Should().NotThrow();
        exam.TotalQuestions.Should().Be(4);
    }
}
