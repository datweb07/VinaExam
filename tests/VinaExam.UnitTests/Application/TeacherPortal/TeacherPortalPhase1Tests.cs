using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using VinaExam.Api.Auth;
using VinaExam.Api.Controllers.V1;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.TeacherPortal;

public sealed class TeacherPortalPhase1Tests
{
    [Fact]
    public void ClassSession_IsAttendanceEditLocked_RespectsSevenDayWindowAndAdminUnlock()
    {
        var start = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        var end = start.AddHours(2);
        var session = ClassSession.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), start, end, "Lesson 1");

        // Within 7 days -> unlocked
        session.IsAttendanceEditLocked(end.AddDays(6).AddHours(23), windowDays: 7).Should().BeFalse();
        session.IsAttendanceEditLocked(end.AddDays(7), windowDays: 7).Should().BeFalse();

        // After 7 days -> locked
        session.IsAttendanceEditLocked(end.AddDays(7).AddMinutes(1), windowDays: 7).Should().BeTrue();

        // Admin unlocks for 24h -> unlocked until expiry, then locked again
        var adminId = Guid.NewGuid();
        var unlockAt = end.AddDays(10);
        session.UnlockAttendance(adminId, unlockAt.AddHours(24));
        session.AttendanceUnlockedByAdminId.Should().Be(adminId);
        session.IsAttendanceEditLocked(unlockAt.AddHours(12), windowDays: 7).Should().BeFalse();
        session.IsAttendanceEditLocked(unlockAt.AddHours(25), windowDays: 7).Should().BeTrue();
    }

    [Fact]
    public void AttendanceRecord_ImplementsAuditLoggedAndStoresLateEditReason_WithoutAffectingSessionStatus()
    {
        typeof(IAuditLogged).IsAssignableFrom(typeof(AttendanceRecord)).Should().BeTrue();

        var session = ClassSession.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.Zero));

        var record = AttendanceRecord.Create(session.Id, Guid.NewGuid(), AttendanceStatus.Present, "On time");
        record.Update(AttendanceStatus.Excused, "Doctor note submitted late", "Student sent medical certificate");

        record.Status.Should().Be(AttendanceStatus.Excused);
        record.LateEditReason.Should().Be("Student sent medical certificate");
        session.Status.Should().Be(ClassSessionStatus.Scheduled);
    }

    [Fact]
    public void Tenant_UpdateAttendancePolicy_ValidatesWindowBounds()
    {
        var tenant = Tenant.Create("Test Center", "test-center");
        tenant.AttendanceEditWindowDays.Should().Be(7);
        tenant.NotifyParentsOnAbsence.Should().BeTrue();

        tenant.UpdateAttendancePolicy(14, notifyParentsOnAbsence: false);
        tenant.AttendanceEditWindowDays.Should().Be(14);
        tenant.NotifyParentsOnAbsence.Should().BeFalse();

        var tooLow = () => tenant.UpdateAttendancePolicy(0, true);
        tooLow.Should().Throw<DomainException>();

        var tooHigh = () => tenant.UpdateAttendancePolicy(91, true);
        tooHigh.Should().Throw<DomainException>();
    }

    [Fact]
    public void ProgressGrade_Update_ValidatesBoundsAndUpdatesFields()
    {
        var now = new DateTimeOffset(2026, 12, 15, 8, 0, 0, TimeSpan.Zero);
        var teacherId = Guid.NewGuid();
        var grade = ProgressGrade.Create(Guid.NewGuid(), Guid.NewGuid(), "Quiz 1", 7.5m, 10m, 1m, teacherId, now, "Good");

        grade.Update("Quiz 1 (Revised)", 8.5m, 10m, 2m, teacherId, now.AddHours(1), "Rechecked Q3");
        grade.Title.Should().Be("Quiz 1 (Revised)");
        grade.Score.Should().Be(8.5m);
        grade.Weight.Should().Be(2m);
        grade.Comment.Should().Be("Rechecked Q3");

        var outOfRange = () => grade.Update("Quiz 1", 11m, 10m, 1m, teacherId, now.AddHours(2));
        outOfRange.Should().Throw<DomainException>();
    }

    [Fact]
    public void ClassesController_Phase1Endpoints_HaveExpectedAuthorizationPolicies()
    {
        var controller = typeof(ClassesController);

        controller.GetMethod(nameof(ClassesController.GetSessionAttendance))!
            .GetCustomAttribute<AuthorizeAttribute>()!.Policy.Should().Be(Policies.TeacherOrAdmin);

        controller.GetMethod(nameof(ClassesController.UnlockSessionAttendance))!
            .GetCustomAttribute<AuthorizeAttribute>()!.Policy.Should().Be(Policies.AdminOnly);

        controller.GetMethod(nameof(ClassesController.GetClassAttendanceHistory))!
            .GetCustomAttribute<AuthorizeAttribute>()!.Policy.Should().Be(Policies.TeacherOrAdmin);

        controller.GetMethod(nameof(ClassesController.GetClassGrades))!
            .GetCustomAttribute<AuthorizeAttribute>()!.Policy.Should().Be(Policies.TeacherOrAdmin);

        controller.GetMethod(nameof(ClassesController.UpdateGrade))!
            .GetCustomAttribute<AuthorizeAttribute>()!.Policy.Should().Be(Policies.TeacherOrAdmin);

        controller.GetMethod(nameof(ClassesController.BatchRecordGrades))!
            .GetCustomAttribute<AuthorizeAttribute>()!.Policy.Should().Be(Policies.TeacherOrAdmin);
    }
}
