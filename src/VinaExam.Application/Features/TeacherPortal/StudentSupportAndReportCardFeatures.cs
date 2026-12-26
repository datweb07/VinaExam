using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Lms;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.TeacherPortal;

// --- 1. At-Risk Student Detection (Free: lms.core, Teacher/Admin only) ---

public sealed record AtRiskStudentDto(
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string Severity,
    int RiskScore,
    int AbsencesLast30Days,
    int ConsecutiveAbsences,
    int MissingAssignmentsCount,
    decimal? RecentAverageScore10,
    bool HasLinkedParent,
    IReadOnlyList<string> Reasons);

public sealed record ClassAtRiskThresholdDto(Guid ClassGroupId, string ClassName, int AbsenceThreshold, decimal MinScore10);

public sealed record AtRiskOverviewDto(
    IReadOnlyList<ClassAtRiskThresholdDto> Thresholds,
    IReadOnlyList<AtRiskStudentDto> Students);

public sealed record GetAtRiskStudentsQuery(Guid? ClassGroupId = null) : IRequest<AtRiskOverviewDto>;

internal sealed class GetAtRiskStudentsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetAtRiskStudentsQuery, AtRiskOverviewDto>
{
    public async Task<AtRiskOverviewDto> Handle(GetAtRiskStudentsQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();
        var past30 = now.AddDays(-30);

        var classesQuery = dbContext.ClassGroups.AsNoTracking().Where(c => c.IsActive);
        if (currentUser.Role == UserRole.Teacher)
        {
            var accessible = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, userId, cancellationToken);
            classesQuery = classesQuery.Where(c => accessible.Contains(c.Id));
        }

        if (request.ClassGroupId.HasValue)
        {
            classesQuery = classesQuery.Where(c => c.Id == request.ClassGroupId.Value);
        }

        var classes = await classesQuery
            .Select(c => new { c.Id, c.Code, c.Name, c.AtRiskAbsenceThreshold, c.AtRiskMinScore10 })
            .ToListAsync(cancellationToken);

        var thresholds = classes
            .Select(c => new ClassAtRiskThresholdDto(c.Id, c.Name, c.AtRiskAbsenceThreshold, c.AtRiskMinScore10))
            .ToList();

        var classIds = classes.Select(c => c.Id).ToList();
        if (classIds.Count == 0)
        {
            return new AtRiskOverviewDto(thresholds, []);
        }

        var enrollments = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals u.Id
            where classIds.Contains(e.ClassGroupId) && e.Status == EnrollmentStatus.Active
            select new { e.ClassGroupId, e.StudentId, u.FullName, u.Email })
            .ToListAsync(cancellationToken);

        if (enrollments.Count == 0)
        {
            return new AtRiskOverviewDto(thresholds, []);
        }

        var studentIds = enrollments.Select(e => e.StudentId).Distinct().ToList();

        var attRecords = await dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(a => classIds.Contains(a.ClassSession.ClassGroupId) && studentIds.Contains(a.StudentId))
            .OrderByDescending(a => a.ClassSession.StartsAt)
            .Select(a => new { a.ClassSession.ClassGroupId, a.StudentId, a.Status, a.ClassSession.StartsAt })
            .ToListAsync(cancellationToken);

        var grades = await dbContext.ProgressGrades
            .AsNoTracking()
            .Where(g => classIds.Contains(g.ClassGroupId) && studentIds.Contains(g.StudentId) && g.MaxScore > 0 && !g.IsExempt)
            .OrderByDescending(g => g.GradedAt)
            .Select(g => new { g.ClassGroupId, g.StudentId, Score10 = g.Score / g.MaxScore * 10m, g.GradedAt })
            .ToListAsync(cancellationToken);

        var pastDueAssignments = await dbContext.Assignments
            .AsNoTracking()
            .Where(a => classIds.Contains(a.ClassGroupId) && !a.IsArchived && a.DueAt < now && a.DueAt >= past30)
            .Select(a => new { a.Id, a.ClassGroupId })
            .ToListAsync(cancellationToken);

        var pastDueIds = pastDueAssignments.Select(a => a.Id).ToList();
        var submissions = pastDueIds.Count == 0
            ? []
            : await dbContext.AssignmentSubmissions
                .AsNoTracking()
                .Where(s => pastDueIds.Contains(s.AssignmentId) && studentIds.Contains(s.StudentId))
                .Select(s => new { s.AssignmentId, s.StudentId })
                .ToListAsync(cancellationToken);

        var parentLinkedStudents = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .Where(l => studentIds.Contains(l.StudentId))
            .Select(l => l.StudentId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var parentLinkedSet = new HashSet<Guid>(parentLinkedStudents);

        var classMap = classes.ToDictionary(c => c.Id);
        var subSet = submissions.Select(s => (s.AssignmentId, s.StudentId)).ToHashSet();

        var results = new List<AtRiskStudentDto>();
        foreach (var en in enrollments)
        {
            var cls = classMap[en.ClassGroupId];
            var stAtt = attRecords.Where(a => a.ClassGroupId == en.ClassGroupId && a.StudentId == en.StudentId).ToList();
            var abs30 = stAtt.Count(a => a.StartsAt >= past30 && a.Status == AttendanceStatus.Absent);

            var consecutiveAbs = 0;
            foreach (var rec in stAtt)
            {
                if (rec.Status == AttendanceStatus.Absent)
                {
                    consecutiveAbs++;
                }
                else
                {
                    break;
                }
            }

            var stGrades = grades.Where(g => g.ClassGroupId == en.ClassGroupId && g.StudentId == en.StudentId).ToList();
            var recentGrades = stGrades.Where(g => g.GradedAt >= past30).ToList();
            decimal? recentAvg = recentGrades.Count > 0
                ? Math.Round(recentGrades.Average(x => x.Score10), 2, MidpointRounding.AwayFromZero)
                : (stGrades.Count > 0 ? Math.Round(stGrades.Take(5).Average(x => x.Score10), 2, MidpointRounding.AwayFromZero) : null);

            var clsAssignIds = pastDueAssignments.Where(a => a.ClassGroupId == en.ClassGroupId).Select(a => a.Id).ToList();
            var missingAssign = clsAssignIds.Count(aid => !subSet.Contains((aid, en.StudentId)));

            var reasons = new List<string>();
            var riskScore = 0;

            if (abs30 >= cls.AtRiskAbsenceThreshold)
            {
                reasons.Add($"Vắng {abs30} buổi trong 30 ngày (ngưỡng {cls.AtRiskAbsenceThreshold})");
                riskScore += 40;
            }

            if (consecutiveAbs >= 2)
            {
                reasons.Add($"Vắng {consecutiveAbs} buổi liên tiếp gần nhất");
                riskScore += 25;
            }

            if (recentAvg.HasValue && recentAvg.Value < cls.AtRiskMinScore10)
            {
                reasons.Add($"Điểm TB gần đây {recentAvg.Value:0.0}/10 (dưới ngưỡng {cls.AtRiskMinScore10:0.0})");
                riskScore += 35;
            }

            if (missingAssign >= 2)
            {
                reasons.Add($"Chưa nộp {missingAssign} bài tập đã quá hạn");
                riskScore += 20;
            }

            if (reasons.Count > 0)
            {
                var severity = riskScore >= 60 ? "High" : riskScore >= 35 ? "Medium" : "Low";
                results.Add(new AtRiskStudentDto(
                    en.StudentId,
                    en.FullName,
                    en.Email,
                    cls.Id,
                    cls.Code,
                    cls.Name,
                    severity,
                    riskScore,
                    abs30,
                    consecutiveAbs,
                    missingAssign,
                    recentAvg,
                    parentLinkedSet.Contains(en.StudentId),
                    reasons));
            }
        }

        return new AtRiskOverviewDto(
            thresholds,
            results.OrderByDescending(r => r.RiskScore).ThenBy(r => r.StudentName).ToList());
    }
}

public sealed record UpdateClassAtRiskThresholdsCommand(
    Guid ClassGroupId,
    int AbsenceThreshold,
    decimal MinScore10) : IRequest;

internal sealed class UpdateClassAtRiskThresholdsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UpdateClassAtRiskThresholdsCommand>
{
    public async Task Handle(UpdateClassAtRiskThresholdsCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var cls = await dbContext.ClassGroups
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, cls.Id, cancellationToken))
        {
            throw new ForbiddenException("You can only configure alert thresholds for your own classes.");
        }

        cls.UpdateAtRiskThresholds(request.AbsenceThreshold, request.MinScore10);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 2. Teacher Private Notes (Free, ADR-056: STRICT AUTHOR-ONLY) ---

public sealed record TeacherPrivateNoteDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    Guid? ClassGroupId,
    Guid? ClassSessionId,
    string Content,
    string? TagsCsv,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record GetMyPrivateNotesQuery(Guid? StudentId = null, Guid? ClassGroupId = null)
    : IRequest<IReadOnlyList<TeacherPrivateNoteDto>>;

internal sealed class GetMyPrivateNotesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetMyPrivateNotesQuery, IReadOnlyList<TeacherPrivateNoteDto>>
{
    public async Task<IReadOnlyList<TeacherPrivateNoteDto>> Handle(
        GetMyPrivateNotesQuery request,
        CancellationToken cancellationToken)
    {
        // ADR-056: ALWAYS filter strictly by AuthorTeacherId == callerId (even for Admin!).
        var authorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var query = dbContext.TeacherPrivateNotes
            .AsNoTracking()
            .Where(n => n.AuthorTeacherId == authorId);

        if (request.StudentId.HasValue)
        {
            query = query.Where(n => n.StudentId == request.StudentId.Value);
        }

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(n => n.ClassGroupId == request.ClassGroupId.Value);
        }

        return await (
            from n in query
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on n.StudentId equals u.Id into uJoin
            from st in uJoin.DefaultIfEmpty()
            orderby n.UpdatedAt ?? n.CreatedAt descending
            select new TeacherPrivateNoteDto(
                n.Id,
                n.StudentId,
                st != null ? st.FullName : string.Empty,
                n.ClassGroupId,
                n.ClassSessionId,
                n.Content,
                n.TagsCsv,
                n.CreatedAt,
                n.UpdatedAt))
            .Take(200)
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateTeacherPrivateNoteCommand(
    Guid StudentId,
    string Content,
    Guid? ClassGroupId = null,
    Guid? ClassSessionId = null,
    string? TagsCsv = null) : IRequest<TeacherPrivateNoteDto>;

internal sealed class CreateTeacherPrivateNoteCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<CreateTeacherPrivateNoteCommand, TeacherPrivateNoteDto>
{
    public async Task<TeacherPrivateNoteDto> Handle(CreateTeacherPrivateNoteCommand request, CancellationToken cancellationToken)
    {
        var authorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessStudentAsync(dbContext, authorId, request.StudentId, cancellationToken))
        {
            throw new ForbiddenException("You can only create private notes for students in your own classes.");
        }

        var entity = TeacherPrivateNote.Create(
            authorId,
            request.StudentId,
            request.Content,
            request.ClassGroupId,
            request.ClassSessionId,
            request.TagsCsv);

        dbContext.TeacherPrivateNotes.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => u.Id == request.StudentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? string.Empty;

        return new TeacherPrivateNoteDto(
            entity.Id,
            entity.StudentId,
            studentName,
            entity.ClassGroupId,
            entity.ClassSessionId,
            entity.Content,
            entity.TagsCsv,
            entity.CreatedAt,
            entity.UpdatedAt);
    }
}

public sealed record UpdateTeacherPrivateNoteCommand(Guid NoteId, string Content, string? TagsCsv = null) : IRequest;

internal sealed class UpdateTeacherPrivateNoteCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UpdateTeacherPrivateNoteCommand>
{
    public async Task Handle(UpdateTeacherPrivateNoteCommand request, CancellationToken cancellationToken)
    {
        var authorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.TeacherPrivateNotes
            .SingleOrDefaultAsync(n => n.Id == request.NoteId && n.AuthorTeacherId == authorId, cancellationToken)
            ?? throw NotFoundException.For<TeacherPrivateNote>(request.NoteId);

        entity.Update(request.Content, request.TagsCsv);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteTeacherPrivateNoteCommand(Guid NoteId) : IRequest;

internal sealed class DeleteTeacherPrivateNoteCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<DeleteTeacherPrivateNoteCommand>
{
    public async Task Handle(DeleteTeacherPrivateNoteCommand request, CancellationToken cancellationToken)
    {
        var authorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.TeacherPrivateNotes
            .SingleOrDefaultAsync(n => n.Id == request.NoteId && n.AuthorTeacherId == authorId, cancellationToken)
            ?? throw NotFoundException.For<TeacherPrivateNote>(request.NoteId);

        dbContext.TeacherPrivateNotes.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 3. Batch Contact Book with Template Variables (Free: lms.core) ---

public sealed record BatchContactBookResultDto(int EntriesCreated, int ParentNotificationsSent);

public sealed record BatchCreateContactBookCommand(
    Guid ClassGroupId,
    IReadOnlyList<Guid> StudentIds,
    ContactBookCategory Category,
    string TemplateContent,
    bool VisibleToParent = true) : IRequest<BatchContactBookResultDto>;

internal sealed class BatchCreateContactBookCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<BatchCreateContactBookCommand, BatchContactBookResultDto>
{
    public async Task<BatchContactBookResultDto> Handle(
        BatchCreateContactBookCommand request,
        CancellationToken cancellationToken)
    {
        var authorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var cls = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, authorId, cls.Id, cancellationToken))
        {
            throw new ForbiddenException("You can only write contact book entries for your own classes.");
        }

        if (string.IsNullOrWhiteSpace(request.TemplateContent))
        {
            throw new DomainException("Template content is required.");
        }

        var targetIds = request.StudentIds.Distinct().Take(150).ToList();
        var enrolledStudents = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals u.Id
            where e.ClassGroupId == cls.Id
                && e.Status == EnrollmentStatus.Active
                && (targetIds.Count == 0 || targetIds.Contains(e.StudentId))
            select new { e.StudentId, u.FullName })
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        foreach (var st in enrolledStudents)
        {
            var rendered = request.TemplateContent
                .Replace("{{studentName}}", st.FullName, StringComparison.OrdinalIgnoreCase)
                .Replace("{{className}}", cls.Name, StringComparison.OrdinalIgnoreCase);

            dbContext.ContactBookEntries.Add(ContactBookEntry.Create(
                cls.Id,
                st.StudentId,
                authorId,
                request.Category,
                rendered,
                request.VisibleToParent));
        }

        var parentNotifCount = 0;
        if (request.VisibleToParent && enrolledStudents.Count > 0)
        {
            var stIds = enrolledStudents.Select(s => s.StudentId).ToList();
            var stNames = enrolledStudents.ToDictionary(s => s.StudentId, s => s.FullName);
            var links = await dbContext.ParentStudentLinks
                .AsNoTracking()
                .Where(l => stIds.Contains(l.StudentId))
                .ToListAsync(cancellationToken);

            foreach (var link in links)
            {
                var stName = stNames.GetValueOrDefault(link.StudentId, "Học viên");
                dbContext.Notifications.Add(Notification.Create(
                    link.ParentId,
                    NotificationType.System,
                    $"Sổ liên lạc mới - {cls.Name}",
                    $"Giáo viên vừa gửi nhận xét mới cho {stName}.",
                    now,
                    "/parent"));
                parentNotifCount++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new BatchContactBookResultDto(enrolledStudents.Count, parentNotifCount);
    }
}

// --- 4. Targeted Class Notifications with Preview & Anti-Spam Cap (Free: lms.core) ---

public sealed record TargetedRecipientDto(Guid StudentId, string StudentName, bool HasLinkedParent);

public sealed record PreviewTargetedRecipientsQuery(
    Guid ClassGroupId,
    string AudienceGroup,
    decimal? ScoreThreshold = null) : IRequest<IReadOnlyList<TargetedRecipientDto>>;

internal sealed class PreviewTargetedRecipientsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<PreviewTargetedRecipientsQuery, IReadOnlyList<TargetedRecipientDto>>
{
    public async Task<IReadOnlyList<TargetedRecipientDto>> Handle(
        PreviewTargetedRecipientsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, request.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only target students in your own classes.");
        }

        var enrolled = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals u.Id
            where e.ClassGroupId == request.ClassGroupId && e.Status == EnrollmentStatus.Active
            orderby u.FullName
            select new { e.StudentId, u.FullName })
            .ToListAsync(cancellationToken);

        if (enrolled.Count == 0)
        {
            return [];
        }

        var matchedIds = new HashSet<Guid>(enrolled.Select(e => e.StudentId));
        var group = request.AudienceGroup.Trim().ToUpperInvariant();

        if (group == "ABSENTLASTSESSION")
        {
            var lastSessionId = await dbContext.ClassSessions
                .AsNoTracking()
                .Where(s => s.ClassGroupId == request.ClassGroupId && s.Status != ClassSessionStatus.Cancelled)
                .OrderByDescending(s => s.StartsAt)
                .Select(s => (Guid?)s.Id)
                .FirstOrDefaultAsync(cancellationToken);

            var absentIds = lastSessionId.HasValue
                ? await dbContext.AttendanceRecords
                    .AsNoTracking()
                    .Where(a => a.ClassSessionId == lastSessionId.Value && a.Status == AttendanceStatus.Absent)
                    .Select(a => a.StudentId)
                    .ToListAsync(cancellationToken)
                : [];
            matchedIds.IntersectWith(absentIds);
        }
        else if (group == "MISSINGASSIGNMENTS")
        {
            var now = timeProvider.GetUtcNow();
            var latestAssignmentId = await dbContext.Assignments
                .AsNoTracking()
                .Where(a => a.ClassGroupId == request.ClassGroupId && !a.IsArchived && a.DueAt <= now)
                .OrderByDescending(a => a.DueAt)
                .Select(a => (Guid?)a.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (latestAssignmentId.HasValue)
            {
                var submittedIds = await dbContext.AssignmentSubmissions
                    .AsNoTracking()
                    .Where(s => s.AssignmentId == latestAssignmentId.Value)
                    .Select(s => s.StudentId)
                    .ToListAsync(cancellationToken);
                matchedIds.ExceptWith(submittedIds);
            }
            else
            {
                matchedIds.Clear();
            }
        }
        else if (group == "LOWSCORE")
        {
            var cutoff = request.ScoreThreshold ?? 5.0m;
            var scores = await dbContext.ProgressGrades
                .AsNoTracking()
                .Where(g => g.ClassGroupId == request.ClassGroupId && g.MaxScore > 0 && !g.IsExempt)
                .Select(g => new { g.StudentId, Score10 = g.Score / g.MaxScore * 10m })
                .ToListAsync(cancellationToken);

            var lowIds = scores
                .GroupBy(s => s.StudentId)
                .Where(g => g.Average(x => x.Score10) < cutoff)
                .Select(g => g.Key)
                .ToList();
            matchedIds.IntersectWith(lowIds);
        }

        var parentLinked = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .Where(l => matchedIds.Contains(l.StudentId))
            .Select(l => l.StudentId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var parentSet = new HashSet<Guid>(parentLinked);

        return enrolled
            .Where(e => matchedIds.Contains(e.StudentId))
            .Select(e => new TargetedRecipientDto(e.StudentId, e.FullName, parentSet.Contains(e.StudentId)))
            .ToList();
    }
}

public sealed record SendTargetedNotificationResultDto(int StudentNotificationsSent, int ParentNotificationsSent);

public sealed record SendTargetedClassNotificationCommand(
    Guid ClassGroupId,
    string AudienceGroup,
    string Title,
    string Message,
    bool IncludeParents = true,
    decimal? ScoreThreshold = null,
    IReadOnlyList<Guid>? StudentIds = null) : IRequest<SendTargetedNotificationResultDto>;

internal sealed class SendTargetedClassNotificationCommandHandler(
    IAppDbContext dbContext,
    ISender sender,
    TimeProvider timeProvider) : IRequestHandler<SendTargetedClassNotificationCommand, SendTargetedNotificationResultDto>
{
    public async Task<SendTargetedNotificationResultDto> Handle(
        SendTargetedClassNotificationCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Message))
        {
            throw new DomainException("Notification title and message are required.");
        }

        var recipients = await sender.Send(
            new PreviewTargetedRecipientsQuery(request.ClassGroupId, request.AudienceGroup, request.ScoreThreshold),
            cancellationToken);
        if (request.StudentIds is { Count: > 0 } chosen)
        {
            // Narrows the audience to the ticked students; it can never add somebody from outside the class.
            recipients = recipients.Where(r => chosen.Contains(r.StudentId)).ToList();
        }

        if (recipients.Count == 0)
        {
            return new SendTargetedNotificationResultDto(0, 0);
        }

        var capped = recipients.Take(100).ToList();
        var now = timeProvider.GetUtcNow();
        foreach (var r in capped)
        {
            dbContext.Notifications.Add(Notification.Create(
                r.StudentId,
                NotificationType.System,
                request.Title.Trim(),
                request.Message.Trim(),
                now,
                $"/classes/{request.ClassGroupId}"));
        }

        var parentCount = 0;
        if (request.IncludeParents)
        {
            var stIds = capped.Select(r => r.StudentId).ToList();
            var parentIds = await dbContext.ParentStudentLinks
                .AsNoTracking()
                .Where(l => stIds.Contains(l.StudentId))
                .Select(l => l.ParentId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var pid in parentIds)
            {
                dbContext.Notifications.Add(Notification.Create(
                    pid,
                    NotificationType.System,
                    request.Title.Trim(),
                    request.Message.Trim(),
                    now,
                    "/parent"));
                parentCount++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new SendTargetedNotificationResultDto(capped.Count, parentCount);
    }
}

// --- 5. Student Report Cards (Pro: certificates.pdf) ---

public sealed record StudentReportCardDto(
    Guid Id,
    Guid ClassGroupId,
    string ClassName,
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    string PeriodLabel,
    decimal AttendanceScore10,
    decimal AssignmentScore10,
    decimal ExamScore10,
    decimal ProgressScore10,
    decimal FinalScore10,
    decimal AttendanceRatePercent,
    string? TeacherRemark,
    ReportCardStatus Status,
    DateTimeOffset? PublishedAt);

public sealed record GetClassReportCardsQuery(Guid ClassGroupId, string? PeriodLabel = null)
    : IRequest<IReadOnlyList<StudentReportCardDto>>;

internal sealed class GetClassReportCardsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetClassReportCardsQuery, IReadOnlyList<StudentReportCardDto>>
{
    public async Task<IReadOnlyList<StudentReportCardDto>> Handle(
        GetClassReportCardsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var cls = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, cls.Id, cancellationToken))
        {
            throw new ForbiddenException("You can only view report cards for your own classes.");
        }

        var query = dbContext.StudentReportCards.AsNoTracking().Where(r => r.ClassGroupId == cls.Id);
        if (!string.IsNullOrWhiteSpace(request.PeriodLabel))
        {
            var period = request.PeriodLabel.Trim();
            query = query.Where(r => r.PeriodLabel == period);
        }

        return await (
            from r in query
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on r.StudentId equals u.Id
            orderby r.PeriodLabel descending, u.FullName
            select new StudentReportCardDto(
                r.Id,
                r.ClassGroupId,
                cls.Name,
                r.StudentId,
                u.FullName,
                u.Email,
                r.PeriodLabel,
                r.AttendanceScore10,
                r.AssignmentScore10,
                r.ExamScore10,
                r.ProgressScore10,
                r.FinalScore10,
                r.AttendanceRatePercent,
                r.TeacherRemark,
                r.Status,
                r.PublishedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record GenerateClassReportCardsCommand(
    Guid ClassGroupId,
    string PeriodLabel,
    string? DefaultRemark = null) : IRequest<int>;

internal sealed class GenerateClassReportCardsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements,
    ISender sender) : IRequestHandler<GenerateClassReportCardsCommand, int>
{
    public async Task<int> Handle(GenerateClassReportCardsCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("certificates.pdf", cancellationToken);
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (string.IsNullOrWhiteSpace(request.PeriodLabel))
        {
            throw new DomainException("Period label is required.");
        }

        var period = request.PeriodLabel.Trim();
        var gradebook = await sender.Send(new GetClassGradebookQuery(request.ClassGroupId), cancellationToken);
        var history = await sender.Send(new GetClassAttendanceHistoryQuery(request.ClassGroupId), cancellationToken);
        var rateByStudent = history.StudentRates.ToDictionary(s => s.StudentId, s => s.AttendanceRatePercent);

        var existing = await dbContext.StudentReportCards
            .Where(r => r.ClassGroupId == request.ClassGroupId && r.PeriodLabel == period)
            .ToDictionaryAsync(r => r.StudentId, cancellationToken);

        var count = 0;
        foreach (var row in gradebook.Rows)
        {
            var attRate = rateByStudent.GetValueOrDefault(row.StudentId, 100m);
            if (existing.TryGetValue(row.StudentId, out var card))
            {
                if (card.Status == ReportCardStatus.Draft)
                {
                    card.UpdateScoresAndRemark(
                        row.AttendanceScore10,
                        row.AssignmentScore10,
                        row.ExamScore10,
                        row.ProgressScore10,
                        row.FinalScore10,
                        attRate,
                        card.TeacherRemark ?? request.DefaultRemark);
                    count++;
                }
            }
            else
            {
                dbContext.StudentReportCards.Add(StudentReportCard.CreateDraft(
                    request.ClassGroupId,
                    row.StudentId,
                    period,
                    row.AttendanceScore10,
                    row.AssignmentScore10,
                    row.ExamScore10,
                    row.ProgressScore10,
                    row.FinalScore10,
                    attRate,
                    teacherId,
                    request.DefaultRemark));
                count++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return count;
    }
}

public sealed record UpdateReportCardRemarkCommand(Guid ReportCardId, string? TeacherRemark) : IRequest;

internal sealed class UpdateReportCardRemarkCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<UpdateReportCardRemarkCommand>
{
    public async Task Handle(UpdateReportCardRemarkCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("certificates.pdf", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var card = await dbContext.StudentReportCards
            .SingleOrDefaultAsync(r => r.Id == request.ReportCardId, cancellationToken)
            ?? throw NotFoundException.For<StudentReportCard>(request.ReportCardId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, card.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only edit report cards in your own classes.");
        }

        card.UpdateRemark(request.TeacherRemark);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record PublishClassReportCardsCommand(
    Guid ClassGroupId,
    string PeriodLabel,
    IReadOnlyList<Guid>? ReportCardIds = null) : IRequest<int>;

internal sealed class PublishClassReportCardsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements,
    TimeProvider timeProvider) : IRequestHandler<PublishClassReportCardsCommand, int>
{
    public async Task<int> Handle(PublishClassReportCardsCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("certificates.pdf", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var cls = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, cls.Id, cancellationToken))
        {
            throw new ForbiddenException("You can only publish report cards for your own classes.");
        }

        var period = request.PeriodLabel.Trim();
        var query = dbContext.StudentReportCards
            .Where(r => r.ClassGroupId == cls.Id && r.PeriodLabel == period && r.Status == ReportCardStatus.Draft);
        if (request.ReportCardIds is { Count: > 0 })
        {
            query = query.Where(r => request.ReportCardIds.Contains(r.Id));
        }

        var drafts = await query.ToListAsync(cancellationToken);
        if (drafts.Count == 0)
        {
            return 0;
        }

        var now = timeProvider.GetUtcNow();
        var studentIds = drafts.Select(d => d.StudentId).Distinct().ToList();
        var parentLinks = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .Where(l => studentIds.Contains(l.StudentId))
            .ToListAsync(cancellationToken);

        foreach (var card in drafts)
        {
            card.Publish(userId, now);
            dbContext.Notifications.Add(Notification.Create(
                card.StudentId,
                NotificationType.GradePublished,
                $"Phiếu điểm {card.PeriodLabel} - {cls.Name}",
                $"Điểm tổng kết: {card.FinalScore10:0.00}/10 · Chuyên cần: {card.AttendanceRatePercent:0.#}%.",
                now,
                "/student/results"));

            foreach (var link in parentLinks.Where(l => l.StudentId == card.StudentId))
            {
                dbContext.Notifications.Add(Notification.Create(
                    link.ParentId,
                    NotificationType.GradePublished,
                    $"Phiếu điểm {card.PeriodLabel} - {cls.Name}",
                    $"Phiếu điểm và nhận xét của con đã được giáo viên công bố ({card.FinalScore10:0.00}/10).",
                    now,
                    "/parent"));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return drafts.Count;
    }
}
