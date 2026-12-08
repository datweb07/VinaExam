using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.UnitTests.Domain;

public sealed class Phase23ClassOperationsTests
{
    [Fact]
    public void TenantHoliday_MatchesExactAndRecurringAnnualDates()
    {
        var nationalDay = TenantHoliday.Create(new DateOnly(2026, 9, 2), "Quốc Khánh", isRecurringAnnual: true);
        var oneOff = TenantHoliday.Create(new DateOnly(2026, 5, 10), "Center Maintenance", isRecurringAnnual: false);

        nationalDay.Matches(new DateOnly(2026, 9, 2)).Should().BeTrue();
        nationalDay.Matches(new DateOnly(2027, 9, 2)).Should().BeTrue();
        nationalDay.Matches(new DateOnly(2026, 9, 3)).Should().BeFalse();

        oneOff.Matches(new DateOnly(2026, 5, 10)).Should().BeTrue();
        oneOff.Matches(new DateOnly(2027, 5, 10)).Should().BeFalse();
    }

    [Fact]
    public void ClassSession_Reschedule_Substitute_AndCancelInvariants()
    {
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        var r1 = Guid.NewGuid();
        var r2 = Guid.NewGuid();
        var start = new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);

        var session = ClassSession.Create(Guid.NewGuid(), r1, t1, start, start.AddHours(2), "Lesson 1");
        session.Status.Should().Be(ClassSessionStatus.Scheduled);

        session.Reschedule(r2, start.AddDays(1), start.AddDays(1).AddHours(2), "Moved to Room 2");
        session.Status.Should().Be(ClassSessionStatus.Rescheduled);
        session.ClassroomId.Should().Be(r2);

        session.AssignSubstitute(t2, "Teacher 1 on leave");
        session.SubstituteTeacherId.Should().Be(t2);
        session.TeacherId.Should().Be(t2);

        session.Cancel("Storm warning");
        session.Status.Should().Be(ClassSessionStatus.Cancelled);

        var act = () => session.Reschedule(r1, start.AddDays(2), start.AddDays(2).AddHours(2));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Enrollment_Hold_Resume_Drop_AndTransferLifecycle()
    {
        var classA = Guid.NewGuid();
        var classB = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var enr = Enrollment.Create(classA, studentId, now);
        enr.PutOnHold(new DateOnly(2026, 8, 1), "Family travel");
        enr.Status.Should().Be(EnrollmentStatus.OnHold);
        enr.HoldUntil.Should().Be(new DateOnly(2026, 8, 1));

        enr.Resume();
        enr.Status.Should().Be(EnrollmentStatus.Active);
        enr.HoldUntil.Should().BeNull();

        enr.Drop("Transferred to Class B");
        enr.Status.Should().Be(EnrollmentStatus.Dropped);

        var transferred = Enrollment.CreateTransferred(classB, studentId, classA, now, "Requested evening schedule");
        transferred.Status.Should().Be(EnrollmentStatus.Active);
        transferred.TransferredFromClassId.Should().Be(classA);
    }

    [Fact]
    public void ContactBookEntry_AcknowledgesOnceIdempotently()
    {
        var entry = ContactBookEntry.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ContactBookCategory.Praise, "Excellent speaking progress!");
        entry.ParentAcknowledgedAt.Should().BeNull();

        var t1 = DateTimeOffset.UtcNow;
        entry.Acknowledge(t1);
        entry.Acknowledge(t1.AddHours(2));
        entry.ParentAcknowledgedAt.Should().Be(t1);
    }
}
