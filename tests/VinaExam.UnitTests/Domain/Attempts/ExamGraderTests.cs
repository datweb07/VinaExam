using VinaExam.Domain.Attempts;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests.Domain.Attempts;

public sealed class ExamGraderTests
{
    [Fact]
    public void Grade_SingleChoice_AwardsFullPointsOnlyForExactCorrectOption()
    {
        var q1 = Guid.NewGuid();
        var q2 = Guid.NewGuid();
        var q3 = Guid.NewGuid();
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var w2 = Guid.NewGuid();
        var c3 = Guid.NewGuid();

        GradableQuestion[] questions =
        [
            new(q1, QuestionType.SingleChoice, 2.0m, new HashSet<Guid> { c1 }),
            new(q2, QuestionType.SingleChoice, 2.0m, new HashSet<Guid> { c2 }),
            new(q3, QuestionType.SingleChoice, 1.0m, new HashSet<Guid> { c3 }),
        ];

        var answers = new Dictionary<Guid, IReadOnlySet<Guid>>
        {
            [q1] = new HashSet<Guid> { c1 }, // right
            [q2] = new HashSet<Guid> { w2 }, // wrong
            // q3 unanswered
        };

        var result = ExamGrader.Grade(questions, answers);

        result.TotalScore.Should().Be(2.0m);
        result.MaxScore.Should().Be(5.0m);
        result.PerQuestion[q1].IsCorrect.Should().BeTrue();
        result.PerQuestion[q2].EarnedPoints.Should().Be(0m);
        result.PerQuestion[q3].EarnedPoints.Should().Be(0m);
    }

    [Fact]
    public void Grade_MultipleChoice_AwardsPartialCreditAndPenalizesWrongGuesses()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var w1 = Guid.NewGuid();
        var w2 = Guid.NewGuid();

        var qFull = Guid.NewGuid();
        var qHalf = Guid.NewGuid();
        var qPenalized = Guid.NewGuid();
        var qAllChecked = Guid.NewGuid();

        var correct = new HashSet<Guid> { c1, c2 };
        GradableQuestion[] questions =
        [
            new(qFull, QuestionType.MultipleChoice, 2.0m, correct),
            new(qHalf, QuestionType.MultipleChoice, 2.0m, correct),
            new(qPenalized, QuestionType.MultipleChoice, 2.0m, correct),
            new(qAllChecked, QuestionType.MultipleChoice, 2.0m, correct),
        ];

        var answers = new Dictionary<Guid, IReadOnlySet<Guid>>
        {
            [qFull] = new HashSet<Guid> { c1, c2 },             // 2/2 -> 2.0 (IsCorrect = true)
            [qHalf] = new HashSet<Guid> { c1 },                 // 1/2 -> 1.0 (partial, IsCorrect = false)
            [qPenalized] = new HashSet<Guid> { c1, c2, w1 },    // (2-1)/2 -> 1.0
            [qAllChecked] = new HashSet<Guid> { c1, c2, w1, w2 }, // (2-2)/2 -> 0.0 (cannot game by ticking all)
        };

        var result = ExamGrader.Grade(questions, answers);

        result.PerQuestion[qFull].EarnedPoints.Should().Be(2.0m);
        result.PerQuestion[qFull].IsCorrect.Should().BeTrue();

        result.PerQuestion[qHalf].EarnedPoints.Should().Be(1.0m);
        result.PerQuestion[qHalf].IsCorrect.Should().BeFalse();

        result.PerQuestion[qPenalized].EarnedPoints.Should().Be(1.0m);
        result.PerQuestion[qPenalized].IsCorrect.Should().BeFalse();

        result.PerQuestion[qAllChecked].EarnedPoints.Should().Be(0m);
        result.TotalScore.Should().Be(4.0m);
        result.MaxScore.Should().Be(8.0m);
    }
}
