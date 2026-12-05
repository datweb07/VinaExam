using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

/// <summary>
/// Half-open time interval <c>[StartsAt, EndsAt)</c>.
/// Adjacent intervals (where <c>a.EndsAt == b.StartsAt</c>) do NOT overlap.
/// Works seamlessly across midnight because <see cref="DateTimeOffset"/> carries full date + offset.
/// </summary>
public readonly record struct TimeInterval
{
    public TimeInterval(DateTimeOffset startsAt, DateTimeOffset endsAt)
    {
        if (endsAt <= startsAt)
        {
            throw new DomainException("End time must be strictly after start time.");
        }

        StartsAt = startsAt;
        EndsAt = endsAt;
    }

    public DateTimeOffset StartsAt { get; }

    public DateTimeOffset EndsAt { get; }

    public bool Overlaps(TimeInterval other) =>
        StartsAt < other.EndsAt && other.StartsAt < EndsAt;
}

public sealed record ScheduledSlot(
    Guid? SessionId,
    Guid ClassroomId,
    Guid TeacherId,
    TimeInterval Interval,
    string Label);

public sealed record ScheduleConflict(
    ScheduleConflictType ConflictType,
    Guid ResourceId,
    TimeInterval ProposedInterval,
    TimeInterval ExistingInterval,
    string ExistingLabel);

/// <summary>
/// Pure domain service for generating weekly recurring schedules and detecting room, teacher,
/// and student time-interval conflicts.
/// </summary>
public static class ScheduleConflictDetector
{
    /// <summary>
    /// Generates <paramref name="totalSessions"/> recurring intervals on the specified
    /// <paramref name="daysOfWeek"/> starting on or after <paramref name="firstDate"/>.
    /// Correctly handles overnight sessions (e.g. 23:00 with a 2-hour duration ends at 01:00 next day).
    /// </summary>
    public static IReadOnlyList<TimeInterval> GenerateRecurringSessions(
        DateOnly firstDate,
        TimeOnly startTime,
        TimeSpan duration,
        TimeSpan utcOffset,
        IReadOnlyCollection<DayOfWeek> daysOfWeek,
        int totalSessions)
    {
        ArgumentNullException.ThrowIfNull(daysOfWeek);

        if (duration <= TimeSpan.Zero)
        {
            throw new DomainException("Session duration must be greater than zero.");
        }

        if (totalSessions <= 0)
        {
            throw new DomainException("Total sessions must be greater than zero.");
        }

        if (daysOfWeek.Count == 0)
        {
            throw new DomainException("At least one day of week must be selected.");
        }

        var allowedDays = daysOfWeek.ToHashSet();
        var results = new List<TimeInterval>(totalSessions);
        var currentDate = firstDate;

        while (results.Count < totalSessions)
        {
            if (allowedDays.Contains(currentDate.DayOfWeek))
            {
                var start = new DateTimeOffset(currentDate, startTime, utcOffset);
                results.Add(new TimeInterval(start, start.Add(duration)));
            }

            currentDate = currentDate.AddDays(1);
        }

        return results;
    }

    /// <summary>
    /// Detects classroom and teacher conflicts between proposed slots and existing slots
    /// (as well as pairwise conflicts within <paramref name="proposed"/>).
    /// </summary>
    public static IReadOnlyList<ScheduleConflict> FindRoomAndTeacherConflicts(
        IReadOnlyList<ScheduledSlot> proposed,
        IReadOnlyList<ScheduledSlot> existing)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        ArgumentNullException.ThrowIfNull(existing);

        var conflicts = new List<ScheduleConflict>();

        // 1. Check proposed against existing sessions.
        foreach (var p in proposed)
        {
            foreach (var e in existing)
            {
                if (p.SessionId.HasValue && e.SessionId.HasValue && p.SessionId == e.SessionId)
                {
                    continue;
                }

                if (!p.Interval.Overlaps(e.Interval))
                {
                    continue;
                }

                if (p.ClassroomId == e.ClassroomId)
                {
                    conflicts.Add(new ScheduleConflict(
                        ScheduleConflictType.Classroom,
                        p.ClassroomId,
                        p.Interval,
                        e.Interval,
                        e.Label));
                }

                if (p.TeacherId == e.TeacherId)
                {
                    conflicts.Add(new ScheduleConflict(
                        ScheduleConflictType.Teacher,
                        p.TeacherId,
                        p.Interval,
                        e.Interval,
                        e.Label));
                }
            }
        }

        // 2. Check proposed slots against each other (prevents self-overlapping batch creation).
        for (var i = 0; i < proposed.Count; i++)
        {
            for (var j = i + 1; j < proposed.Count; j++)
            {
                if (!proposed[i].Interval.Overlaps(proposed[j].Interval))
                {
                    continue;
                }

                if (proposed[i].ClassroomId == proposed[j].ClassroomId)
                {
                    conflicts.Add(new ScheduleConflict(
                        ScheduleConflictType.Classroom,
                        proposed[i].ClassroomId,
                        proposed[j].Interval,
                        proposed[i].Interval,
                        proposed[i].Label));
                }
            }
        }

        return conflicts;
    }

    /// <summary>
    /// Detects student schedule conflicts when enrolling in a class or adding sessions to an enrolled class.
    /// </summary>
    public static IReadOnlyList<ScheduleConflict> FindStudentConflicts(
        Guid studentId,
        IReadOnlyList<(TimeInterval Interval, string Label)> proposedSessions,
        IReadOnlyList<(TimeInterval Interval, string Label)> existingStudentSessions)
    {
        ArgumentNullException.ThrowIfNull(proposedSessions);
        ArgumentNullException.ThrowIfNull(existingStudentSessions);

        var conflicts = new List<ScheduleConflict>();
        foreach (var proposed in proposedSessions)
        {
            foreach (var existing in existingStudentSessions)
            {
                if (proposed.Interval.Overlaps(existing.Interval))
                {
                    conflicts.Add(new ScheduleConflict(
                        ScheduleConflictType.Student,
                        studentId,
                        proposed.Interval,
                        existing.Interval,
                        existing.Label));
                }
            }
        }

        return conflicts;
    }
}
