using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.UnitTests.Domain.Lms;

public sealed class GradebookAndLmsLearningTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GradebookWeightConfig_RequiresSumTo100()
    {
        var act = () => GradebookWeightConfig.Create(Guid.NewGuid(), 10m, 20m, 30m, 30m);
        act.Should().Throw<DomainException>();

        var valid = GradebookWeightConfig.Create(Guid.NewGuid(), 10m, 30m, 40m, 20m);
        valid.ExamWeight.Should().Be(40m);
    }

    [Fact]
    public void GradebookCalculator_ComputesWeightedFinalScore()
    {
        // 10*0.1 + 8*0.3 + 9*0.4 + 7*0.2 = 1.0 + 2.4 + 3.6 + 1.4 = 8.4
        var final = GradebookCalculator.ComputeFinalScore(10m, 8m, 9m, 7m, 10m, 30m, 40m, 20m);
        final.Should().Be(8.40m);
    }

    [Fact]
    public void AssignmentSubmission_EnforcesLatePolicy_AndMarksLateWhenAllowed()
    {
        var dueAt = Now.AddHours(-1);

        var disallowed = () => AssignmentSubmission.Submit(
            Guid.NewGuid(), Guid.NewGuid(), dueAt, allowLateSubmission: false, Now, "Late work", null);
        disallowed.Should().Throw<DomainException>();

        var allowed = AssignmentSubmission.Submit(
            Guid.NewGuid(), Guid.NewGuid(), dueAt, allowLateSubmission: true, Now, "Late work", null);
        allowed.Status.Should().Be(AssignmentSubmissionStatus.Late);

        allowed.Grade(8.5m, 10m, "Good effort", Guid.NewGuid(), Now.AddHours(1));
        allowed.Status.Should().Be(AssignmentSubmissionStatus.Graded);
        allowed.Score.Should().Be(8.5m);
    }

    [Fact]
    public void Enrollment_Waitlist_PromotesToActive()
    {
        var e = Enrollment.CreateWaitlisted(Guid.NewGuid(), Guid.NewGuid(), Now);
        e.Status.Should().Be(EnrollmentStatus.Waitlisted);

        e.PromoteFromWaitlist();
        e.Status.Should().Be(EnrollmentStatus.Active);
    }
}
