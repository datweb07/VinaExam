using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Application.Features.Files;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

// ---------------------------------------------------------------------------
// 1. Aggregated Assignments Across All Student Classes
// ---------------------------------------------------------------------------

/// <summary>
/// Minor-safe (ADR-051) study group member representation: exposes full name and leader flag ONLY (no email/phone).
/// </summary>
public sealed record StudentStudyGroupMemberDto(
    string FullName,
    bool IsLeader,
    bool IsMe);

public sealed record StudentStudyGroupDto(
    Guid StudyGroupId,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string GroupName,
    string? Description,
    bool IsLeader,
    IReadOnlyList<StudentStudyGroupMemberDto> Members);

public sealed record GetStudentStudyGroupsQuery(
    Guid? ClassGroupId = null) : IRequest<IReadOnlyList<StudentStudyGroupDto>>;

/// <summary>
/// Student-safe projection of SessionLogbook: exposes only taught topic, lesson summary, and shared homework.
/// Strictly excludes GeneralRemarks, AbsentStudentNames, and attendance counts.
/// </summary>
public sealed record StudentSessionHomeworkDto(
    Guid SessionId,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string TopicTaught,
    string LessonSummary,
    string? HomeworkAssigned,
    DateTimeOffset RecordedAt);

public sealed record GetStudentHomeworkQuery(
    Guid? ClassGroupId = null,
    Guid? SessionId = null,
    int Limit = 20) : IRequest<IReadOnlyList<StudentSessionHomeworkDto>>;

internal sealed class GetStudentHomeworkQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetStudentHomeworkQuery, IReadOnlyList<StudentSessionHomeworkDto>>
{
    public async Task<IReadOnlyList<StudentSessionHomeworkDto>> Handle(
        GetStudentHomeworkQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();
        var take = Math.Clamp(request.Limit <= 0 ? 20 : request.Limit, 1, 50);

        var query =
            from lb in dbContext.SessionLogbooks.AsNoTracking()
            join s in dbContext.ClassSessions.AsNoTracking() on lb.ClassSessionId equals s.Id
            join c in dbContext.ClassGroups.AsNoTracking() on s.ClassGroupId equals c.Id
            join e in dbContext.Enrollments.AsNoTracking() on c.Id equals e.ClassGroupId
            where e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
                && lb.ShareHomeworkWithStudents
                && s.StartsAt <= now
                && s.Status != ClassSessionStatus.Cancelled
            select new { lb, s, c };

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(x => x.c.Id == request.ClassGroupId.Value);
        }

        if (request.SessionId.HasValue)
        {
            query = query.Where(x => x.s.Id == request.SessionId.Value);
        }

        return await query
            .OrderByDescending(x => x.s.StartsAt)
            .Take(take)
            .Select(x => new StudentSessionHomeworkDto(
                x.s.Id,
                x.c.Id,
                x.c.Code,
                x.c.Name,
                x.s.StartsAt,
                x.s.EndsAt,
                x.lb.TopicTaught,
                x.lb.LessonSummary,
                x.lb.HomeworkAssigned,
                x.lb.UpdatedAt ?? x.lb.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

// ---------------------------------------------------------------------------
// 1c. Published Student Report Cards + Branded PDF Export (Pro: certificates.pdf)
// ---------------------------------------------------------------------------

public sealed record StudentPublishedReportCardDto(
    Guid Id,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string PeriodLabel,
    decimal AttendanceScore10,
    decimal AssignmentScore10,
    decimal ExamScore10,
    decimal ProgressScore10,
    decimal FinalScore10,
    decimal AttendanceRatePercent,
    string? TeacherRemark,
    DateTimeOffset PublishedAt,
    bool CanDownloadPdf);

public sealed record StudentReportCardPdfResultDto(
    byte[] Content,
    string FileName);

public sealed record GetStudentPublishedReportCardsQuery(
    Guid? ClassGroupId = null) : IRequest<IReadOnlyList<StudentPublishedReportCardDto>>;

internal sealed class GetStudentPublishedReportCardsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<GetStudentPublishedReportCardsQuery, IReadOnlyList<StudentPublishedReportCardDto>>
{
    public async Task<IReadOnlyList<StudentPublishedReportCardDto>> Handle(
        GetStudentPublishedReportCardsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var entitlementSnapshot = await entitlements.GetCurrentEntitlementsAsync(cancellationToken);
        var canDownloadPdf = entitlementSnapshot.Features.Contains("certificates.pdf", StringComparer.OrdinalIgnoreCase);

        var query =
            from rc in dbContext.StudentReportCards.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on rc.ClassGroupId equals c.Id
            where rc.StudentId == studentId
                && rc.Status == ReportCardStatus.Published
            select new { rc, c };

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(x => x.rc.ClassGroupId == request.ClassGroupId.Value);
        }

        return await query
            .OrderByDescending(x => x.rc.PublishedAt ?? x.rc.UpdatedAt ?? x.rc.CreatedAt)
            .Select(x => new StudentPublishedReportCardDto(
                x.rc.Id,
                x.rc.ClassGroupId,
                x.c.Code,
                x.c.Name,
                x.rc.PeriodLabel,
                x.rc.AttendanceScore10,
                x.rc.AssignmentScore10,
                x.rc.ExamScore10,
                x.rc.ProgressScore10,
                x.rc.FinalScore10,
                x.rc.AttendanceRatePercent,
                x.rc.TeacherRemark,
                x.rc.PublishedAt ?? x.rc.CreatedAt,
                canDownloadPdf))
            .ToListAsync(cancellationToken);
    }
}

public sealed record DownloadStudentReportCardPdfQuery(
    Guid ReportCardId) : IRequest<StudentReportCardPdfResultDto>;

internal sealed class DownloadStudentReportCardPdfQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IEntitlementService entitlements,
    IPdfDocumentGenerator pdfGenerator) : IRequestHandler<DownloadStudentReportCardPdfQuery, StudentReportCardPdfResultDto>
{
    public async Task<StudentReportCardPdfResultDto> Handle(
        DownloadStudentReportCardPdfQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        // Enforce Pro entitlement for PDF export
        await entitlements.EnsureFeatureAsync("certificates.pdf", cancellationToken);

        // Strictly require ownership AND Published status; never expose Drafts or other students' cards
        var row = await (
            from rc in dbContext.StudentReportCards.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on rc.ClassGroupId equals c.Id
            join u in dbContext.Users.AsNoTracking() on rc.StudentId equals u.Id
            where rc.Id == request.ReportCardId
                && rc.StudentId == studentId
                && rc.Status == ReportCardStatus.Published
            select new
            {
                rc,
                ClassCode = c.Code,
                ClassName = c.Name,
                StudentName = u.FullName,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Published report card '{request.ReportCardId}' was not found.");

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new { t.Name, t.AccentColor, t.LogoUrl })
            .FirstOrDefaultAsync(cancellationToken);

        var pdfBytes = pdfGenerator.GenerateStudentReportCardPdf(new StudentReportCardDocumentModel(
            tenant?.Name ?? "VinaExam",
            tenant?.AccentColor,
            TenantLogoBytes: null,
            row.StudentName,
            row.ClassName,
            row.ClassCode,
            row.rc.PeriodLabel,
            row.rc.AttendanceScore10,
            row.rc.AssignmentScore10,
            row.rc.ExamScore10,
            row.rc.ProgressScore10,
            row.rc.FinalScore10,
            row.rc.AttendanceRatePercent,
            row.rc.TeacherRemark,
            row.rc.PublishedAt ?? row.rc.CreatedAt));

        var safeCode = new string(row.ClassCode.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_').ToArray());
        var safePeriod = new string(row.rc.PeriodLabel.Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_').ToArray());
        var fileName = $"report-card-{(string.IsNullOrEmpty(safeCode) ? "class" : safeCode)}-{(string.IsNullOrEmpty(safePeriod) ? "term" : safePeriod)}.pdf";

        return new StudentReportCardPdfResultDto(pdfBytes, fileName);
    }
}

public sealed record StudentAssignmentItemDto(
    Guid AssignmentId,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    decimal MaxScore,
    bool AllowLateSubmission,
    string SubmissionStatus,
    DateTimeOffset? SubmittedAt,
    decimal? Score,
    string? Feedback,
    string? MyTextContent,
    string? MyFileUrl,
    bool CanSubmitOrResubmit,
    decimal LatePenaltyPercentPerDay = 0m,
    bool AllowResubmission = true,
    AssignmentGradeReleasePolicy GradeReleasePolicy = AssignmentGradeReleasePolicy.Immediate,
    DateTimeOffset? GradesPublishedAt = null,
    bool IsGradePublished = false,
    string GradeVisibilityState = "NotGraded",
    decimal LatePenaltyApplied = 0m,
    Guid? RubricId = null,
    string? RubricTitle = null,
    string? RubricCriteriaJson = null,
    string? RubricScoresJson = null,
    DateTimeOffset? GradedAt = null,
    bool IsGroupAssignment = false,
    Guid? StudyGroupId = null,
    IReadOnlyList<AssignmentAttachmentDto>? Attachments = null,
    string? StudyGroupName = null,
    IReadOnlyList<StudentStudyGroupMemberDto>? StudyGroupMembers = null,
    string? SubmittedByStudentName = null,
    DateTimeOffset? CutoffAt = null,
    AssignmentSubmissionKinds AllowedSubmissionKinds = AssignmentSubmissionKinds.Any,
    IReadOnlyList<string>? AllowedFileExtensions = null,
    int MaxFiles = Assignment.DefaultMaxFiles,
    int MaxSubmissions = 0,
    int SubmissionCount = 0);

public sealed record GetStudentAllAssignmentsQuery(
    Guid? ClassGroupId = null,
    string? Status = null) : IRequest<IReadOnlyList<StudentAssignmentItemDto>>;

public sealed record GetStudentAssignmentDetailQuery(
    Guid AssignmentId) : IRequest<StudentAssignmentItemDto>;

internal static class StudentAssignmentProjectionHelper
{
    public static StudentAssignmentItemDto Project(
        Assignment assignment,
        AssignmentSchedule schedule,
        string classCode,
        string className,
        AssignmentSubmission? sub,
        (string Title, string CriteriaJson)? rubricInfo,
        IReadOnlyList<AssignmentAttachmentDto> attachments,
        DateTimeOffset now,
        Guid? resolvedStudyGroupId = null,
        string? studyGroupName = null,
        IReadOnlyList<StudentStudyGroupMemberDto>? studyGroupMembers = null,
        string? submittedByStudentName = null)
    {
        var isGraded = sub is not null && sub.Status == AssignmentSubmissionStatus.Graded;
        var isGradeVisible = isGraded && assignment.AreGradesVisibleToStudent(now) && sub!.IsGradePublished;

        string gradeVisibilityState;
        if (!isGraded)
        {
            gradeVisibilityState = "NotGraded";
        }
        else if (isGradeVisible)
        {
            gradeVisibilityState = "Published";
        }
        else if (assignment.GradeReleasePolicy == AssignmentGradeReleasePolicy.Scheduled
            && assignment.GradesPublishedAt.HasValue
            && assignment.GradesPublishedAt.Value > now)
        {
            gradeVisibilityState = "Scheduled";
        }
        else
        {
            gradeVisibilityState = "PendingRelease";
        }

        var status = sub is null
            ? "NotSubmitted"
            : isGraded && !isGradeVisible
                ? "AwaitingRelease"
                : sub.Status.ToString();

        var hasRequiredGroup = !assignment.IsGroupAssignment || resolvedStudyGroupId.HasValue;
        var canSubmit = hasRequiredGroup
            && (sub is null
                || (assignment.AllowResubmission
                    && sub.Status != AssignmentSubmissionStatus.Graded
                    && (schedule.MaxSubmissions == 0 || sub.SubmissionCount < schedule.MaxSubmissions)))
            && !schedule.IsClosed(now, assignment.AllowLateSubmission);

        return new StudentAssignmentItemDto(
            assignment.Id,
            assignment.ClassGroupId,
            classCode,
            className,
            assignment.Title,
            assignment.Description,
            schedule.DueAt,
            assignment.MaxScore,
            assignment.AllowLateSubmission,
            status,
            sub?.SubmittedAt,
            isGradeVisible ? sub!.Score : null,
            isGradeVisible ? sub!.Feedback : null,
            sub?.TextContent,
            sub?.FileUrl,
            canSubmit,
            assignment.LatePenaltyPercentPerDay,
            assignment.AllowResubmission,
            assignment.GradeReleasePolicy,
            assignment.GradesPublishedAt,
            isGradeVisible,
            gradeVisibilityState,
            isGradeVisible ? sub!.LatePenaltyApplied : 0m,
            assignment.RubricId,
            rubricInfo?.Title,
            rubricInfo?.CriteriaJson,
            isGradeVisible ? sub!.RubricScoresJson : null,
            isGradeVisible ? sub!.GradedAt : null,
            assignment.IsGroupAssignment,
            sub?.StudyGroupId ?? resolvedStudyGroupId,
            attachments,
            studyGroupName,
            studyGroupMembers,
            submittedByStudentName,
            schedule.CutoffAt,
            assignment.AllowedSubmissionKinds,
            assignment.AllowedFileExtensions?.Split(','),
            assignment.MaxFiles,
            schedule.MaxSubmissions,
            sub?.SubmissionCount ?? 0);
    }
}

internal sealed class GetStudentStudyGroupsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetStudentStudyGroupsQuery, IReadOnlyList<StudentStudyGroupDto>>
{
    public async Task<IReadOnlyList<StudentStudyGroupDto>> Handle(
        GetStudentStudyGroupsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var myMemberships = await (
            from m in dbContext.ClassStudyGroupMembers.AsNoTracking()
            join g in dbContext.ClassStudyGroups.AsNoTracking() on m.StudyGroupId equals g.Id
            join c in dbContext.ClassGroups.AsNoTracking() on g.ClassGroupId equals c.Id
            join e in dbContext.Enrollments.AsNoTracking() on c.Id equals e.ClassGroupId
            where m.StudentId == studentId
                && e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
                && (!request.ClassGroupId.HasValue || g.ClassGroupId == request.ClassGroupId.Value)
            select new
            {
                g.Id,
                g.ClassGroupId,
                ClassCode = c.Code,
                ClassName = c.Name,
                g.Name,
                g.Description,
                m.IsLeader,
            })
            .ToListAsync(cancellationToken);

        if (myMemberships.Count == 0)
        {
            return [];
        }

        var groupIds = myMemberships.Select(x => x.Id).Distinct().ToList();

        var allMembers = await (
            from m in dbContext.ClassStudyGroupMembers.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on m.StudentId equals u.Id
            where groupIds.Contains(m.StudyGroupId)
            orderby m.IsLeader descending, u.FullName
            select new
            {
                m.StudyGroupId,
                m.StudentId,
                u.FullName,
                m.IsLeader,
            })
            .ToListAsync(cancellationToken);

        var membersByGroup = allMembers
            .GroupBy(x => x.StudyGroupId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<StudentStudyGroupMemberDto>)g
                    .Select(x => new StudentStudyGroupMemberDto(x.FullName, x.IsLeader, x.StudentId == studentId))
                    .ToList());

        return myMemberships
            .OrderBy(x => x.ClassName)
            .ThenBy(x => x.Name)
            .Select(x => new StudentStudyGroupDto(
                x.Id,
                x.ClassGroupId,
                x.ClassCode,
                x.ClassName,
                x.Name,
                x.Description,
                x.IsLeader,
                membersByGroup.TryGetValue(x.Id, out var members) ? members : []))
            .ToList();
    }
}

internal sealed class GetStudentAllAssignmentsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ISignedAttachmentUrlService signedUrlService,
    TimeProvider timeProvider) : IRequestHandler<GetStudentAllAssignmentsQuery, IReadOnlyList<StudentAssignmentItemDto>>
{
    public async Task<IReadOnlyList<StudentAssignmentItemDto>> Handle(
        GetStudentAllAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        var now = timeProvider.GetUtcNow();

        var classes = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            where e.StudentId == studentId && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
            select new { c.Id, c.Code, c.Name })
            .ToListAsync(cancellationToken);

        var classIds = request.ClassGroupId.HasValue
            ? classes.Where(c => c.Id == request.ClassGroupId.Value).Select(c => c.Id).ToList()
            : classes.Select(c => c.Id).ToList();

        if (classIds.Count == 0)
        {
            return [];
        }

        var classById = classes.ToDictionary(c => c.Id);

        var assignments = await dbContext.Assignments
            .AsNoTracking()
            .Where(a => classIds.Contains(a.ClassGroupId))
            .VisibleToStudent(dbContext, studentId, now)
            .OrderBy(a => a.DueAt)
            .ToListAsync(cancellationToken);
        var locked = await LearnerContentLocks.GetLockedReferencesAsync(dbContext, studentId, classIds, now, cancellationToken);
        assignments.RemoveAll(a => locked.Contains((ContentItemType.Assignment, a.Id)));

        var schedules = await AssignmentRules.GetSchedulesAsync(dbContext, assignments, studentId, cancellationToken);
        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var submissions = assignmentIds.Count == 0
            ? new Dictionary<Guid, AssignmentSubmission>()
            : await dbContext.AssignmentSubmissions
                .AsNoTracking()
                .Where(s => s.StudentId == studentId && assignmentIds.Contains(s.AssignmentId))
                .ToDictionaryAsync(s => s.AssignmentId, cancellationToken);

        var rubricIds = assignments
            .Where(a => a.RubricId.HasValue)
            .Select(a => a.RubricId!.Value)
            .Distinct()
            .ToList();

        var rubrics = rubricIds.Count == 0
            ? new Dictionary<Guid, (string Title, string CriteriaJson)>()
            : await dbContext.GradingRubrics
                .AsNoTracking()
                .Where(r => rubricIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, r => (r.Title, r.CriteriaJson), cancellationToken);

        // Batch-load student's study groups & teammates (full name only, ADR-051) for any class with group assignments
        var groupClassIds = assignments
            .Where(a => a.IsGroupAssignment)
            .Select(a => a.ClassGroupId)
            .Distinct()
            .ToList();

        var groupByClass = new Dictionary<Guid, (Guid GroupId, string Name, List<Guid> MemberIds, IReadOnlyList<StudentStudyGroupMemberDto> Members)>();
        var relevantStudentIdsForAttachments = new HashSet<Guid> { studentId };

        if (groupClassIds.Count > 0)
        {
            var myGroups = await (
                from m in dbContext.ClassStudyGroupMembers.AsNoTracking()
                join g in dbContext.ClassStudyGroups.AsNoTracking() on m.StudyGroupId equals g.Id
                where m.StudentId == studentId && groupClassIds.Contains(g.ClassGroupId)
                select new { g.Id, g.ClassGroupId, g.Name })
                .ToListAsync(cancellationToken);

            var myGroupIds = myGroups.Select(g => g.Id).Distinct().ToList();
            if (myGroupIds.Count > 0)
            {
                var groupMembers = await (
                    from m in dbContext.ClassStudyGroupMembers.AsNoTracking()
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on m.StudentId equals u.Id
                    where myGroupIds.Contains(m.StudyGroupId)
                    orderby m.IsLeader descending, u.FullName
                    select new { m.StudyGroupId, m.StudentId, u.FullName, m.IsLeader })
                    .ToListAsync(cancellationToken);

                foreach (var g in myGroups)
                {
                    var members = groupMembers.Where(x => x.StudyGroupId == g.Id).ToList();
                    foreach (var mem in members)
                    {
                        relevantStudentIdsForAttachments.Add(mem.StudentId);
                    }

                    groupByClass[g.ClassGroupId] = (
                        g.Id,
                        g.Name,
                        members.Select(x => x.StudentId).ToList(),
                        members.Select(x => new StudentStudyGroupMemberDto(x.FullName, x.IsLeader, x.StudentId == studentId)).ToList());
                }
            }
        }

        // Resolve submitter display names (full name only)
        var submitterIds = submissions.Values
            .Where(s => s.SubmittedByStudentId.HasValue)
            .Select(s => s.SubmittedByStudentId!.Value)
            .Distinct()
            .ToList();

        var submitterNames = submitterIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users
                .AsNoTracking()
                .IncludeSoftDeletedForTenant(tenantContext)
                .Where(u => submitterIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var rawAttachments = assignmentIds.Count == 0
            ? []
            : await dbContext.AssignmentSubmissionAttachments
                .AsNoTracking()
                .Current()
                .Where(a => relevantStudentIdsForAttachments.Contains(a.StudentId) && assignmentIds.Contains(a.AssignmentId))
                .OrderBy(a => a.CreatedAt)
                .ToListAsync(cancellationToken);

        var items = assignments.Select(a =>
        {
            var cls = classById[a.ClassGroupId];
            submissions.TryGetValue(a.Id, out var sub);
            (string Title, string CriteriaJson)? rubricInfo = a.RubricId.HasValue && rubrics.TryGetValue(a.RubricId.Value, out var ri)
                ? ri
                : null;

            Guid? resolvedGroupId = null;
            string? groupName = null;
            IReadOnlyList<StudentStudyGroupMemberDto>? groupMembersDto = null;
            HashSet<Guid> allowedAttachmentOwners = [studentId];

            if (a.IsGroupAssignment && groupByClass.TryGetValue(a.ClassGroupId, out var grp))
            {
                resolvedGroupId = grp.GroupId;
                groupName = grp.Name;
                groupMembersDto = grp.Members;
                allowedAttachmentOwners = grp.MemberIds.ToHashSet();
            }

            IReadOnlyList<AssignmentAttachmentDto> attList = rawAttachments
                .Where(att => att.AssignmentId == a.Id && allowedAttachmentOwners.Contains(att.StudentId))
                .Select(att => new AssignmentAttachmentDto(
                    att.Id,
                    att.FileName,
                    att.ContentType,
                    att.SizeBytes,
                    signedUrlService.CreateDownloadUrl(att.Id, tenantId, studentId),
                    att.CreatedAt))
                .ToList();

            string? submittedByName = sub?.SubmittedByStudentId is Guid subById && submitterNames.TryGetValue(subById, out var nm)
                ? nm
                : null;

            return StudentAssignmentProjectionHelper.Project(
                a,
                schedules[a.Id],
                cls.Code,
                cls.Name,
                sub,
                rubricInfo,
                attList,
                now,
                resolvedGroupId,
                groupName,
                groupMembersDto,
                submittedByName);
        }).ToList();

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var filter = request.Status.Trim();
            if (string.Equals(filter, "DueSoon", StringComparison.OrdinalIgnoreCase))
            {
                var horizon = now.AddHours(48);
                items = items
                    .Where(i => i.SubmissionStatus == "NotSubmitted" && i.DueAt >= now && i.DueAt <= horizon)
                    .ToList();
            }
            else
            {
                items = items
                    .Where(i => string.Equals(i.SubmissionStatus, filter, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
        }

        return items;
    }
}

internal sealed class GetStudentAssignmentDetailQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ISignedAttachmentUrlService signedUrlService,
    TimeProvider timeProvider) : IRequestHandler<GetStudentAssignmentDetailQuery, StudentAssignmentItemDto>
{
    public async Task<StudentAssignmentItemDto> Handle(
        GetStudentAssignmentDetailQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        var now = timeProvider.GetUtcNow();

        var row = await (
            from a in dbContext.Assignments.AsNoTracking().VisibleToStudent(dbContext, studentId, now)
            join c in dbContext.ClassGroups.AsNoTracking() on a.ClassGroupId equals c.Id
            join e in dbContext.Enrollments.AsNoTracking() on c.Id equals e.ClassGroupId
            where a.Id == request.AssignmentId
                && e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
            select new { Assignment = a, ClassCode = c.Code, ClassName = c.Name })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Assignment '{request.AssignmentId}' was not found.");
        await LearnerContentLocks.EnsureUnlockedAsync(
            dbContext, studentId, [row.Assignment.ClassGroupId], ContentItemType.Assignment, row.Assignment.Id, now, cancellationToken);

        var sub = await dbContext.AssignmentSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.AssignmentId == row.Assignment.Id && s.StudentId == studentId,
                cancellationToken);

        (string Title, string CriteriaJson)? rubricInfo = null;
        if (row.Assignment.RubricId.HasValue)
        {
            var rubric = await dbContext.GradingRubrics
                .AsNoTracking()
                .Where(r => r.Id == row.Assignment.RubricId.Value)
                .Select(r => new { r.Title, r.CriteriaJson })
                .FirstOrDefaultAsync(cancellationToken);
            if (rubric is not null)
            {
                rubricInfo = (rubric.Title, rubric.CriteriaJson);
            }
        }

        Guid? resolvedGroupId = null;
        string? groupName = null;
        IReadOnlyList<StudentStudyGroupMemberDto>? groupMembersDto = null;
        var attachmentOwnerIds = new List<Guid> { studentId };

        if (row.Assignment.IsGroupAssignment)
        {
            var myGroup = await (
                from m in dbContext.ClassStudyGroupMembers.AsNoTracking()
                join g in dbContext.ClassStudyGroups.AsNoTracking() on m.StudyGroupId equals g.Id
                where m.StudentId == studentId && g.ClassGroupId == row.Assignment.ClassGroupId
                select new { g.Id, g.Name })
                .FirstOrDefaultAsync(cancellationToken);

            if (myGroup is not null)
            {
                resolvedGroupId = myGroup.Id;
                groupName = myGroup.Name;
                var members = await (
                    from m in dbContext.ClassStudyGroupMembers.AsNoTracking()
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on m.StudentId equals u.Id
                    where m.StudyGroupId == myGroup.Id
                    orderby m.IsLeader descending, u.FullName
                    select new { m.StudentId, u.FullName, m.IsLeader })
                    .ToListAsync(cancellationToken);

                attachmentOwnerIds = members.Select(x => x.StudentId).Distinct().ToList();
                groupMembersDto = members
                    .Select(x => new StudentStudyGroupMemberDto(x.FullName, x.IsLeader, x.StudentId == studentId))
                    .ToList();
            }
        }

        string? submittedByName = null;
        if (sub?.SubmittedByStudentId is Guid subById)
        {
            submittedByName = await dbContext.Users
                .AsNoTracking()
                .IncludeSoftDeletedForTenant(tenantContext)
                .Where(u => u.Id == subById)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var attachments = (await dbContext.AssignmentSubmissionAttachments
            .AsNoTracking()
            .Current()
            .Where(a => a.AssignmentId == row.Assignment.Id && attachmentOwnerIds.Contains(a.StudentId))
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(cancellationToken))
            .Select(a => new AssignmentAttachmentDto(
                a.Id,
                a.FileName,
                a.ContentType,
                a.SizeBytes,
                signedUrlService.CreateDownloadUrl(a.Id, tenantId, studentId),
                a.CreatedAt))
            .ToList();

        return StudentAssignmentProjectionHelper.Project(
            row.Assignment,
            await AssignmentRules.GetScheduleAsync(dbContext, row.Assignment, studentId, cancellationToken),
            row.ClassCode,
            row.ClassName,
            sub,
            rubricInfo,
            attachments,
            now,
            resolvedGroupId,
            groupName,
            groupMembersDto,
            submittedByName);
    }
}

// ---------------------------------------------------------------------------
// 2. Aggregated Learning Materials + Personal Completion & Favorites
// ---------------------------------------------------------------------------

public sealed record StudentMaterialItemDto(
    Guid MaterialId,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string ChapterName,
    string Title,
    MaterialType Type,
    string Url,
    string? Description,
    DateTimeOffset CreatedAt,
    bool IsCompleted,
    bool IsFavorite);

public sealed record GetStudentAllMaterialsQuery(
    Guid? ClassGroupId = null,
    MaterialType? Type = null,
    bool? FavoritesOnly = null,
    string? Search = null) : IRequest<IReadOnlyList<StudentMaterialItemDto>>;

internal sealed class GetStudentAllMaterialsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetStudentAllMaterialsQuery, IReadOnlyList<StudentMaterialItemDto>>
{
    public async Task<IReadOnlyList<StudentMaterialItemDto>> Handle(
        GetStudentAllMaterialsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var classes = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            where e.StudentId == studentId && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
            select new { c.Id, c.Code, c.Name })
            .ToListAsync(cancellationToken);

        var classIds = request.ClassGroupId.HasValue
            ? classes.Where(c => c.Id == request.ClassGroupId.Value).Select(c => c.Id).ToList()
            : classes.Select(c => c.Id).ToList();

        if (classIds.Count == 0)
        {
            return [];
        }

        var classById = classes.ToDictionary(c => c.Id);

        var now = timeProvider.GetUtcNow();
        var query = dbContext.LearningMaterials
            .AsNoTracking()
            .Where(m => classIds.Contains(m.ClassGroupId))
            .VisibleToLearners(dbContext, now);

        if (request.Type.HasValue)
        {
            query = query.Where(m => m.Type == request.Type.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862
            query = query.Where(m => m.Title.ToLower().Contains(term) || m.ChapterName.ToLower().Contains(term));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var materials = await query
            .OrderBy(m => m.ChapterName)
            .ThenByDescending(m => m.CreatedAt)
            .ToListAsync(cancellationToken);

        var locked = await LearnerContentLocks.GetLockedReferencesAsync(dbContext, studentId, classIds, now, cancellationToken);
        materials.RemoveAll(m => locked.Contains((ContentItemType.Material, m.Id)));

        var matIds = materials.Select(m => (Guid?)m.Id).ToList();
        var progressByMat = matIds.Count == 0
            ? new Dictionary<Guid, StudentMaterialProgress>()
            : await dbContext.StudentMaterialProgresses
                .AsNoTracking()
                .Where(p => p.StudentId == studentId && matIds.Contains(p.LearningMaterialId))
                .ToDictionaryAsync(p => p.LearningMaterialId!.Value, cancellationToken);

        var list = materials.Select(m =>
        {
            var cls = classById[m.ClassGroupId];
            progressByMat.TryGetValue(m.Id, out var prog);
            return new StudentMaterialItemDto(
                m.Id,
                m.ClassGroupId,
                cls.Code,
                cls.Name,
                m.ChapterName,
                m.Title,
                m.Type,
                m.Url,
                m.Description,
                m.CreatedAt,
                prog?.IsCompleted ?? false,
                prog?.IsFavorite ?? false);
        }).ToList();

        if (request.FavoritesOnly == true)
        {
            list = list.Where(x => x.IsFavorite).ToList();
        }

        return list;
    }
}

public sealed record UpdateStudentMaterialProgressCommand(
    Guid LearningMaterialId,
    bool IsCompleted,
    bool IsFavorite) : IRequest;

internal sealed class UpdateStudentMaterialProgressCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UpdateStudentMaterialProgressCommand>
{
    public async Task Handle(UpdateStudentMaterialProgressCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();
        var mat = await dbContext.LearningMaterials
            .AsNoTracking()
            .VisibleToLearners(dbContext, now)
            .SingleOrDefaultAsync(m => m.Id == request.LearningMaterialId, cancellationToken)
            ?? throw NotFoundException.For<LearningMaterial>(request.LearningMaterialId);

        var enrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(e =>
                e.StudentId == studentId
                && e.ClassGroupId == mat.ClassGroupId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                cancellationToken);
        if (!enrolled)
        {
            throw new ForbiddenException("You are not enrolled in this class.");
        }

        await LearnerContentLocks.EnsureUnlockedAsync(
            dbContext, studentId, [mat.ClassGroupId], ContentItemType.Material, mat.Id, now, cancellationToken);
        var existing = await dbContext.StudentMaterialProgresses
            .SingleOrDefaultAsync(
                p => p.StudentId == studentId && p.LearningMaterialId == request.LearningMaterialId,
                cancellationToken);

        if (existing is null)
        {
            dbContext.StudentMaterialProgresses.Add(StudentMaterialProgress.Create(
                studentId,
                request.LearningMaterialId,
                request.IsCompleted,
                request.IsFavorite,
                now));
        }
        else
        {
            existing.Update(request.IsCompleted, request.IsFavorite, now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// ---------------------------------------------------------------------------
// 3. Class Q&A Discussions (Moderated, Reportable, No Sensitive PII)
// ---------------------------------------------------------------------------

public sealed record ClassDiscussionPostDto(
    Guid Id,
    Guid ClassGroupId,
    Guid? ParentPostId,
    string AuthorDisplayName,
    string AuthorRole,
    string? Title,
    string Content,
    bool IsHiddenByModerator,
    int ReportCount,
    DateTimeOffset CreatedAt);

public sealed record GetClassDiscussionsQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<ClassDiscussionPostDto>>;

internal sealed class GetClassDiscussionsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetClassDiscussionsQuery, IReadOnlyList<ClassDiscussionPostDto>>
{
    public async Task<IReadOnlyList<ClassDiscussionPostDto>> Handle(
        GetClassDiscussionsQuery request,
        CancellationToken cancellationToken)
    {
        var isStaff = currentUser.Role is UserRole.Admin or UserRole.Teacher;
        if (currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            var enrolled = await dbContext.Enrollments
                .AsNoTracking()
                .AnyAsync(e =>
                    e.StudentId == studentId
                    && e.ClassGroupId == request.ClassGroupId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                    cancellationToken);
            if (!enrolled)
            {
                throw new ForbiddenException("You do not have access to this class discussion.");
            }
        }
        else if (currentUser.Role == UserRole.Parent)
        {
            var parentId = currentUser.UserId ?? Guid.Empty;
            var canAccess = await ParentScopeHelper.CanAccessClassAsync(
                dbContext,
                parentId,
                request.ClassGroupId,
                requireScheduleConsent: true,
                includeCompleted: false,
                cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You do not have access to this class discussion.");
            }
        }

        var query = dbContext.ClassDiscussionPosts
            .AsNoTracking()
            .Where(p => p.ClassGroupId == request.ClassGroupId);

        if (!isStaff)
        {
            query = query.Where(p => !p.IsHiddenByModerator);
        }

        return await query
            .OrderByDescending(p => p.CreatedAt)
            .Take(100)
            .Select(p => new ClassDiscussionPostDto(
                p.Id,
                p.ClassGroupId,
                p.ParentPostId,
                p.AuthorDisplayName,
                p.AuthorRole,
                p.Title,
                p.Content,
                p.IsHiddenByModerator,
                p.ReportCount,
                p.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateClassDiscussionPostCommand(
    Guid ClassGroupId,
    string? Title,
    string Content,
    Guid? ParentPostId = null) : IRequest<ClassDiscussionPostDto>;

internal sealed class CreateClassDiscussionPostCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<CreateClassDiscussionPostCommand, ClassDiscussionPostDto>
{
    public async Task<ClassDiscussionPostDto> Handle(
        CreateClassDiscussionPostCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        if (currentUser.Role == UserRole.Parent)
        {
            throw new ForbiddenException("Parents cannot post in class discussions.");
        }

        if (currentUser.Role == UserRole.Student)
        {
            var enrolled = await dbContext.Enrollments
                .AsNoTracking()
                .AnyAsync(e =>
                    e.StudentId == userId
                    && e.ClassGroupId == request.ClassGroupId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                    cancellationToken);
            if (!enrolled)
            {
                throw new ForbiddenException("You must be enrolled in this class to post.");
            }
        }

        var author = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.FullName, u.Role })
            .SingleAsync(cancellationToken);

        var post = ClassDiscussionPost.Create(
            request.ClassGroupId,
            userId,
            author.FullName,
            author.Role.ToString(),
            request.Content,
            request.Title,
            request.ParentPostId);

        dbContext.ClassDiscussionPosts.Add(post);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClassDiscussionPostDto(
            post.Id,
            post.ClassGroupId,
            post.ParentPostId,
            post.AuthorDisplayName,
            post.AuthorRole,
            post.Title,
            post.Content,
            post.IsHiddenByModerator,
            post.ReportCount,
            post.CreatedAt);
    }
}

public sealed record ReportDiscussionPostCommand(Guid PostId) : IRequest;

internal sealed class ReportDiscussionPostCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<ReportDiscussionPostCommand>
{
    public async Task Handle(ReportDiscussionPostCommand request, CancellationToken cancellationToken)
    {
        var post = await dbContext.ClassDiscussionPosts
            .SingleOrDefaultAsync(p => p.Id == request.PostId, cancellationToken)
            ?? throw NotFoundException.For<ClassDiscussionPost>(request.PostId);

        post.Report();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ModerateDiscussionPostCommand(Guid PostId, bool Hide, string? Note) : IRequest;

internal sealed class ModerateDiscussionPostCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<ModerateDiscussionPostCommand>
{
    public async Task Handle(ModerateDiscussionPostCommand request, CancellationToken cancellationToken)
    {
        var post = await dbContext.ClassDiscussionPosts
            .SingleOrDefaultAsync(p => p.Id == request.PostId, cancellationToken)
            ?? throw NotFoundException.For<ClassDiscussionPost>(request.PostId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, post.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only moderate discussions in your own classes.");
            }
        }

        post.Moderate(request.Hide, request.Note);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// ---------------------------------------------------------------------------
// 4. Leave / Reschedule Requests (Student Submit + Teacher/Admin Resolve)
// ---------------------------------------------------------------------------

public sealed record StudentLeaveRequestDto(
    Guid Id,
    Guid ClassGroupId,
    string ClassName,
    Guid? ClassSessionId,
    Guid StudentId,
    string StudentName,
    string Reason,
    string? AttachmentUrl,
    string? MakeupPreference,
    StudentRequestStatus Status,
    string? ReviewNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

public sealed record CreateStudentLeaveRequestCommand(
    Guid ClassGroupId,
    Guid? ClassSessionId,
    string Reason,
    string? AttachmentUrl,
    string? MakeupPreference,
    Guid? FileId = null) : IRequest<StudentLeaveRequestDto>;

internal sealed class CreateStudentLeaveRequestCommandValidator : AbstractValidator<CreateStudentLeaveRequestCommand>
{
    public CreateStudentLeaveRequestCommandValidator()
    {
        RuleFor(x => x.ClassGroupId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1500);
        RuleFor(x => x.AttachmentUrl).MaximumLength(1000);
        RuleFor(x => x.MakeupPreference).MaximumLength(500);
    }
}

internal sealed class CreateStudentLeaveRequestCommandHandler(
    IAppDbContext dbContext,
    IFileAssetStore files,
    ICurrentUser currentUser) : IRequestHandler<CreateStudentLeaveRequestCommand, StudentLeaveRequestDto>
{
    public async Task<StudentLeaveRequestDto> Handle(
        CreateStudentLeaveRequestCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var cls = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.Id == request.ClassGroupId)
            .Select(c => new { c.Id, c.Name })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        var enrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(e =>
                e.StudentId == studentId
                && e.ClassGroupId == request.ClassGroupId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                cancellationToken);
        if (!enrolled)
        {
            throw new ForbiddenException("You are not enrolled in this class.");
        }

        var entity = StudentLeaveRequest.Create(
            request.ClassGroupId,
            studentId,
            request.Reason,
            request.ClassSessionId,
            request.FileId is { } fileId ? FileAssetUrls.ContentUrl(fileId) : request.AttachmentUrl,
            request.MakeupPreference);

        dbContext.StudentLeaveRequests.Add(entity);
        if (request.FileId.HasValue)
        {
            await files.SetUsagesAsync(FileOwnerType.LeaveRequest, entity.Id, [request.FileId.Value], cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        return new StudentLeaveRequestDto(
            entity.Id,
            entity.ClassGroupId,
            cls.Name,
            entity.ClassSessionId,
            entity.StudentId,
            studentName,
            entity.Reason,
            entity.AttachmentUrl,
            entity.MakeupPreference,
            entity.Status,
            entity.ReviewNote,
            entity.CreatedAt,
            entity.ReviewedAt);
    }
}

public sealed record GetStudentLeaveRequestsQuery(bool MyOnly = true, StudentRequestStatus? Status = null)
    : IRequest<IReadOnlyList<StudentLeaveRequestDto>>;

internal sealed class GetStudentLeaveRequestsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetStudentLeaveRequestsQuery, IReadOnlyList<StudentLeaveRequestDto>>
{
    public async Task<IReadOnlyList<StudentLeaveRequestDto>> Handle(
        GetStudentLeaveRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var query = from r in dbContext.StudentLeaveRequests.AsNoTracking()
                    join c in dbContext.ClassGroups.AsNoTracking() on r.ClassGroupId equals c.Id
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on r.StudentId equals u.Id
                    select new { r, ClassName = c.Name, StudentName = u.FullName };

        if (request.MyOnly || currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            query = query.Where(x => x.r.StudentId == studentId);
        }
        else if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            var accessibleClassIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
            query = query.Where(x => accessibleClassIds.Contains(x.r.ClassGroupId));
        }

        if (request.Status.HasValue)
        {
            query = query.Where(x => x.r.Status == request.Status.Value);
        }

        return await query
            .OrderByDescending(x => x.r.CreatedAt)
            .Take(100)
            .Select(x => new StudentLeaveRequestDto(
                x.r.Id,
                x.r.ClassGroupId,
                x.ClassName,
                x.r.ClassSessionId,
                x.r.StudentId,
                x.StudentName,
                x.r.Reason,
                x.r.AttachmentUrl,
                x.r.MakeupPreference,
                x.r.Status,
                x.r.ReviewNote,
                x.r.CreatedAt,
                x.r.ReviewedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record ResolveStudentLeaveRequestCommand(Guid RequestId, bool Approve, string? ReviewNote) : IRequest;

internal sealed class ResolveStudentLeaveRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ResolveStudentLeaveRequestCommand>
{
    public async Task Handle(ResolveStudentLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        var reviewerId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var entity = await dbContext.StudentLeaveRequests
            .SingleOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken)
            ?? throw NotFoundException.For<StudentLeaveRequest>(request.RequestId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, reviewerId, entity.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only resolve leave requests for your own classes.");
            }
        }

        entity.Resolve(request.Approve, reviewerId, request.ReviewNote, now);

        dbContext.Notifications.Add(Notification.Create(
            entity.StudentId,
            NotificationType.System,
            request.Approve ? "Yêu cầu xin nghỉ đã được duyệt" : "Yêu cầu xin nghỉ bị từ chối",
            string.IsNullOrWhiteSpace(request.ReviewNote)
                ? (request.Approve ? "Giáo viên/trung tâm đã chấp thuận yêu cầu xin nghỉ của bạn." : "Yêu cầu xin nghỉ của bạn chưa được chấp thuận.")
                : request.ReviewNote,
            now,
            $"/classes/{entity.ClassGroupId}?tab=self-service"));

        var parentIds = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .Where(l => l.StudentId == entity.StudentId)
            .Select(l => l.ParentId)
            .ToListAsync(cancellationToken);

        foreach (var parentId in parentIds)
        {
            dbContext.Notifications.Add(Notification.Create(
                parentId,
                NotificationType.System,
                request.Approve ? "Đơn xin nghỉ của con đã được duyệt" : "Đơn xin nghỉ của con bị từ chối",
                string.IsNullOrWhiteSpace(request.ReviewNote)
                    ? (request.Approve ? "Giáo viên/trung tâm đã chấp thuận đơn xin nghỉ." : "Đơn xin nghỉ chưa được chấp thuận.")
                    : request.ReviewNote,
                now,
                "/parent/leave-requests"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// ---------------------------------------------------------------------------
// 5. Self-Service Open Class Catalog & Enrollment / Hold / Transfer Requests
// ---------------------------------------------------------------------------

public sealed record OpenClassCatalogItemDto(
    Guid ClassGroupId,
    string Code,
    string Name,
    string CourseName,
    string TeacherName,
    int MaxStudents,
    int ActiveStudentCount,
    int AvailableSeats,
    DateOnly StartDate,
    DateOnly? EndDate,
    string? MyEnrollmentStatus);

public sealed record GetOpenClassesCatalogQuery(Guid? StudentId = null) : IRequest<IReadOnlyList<OpenClassCatalogItemDto>>;

internal sealed class GetOpenClassesCatalogQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetOpenClassesCatalogQuery, IReadOnlyList<OpenClassCatalogItemDto>>
{
    public async Task<IReadOnlyList<OpenClassCatalogItemDto>> Handle(
        GetOpenClassesCatalogQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        if (currentUser.Role == UserRole.Parent)
        {
            var childId = request.StudentId ?? throw new DomainException("Choose a child first.");
            await ParentScopeHelper.RequireLinkedChildAsync(dbContext, studentId, childId, cancellationToken);
            studentId = childId;
        }

        var myEnrollments = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.StudentId == studentId)
            .ToDictionaryAsync(e => e.ClassGroupId, e => e.Status.ToString(), cancellationToken);

        var classes = await (
            from c in dbContext.ClassGroups.AsNoTracking()
            join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on c.TeacherId equals t.Id
            where c.IsActive
            orderby c.StartDate descending
            select new
            {
                c.Id,
                c.Code,
                c.Name,
                CourseName = c.Course.Name,
                TeacherName = t.FullName,
                c.MaxStudents,
                ActiveCount = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                c.StartDate,
                c.EndDate,
            })
            .Take(100)
            .ToListAsync(cancellationToken);

        return classes.Select(c => new OpenClassCatalogItemDto(
            c.Id,
            c.Code,
            c.Name,
            c.CourseName,
            c.TeacherName,
            c.MaxStudents,
            c.ActiveCount,
            Math.Max(0, c.MaxStudents - c.ActiveCount),
            c.StartDate,
            c.EndDate,
            myEnrollments.GetValueOrDefault(c.Id))).ToList();
    }
}

public sealed record StudentEnrollmentRequestDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    EnrollmentRequestType RequestType,
    Guid? TargetClassGroupId,
    string? TargetClassName,
    Guid? FromClassGroupId,
    string? FromClassName,
    string? Reason,
    StudentRequestStatus Status,
    string? ReviewNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt,
    EnrollmentRequestReviewDto? Review = null);

/// <summary>What the reviewer needs before approving; only filled for pending requests in the center queue.</summary>
public sealed record EnrollmentRequestReviewDto(
    int? TargetActiveCount,
    int? TargetMaxStudents,
    string? ConflictingClassName,
    DateTimeOffset? ConflictStartsAt,
    decimal OutstandingBalance);

public sealed record CreateStudentEnrollmentRequestCommand(
    EnrollmentRequestType RequestType,
    Guid? TargetClassGroupId,
    Guid? FromClassGroupId,
    string? Reason,
    Guid? StudentId = null) : IRequest<StudentEnrollmentRequestDto>;

internal sealed class CreateStudentEnrollmentRequestCommandValidator : AbstractValidator<CreateStudentEnrollmentRequestCommand>
{
    public CreateStudentEnrollmentRequestCommandValidator()
    {
        RuleFor(x => x.RequestType).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}

internal sealed class CreateStudentEnrollmentRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<CreateStudentEnrollmentRequestCommand, StudentEnrollmentRequestDto>
{
    public async Task<StudentEnrollmentRequestDto> Handle(
        CreateStudentEnrollmentRequestCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var studentId = userId;
        if (currentUser.Role == UserRole.Parent)
        {
            studentId = request.StudentId ?? throw new DomainException("Choose which child this request is for.");
            await ParentScopeHelper.RequireLinkedChildAsync(dbContext, userId, studentId, cancellationToken);
        }

        if (request.TargetClassGroupId.HasValue
            && !await dbContext.ClassGroups.AnyAsync(c => c.Id == request.TargetClassGroupId && c.IsActive, cancellationToken))
        {
            throw NotFoundException.For<ClassGroup>(request.TargetClassGroupId.Value);
        }

        if (request.FromClassGroupId.HasValue
            && request.RequestType != EnrollmentRequestType.Enroll
            && !await dbContext.Enrollments.AnyAsync(
                e => e.ClassGroupId == request.FromClassGroupId
                    && e.StudentId == studentId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                cancellationToken))
        {
            throw new DomainException("The student is not in this class.");
        }

        if (await dbContext.StudentEnrollmentRequests.AnyAsync(
                r => r.StudentId == studentId
                    && r.Status == StudentRequestStatus.Pending
                    && r.RequestType == request.RequestType
                    && r.TargetClassGroupId == request.TargetClassGroupId
                    && r.FromClassGroupId == request.FromClassGroupId,
                cancellationToken))
        {
            throw new ConflictException("The same request is already waiting for a decision.");
        }

        var entity = StudentEnrollmentRequest.Create(
            studentId,
            request.RequestType,
            request.TargetClassGroupId,
            request.FromClassGroupId,
            request.Reason);

        dbContext.StudentEnrollmentRequests.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        return new StudentEnrollmentRequestDto(
            entity.Id,
            entity.StudentId,
            studentName,
            entity.RequestType,
            entity.TargetClassGroupId,
            null,
            entity.FromClassGroupId,
            null,
            entity.Reason,
            entity.Status,
            entity.ReviewNote,
            entity.CreatedAt,
            entity.ReviewedAt);
    }
}

public sealed record GetStudentEnrollmentRequestsQuery(
    bool MyOnly = true, StudentRequestStatus? Status = null, Guid? ChildId = null)
    : IRequest<IReadOnlyList<StudentEnrollmentRequestDto>>;

internal sealed class GetStudentEnrollmentRequestsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider)
    : IRequestHandler<GetStudentEnrollmentRequestsQuery, IReadOnlyList<StudentEnrollmentRequestDto>>
{
    public async Task<IReadOnlyList<StudentEnrollmentRequestDto>> Handle(
        GetStudentEnrollmentRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.StudentEnrollmentRequests.AsNoTracking();
        if (request.MyOnly || currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            query = currentUser.Role == UserRole.Parent
                ? query.Where(r => dbContext.ParentStudentLinks.Any(l => l.ParentId == studentId && l.StudentId == r.StudentId)
                    && (request.ChildId == null || r.StudentId == request.ChildId))
                : query.Where(r => r.StudentId == studentId);
        }
        else if (currentUser.BranchScope is { } branches)
        {
            query = query.Where(r => dbContext.ClassGroups.Any(c =>
                c.Id == (r.TargetClassGroupId ?? r.FromClassGroupId) && branches.Contains(c.BranchId!.Value)));
        }

        if (request.Status.HasValue)
        {
            query = query.Where(r => r.Status == request.Status.Value);
        }

        var rows = await query.OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync(cancellationToken);
        var reviews = request.MyOnly || currentUser.Role != UserRole.Admin
            ? []
            : await LoadReviewsAsync(rows.Where(r => r.Status == StudentRequestStatus.Pending).ToList(), cancellationToken);
        var userIds = rows.Select(r => r.StudentId).Distinct().ToList();
        var classIds = rows
            .SelectMany(r => new[] { r.TargetClassGroupId, r.FromClassGroupId })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var users = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var classes = classIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.ClassGroups.AsNoTracking()
                .Where(c => classIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        return rows.Select(r => new StudentEnrollmentRequestDto(
            r.Id,
            r.StudentId,
            users.GetValueOrDefault(r.StudentId, string.Empty),
            r.RequestType,
            r.TargetClassGroupId,
            r.TargetClassGroupId.HasValue ? classes.GetValueOrDefault(r.TargetClassGroupId.Value) : null,
            r.FromClassGroupId,
            r.FromClassGroupId.HasValue ? classes.GetValueOrDefault(r.FromClassGroupId.Value) : null,
            r.Reason,
            r.Status,
            r.ReviewNote,
            r.CreatedAt,
            r.ReviewedAt,
            reviews.GetValueOrDefault(r.Id))).ToList();
    }

    private async Task<Dictionary<Guid, EnrollmentRequestReviewDto>> LoadReviewsAsync(
        List<StudentEnrollmentRequest> pending,
        CancellationToken cancellationToken)
    {
        if (pending.Count == 0)
        {
            return [];
        }

        var now = timeProvider.GetUtcNow();
        var studentIds = pending.Select(r => r.StudentId).Distinct().ToList();
        var targetIds = pending.Where(r => r.TargetClassGroupId.HasValue).Select(r => r.TargetClassGroupId!.Value).Distinct().ToList();
        var sizes = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => targetIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Name, c.MaxStudents, Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active) })
            .ToDictionaryAsync(c => c.Id, cancellationToken);
        var balances = await dbContext.Invoices.AsNoTracking()
            .Where(i => studentIds.Contains(i.StudentId)
                && i.Status != InvoiceStatus.Cancelled && i.Status != InvoiceStatus.Refunded)
            .GroupBy(i => i.StudentId)
            .Select(g => new { g.Key, Due = g.Sum(i => i.OriginalAmount - i.DiscountAmount - i.PaidAmount) })
            .ToDictionaryAsync(x => x.Key, x => x.Due, cancellationToken);
        var memberships = await dbContext.Enrollments.AsNoTracking()
            .Where(e => studentIds.Contains(e.StudentId) && e.Status == EnrollmentStatus.Active)
            .Select(e => new { e.StudentId, e.ClassGroupId })
            .ToListAsync(cancellationToken);
        var classIds = memberships.Select(m => m.ClassGroupId).Concat(targetIds).Distinct().ToList();
        var sessions = (await dbContext.ClassSessions.AsNoTracking()
            .Where(s => classIds.Contains(s.ClassGroupId) && s.EndsAt > now && s.Status != ClassSessionStatus.Cancelled)
            .Select(s => new { s.ClassGroupId, ClassName = s.ClassGroup.Name, s.StartsAt, s.EndsAt })
            .ToListAsync(cancellationToken))
            .ToLookup(s => s.ClassGroupId, s => (new TimeInterval(s.StartsAt, s.EndsAt), s.ClassName));

        return pending.ToDictionary(r => r.Id, r =>
        {
            var size = r.TargetClassGroupId.HasValue ? sizes.GetValueOrDefault(r.TargetClassGroupId.Value) : null;
            IReadOnlyList<ScheduleConflict> conflicts = size is null
                ? []
                : ScheduleConflictDetector.FindStudentConflicts(
                    r.StudentId,
                    sessions[size.Id].ToList(),
                    memberships.Where(m => m.StudentId == r.StudentId && m.ClassGroupId != size.Id && m.ClassGroupId != r.FromClassGroupId)
                        .SelectMany(m => sessions[m.ClassGroupId]).ToList());
            var conflict = conflicts.Count > 0 ? conflicts[0] : null;
            return new EnrollmentRequestReviewDto(
                size?.Active,
                size?.MaxStudents,
                conflict?.ExistingLabel,
                conflict?.ProposedInterval.StartsAt,
                Math.Max(0, balances.GetValueOrDefault(r.StudentId)));
        });
    }
}

public sealed record ResolveStudentEnrollmentRequestCommand(Guid RequestId, bool Approve, string? ReviewNote) : IRequest;

internal sealed class ResolveStudentEnrollmentRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ISender sender,
    TimeProvider timeProvider) : IRequestHandler<ResolveStudentEnrollmentRequestCommand>
{
    public async Task Handle(ResolveStudentEnrollmentRequestCommand request, CancellationToken cancellationToken)
    {
        var reviewerId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var entity = await dbContext.StudentEnrollmentRequests
            .SingleOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken)
            ?? throw NotFoundException.For<StudentEnrollmentRequest>(request.RequestId);

        entity.Resolve(request.Approve, reviewerId, request.ReviewNote, now);

        dbContext.Notifications.Add(Notification.Create(
            entity.StudentId,
            NotificationType.System,
            request.Approve ? "Yêu cầu ghi danh/lớp học đã được duyệt" : "Yêu cầu ghi danh/lớp học bị từ chối",
            string.IsNullOrWhiteSpace(request.ReviewNote)
                ? (request.Approve ? "Trung tâm đã duyệt yêu cầu của bạn." : "Yêu cầu của bạn chưa được chấp thuận.")
                : request.ReviewNote,
            now,
            "/student/courses"));
        if (entity.CreatedBy is { } requester && requester != entity.StudentId)
        {
            dbContext.Notifications.Add(Notification.Create(
                requester,
                NotificationType.System,
                request.Approve ? "Yêu cầu về lớp học của con đã được duyệt" : "Yêu cầu về lớp học của con bị từ chối",
                string.IsNullOrWhiteSpace(request.ReviewNote) ? "Xem chi tiết trong mục Ghi danh." : request.ReviewNote,
                now,
                "/parent/enrollment"));
        }

        // The decision and the class change are saved together: these commands use the same unit of work,
        // so a full class or a clash leaves the request pending.
        if (request.Approve)
        {
            await ApplyAsync(entity, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task ApplyAsync(StudentEnrollmentRequest entity, CancellationToken cancellationToken)
    {
        if (entity.TargetClassGroupId is { } targetId && currentUser.BranchScope is not null)
        {
            currentUser.EnsureBranch(await dbContext.ClassGroups
                .Where(c => c.Id == targetId).Select(c => c.BranchId).SingleOrDefaultAsync(cancellationToken));
        }

        if (entity.RequestType == EnrollmentRequestType.Enroll)
        {
            await sender.Send(new EnrollStudentCommand(entity.TargetClassGroupId!.Value, entity.StudentId), cancellationToken);
            return;
        }

        var enrollmentId = await dbContext.Enrollments
            .Where(e => e.ClassGroupId == entity.FromClassGroupId
                && e.StudentId == entity.StudentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold))
            .Select(e => (Guid?)e.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("The student is no longer in this class.");
        if (entity.RequestType == EnrollmentRequestType.Hold)
        {
            await sender.Send(new HoldEnrollmentCommand(enrollmentId, null, entity.Reason), cancellationToken);
        }
        else
        {
            await sender.Send(new TransferEnrollmentCommand(enrollmentId, entity.TargetClassGroupId!.Value, entity.Reason), cancellationToken);
        }
    }
}

// ---------------------------------------------------------------------------
// 6. Anonymous Class Feedback Survey
// ---------------------------------------------------------------------------

public sealed record SubmitClassFeedbackSurveyCommand(Guid ClassGroupId, int Rating, string? Comment) : IRequest;

internal sealed class SubmitClassFeedbackSurveyCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<SubmitClassFeedbackSurveyCommand>
{
    public async Task Handle(SubmitClassFeedbackSurveyCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        var enrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(e => e.StudentId == studentId && e.ClassGroupId == request.ClassGroupId, cancellationToken);
        if (!enrolled)
        {
            throw new ForbiddenException("You must be enrolled in this class to submit feedback.");
        }

        var hash = ClassFeedbackSurvey.ComputeAnonymousHash(tenantId, request.ClassGroupId, studentId);
        var already = await dbContext.ClassFeedbackSurveys
            .AnyAsync(s => s.ClassGroupId == request.ClassGroupId && s.StudentHash == hash, cancellationToken);
        if (already)
        {
            throw new ConflictException("You have already submitted anonymous feedback for this class.");
        }

        dbContext.ClassFeedbackSurveys.Add(ClassFeedbackSurvey.Create(
            tenantId,
            request.ClassGroupId,
            studentId,
            request.Rating,
            request.Comment,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
