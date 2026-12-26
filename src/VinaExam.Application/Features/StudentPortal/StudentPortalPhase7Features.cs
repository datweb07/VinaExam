using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.StudentPortal;

// =========================================================================
// Phase 7.2 - Student Onboarding Checklist Status & Center Contact Info
// =========================================================================

public sealed record StudentCenterContactDto(
    string CenterName,
    string? ContactEmail,
    string? ContactPhone,
    string? Address,
    string? Website);

public sealed record StudentOnboardingStatusDto(
    bool HasJoinedClass,
    bool HasConfiguredNotifications,
    bool HasLinkedParent,
    StudentCenterContactDto CenterContact);

public sealed record GetStudentOnboardingStatusQuery : IRequest<StudentOnboardingStatusDto>;

internal sealed class GetStudentOnboardingStatusQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetStudentOnboardingStatusQuery, StudentOnboardingStatusDto>
{
    public async Task<StudentOnboardingStatusDto> Handle(
        GetStudentOnboardingStatusQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        var hasJoinedClass = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.StudentId == studentId
                    && (e.Status == EnrollmentStatus.Active
                        || e.Status == EnrollmentStatus.OnHold
                        || e.Status == EnrollmentStatus.Completed),
                cancellationToken);

        var hasConfiguredNotifications = await dbContext.NotificationPreferences
            .AsNoTracking()
            .AnyAsync(p => p.UserId == studentId, cancellationToken);

        var hasLinkedParent = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .AnyAsync(l => l.StudentId == studentId, cancellationToken);

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new
            {
                t.Name,
                t.ContactEmail,
                t.ContactPhone,
                t.Province,
                t.Website,
            })
            .FirstOrDefaultAsync(cancellationToken);

        var primaryBranchAddress = await dbContext.Branches
            .AsNoTracking()
            .Where(b => b.IsActive && !string.IsNullOrWhiteSpace(b.Address))
            .OrderBy(b => b.CreatedAt)
            .Select(b => b.Address)
            .FirstOrDefaultAsync(cancellationToken);

        var contact = new StudentCenterContactDto(
            tenant?.Name ?? "VinaExam",
            tenant?.ContactEmail,
            tenant?.ContactPhone,
            primaryBranchAddress ?? tenant?.Province,
            tenant?.Website);

        return new StudentOnboardingStatusDto(
            hasJoinedClass,
            hasConfiguredNotifications,
            hasLinkedParent,
            contact);
    }
}

// =========================================================================
// Phase 7.3 - Student Global Search (Ctrl/Cmd+K, strictly scoped to self)
// =========================================================================

public static class StudentSearchQueryValidator
{
    public const int MinQueryLength = 2;
    public const int MaxQueryLength = 80;

    public static string? NormalizeQuery(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (trimmed.Length < MinQueryLength)
        {
            return null;
        }

        return trimmed.Length > MaxQueryLength ? trimmed[..MaxQueryLength] : trimmed;
    }
}

public sealed record StudentSearchHitDto(
    string Category,
    Guid Id,
    string Title,
    string? Subtitle,
    string LinkUrl);

public sealed record StudentGlobalSearchResultDto(
    string Query,
    int TotalHits,
    IReadOnlyList<StudentSearchHitDto> Classes,
    IReadOnlyList<StudentSearchHitDto> Assignments,
    IReadOnlyList<StudentSearchHitDto> Materials,
    IReadOnlyList<StudentSearchHitDto> Exams,
    IReadOnlyList<StudentSearchHitDto> Notifications,
    IReadOnlyList<StudentSearchHitDto> Invoices);

public sealed record SearchStudentPortalQuery(
    string? Q,
    int LimitPerGroup = 5) : IRequest<StudentGlobalSearchResultDto>;

internal sealed class SearchStudentPortalQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SearchStudentPortalQuery, StudentGlobalSearchResultDto>
{
    public async Task<StudentGlobalSearchResultDto> Handle(
        SearchStudentPortalQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var normalized = StudentSearchQueryValidator.NormalizeQuery(request.Q);
        if (normalized is null)
        {
            return new StudentGlobalSearchResultDto(
                request.Q?.Trim() ?? string.Empty,
                0,
                [],
                [],
                [],
                [],
                [],
                []);
        }

        var termLower = normalized.ToLowerInvariant();
        var take = Math.Clamp(request.LimitPerGroup <= 0 ? 5 : request.LimitPerGroup, 1, 10);
        var now = timeProvider.GetUtcNow();

        // 1. Enrolled classes (source of truth for class-scoped resources)
        var enrolledClasses = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            where e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.OnHold
                    || e.Status == EnrollmentStatus.Completed)
            select new { c.Id, c.Code, c.Name })
            .ToListAsync(cancellationToken);

        var classIds = enrolledClasses.Select(c => c.Id).Distinct().ToList();
        var classNameById = enrolledClasses.ToDictionary(c => c.Id, c => c.Name);

        var classHits = enrolledClasses
            .Where(c => c.Name.Contains(normalized, StringComparison.OrdinalIgnoreCase)
                || c.Code.Contains(normalized, StringComparison.OrdinalIgnoreCase))
            .Take(take)
            .Select(c => new StudentSearchHitDto("class", c.Id, c.Name, c.Code, $"/classes/{c.Id}"))
            .ToList();

        // 2. Assignments (enrolled classes, non-archived; never exposes unpublished grades)
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates string.ToLower().Contains() to SQL LOWER/LIKE
        var assignmentHits = classIds.Count == 0
            ? new List<StudentSearchHitDto>()
            : (await dbContext.Assignments
                .AsNoTracking()
                .VisibleToStudent(dbContext, studentId, now)
                .Where(a => classIds.Contains(a.ClassGroupId)
                    && (a.Title.ToLower().Contains(termLower)
                        || (a.Description != null && a.Description.ToLower().Contains(termLower))))
                .OrderByDescending(a => a.DueAt)
                .Take(take)
                .Select(a => new { a.Id, a.Title, a.ClassGroupId })
                .ToListAsync(cancellationToken))
                .Select(a => new StudentSearchHitDto(
                    "assignment",
                    a.Id,
                    a.Title,
                    classNameById.GetValueOrDefault(a.ClassGroupId),
                    "/student/assignments"))
                .ToList();

        // 3. Learning Materials (enrolled classes, non-archived, unlocked only)
        var materialHits = classIds.Count == 0
            ? new List<StudentSearchHitDto>()
            : (await dbContext.LearningMaterials
                .AsNoTracking()
                .VisibleToLearners(dbContext, now)
                .Where(m => classIds.Contains(m.ClassGroupId)
                    && (m.Title.ToLower().Contains(termLower)
                        || m.ChapterName.ToLower().Contains(termLower)
                        || (m.Description != null && m.Description.ToLower().Contains(termLower))))
                .OrderByDescending(m => m.CreatedAt)
                .Take(take)
                .Select(m => new { m.Id, m.Title, m.ChapterName, m.ClassGroupId })
                .ToListAsync(cancellationToken))
                .Select(m => new StudentSearchHitDto(
                    "material",
                    m.Id,
                    m.Title,
                    $"{classNameById.GetValueOrDefault(m.ClassGroupId)} · {m.ChapterName}",
                    "/student/materials"))
                .ToList();

        // 4. Published Exams assigned to this student or their enrolled classes
        var assignedExamIds = await dbContext.ExamAssignments
            .AsNoTracking()
            .Where(ea => ea.StudentId == studentId
                || (ea.ClassGroupId.HasValue && classIds.Contains(ea.ClassGroupId.Value)))
            .Select(ea => ea.ExamId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var examHits = (await dbContext.Exams
            .AsNoTracking()
            .VisibleToStudent(dbContext, studentId, classIds, now)
            .Where(e => ((e.AssignedClassGroupId.HasValue && classIds.Contains(e.AssignedClassGroupId.Value))
                    || assignedExamIds.Contains(e.Id))
                && e.Title.ToLower().Contains(termLower))
            .OrderByDescending(e => e.StartsAt ?? e.CreatedAt)
            .Take(take)
            .Select(e => new { e.Id, e.Title, e.DurationMinutes })
            .ToListAsync(cancellationToken))
            .Select(e => new StudentSearchHitDto(
                "exam",
                e.Id,
                e.Title,
                $"{e.DurationMinutes} min",
                $"/student/exams/{e.Id}/prepare"))
            .ToList();

        // 5. Personal Notifications
        var notificationHits = (await dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == studentId
                && (n.Title.ToLower().Contains(termLower) || n.Message.ToLower().Contains(termLower)))
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .Select(n => new { n.Id, n.Title, n.Message, n.LinkUrl })
            .ToListAsync(cancellationToken))
            .Select(n => new StudentSearchHitDto(
                "notification",
                n.Id,
                n.Title,
                n.Message.Length > 80 ? n.Message[..77] + "..." : n.Message,
                string.IsNullOrWhiteSpace(n.LinkUrl) ? "/student/notifications" : n.LinkUrl))
            .ToList();

        // 6. Personal Invoices
        var invoiceHits = (await dbContext.Invoices
            .AsNoTracking()
            .Where(inv => inv.StudentId == studentId
                && (inv.InvoiceCode.ToLower().Contains(termLower)
                    || inv.Description.ToLower().Contains(termLower)))
            .OrderByDescending(inv => inv.CreatedAt)
            .Take(take)
            .Select(inv => new { inv.Id, inv.InvoiceCode, inv.Description, inv.Status })
            .ToListAsync(cancellationToken))
            .Select(inv => new StudentSearchHitDto(
                "invoice",
                inv.Id,
                inv.InvoiceCode,
                $"{inv.Description} ({inv.Status})",
                "/student/invoices"))
            .ToList();
#pragma warning restore CA1304, CA1311, CA1862

        var total = classHits.Count
            + assignmentHits.Count
            + materialHits.Count
            + examHits.Count
            + notificationHits.Count
            + invoiceHits.Count;

        return new StudentGlobalSearchResultDto(
            normalized,
            total,
            classHits,
            assignmentHits,
            materialHits,
            examHits,
            notificationHits,
            invoiceHits);
    }
}
