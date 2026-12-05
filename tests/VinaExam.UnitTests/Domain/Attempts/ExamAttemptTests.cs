using VinaExam.Domain.Attempts;
using VinaExam.Domain.Exams;

namespace VinaExam.UnitTests.Domain.Attempts;

public sealed class ExamAttemptTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 15, 0, 0, TimeSpan.Zero);

    private static ExamAttempt StartSampleAttempt(int durationMinutes = 30)
    {
        var paper = new GeneratedExamPaper(42, [], 10.0m);
        return ExamAttempt.Start(Guid.NewGuid(), Guid.NewGuid(), paper, Now, durationMinutes);
    }

    [Fact]
    public void Start_SetsServerTimestampsAndActiveSlotToEmpty()
    {
        var attempt = StartSampleAttempt(durationMinutes: 45);

        attempt.StartedAt.Should().Be(Now);
        attempt.ExpiresAt.Should().Be(Now.AddMinutes(45));
        attempt.Status.Should().Be(AttemptStatus.InProgress);
        attempt.ActiveSlot.Should().Be(Guid.Empty);
        attempt.GetRemainingSeconds(Now.AddMinutes(44)).Should().Be(60);
        attempt.GetRemainingSeconds(Now.AddMinutes(50)).Should().Be(0);
    }

    [Fact]
    public void CompleteGrading_ReleasesActiveSlotAndIsIdempotent()
    {
        var attempt = StartSampleAttempt();

        attempt.CompleteGrading(8.0m, 10.0m, 5.0m, Now.AddMinutes(20), autoSubmitted: false, isLateSubmission: false);
        var slotAfterFirst = attempt.ActiveSlot;

        attempt.Status.Should().Be(AttemptStatus.Submitted);
        attempt.Score.Should().Be(8.0m);
        attempt.IsPassed.Should().BeTrue();
        slotAfterFirst.Should().NotBe(Guid.Empty);

        // Second call is ignored (idempotent).
        attempt.CompleteGrading(1.0m, 10.0m, 5.0m, Now.AddMinutes(25), autoSubmitted: true, isLateSubmission: true);
        attempt.Score.Should().Be(8.0m);
        attempt.Status.Should().Be(AttemptStatus.Submitted);
        attempt.ActiveSlot.Should().Be(slotAfterFirst);
    }

    [Fact]
    public void RecordSuspiciousActivity_FlagsAttemptOnceThresholdReached()
    {
        var attempt = StartSampleAttempt();

        attempt.RecordSuspiciousActivity(SuspiciousEventType.TabSwitch, "Tab 1", Now.AddMinutes(1), flagThreshold: 3);
        attempt.RecordSuspiciousActivity(SuspiciousEventType.FullscreenExit, "Esc", Now.AddMinutes(2), flagThreshold: 3);
        attempt.FlaggedForReview.Should().BeFalse();

        attempt.RecordSuspiciousActivity(SuspiciousEventType.TabSwitch, "Tab 2", Now.AddMinutes(3), flagThreshold: 3);
        attempt.SuspiciousEventCount.Should().Be(3);
        attempt.FlaggedForReview.Should().BeTrue();
    }
}
