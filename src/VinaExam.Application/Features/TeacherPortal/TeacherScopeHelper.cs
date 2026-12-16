using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.TeacherPortal;

public enum ClassTaCapability
{
    TakeAttendance = 0,
    GradeAssignments = 1,
    ManageMaterials = 2,
    ViewRoster = 3,
    ModerateDiscussions = 4,
    EditGradebook = 5,
}

/// <summary>
/// Centralized data-scoping helper enforcing that Teacher users only access their own
/// classes (owned or assigned/substitute sessions), exams (created or assigned to their classes),
/// and students (enrolled in their classes). Admins retain full tenant-wide visibility.
/// </summary>
internal static class TeacherScopeHelper
{
    public static async Task<List<Guid>> GetAccessibleClassIdsAsync(
        IAppDbContext dbContext,
        Guid teacherId,
        CancellationToken cancellationToken)
    {
        var ownedClassIds = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.TeacherId == teacherId)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        var sessionClassIds = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.TeacherId == teacherId || s.SubstituteTeacherId == teacherId)
            .Select(s => s.ClassGroupId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var taClassIds = await dbContext.ClassTeachingAssistants
            .AsNoTracking()
            .Where(ta => ta.UserId == teacherId && ta.IsActive)
            .Select(ta => ta.ClassGroupId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (sessionClassIds.Count == 0 && taClassIds.Count == 0)
        {
            return ownedClassIds;
        }

        var set = new HashSet<Guid>(ownedClassIds);
        foreach (var id in sessionClassIds)
        {
            set.Add(id);
        }

        foreach (var id in taClassIds)
        {
            set.Add(id);
        }

        return [.. set];
    }

    public static async Task<List<Guid>> GetAccessibleExamIdsAsync(
        IAppDbContext dbContext,
        Guid teacherId,
        IReadOnlyCollection<Guid> accessibleClassIds,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Exams
            .AsNoTracking()
            .Where(e =>
                e.CreatedByTeacherId == teacherId
                || (e.AssignedClassGroupId != null && accessibleClassIds.Contains(e.AssignedClassGroupId.Value))
                || dbContext.ExamAssignments.Any(a =>
                    a.ExamId == e.Id
                    && a.ClassGroupId != null
                    && accessibleClassIds.Contains(a.ClassGroupId.Value)));

        return await query.Select(e => e.Id).ToListAsync(cancellationToken);
    }

    public static async Task<bool> CanAccessClassAsync(
        IAppDbContext dbContext,
        Guid teacherId,
        Guid classGroupId,
        CancellationToken cancellationToken)
    {
        var ownsClass = await dbContext.ClassGroups
            .AsNoTracking()
            .AnyAsync(c => c.Id == classGroupId && c.TeacherId == teacherId, cancellationToken);
        if (ownsClass)
        {
            return true;
        }

        var hasSession = await dbContext.ClassSessions
            .AsNoTracking()
            .AnyAsync(
                s => s.ClassGroupId == classGroupId
                    && (s.TeacherId == teacherId || s.SubstituteTeacherId == teacherId),
                cancellationToken);
        if (hasSession)
        {
            return true;
        }

        return await dbContext.ClassTeachingAssistants
            .AsNoTracking()
            .AnyAsync(ta => ta.ClassGroupId == classGroupId && ta.UserId == teacherId && ta.IsActive, cancellationToken);
    }

    public static async Task<bool> HasClassPermissionAsync(
        IAppDbContext dbContext,
        Guid userId,
        bool isAdmin,
        Guid classGroupId,
        ClassTaCapability capability,
        CancellationToken cancellationToken)
    {
        if (isAdmin)
        {
            return true;
        }

        var ownsClass = await dbContext.ClassGroups
            .AsNoTracking()
            .AnyAsync(c => c.Id == classGroupId && c.TeacherId == userId, cancellationToken);
        if (ownsClass)
        {
            return true;
        }

        var hasSession = await dbContext.ClassSessions
            .AsNoTracking()
            .AnyAsync(
                s => s.ClassGroupId == classGroupId
                    && (s.TeacherId == userId || s.SubstituteTeacherId == userId),
                cancellationToken);
        if (hasSession)
        {
            return true;
        }

        var ta = await dbContext.ClassTeachingAssistants
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.ClassGroupId == classGroupId && x.UserId == userId && x.IsActive, cancellationToken);
        if (ta is null)
        {
            return false;
        }

        return capability switch
        {
            ClassTaCapability.TakeAttendance => ta.CanTakeAttendance,
            ClassTaCapability.GradeAssignments => ta.CanGradeAssignments,
            ClassTaCapability.ManageMaterials => ta.CanManageMaterials,
            ClassTaCapability.ViewRoster => ta.CanViewRoster,
            ClassTaCapability.ModerateDiscussions => ta.CanModerateDiscussions,
            ClassTaCapability.EditGradebook => ta.CanEditGradebook,
            _ => false,
        };
    }

    public static async Task<bool> CanAccessStudentAsync(
        IAppDbContext dbContext,
        Guid teacherId,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        var accessibleClassIds = await GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
        if (accessibleClassIds.Count == 0)
        {
            return false;
        }

        return await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.StudentId == studentId
                    && accessibleClassIds.Contains(e.ClassGroupId)
                    && e.Status != EnrollmentStatus.Waitlisted,
                cancellationToken);
    }
}
