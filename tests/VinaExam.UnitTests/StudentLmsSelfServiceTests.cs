using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.UnitTests;

public sealed class StudentLmsSelfServiceTests
{
    [Fact]
    public void LeaveRequest_ResolvesOnceAndRejectsSecondResolution()
    {
        var now = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        var req = StudentLeaveRequest.Create(Guid.NewGuid(), Guid.NewGuid(), "Medical appointment", makeupPreference: "Saturday morning");

        req.Status.Should().Be(StudentRequestStatus.Pending);
        req.Resolve(approve: true, Guid.NewGuid(), "Approved for Saturday makeup", now);
        req.Status.Should().Be(StudentRequestStatus.Approved);

        var act = () => req.Resolve(approve: false, Guid.NewGuid(), "Late change", now.AddMinutes(5));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void EnrollmentRequest_ValidatesRequiredClassIdsByRequestType()
    {
        var studentId = Guid.NewGuid();
        var actEnroll = () => StudentEnrollmentRequest.Create(studentId, EnrollmentRequestType.Enroll, null, null, null);
        actEnroll.Should().Throw<DomainException>();

        var actTransfer = () => StudentEnrollmentRequest.Create(studentId, EnrollmentRequestType.Transfer, Guid.NewGuid(), null, "Schedule clash");
        actTransfer.Should().Throw<DomainException>();

        var valid = StudentEnrollmentRequest.Create(studentId, EnrollmentRequestType.Transfer, Guid.NewGuid(), Guid.NewGuid(), "Schedule clash");
        valid.Status.Should().Be(StudentRequestStatus.Pending);
    }

    [Fact]
    public void ClassFeedbackSurvey_ComputesDeterministicAnonymousHashAndEnforcesRatingRange()
    {
        var tenantId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var h1 = ClassFeedbackSurvey.ComputeAnonymousHash(tenantId, classId, studentId);
        var h2 = ClassFeedbackSurvey.ComputeAnonymousHash(tenantId, classId, studentId);
        h1.Should().Be(h2);
        h1.Length.Should().Be(64);
        h1.Should().NotContain(studentId.ToString());

        var bad = () => ClassFeedbackSurvey.Create(tenantId, classId, studentId, 6, "Great", now);
        bad.Should().Throw<DomainException>();
    }

    [Fact]
    public void AssignmentSubmission_AllowsResubmitBeforeGradingAndBlocksAfterGrading()
    {
        var dueAt = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var sub = AssignmentSubmission.Submit(Guid.NewGuid(), Guid.NewGuid(), dueAt, true, dueAt.AddDays(-1), "Draft 1", null);

        sub.Resubmit(dueAt, true, dueAt.AddHours(-2), "Draft 2 revised", "https://files.example/hw.pdf");
        sub.TextContent.Should().Be("Draft 2 revised");
        sub.FileUrl.Should().Be("https://files.example/hw.pdf");

        sub.Grade(9m, 10m, "Well done", Guid.NewGuid(), dueAt.AddHours(1));
        var act = () => sub.Resubmit(dueAt, true, dueAt.AddHours(2), "Draft 3", null);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Assignment_AreGradesVisibleToStudent_RespectsImmediateManualBatchAndScheduledPolicies()
    {
        var now = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var classId = Guid.NewGuid();
        var teacherId = Guid.NewGuid();

        var immediate = Assignment.Create(
            classId, "Immediate HW", now.AddDays(1), 10m, true, teacherId,
            gradeReleasePolicy: AssignmentGradeReleasePolicy.Immediate);
        immediate.AreGradesVisibleToStudent(now).Should().BeTrue();

        var manual = Assignment.Create(
            classId, "Manual HW", now.AddDays(1), 10m, true, teacherId,
            gradeReleasePolicy: AssignmentGradeReleasePolicy.ManualBatch);
        manual.AreGradesVisibleToStudent(now).Should().BeFalse();
        manual.PublishGrades(now);
        manual.AreGradesVisibleToStudent(now).Should().BeTrue();

        var scheduled = Assignment.Create(
            classId, "Scheduled HW", now.AddDays(1), 10m, true, teacherId,
            gradeReleasePolicy: AssignmentGradeReleasePolicy.Scheduled,
            gradesPublishedAt: now.AddHours(2));
        scheduled.AreGradesVisibleToStudent(now).Should().BeFalse();
        scheduled.AreGradesVisibleToStudent(now.AddHours(2)).Should().BeTrue();
    }

    [Fact]
    public void Assignment_ComputeLatePenalty_CalculatesDailyPenaltyAndCapsAtRawScore()
    {
        var dueAt = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var asg = Assignment.Create(
            Guid.NewGuid(), "Essay", dueAt, 10m, true, Guid.NewGuid(),
            latePenaltyPercentPerDay: 10m);

        asg.ComputeLatePenalty(dueAt.AddMinutes(-1), 8m).Should().Be(0m);
        asg.ComputeLatePenalty(dueAt.AddHours(1), 8m).Should().Be(0.8m);
        asg.ComputeLatePenalty(dueAt.AddDays(2).AddMinutes(5), 8m).Should().Be(2.4m);
        asg.ComputeLatePenalty(dueAt.AddDays(15), 8m).Should().Be(8m);
    }
}
