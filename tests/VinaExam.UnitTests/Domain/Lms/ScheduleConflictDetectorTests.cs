using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.UnitTests.Domain.Lms;

public sealed class ScheduleConflictDetectorTests
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static DateTimeOffset At(int day, int hour, int minute = 0) =>
        new(2026, 12, day, hour, minute, 0, VietnamOffset);

    [Fact]
    public void TimeInterval_AdjacentIntervals_DoNotOverlap()
    {
        var morning = new TimeInterval(At(10, 8), At(10, 10));
        var lateMorning = new TimeInterval(At(10, 10), At(10, 12));

        morning.Overlaps(lateMorning).Should().BeFalse();
        lateMorning.Overlaps(morning).Should().BeFalse();
    }

    [Fact]
    public void TimeInterval_PartialAndContainedOverlaps_ReturnTrue()
    {
        var a = new TimeInterval(At(10, 9), At(10, 11));
        var partial = new TimeInterval(At(10, 10, 30), At(10, 12));
        var contained = new TimeInterval(At(10, 9, 30), At(10, 10, 30));

        a.Overlaps(partial).Should().BeTrue();
        a.Overlaps(contained).Should().BeTrue();
        contained.Overlaps(a).Should().BeTrue();
    }

    [Fact]
    public void TimeInterval_CrossingMidnight_DetectsOverlapAndAdjacencyAccurately()
    {
        var overnight = new TimeInterval(At(10, 23), At(11, 1));      // 23:00 Day 10 -> 01:00 Day 11
        var afterMidnightOverlap = new TimeInterval(At(11, 0, 30), At(11, 2)); // 00:30 -> 02:00 Day 11
        var afterMidnightAdjacent = new TimeInterval(At(11, 1), At(11, 3));    // 01:00 -> 03:00 Day 11

        overnight.Overlaps(afterMidnightOverlap).Should().BeTrue();
        overnight.Overlaps(afterMidnightAdjacent).Should().BeFalse();
    }

    [Fact]
    public void TimeInterval_EndBeforeOrEqualStart_ThrowsDomainException()
    {
        var same = () => new TimeInterval(At(10, 10), At(10, 10));
        var reversed = () => new TimeInterval(At(10, 11), At(10, 10));

        same.Should().Throw<DomainException>();
        reversed.Should().Throw<DomainException>();
    }

    [Fact]
    public void GenerateRecurringSessions_WeeklyMonWedFri_GeneratesExactDatesAndOvernightSupport()
    {
        // 2026-12-07 is a Monday
        var sessions = ScheduleConflictDetector.GenerateRecurringSessions(
            firstDate: new DateOnly(2026, 12, 7),
            startTime: new TimeOnly(23, 0),
            duration: TimeSpan.FromHours(2),
            utcOffset: VietnamOffset,
            daysOfWeek: [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            totalSessions: 4);

        sessions.Should().HaveCount(4);
        sessions[0].StartsAt.Should().Be(new DateTimeOffset(2026, 12, 7, 23, 0, 0, VietnamOffset));
        sessions[0].EndsAt.Should().Be(new DateTimeOffset(2026, 12, 8, 1, 0, 0, VietnamOffset)); // crosses midnight
        sessions[1].StartsAt.DayOfWeek.Should().Be(DayOfWeek.Wednesday);
        sessions[2].StartsAt.DayOfWeek.Should().Be(DayOfWeek.Friday);
        sessions[3].StartsAt.Should().Be(new DateTimeOffset(2026, 12, 14, 23, 0, 0, VietnamOffset)); // next Monday
    }

    [Fact]
    public void FindRoomAndTeacherConflicts_DetectsBothClassroomAndTeacherConflicts()
    {
        var room1 = Guid.NewGuid();
        var room2 = Guid.NewGuid();
        var teacher1 = Guid.NewGuid();
        var teacher2 = Guid.NewGuid();

        ScheduledSlot[] existing =
        [
            new(Guid.NewGuid(), room1, teacher1, new TimeInterval(At(10, 18), At(10, 20)), "Class A"),
        ];

        // Same room, different teacher -> Classroom conflict
        var roomConflict = ScheduleConflictDetector.FindRoomAndTeacherConflicts(
            [new(null, room1, teacher2, new TimeInterval(At(10, 19), At(10, 21)), "Class B")],
            existing);
        roomConflict.Should().ContainSingle(c => c.ConflictType == ScheduleConflictType.Classroom);

        // Different room, same teacher -> Teacher conflict
        var teacherConflict = ScheduleConflictDetector.FindRoomAndTeacherConflicts(
            [new(null, room2, teacher1, new TimeInterval(At(10, 19), At(10, 21)), "Class C")],
            existing);
        teacherConflict.Should().ContainSingle(c => c.ConflictType == ScheduleConflictType.Teacher);

        // Adjacent time (20:00-22:00) in same room & same teacher -> NO conflict
        var backToBack = ScheduleConflictDetector.FindRoomAndTeacherConflicts(
            [new(null, room1, teacher1, new TimeInterval(At(10, 20), At(10, 22)), "Class D")],
            existing);
        backToBack.Should().BeEmpty();
    }

    [Fact]
    public void FindStudentConflicts_DetectsOverlapAcrossClasses()
    {
        var studentId = Guid.NewGuid();
        var conflicts = ScheduleConflictDetector.FindStudentConflicts(
            studentId,
            [(new TimeInterval(At(12, 19), At(12, 21)), "Target Class")],
            [(new TimeInterval(At(12, 18, 30), At(12, 19, 30)), "Existing Class")]);

        conflicts.Should().ContainSingle(c =>
            c.ConflictType == ScheduleConflictType.Student && c.ResourceId == studentId);
    }
}
