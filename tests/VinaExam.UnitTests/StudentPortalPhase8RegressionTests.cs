using VinaExam.Application.Features.Attempts;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests;

public sealed class StudentPortalPhase8RegressionTests
{
    private static GeneratedExamPaper CreateSingleQuestionPaper(Guid qId, Guid optId) =>
        new(
            Seed: 42,
            Questions:
            [
                new GeneratedExamQuestion(
                    qId,
                    Guid.NewGuid(),
                    Difficulty.Medium,
                    QuestionType.SingleChoice,
                    "Sample exam question",
                    null,
                    1m,
                    1,
                    [new GeneratedExamOption(optId, "Option A", true, 1)],
                    null),
            ],
            TotalPoints: 1m);

    [Theory]
    [InlineData(ResultVisibilityPolicy.Immediate, false, true)]
    [InlineData(ResultVisibilityPolicy.Immediate, true, true)]
    [InlineData(ResultVisibilityPolicy.AfterExamCloses, false, false)]
    [InlineData(ResultVisibilityPolicy.AfterExamCloses, true, true)]
    [InlineData(ResultVisibilityPolicy.Hidden, false, false)]
    [InlineData(ResultVisibilityPolicy.Hidden, true, false)]
    public void Exam_ResultVisibilityPolicyMatrix_BehavesAccuratelyBeforeAndAfterExamClose(
        ResultVisibilityPolicy policy,
        bool afterExamCloses,
        bool expectedVisible)
    {
        var startsAt = new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero);
        var endsAt = startsAt.AddHours(2);
        var exam = Exam.Create(
            Guid.NewGuid(),
            "Policy Matrix Exam",
            60,
            5m,
            Guid.NewGuid(),
            [new ExamMatrixRuleInput(Guid.NewGuid(), Difficulty.Medium, 5, 1m)],
            startsAt: startsAt,
            endsAt: endsAt,
            resultPolicy: policy,
            showCorrectAnswers: true);

        var checkTime = afterExamCloses ? endsAt.AddMinutes(1) : endsAt.AddMinutes(-15);
        exam.AreResultsVisibleToStudent(checkTime).Should().Be(expectedVisible);
    }

    [Fact]
    public void Exam_HiddenPolicy_BecomesVisibleOnlyWhenExplicitlyPublished()
    {
        var now = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        var exam = Exam.Create(
            Guid.NewGuid(),
            "Hidden Exam",
            45,
            2m,
            Guid.NewGuid(),
            [new ExamMatrixRuleInput(Guid.NewGuid(), Difficulty.Easy, 3, 1m)],
            resultPolicy: ResultVisibilityPolicy.Hidden,
            showCorrectAnswers: false);

        exam.AreResultsVisibleToStudent(now).Should().BeFalse();
        exam.ShowCorrectAnswers.Should().BeFalse();

        exam.PublishResults(Guid.NewGuid(), now.AddHours(1));
        exam.AreResultsVisibleToStudent(now.AddHours(1)).Should().BeTrue();
        exam.ShowCorrectAnswers.Should().BeFalse();
    }

    [Fact]
    public void ExamAttempt_AccommodationsExtendDeadline_AndDuplicateCompleteGradingIsIdempotent()
    {
        var startedAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var paper = CreateSingleQuestionPaper(Guid.NewGuid(), Guid.NewGuid());

        // 45 min base + 15 min accommodation = 60 min effective deadline
        var effectiveExpires = startedAt.AddMinutes(60);
        var attempt = ExamAttempt.Start(
            Guid.NewGuid(),
            Guid.NewGuid(),
            paper,
            startedAt,
            durationMinutes: 45,
            effectiveExpiresAt: effectiveExpires);

        attempt.ExpiresAt.Should().Be(effectiveExpires);
        attempt.GetRemainingSeconds(startedAt.AddMinutes(50)).Should().Be(600);
        attempt.GetRemainingSeconds(startedAt.AddMinutes(61)).Should().Be(0);

        attempt.CompleteGrading(8m, 10m, 5m, startedAt.AddMinutes(20), autoSubmitted: false, isLateSubmission: false);
        attempt.Status.Should().Be(AttemptStatus.Submitted);
        attempt.Score.Should().Be(8m);

        // Duplicate submit call is ignored (idempotent, never overwrites score or timestamp)
        attempt.CompleteGrading(2m, 10m, 5m, startedAt.AddMinutes(25), autoSubmitted: false, isLateSubmission: false);
        attempt.Score.Should().Be(8m);
        attempt.SubmittedAt.Should().Be(startedAt.AddMinutes(20));
        attempt.GetRemainingSeconds(startedAt.AddMinutes(25)).Should().Be(0);
    }

    [Fact]
    public void ExamAttempt_AutoSubmitSetsAutoSubmittedStatus()
    {
        var startedAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var paper = CreateSingleQuestionPaper(Guid.NewGuid(), Guid.NewGuid());

        var attempt = ExamAttempt.Start(Guid.NewGuid(), Guid.NewGuid(), paper, startedAt, 30);
        attempt.CompleteGrading(6m, 10m, 5m, startedAt.AddMinutes(31), autoSubmitted: true, isLateSubmission: false);
        attempt.Status.Should().Be(AttemptStatus.AutoSubmitted);
        attempt.AutoSubmitted.Should().BeTrue();
    }

    [Fact]
    public void AttemptQuestionOptionDto_DoesNotExposeIsCorrectOrAnswerKeyProperty()
    {
        // ADR-049 guardrail: student-facing exam payload DTO must never carry IsCorrect / CorrectAnswer
        var optionProps = typeof(AttemptOptionViewDto).GetProperties().Select(p => p.Name).ToArray();
        optionProps.Should().NotContain(n =>
            n.Contains("Correct", StringComparison.OrdinalIgnoreCase)
            || n.Contains("AnswerKey", StringComparison.OrdinalIgnoreCase));

        var questionProps = typeof(AttemptQuestionViewDto).GetProperties().Select(p => p.Name).ToArray();
        questionProps.Should().NotContain(n =>
            n.Contains("Correct", StringComparison.OrdinalIgnoreCase)
            || n.Contains("AnswerKey", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Explanation", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Question_IsPracticeEligible_DefaultsToFalseForAntiLeakSafety()
    {
        var q = Question.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Difficulty.Medium,
            QuestionType.SingleChoice,
            "2 + 2 = ?",
            Guid.NewGuid(),
            [new QuestionOptionInput("4", true), new QuestionOptionInput("5", false)]);

        q.IsPracticeEligible.Should().BeFalse();
    }

    [Fact]
    public void Assignment_GradeReleasePolicyMatrix_NeverLeaksBeforeScheduleOrPublish()
    {
        var now = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var scheduledFuture = Assignment.Create(
            Guid.NewGuid(),
            "Scheduled",
            now.AddDays(1),
            10m,
            true,
            Guid.NewGuid(),
            gradeReleasePolicy: AssignmentGradeReleasePolicy.Scheduled,
            gradesPublishedAt: now.AddMinutes(30));

        scheduledFuture.AreGradesVisibleToStudent(now).Should().BeFalse();
        scheduledFuture.AreGradesVisibleToStudent(now.AddMinutes(29)).Should().BeFalse();
        scheduledFuture.AreGradesVisibleToStudent(now.AddMinutes(30)).Should().BeTrue();
    }
}
