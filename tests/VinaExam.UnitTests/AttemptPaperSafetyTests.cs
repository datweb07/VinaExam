using System.Text.Json;
using VinaExam.Application.Features.Attempts;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests;

public sealed class AttemptPaperSafetyTests
{
    private static readonly string[] ExpectedSteps = ["Step 1", "Step 2", "Step 3"];

    [Fact]
    public void BuildSafeQuestionView_FillInTheBlank_NeverExposesAcceptedAnswers()
    {
        var rawOptions = new List<AttemptOptionViewDto>
        {
            new(Guid.NewGuid(), "Ha Noi", 1),
            new(Guid.NewGuid(), "Hà Nội", 2),
        };

        var view = AttemptPaperLoader.BuildSafeQuestionView(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            2m,
            QuestionType.FillInTheBlank,
            "Thủ đô của Việt Nam là _____.",
            null,
            rawOptions,
            [],
            null,
            null);

        view.Options.Should().BeEmpty();
        view.MatchingLeftItems.Should().BeNull();
        view.OrderingItems.Should().BeNull();
    }

    [Fact]
    public void BuildSafeQuestionView_Matching_SplitsAndShufflesWithoutLeakingPairs_AndMatchesGraderFormat()
    {
        var rawOptions = new List<AttemptOptionViewDto>
        {
            new(Guid.NewGuid(), "Vietnam => Hanoi", 1),
            new(Guid.NewGuid(), "Japan => Tokyo", 2),
            new(Guid.NewGuid(), "France => Paris", 3),
        };

        var attemptId = Guid.NewGuid();
        var questionId = Guid.NewGuid();

        var view = AttemptPaperLoader.BuildSafeQuestionView(
            attemptId,
            questionId,
            2,
            3m,
            QuestionType.Matching,
            "Match each country to its capital.",
            null,
            rawOptions,
            [],
            null,
            null);

        view.Options.Should().BeEmpty();
        view.MatchingLeftItems.Should().Equal("Vietnam", "Japan", "France");
        view.MatchingRightItems.Should().BeEquivalentTo(["Hanoi", "Tokyo", "Paris"]);

        // Verify the JSON map produced by the frontend Matching UI grades cleanly with ExamGrader.
        var frontendPayload = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["Vietnam"] = "Hanoi",
            ["Japan"] = "Tokyo",
            ["France"] = "Paris",
        });

        var gradable = new GradableQuestion(
            questionId,
            QuestionType.Matching,
            3m,
            new HashSet<Guid>(),
            ExpectedSequence: ["Vietnam => Hanoi", "Japan => Tokyo", "France => Paris"]);

        var result = ExamGrader.Grade(
            [gradable],
            new Dictionary<Guid, SubmittedAnswerPayload>
            {
                [questionId] = new(TextAnswer: frontendPayload),
            },
            wrongPenaltyRatio: 0m);

        result.TotalScore.Should().Be(3m);
        result.PerQuestion[questionId].IsCorrect.Should().BeTrue();
    }

    [Fact]
    public void BuildSafeQuestionView_Ordering_ShufflesItemsWithoutLeakingOrder_AndMatchesGraderFormat()
    {
        var rawOptions = new List<AttemptOptionViewDto>
        {
            new(Guid.NewGuid(), "Step 1", 1),
            new(Guid.NewGuid(), "Step 2", 2),
            new(Guid.NewGuid(), "Step 3", 3),
        };

        var questionId = Guid.NewGuid();
        var view = AttemptPaperLoader.BuildSafeQuestionView(
            Guid.NewGuid(),
            questionId,
            3,
            3m,
            QuestionType.Ordering,
            "Put the steps in chronological order.",
            null,
            rawOptions,
            [],
            null,
            null);

        view.Options.Should().BeEmpty();
        view.OrderingItems.Should().BeEquivalentTo(ExpectedSteps);
        view.OrderingItems.Should().NotEqual(ExpectedSteps);

        // Verify the JSON array produced by the frontend Ordering UI grades cleanly with ExamGrader.
        var frontendPayload = JsonSerializer.Serialize(ExpectedSteps);
        var gradable = new GradableQuestion(
            questionId,
            QuestionType.Ordering,
            3m,
            new HashSet<Guid>(),
            ExpectedSequence: ExpectedSteps);

        var result = ExamGrader.Grade(
            [gradable],
            new Dictionary<Guid, SubmittedAnswerPayload>
            {
                [questionId] = new(TextAnswer: frontendPayload),
            },
            wrongPenaltyRatio: 0m);

        result.TotalScore.Should().Be(3m);
        result.PerQuestion[questionId].IsCorrect.Should().BeTrue();
    }
}
