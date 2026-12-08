using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests.Domain;

public sealed class Phase22ExamDayOperationsTests
{
    private static ExamAttempt CreateInProgressAttempt(DateTimeOffset startedAt, int durationMinutes = 30)
    {
        var paper = new GeneratedExamPaper(
            Seed: 42,
            Questions:
            [
                new GeneratedExamQuestion(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Difficulty.Easy,
                    QuestionType.SingleChoice,
                    "Sample Q",
                    null,
                    10m,
                    1,
                    [new GeneratedExamOption(Guid.NewGuid(), "A", true, 1)]),
            ],
            TotalPoints: 10m);

        return ExamAttempt.Start(Guid.NewGuid(), Guid.NewGuid(), paper, startedAt, durationMinutes);
    }

    [Fact]
    public void RecordHeartbeat_DetectsConcurrentSessionAndIpChange()
    {
        var now = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
        var attempt = CreateInProgressAttempt(now);

        // Initial heartbeat sets session token and IP cleanly.
        attempt.RecordHeartbeat(now.AddMinutes(1), "sess-tab-1", "10.0.0.1", "Chrome/125", flagThreshold: 3);
        attempt.SuspiciousEventCount.Should().Be(0);
        attempt.FlaggedForReview.Should().BeFalse();

        // Second device sends a different session token -> ConcurrentSession (+40 suspicion score -> auto-flagged).
        attempt.RecordHeartbeat(now.AddMinutes(2), "sess-tab-2", "10.0.0.1", "Chrome/125", flagThreshold: 3);
        attempt.SuspiciousEventCount.Should().Be(1);
        attempt.SuspicionScore.Should().Be(40);
        attempt.FlaggedForReview.Should().BeTrue();

        // Client IP changes mid-exam -> DeviceOrIpChanged (+30).
        attempt.RecordHeartbeat(now.AddMinutes(3), "sess-tab-2", "10.0.0.99", "Chrome/125", flagThreshold: 3);
        attempt.SuspiciousEventCount.Should().Be(2);
        attempt.SuspicionScore.Should().Be(70);
    }

    [Fact]
    public void ExtendTime_Reopen_AndApplyScoreAdjustment_EnforceInvariants()
    {
        var now = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
        var attempt = CreateInProgressAttempt(now, durationMinutes: 30);

        attempt.ExtendTime(15);
        attempt.ExpiresAt.Should().Be(now.AddMinutes(45));

        attempt.CompleteGrading(score: 4m, maxScore: 10m, passScore: 5m, now.AddMinutes(20), autoSubmitted: false, isLateSubmission: false);
        attempt.IsFinished.Should().BeTrue();
        attempt.IsPassed.Should().BeFalse();

        // Reopen restores InProgress and ActiveSlot == Guid.Empty.
        attempt.Reopen(now.AddMinutes(60));
        attempt.IsFinished.Should().BeFalse();
        attempt.ActiveSlot.Should().Be(Guid.Empty);
        attempt.ExpiresAt.Should().Be(now.AddMinutes(60));

        // Submit again and adjust score (+2 -> 6 >= 5 -> Passed).
        attempt.CompleteGrading(score: 4m, maxScore: 10m, passScore: 5m, now.AddMinutes(25), autoSubmitted: false, isLateSubmission: false);
        attempt.ApplyScoreAdjustment(2m, "Bonus for technical interruption", passScore: 5m);
        attempt.Score.Should().Be(6m);
        attempt.IsPassed.Should().BeTrue();
        attempt.ScoreAdjustmentDelta.Should().Be(2m);

        // Verification code is generated once and remains stable.
        var code1 = attempt.EnsureVerificationCode();
        var code2 = attempt.EnsureVerificationCode();
        code1.Should().StartWith("VE-");
        code2.Should().Be(code1);
    }

    [Fact]
    public void PublishResults_OverridesHiddenPolicyAndIsIdempotent()
    {
        var now = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
        var exam = Exam.Create(
            Guid.NewGuid(),
            "Controlled Release Exam",
            30,
            5m,
            Guid.NewGuid(),
            [new ExamMatrixRuleInput(Guid.NewGuid(), Difficulty.Easy, 5, 2m)],
            resultPolicy: ResultVisibilityPolicy.Hidden);

        exam.AreResultsVisibleToStudent(now).Should().BeFalse();

        var actor = Guid.NewGuid();
        exam.PublishResults(actor, now).Should().BeTrue();
        exam.PublishResults(actor, now.AddMinutes(5)).Should().BeFalse();
        exam.AreResultsVisibleToStudent(now).Should().BeTrue();
    }

    [Fact]
    public void ExtendTime_OnFinishedAttempt_ThrowsDomainException()
    {
        var now = DateTimeOffset.UtcNow;
        var attempt = CreateInProgressAttempt(now);
        attempt.CompleteGrading(5m, 10m, 5m, now.AddMinutes(5), false, false);

        var act = () => attempt.ExtendTime(10);
        act.Should().Throw<DomainException>();
    }
}
