using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.CourseContent;

/// <summary>
/// The single definition of "may a learner or parent know this content exists?". Every student or parent query
/// over materials, assignments or exams must go through these filters instead of repeating the conditions
/// (repeating them is how archived materials leaked before). Per-student locks (prerequisites, groups) are added
/// by <see cref="LearnerContentLocks"/>.
/// </summary>
public static class ClassContentVisibility
{
    public static IQueryable<LearningMaterial> VisibleToLearners(
        this IQueryable<LearningMaterial> materials,
        IAppDbContext dbContext,
        DateTimeOffset now) =>
        materials.Where(m => !m.IsArchived
            && (m.UnlockAt == null || m.UnlockAt <= now)
            && !BlockedItems(dbContext, now).Any(i =>
                i.Type == ContentItemType.Material && i.ReferenceId == m.Id));

    public static IQueryable<Assignment> VisibleToLearners(
        this IQueryable<Assignment> assignments,
        IAppDbContext dbContext,
        DateTimeOffset now) =>
        assignments.Where(a => !a.IsArchived
            && !a.IsDraft
            && (a.OpensAt == null || a.OpensAt <= now)
            && !BlockedItems(dbContext, now).Any(i =>
                i.Type == ContentItemType.Assignment && i.ReferenceId == a.Id));

    /// <summary>Also drops assignments given only to other students or groups.</summary>
    public static IQueryable<Assignment> VisibleToStudent(
        this IQueryable<Assignment> assignments,
        IAppDbContext dbContext,
        Guid studentId,
        DateTimeOffset now) =>
        assignments
            .VisibleToLearners(dbContext, now)
            .Where(a => !a.OnlyForOverrides || dbContext.AssignmentOverrides.Any(o =>
                o.AssignmentId == a.Id
                && (o.StudentId == studentId
                    || dbContext.ClassStudyGroupMembers.Any(m => m.StudyGroupId == o.StudyGroupId && m.StudentId == studentId))));

    /// <summary>Which of these students received the assignments that are not for the whole class.</summary>
    public static async Task<HashSet<(Guid AssignmentId, Guid StudentId)>> GetRestrictedAudienceAsync(
        IAppDbContext dbContext,
        IEnumerable<Assignment> assignments,
        IReadOnlyCollection<Guid> studentIds,
        CancellationToken cancellationToken)
    {
        var ids = assignments.Where(a => a.OnlyForOverrides).Select(a => a.Id).ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var direct = await dbContext.AssignmentOverrides.AsNoTracking()
            .Where(o => ids.Contains(o.AssignmentId) && o.StudentId != null && studentIds.Contains(o.StudentId.Value))
            .Select(o => new { o.AssignmentId, StudentId = o.StudentId!.Value })
            .ToListAsync(cancellationToken);
        var viaGroup = await (
            from o in dbContext.AssignmentOverrides.AsNoTracking()
            join m in dbContext.ClassStudyGroupMembers.AsNoTracking() on o.StudyGroupId equals m.StudyGroupId
            where ids.Contains(o.AssignmentId) && studentIds.Contains(m.StudentId)
            select new { o.AssignmentId, m.StudentId })
            .ToListAsync(cancellationToken);
        return direct.Concat(viaGroup).Select(x => (x.AssignmentId, x.StudentId)).ToHashSet();
    }

    /// <summary>
    /// Published exams this student may take: public ones, ones assigned to them personally, and ones assigned to
    /// one of <paramref name="classIds"/> where the course page does not hide them. An exam shared by two classes
    /// stays visible through the class that shows it.
    /// </summary>
    public static IQueryable<Exam> VisibleToStudent(
        this IQueryable<Exam> exams,
        IAppDbContext dbContext,
        Guid studentId,
        IReadOnlyCollection<Guid> classIds,
        DateTimeOffset now) =>
        exams.Where(e => e.IsPublished && !e.IsArchived && !e.IsTemplate)
            .Where(e =>
                (e.AssignedClassGroupId == null && !dbContext.ExamAssignments.Any(a => a.ExamId == e.Id))
                || dbContext.ExamAssignments.Any(a => a.ExamId == e.Id && a.StudentId == studentId)
                || (e.AssignedClassGroupId != null
                    && classIds.Contains(e.AssignedClassGroupId.Value)
                    && !BlockedItems(dbContext, now).Any(i =>
                        i.Type == ContentItemType.Exam && i.ReferenceId == e.Id && i.ClassGroupId == e.AssignedClassGroupId))
                || dbContext.ExamAssignments.Any(a =>
                    a.ExamId == e.Id
                    && a.ClassGroupId != null
                    && classIds.Contains(a.ClassGroupId.Value)
                    && !BlockedItems(dbContext, now).Any(i =>
                        i.Type == ContentItemType.Exam && i.ReferenceId == e.Id && i.ClassGroupId == a.ClassGroupId)));

    /// <summary>Course items that are hidden, not open yet or already closed, directly or through their section.</summary>
    public static IQueryable<ClassContentItem> BlockedItems(IAppDbContext dbContext, DateTimeOffset now) =>
        from i in dbContext.ClassContentItems
        join s in dbContext.ClassContentSections on i.SectionId equals s.Id
        where i.Visibility == ContentVisibility.Hidden
            || s.IsHidden
            || (s.AvailableFrom != null && s.AvailableFrom > now)
            || (i.AvailableFrom != null && i.AvailableFrom > now)
            || (i.AvailableUntil != null && i.AvailableUntil <= now)
        select i;
}
