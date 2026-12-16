using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.ParentPortal;

internal sealed record ParentChildLinkInfo(
    Guid LinkId,
    Guid StudentId,
    string Relationship,
    bool ShareGradesConsent,
    bool ShareAttendanceConsent,
    bool ShareScheduleConsent,
    DateTimeOffset? ConsentUpdatedAt);

/// <summary>
/// Centralized data-scoping and consent helper for Parent users.
/// Ensures Parents only ever access linked children within the current tenant,
/// strictly respecting per-child consent flags and enrollment boundaries.
/// </summary>
internal static class ParentScopeHelper
{
    public static async Task<List<ParentChildLinkInfo>> GetLinkedChildrenAsync(
        IAppDbContext dbContext,
        Guid parentId,
        CancellationToken cancellationToken) =>
        await dbContext.ParentStudentLinks
            .AsNoTracking()
            .Where(l => l.ParentId == parentId)
            .Select(l => new ParentChildLinkInfo(
                l.Id,
                l.StudentId,
                l.Relationship,
                l.StudentShareGradesConsent,
                l.StudentShareAttendanceConsent,
                l.StudentShareScheduleConsent,
                l.ConsentUpdatedAt))
            .ToListAsync(cancellationToken);

    public static async Task<ParentChildLinkInfo> RequireLinkedChildAsync(
        IAppDbContext dbContext,
        Guid parentId,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        var link = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .Where(l => l.ParentId == parentId && l.StudentId == studentId)
            .Select(l => new ParentChildLinkInfo(
                l.Id,
                l.StudentId,
                l.Relationship,
                l.StudentShareGradesConsent,
                l.StudentShareAttendanceConsent,
                l.StudentShareScheduleConsent,
                l.ConsentUpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);

        return link ?? throw new ForbiddenException("You are not linked to this student.");
    }

    public static async Task<List<Guid>> GetAccessibleClassIdsAsync(
        IAppDbContext dbContext,
        Guid parentId,
        Guid? studentIdFilter = null,
        bool requireScheduleConsent = true,
        bool includeCompleted = false,
        CancellationToken cancellationToken = default)
    {
        var links = await GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);
        var allowedStudentIds = links
            .Where(l => !studentIdFilter.HasValue || l.StudentId == studentIdFilter.Value)
            .Where(l => !requireScheduleConsent || l.ShareScheduleConsent)
            .Select(l => l.StudentId)
            .ToList();

        if (allowedStudentIds.Count == 0)
        {
            return [];
        }

        return await dbContext.Enrollments
            .AsNoTracking()
            .Where(e =>
                allowedStudentIds.Contains(e.StudentId)
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.OnHold
                    || (includeCompleted && e.Status == EnrollmentStatus.Completed)))
            .Select(e => e.ClassGroupId)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    public static async Task<bool> CanAccessClassAsync(
        IAppDbContext dbContext,
        Guid parentId,
        Guid classGroupId,
        bool requireScheduleConsent = true,
        bool includeCompleted = false,
        CancellationToken cancellationToken = default)
    {
        var links = await GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);
        var allowedStudentIds = links
            .Where(l => !requireScheduleConsent || l.ShareScheduleConsent)
            .Select(l => l.StudentId)
            .ToList();

        if (allowedStudentIds.Count == 0)
        {
            return false;
        }

        return await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.ClassGroupId == classGroupId
                    && allowedStudentIds.Contains(e.StudentId)
                    && (e.Status == EnrollmentStatus.Active
                        || e.Status == EnrollmentStatus.OnHold
                        || (includeCompleted && e.Status == EnrollmentStatus.Completed)),
                cancellationToken);
    }

    public static bool IsExamResultVisible(
        ResultVisibilityPolicy resultPolicy,
        DateTimeOffset? endsAt,
        DateTimeOffset? resultsPublishedAt,
        DateTimeOffset now) =>
        resultsPublishedAt.HasValue
        || resultPolicy switch
        {
            ResultVisibilityPolicy.Immediate => true,
            ResultVisibilityPolicy.AfterExamCloses => !endsAt.HasValue || now >= endsAt.Value,
            ResultVisibilityPolicy.Hidden => false,
            _ => false,
        };
}
