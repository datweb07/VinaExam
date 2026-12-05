using VinaExam.Domain.Exams;

namespace VinaExam.UnitTests.Domain.Exams;

public sealed class ExamStatisticsCalculatorTests
{
    [Fact]
    public void ComputeMedian_EmptyList_ReturnsZero() =>
        ExamStatisticsCalculator.ComputeMedian([]).Should().Be(0m);

    [Fact]
    public void ComputeMedian_SingleElement_ReturnsElement() =>
        ExamStatisticsCalculator.ComputeMedian([7.5m]).Should().Be(7.5m);

    [Fact]
    public void ComputeMedian_OddCount_ReturnsMiddleAfterSorting() =>
        ExamStatisticsCalculator.ComputeMedian([9m, 2m, 5m, 10m, 4m]).Should().Be(5m);

    [Fact]
    public void ComputeMedian_EvenCount_ReturnsAverageOfTwoMiddleValues() =>
        ExamStatisticsCalculator.ComputeMedian([10m, 2m, 6m, 8m]).Should().Be(7m);

    [Fact]
    public void BuildHistogram_PlacesBoundaryValuesIntoExpectedBuckets()
    {
        (decimal Score, decimal MaxScore)[] entries =
        [
            (0m, 10m),    // 0%   -> bucket 0 (0-10%)
            (0.99m, 10m), // 9.9% -> bucket 0 (0-10%)
            (1.0m, 10m),  // 10%  -> bucket 1 (10-20%)
            (5.5m, 10m),  // 55%  -> bucket 5 (50-60%)
            (9.0m, 10m),  // 90%  -> bucket 9 (90-100%)
            (10.0m, 10m), // 100% -> bucket 9 (90-100%, must not overflow)
        ];

        var buckets = ExamStatisticsCalculator.BuildHistogram(entries);

        buckets.Should().HaveCount(10);
        buckets[0].Label.Should().Be("0-10%");
        buckets[0].Count.Should().Be(2);
        buckets[1].Count.Should().Be(1);
        buckets[5].Count.Should().Be(1);
        buckets[9].Label.Should().Be("90-100%");
        buckets[9].Count.Should().Be(2);
        buckets.Sum(b => b.Count).Should().Be(entries.Length);
    }

    [Theory]
    [InlineData(0, 0, QuestionDifficultyAssessment.InsufficientData)]
    [InlineData(95, 10, QuestionDifficultyAssessment.TooEasy)]
    [InlineData(90, 10, QuestionDifficultyAssessment.TooEasy)]
    [InlineData(60, 10, QuestionDifficultyAssessment.Balanced)]
    [InlineData(25, 10, QuestionDifficultyAssessment.TooHard)]
    [InlineData(10, 10, QuestionDifficultyAssessment.TooHard)]
    public void ClassifyQuestion_CategorizesCorrectly(
        decimal correctRatePercent,
        int totalAppeared,
        QuestionDifficultyAssessment expected) =>
        ExamStatisticsCalculator.ClassifyQuestion(correctRatePercent, totalAppeared)
            .Should().Be(expected);
}
