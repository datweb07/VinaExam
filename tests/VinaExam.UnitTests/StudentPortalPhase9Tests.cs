using VinaExam.Application.Features.StudentPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.UnitTests;

public sealed class StudentPortalPhase9Tests
{
    [Fact]
    public void AssignmentExtensionRequest_Create_And_Resolve_Works()
    {
        var originalDue = DateTimeOffset.UtcNow.AddDays(1);
        var requestedDue = originalDue.AddDays(2);
        var req = AssignmentExtensionRequest.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            originalDue,
            requestedDue,
            "Family emergency");

        req.Status.Should().Be(ExtensionRequestStatus.Pending);

        var teacherId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        req.Resolve(approve: true, teacherId, "Approved for 48 hours", now);

        req.Status.Should().Be(ExtensionRequestStatus.Approved);
        req.ResolvedByTeacherId.Should().Be(teacherId);
        req.TeacherNote.Should().Be("Approved for 48 hours");

        var secondResolve = () => req.Resolve(approve: false, teacherId, "Too late", now);
        secondResolve.Should().Throw<DomainException>();
    }

    [Fact]
    public void AssignmentExtensionRequest_Rejects_RequestedDueAt_NotAfterOriginal()
    {
        var originalDue = DateTimeOffset.UtcNow.AddDays(2);
        var act = () => AssignmentExtensionRequest.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            originalDue,
            originalDue.AddMinutes(-5),
            "Need time");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void StudentSessionNote_Create_And_Update_EnforcesBounds()
    {
        var note = StudentSessionNote.Create(Guid.NewGuid(), Guid.NewGuid(), "Key concepts", "Takeaway 1");
        note.Content.Should().Be("Key concepts");
        note.KeyTakeaways.Should().Be("Takeaway 1");

        var tooLong = () => note.Update(new string('a', 4001), null);
        tooLong.Should().Throw<DomainException>();
    }

    [Fact]
    public void ParentStudentLink_DefaultsToConsented_AndCanRevokeSelectively()
    {
        var link = ParentStudentLink.Create(Guid.NewGuid(), Guid.NewGuid(), "Mother");
        link.StudentShareGradesConsent.Should().BeTrue();
        link.StudentShareAttendanceConsent.Should().BeTrue();
        link.StudentShareScheduleConsent.Should().BeTrue();

        var now = DateTimeOffset.UtcNow;
        link.UpdateStudentConsent(shareGrades: false, shareAttendance: true, shareSchedule: false, now);

        link.StudentShareGradesConsent.Should().BeFalse();
        link.StudentShareAttendanceConsent.Should().BeTrue();
        link.StudentShareScheduleConsent.Should().BeFalse();
        link.ConsentUpdatedAt.Should().Be(now);
    }

    [Fact]
    public void StudentOutcomeGoal_ValidatesPercentageBounds()
    {
        var goal = StudentOutcomeGoal.Create(Guid.NewGuid(), Guid.NewGuid(), 85.45m, new DateOnly(2027, 1, 15), "Practice weekly");
        goal.TargetPercent.Should().Be(85.4m);

        var invalidLow = () => goal.Update(0m, null, null);
        invalidLow.Should().Throw<DomainException>();

        var invalidHigh = () => goal.Update(101m, null, null);
        invalidHigh.Should().Throw<DomainException>();
    }

    [Fact]
    public void StudentSelfStudyGroup_Create_And_MinorSafetyDtoCheck()
    {
        var group = StudentSelfStudyGroup.Create(Guid.NewGuid(), Guid.NewGuid(), "Math Study Circle", "Prep for midterms", "ab12cd34", 6);
        group.JoinCode.Should().Be("AB12CD34");
        group.MaxMembers.Should().Be(6);

        var invalidCapacity = () => StudentSelfStudyGroup.Create(Guid.NewGuid(), Guid.NewGuid(), "Too big", null, "ABCD1234", 25);
        invalidCapacity.Should().Throw<DomainException>();

        // ADR-051 minor safety: SelfStudyGroupMemberDto MUST NOT expose Email or Phone
        var memberProps = typeof(SelfStudyGroupMemberDto).GetProperties().Select(p => p.Name).ToArray();
        memberProps.Should().NotContain(p => p.Contains("Email", StringComparison.OrdinalIgnoreCase));
        memberProps.Should().NotContain(p => p.Contains("Phone", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UserCalendarConnection_IsNotAuditLogged_SoOAuthTokensNeverLeakToAuditLogs()
    {
        typeof(IAuditLogged).IsAssignableFrom(typeof(UserCalendarConnection)).Should().BeFalse();
    }
}
