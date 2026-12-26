using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Lms;
using VinaExam.Domain.Attempts;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.ParentPortal;

// ---------------------------------------------------------------------------
// 1. Module 6: Parent Classes, Announcements, Materials & Assignments (Read-Only)
// ---------------------------------------------------------------------------

public sealed record ParentEnrolledClassDto(
    Guid ClassGroupId,
    string Code,
    string Name,
    string CourseName,
    string TeacherName,
    Guid StudentId,
    string StudentName,
    EnrollmentStatus EnrollmentStatus,
    DateOnly StartDate,
    DateOnly? EndDate);

public sealed record ParentClassAnnouncementDto(
    Guid Id,
    Guid ClassGroupId,
    string ClassName,
    string AuthorName,
    string Title,
    string Content,
    bool IsPinned,
    DateTimeOffset CreatedAt);

public sealed record ParentLearningMaterialDto(
    Guid Id,
    Guid ClassGroupId,
    string ClassName,
    string ChapterName,
    string Title,
    MaterialType Type,
    string Url,
    string? Description,
    DateTimeOffset CreatedAt);

public sealed record ParentAssignmentProgressDto(
    Guid AssignmentId,
    Guid ClassGroupId,
    string ClassName,
    Guid StudentId,
    string StudentName,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    decimal MaxScore,
    AssignmentSubmissionStatus SubmissionStatus,
    DateTimeOffset? SubmittedAt,
    bool IsOverdue,
    decimal? PublishedScore,
    string? PublishedFeedback,
    bool GradeHiddenByConsent,
    bool GradeNotYetPublished);

public sealed record ParentLearningOverviewDto(
    bool ScheduleConsentRevoked,
    int TotalAssignments,
    int CompletedAssignments,
    int UpcomingAssignments,
    int OverdueAssignments,
    int GradedAssignments,
    IReadOnlyList<ParentEnrolledClassDto> Classes,
    IReadOnlyList<ParentClassAnnouncementDto> Announcements,
    IReadOnlyList<ParentLearningMaterialDto> Materials,
    IReadOnlyList<ParentAssignmentProgressDto> Assignments);

public sealed record GetParentLearningOverviewQuery(
    Guid? StudentId = null,
    Guid? ClassGroupId = null) : IRequest<ParentLearningOverviewDto>;

internal sealed class GetParentLearningOverviewQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetParentLearningOverviewQuery, ParentLearningOverviewDto>
{
    public async Task<ParentLearningOverviewDto> Handle(
        GetParentLearningOverviewQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();
        var links = await ParentScopeHelper.GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);

        if (request.StudentId.HasValue)
        {
            var single = links.SingleOrDefault(l => l.StudentId == request.StudentId.Value)
                ?? throw new ForbiddenException("You are not linked to this student.");
            if (!single.ShareScheduleConsent)
            {
                return new ParentLearningOverviewDto(true, 0, 0, 0, 0, 0, [], [], [], []);
            }

            links = [single];
        }

        var scheduleLinks = links.Where(l => l.ShareScheduleConsent).ToList();
        if (scheduleLinks.Count == 0)
        {
            return new ParentLearningOverviewDto(
                ScheduleConsentRevoked: links.Count > 0,
                0,
                0,
                0,
                0,
                0,
                [],
                [],
                [],
                []);
        }

        var gradeConsentByStudent = scheduleLinks.ToDictionary(l => l.StudentId, l => l.ShareGradesConsent);
        var studentIds = scheduleLinks.Select(l => l.StudentId).ToList();

        var enrollmentsRaw = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on c.TeacherId equals t.Id
            join s in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals s.Id
            where studentIds.Contains(e.StudentId)
                && (e.Status == EnrollmentStatus.Active
                    || e.Status == EnrollmentStatus.OnHold
                    || e.Status == EnrollmentStatus.Completed)
            select new ParentEnrolledClassDto(
                c.Id,
                c.Code,
                c.Name,
                c.Course.Name,
                t.FullName,
                s.Id,
                s.FullName,
                e.Status,
                c.StartDate,
                c.EndDate))
            .ToListAsync(cancellationToken);

        var filteredEnrollments = request.ClassGroupId.HasValue
            ? enrollmentsRaw.Where(e => e.ClassGroupId == request.ClassGroupId.Value).ToList()
            : enrollmentsRaw;

        var classIds = filteredEnrollments.Select(e => e.ClassGroupId).Distinct().ToList();
        if (classIds.Count == 0)
        {
            return new ParentLearningOverviewDto(false, 0, 0, 0, 0, 0, enrollmentsRaw, [], [], []);
        }

        var classNameMap = filteredEnrollments
            .GroupBy(e => e.ClassGroupId)
            .ToDictionary(g => g.Key, g => g.First().Name);

        var announcements = await (
            from a in dbContext.ClassAnnouncements.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.AuthorUserId equals u.Id
            where classIds.Contains(a.ClassGroupId)
                && !a.IsArchived
                && (a.ScheduledPublishAt == null || a.ScheduledPublishAt <= now)
            orderby a.IsPinned descending, a.CreatedAt descending
            select new
            {
                a.Id,
                a.ClassGroupId,
                AuthorName = u.FullName,
                a.Title,
                a.Content,
                a.IsPinned,
                a.CreatedAt,
            })
            .Take(50)
            .ToListAsync(cancellationToken);

        var announcementDtos = announcements
            .Select(a => new ParentClassAnnouncementDto(
                a.Id,
                a.ClassGroupId,
                classNameMap.GetValueOrDefault(a.ClassGroupId, string.Empty),
                a.AuthorName,
                a.Title,
                a.Content,
                a.IsPinned,
                a.CreatedAt))
            .ToList();

        var materials = await dbContext.LearningMaterials
            .AsNoTracking()
            .Where(m => classIds.Contains(m.ClassGroupId))
            .VisibleToLearners(dbContext, now)
            .OrderBy(m => m.ChapterName)
            .ThenByDescending(m => m.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        var materialDtos = materials
            .Select(m => new ParentLearningMaterialDto(
                m.Id,
                m.ClassGroupId,
                classNameMap.GetValueOrDefault(m.ClassGroupId, string.Empty),
                m.ChapterName,
                m.Title,
                m.Type,
                m.Url,
                m.Description,
                m.CreatedAt))
            .ToList();

        var assignments = await dbContext.Assignments
            .AsNoTracking()
            .Where(a => classIds.Contains(a.ClassGroupId))
            .VisibleToLearners(dbContext, now)
            .OrderByDescending(a => a.DueAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var submissions = assignmentIds.Count == 0
            ? []
            : await dbContext.AssignmentSubmissions
                .AsNoTracking()
                .Where(s => assignmentIds.Contains(s.AssignmentId) && studentIds.Contains(s.StudentId))
                .Select(s => new
                {
                    s.AssignmentId,
                    s.StudentId,
                    s.Status,
                    s.SubmittedAt,
                    s.Score,
                    s.Feedback,
                    s.IsGradePublished,
                })
                .ToListAsync(cancellationToken);

        var audience = await ClassContentVisibility.GetRestrictedAudienceAsync(dbContext, assignments, studentIds, cancellationToken);
        var subLookup = submissions.ToDictionary(s => (s.AssignmentId, s.StudentId));
        var enrollmentsByClass = filteredEnrollments.ToLookup(e => e.ClassGroupId);

        var assignmentProgress = new List<ParentAssignmentProgressDto>();
        foreach (var a in assignments)
        {
            var gradesVisibleForAssignment = a.AreGradesVisibleToStudent(now);
            foreach (var enr in enrollmentsByClass[a.ClassGroupId])
            {
                if (a.OnlyForOverrides && !audience.Contains((a.Id, enr.StudentId)))
                {
                    continue;
                }

                subLookup.TryGetValue((a.Id, enr.StudentId), out var sub);
                var status = sub?.Status ?? AssignmentSubmissionStatus.NotSubmitted;
                var isOverdue = status == AssignmentSubmissionStatus.NotSubmitted && a.DueAt < now;
                var canSeeGrades = gradeConsentByStudent.GetValueOrDefault(enr.StudentId, false);
                var hasGradedSub = sub is not null && sub.Status == AssignmentSubmissionStatus.Graded;
                var gradePublished = gradesVisibleForAssignment && (sub?.IsGradePublished ?? false);

                decimal? publishedScore = null;
                string? publishedFeedback = null;
                if (hasGradedSub && canSeeGrades && gradePublished)
                {
                    publishedScore = sub!.Score;
                    publishedFeedback = sub.Feedback;
                }

                assignmentProgress.Add(new ParentAssignmentProgressDto(
                    a.Id,
                    a.ClassGroupId,
                    enr.Name,
                    enr.StudentId,
                    enr.StudentName,
                    a.Title,
                    a.Description,
                    a.DueAt,
                    a.MaxScore,
                    status,
                    sub?.SubmittedAt,
                    isOverdue,
                    publishedScore,
                    publishedFeedback,
                    GradeHiddenByConsent: hasGradedSub && !canSeeGrades,
                    GradeNotYetPublished: hasGradedSub && canSeeGrades && !gradePublished));
            }
        }

        var completedCount = assignmentProgress.Count(x => x.SubmissionStatus != AssignmentSubmissionStatus.NotSubmitted);
        var overdueCount = assignmentProgress.Count(x => x.IsOverdue);
        var upcomingCount = assignmentProgress.Count(x => x.SubmissionStatus == AssignmentSubmissionStatus.NotSubmitted && !x.IsOverdue);
        var gradedCount = assignmentProgress.Count(x => x.PublishedScore.HasValue);

        return new ParentLearningOverviewDto(
            ScheduleConsentRevoked: false,
            assignmentProgress.Count,
            completedCount,
            upcomingCount,
            overdueCount,
            gradedCount,
            enrollmentsRaw,
            announcementDtos,
            materialDtos,
            assignmentProgress);
    }
}

// ---------------------------------------------------------------------------
// 2. Module 7: Parent Exam Results & Score Trend
// ---------------------------------------------------------------------------

public sealed record ParentExamResultItemDto(
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    Guid StudentId,
    string StudentName,
    string? SubjectName,
    Guid? ClassGroupId,
    string? ClassName,
    decimal Score,
    decimal MaxScore,
    decimal Percent,
    bool IsPassed,
    DateTimeOffset SubmittedAt);

public sealed record ParentExamResultsOverviewDto(
    bool GradesConsentRevoked,
    int TotalExams,
    int PassedCount,
    decimal AveragePercent,
    IReadOnlyList<ParentExamResultItemDto> Results);

public sealed record GetParentExamResultsQuery(
    Guid? StudentId = null,
    Guid? ClassGroupId = null) : IRequest<ParentExamResultsOverviewDto>;

internal sealed class GetParentExamResultsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetParentExamResultsQuery, ParentExamResultsOverviewDto>
{
    public async Task<ParentExamResultsOverviewDto> Handle(
        GetParentExamResultsQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();
        var links = await ParentScopeHelper.GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);

        if (request.StudentId.HasValue)
        {
            var single = links.SingleOrDefault(l => l.StudentId == request.StudentId.Value)
                ?? throw new ForbiddenException("You are not linked to this student.");
            if (!single.ShareGradesConsent)
            {
                return new ParentExamResultsOverviewDto(true, 0, 0, 0m, []);
            }

            links = [single];
        }

        var consentedIds = links.Where(l => l.ShareGradesConsent).Select(l => l.StudentId).ToList();
        if (consentedIds.Count == 0)
        {
            return new ParentExamResultsOverviewDto(
                GradesConsentRevoked: links.Count > 0,
                0,
                0,
                0m,
                []);
        }

        var query = from a in dbContext.ExamAttempts.AsNoTracking()
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.StudentId equals u.Id
                    where consentedIds.Contains(a.StudentId)
                        && a.Status != AttemptStatus.InProgress
                        && (a.Exam.ResultsPublishedAt != null
                            || a.Exam.ResultPolicy == ResultVisibilityPolicy.Immediate
                            || (a.Exam.ResultPolicy == ResultVisibilityPolicy.AfterExamCloses
                                && (a.Exam.EndsAt == null || a.Exam.EndsAt <= now)))
                    select new
                    {
                        a.Id,
                        a.ExamId,
                        ExamTitle = a.Exam.Title,
                        a.StudentId,
                        StudentName = u.FullName,
                        SubjectName = a.Exam.Subject.Name,
                        ClassGroupId = a.Exam.AssignedClassGroupId,
                        Score = a.Score ?? 0m,
                        a.MaxScore,
                        IsPassed = a.IsPassed ?? false,
                        SubmittedAt = a.SubmittedAt ?? a.CreatedAt,
                    };

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(x => x.ClassGroupId == request.ClassGroupId.Value);
        }

        var rows = await query
            .OrderByDescending(x => x.SubmittedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        var classIds = rows.Where(r => r.ClassGroupId.HasValue).Select(r => r.ClassGroupId!.Value).Distinct().ToList();
        var classNames = classIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.ClassGroups
                .AsNoTracking()
                .Where(c => classIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var results = rows.Select(r =>
        {
            var pct = r.MaxScore > 0m ? Math.Round(r.Score / r.MaxScore * 100m, 1, MidpointRounding.AwayFromZero) : 0m;
            return new ParentExamResultItemDto(
                r.Id,
                r.ExamId,
                r.ExamTitle,
                r.StudentId,
                r.StudentName,
                r.SubjectName,
                r.ClassGroupId,
                r.ClassGroupId.HasValue ? classNames.GetValueOrDefault(r.ClassGroupId.Value) : null,
                r.Score,
                r.MaxScore,
                pct,
                r.IsPassed,
                r.SubmittedAt);
        }).ToList();

        var total = results.Count;
        var passed = results.Count(r => r.IsPassed);
        var avgPct = total == 0 ? 0m : Math.Round(results.Average(r => r.Percent), 1, MidpointRounding.AwayFromZero);

        return new ParentExamResultsOverviewDto(
            GradesConsentRevoked: false,
            total,
            passed,
            avgPct,
            results);
    }
}

// ---------------------------------------------------------------------------
// 3. Module 8: Parent Published Report Cards & PDF Export
// ---------------------------------------------------------------------------

public sealed record ParentReportCardDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string PeriodLabel,
    decimal? AttendanceScore10,
    decimal? AssignmentScore10,
    decimal? ExamScore10,
    decimal? ProgressScore10,
    decimal? FinalScore10,
    decimal? AttendanceRatePercent,
    string? TeacherRemark,
    DateTimeOffset PublishedAt,
    bool AttendanceHiddenByConsent);

public sealed record ParentReportCardsOverviewDto(
    bool GradesConsentRevoked,
    bool CanDownloadPdf,
    IReadOnlyList<ParentReportCardDto> ReportCards);

public sealed record GetParentReportCardsQuery(
    Guid? StudentId = null,
    string? Period = null) : IRequest<ParentReportCardsOverviewDto>;

internal sealed class GetParentReportCardsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IEntitlementService entitlements) : IRequestHandler<GetParentReportCardsQuery, ParentReportCardsOverviewDto>
{
    public async Task<ParentReportCardsOverviewDto> Handle(
        GetParentReportCardsQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var links = await ParentScopeHelper.GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);

        var entitlementSnapshot = await entitlements.GetCurrentEntitlementsAsync(cancellationToken);
        var canDownloadPdf = entitlementSnapshot.Features.Contains("certificates.pdf", StringComparer.OrdinalIgnoreCase);

        if (request.StudentId.HasValue)
        {
            var single = links.SingleOrDefault(l => l.StudentId == request.StudentId.Value)
                ?? throw new ForbiddenException("You are not linked to this student.");
            if (!single.ShareGradesConsent)
            {
                return new ParentReportCardsOverviewDto(true, canDownloadPdf, []);
            }

            links = [single];
        }

        var consentedLinks = links.Where(l => l.ShareGradesConsent).ToList();
        if (consentedLinks.Count == 0)
        {
            return new ParentReportCardsOverviewDto(
                GradesConsentRevoked: links.Count > 0,
                canDownloadPdf,
                []);
        }

        var consentedIds = consentedLinks.Select(l => l.StudentId).ToList();
        var attendanceConsentMap = consentedLinks.ToDictionary(l => l.StudentId, l => l.ShareAttendanceConsent);

        var query = from rc in dbContext.StudentReportCards.AsNoTracking()
                    join c in dbContext.ClassGroups.AsNoTracking() on rc.ClassGroupId equals c.Id
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on rc.StudentId equals u.Id
                    where consentedIds.Contains(rc.StudentId) && rc.Status == ReportCardStatus.Published
                    select new
                    {
                        rc,
                        ClassCode = c.Code,
                        ClassName = c.Name,
                        StudentName = u.FullName,
                    };

        if (!string.IsNullOrWhiteSpace(request.Period))
        {
            var period = request.Period.Trim();
            query = query.Where(x => x.rc.PeriodLabel == period);
        }

        var rows = await query
            .OrderByDescending(x => x.rc.PublishedAt ?? x.rc.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        var items = rows.Select(x =>
        {
            var showAttendance = attendanceConsentMap.GetValueOrDefault(x.rc.StudentId, false);
            return new ParentReportCardDto(
                x.rc.Id,
                x.rc.StudentId,
                x.StudentName,
                x.rc.ClassGroupId,
                x.ClassCode,
                x.ClassName,
                x.rc.PeriodLabel,
                showAttendance ? x.rc.AttendanceScore10 : null,
                x.rc.AssignmentScore10,
                x.rc.ExamScore10,
                x.rc.ProgressScore10,
                x.rc.FinalScore10,
                showAttendance ? x.rc.AttendanceRatePercent : null,
                x.rc.TeacherRemark,
                x.rc.PublishedAt ?? x.rc.CreatedAt,
                AttendanceHiddenByConsent: !showAttendance);
        }).ToList();

        return new ParentReportCardsOverviewDto(false, canDownloadPdf, items);
    }
}

public sealed record DownloadParentReportCardPdfQuery(Guid ReportCardId) : IRequest<StudentReportCardPdfResultDto>;

internal sealed class DownloadParentReportCardPdfQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IEntitlementService entitlements,
    IPdfDocumentGenerator pdfGenerator) : IRequestHandler<DownloadParentReportCardPdfQuery, StudentReportCardPdfResultDto>
{
    public async Task<StudentReportCardPdfResultDto> Handle(
        DownloadParentReportCardPdfQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        // Strictly enforce backend Pro entitlement for PDF export
        await entitlements.EnsureFeatureAsync("certificates.pdf", cancellationToken);

        var row = await (
            from rc in dbContext.StudentReportCards.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on rc.ClassGroupId equals c.Id
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on rc.StudentId equals u.Id
            where rc.Id == request.ReportCardId && rc.Status == ReportCardStatus.Published
            select new
            {
                rc,
                ClassCode = c.Code,
                ClassName = c.Name,
                StudentName = u.FullName,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Published report card '{request.ReportCardId}' was not found.");

        var link = await ParentScopeHelper.RequireLinkedChildAsync(dbContext, parentId, row.rc.StudentId, cancellationToken);
        if (!link.ShareGradesConsent)
        {
            throw new ForbiddenException("Student has not granted consent to share grades and report cards.");
        }

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new { t.Name, t.AccentColor })
            .FirstOrDefaultAsync(cancellationToken);

        var pdfBytes = pdfGenerator.GenerateStudentReportCardPdf(new StudentReportCardDocumentModel(
            tenant?.Name ?? "VinaExam",
            tenant?.AccentColor,
            TenantLogoBytes: null,
            row.StudentName,
            row.ClassName,
            row.ClassCode,
            row.rc.PeriodLabel,
            link.ShareAttendanceConsent ? row.rc.AttendanceScore10 : 0m,
            row.rc.AssignmentScore10,
            row.rc.ExamScore10,
            row.rc.ProgressScore10,
            row.rc.FinalScore10,
            link.ShareAttendanceConsent ? row.rc.AttendanceRatePercent : 0m,
            row.rc.TeacherRemark,
            row.rc.PublishedAt ?? row.rc.CreatedAt));

        var safeCode = new string(row.ClassCode.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_').ToArray());
        var safePeriod = new string(row.rc.PeriodLabel.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_').ToArray());
        var fileName = $"report-card-{(string.IsNullOrEmpty(safeCode) ? "class" : safeCode)}-{(string.IsNullOrEmpty(safePeriod) ? "term" : safePeriod)}.pdf";

        return new StudentReportCardPdfResultDto(pdfBytes, fileName);
    }
}
