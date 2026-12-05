using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests.Domain.Attempts;

public sealed class StrategyGraderAndExamConfigTests
{
    [Fact]
    public void FillInTheBlank_MatchesCaseAndDiacriticInsensitively()
    {
        var qId = Guid.NewGuid();
        var questions = new List<GradableQuestion>
        {
            new(qId, QuestionType.FillInTheBlank, 2m, new HashSet<Guid>(), AcceptedAnswers: ["Hà Nội", "Ha Noi"]),
        };

        var answers = new Dictionary<Guid, SubmittedAnswerPayload>
        {
            [qId] = new(TextAnswer: "  ha noi "),
        };

        var result = ExamGrader.Grade(questions, answers);
        result.TotalScore.Should().Be(2m);
        result.PerQuestion[qId].IsCorrect.Should().BeTrue();
    }

    [Fact]
    public void Matching_AwardsPartialCreditProportionalToMatchedPairs()
    {
        var qId = Guid.NewGuid();
        var questions = new List<GradableQuestion>
        {
            new(qId, QuestionType.Matching, 4m, new HashSet<Guid>(), ExpectedSequence: ["VN => Hanoi", "JP => Tokyo"]),
        };

        var answers = new Dictionary<Guid, SubmittedAnswerPayload>
        {
            [qId] = new(TextAnswer: "{\"VN\":\"Hanoi\",\"JP\":\"Osaka\"}"),
        };

        var result = ExamGrader.Grade(questions, answers);
        result.TotalScore.Should().Be(2m);
        result.PerQuestion[qId].IsCorrect.Should().BeFalse();
    }

    [Fact]
    public void Ordering_AwardsFullPointsOnExactOrder_AndPartialOtherwise()
    {
        var qId = Guid.NewGuid();
        var questions = new List<GradableQuestion>
        {
            new(qId, QuestionType.Ordering, 3m, new HashSet<Guid>(), ExpectedSequence: ["First", "Second", "Third"]),
        };

        var exact = ExamGrader.Grade(questions, new Dictionary<Guid, SubmittedAnswerPayload>
        {
            [qId] = new(TextAnswer: "[\"First\",\"Second\",\"Third\"]"),
        });
        exact.TotalScore.Should().Be(3m);
        exact.PerQuestion[qId].IsCorrect.Should().BeTrue();

        var partial = ExamGrader.Grade(questions, new Dictionary<Guid, SubmittedAnswerPayload>
        {
            [qId] = new(TextAnswer: "[\"First\",\"Third\",\"Second\"]"),
        });
        partial.TotalScore.Should().Be(1m);
        partial.PerQuestion[qId].IsCorrect.Should().BeFalse();
    }

    [Fact]
    public void Essay_MarksRequiresManualGrading()
    {
        var qId = Guid.NewGuid();
        var questions = new List<GradableQuestion>
        {
            new(qId, QuestionType.Essay, 5m, new HashSet<Guid>()),
        };

        var result = ExamGrader.Grade(questions, new Dictionary<Guid, SubmittedAnswerPayload>
        {
            [qId] = new(TextAnswer: "Detailed essay answer."),
        });

        result.HasPendingManualGrading.Should().BeTrue();
        result.PerQuestion[qId].RequiresManualGrading.Should().BeTrue();
        result.PerQuestion[qId].EarnedPoints.Should().Be(0m);
    }

    [Fact]
    public void NegativeMarking_DeductsWrongPenalty_AndClampsTotalAtZero()
    {
        var q1 = Guid.NewGuid();
        var q2 = Guid.NewGuid();
        var optCorrect = Guid.NewGuid();
        var optWrong = Guid.NewGuid();

        var questions = new List<GradableQuestion>
        {
            new(q1, QuestionType.SingleChoice, 2m, new HashSet<Guid> { optCorrect }),
            new(q2, QuestionType.TrueFalse, 2m, new HashSet<Guid> { optCorrect }),
        };

        var answers = new Dictionary<Guid, SubmittedAnswerPayload>
        {
            [q1] = new(new HashSet<Guid> { optCorrect }),
            [q2] = new(new HashSet<Guid> { optWrong }),
        };

        var result = ExamGrader.Grade(questions, answers, wrongPenaltyRatio: 0.25m);
        // 2.0 - (2.0 * 0.25) = 1.5
        result.TotalScore.Should().Be(1.5m);

        // Both wrong -> clamped at 0 instead of -1.0
        var allWrong = ExamGrader.Grade(questions, new Dictionary<Guid, SubmittedAnswerPayload>
        {
            [q1] = new(new HashSet<Guid> { optWrong }),
            [q2] = new(new HashSet<Guid> { optWrong }),
        }, wrongPenaltyRatio: 0.5m);
        allWrong.TotalScore.Should().Be(0m);
    }

    [Fact]
    public void Question_NormalizeTags_DeduplicatesAndLowercases()
    {
        var normalized = Question.NormalizeTags([" Algebra ", "midterm", "ALGEBRA", ""]);
        normalized.Should().Be("algebra,midterm");
    }

    [Fact]
    public void ExamAccommodation_RequiresPositiveMinutesOrAttempts()
    {
        var act = () => ExamAccommodation.Create(Guid.NewGuid(), Guid.NewGuid(), 0, 0);
        act.Should().Throw<DomainException>();

        var valid = ExamAccommodation.Create(Guid.NewGuid(), Guid.NewGuid(), 15, 1, "Medical extension");
        valid.ExtraMinutes.Should().Be(15);
        valid.ExtraAttempts.Should().Be(1);
    }
}
