using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.TeacherPortal;

// --- 1. Class Content Management (Edit / Archive / Delete / Clone) ---

public sealed record UpdateAnnouncementCommand(
    Guid AnnouncementId,
    string Title,
    string Content,
    bool IsPinned,
    DateTimeOffset? ScheduledPublishAt = null,
    string? AttachmentsJson = null,
    IReadOnlyList<Guid>? FileIds = null) : IRequest;

internal sealed class UpdateAnnouncementCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileAssetStore fileAssets) : IRequestHandler<UpdateAnnouncementCommand>
{
    public async Task Handle(UpdateAnnouncementCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.ClassAnnouncements
            .SingleOrDefaultAsync(a => a.Id == request.AnnouncementId, cancellationToken)
            ?? throw NotFoundException.For<ClassAnnouncement>(request.AnnouncementId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only edit announcements in your own classes.");
        }

        entity.Update(request.Title, request.Content, request.IsPinned, request.ScheduledPublishAt, request.AttachmentsJson);
        if (request.FileIds is not null)
        {
            await fileAssets.SetUsagesAsync(FileOwnerType.Announcement, entity.Id, request.FileIds, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ArchiveAnnouncementCommand(Guid AnnouncementId, bool Archived) : IRequest;

internal sealed class ArchiveAnnouncementCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<ArchiveAnnouncementCommand>
{
    public async Task Handle(ArchiveAnnouncementCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.ClassAnnouncements
            .SingleOrDefaultAsync(a => a.Id == request.AnnouncementId, cancellationToken)
            ?? throw NotFoundException.For<ClassAnnouncement>(request.AnnouncementId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only archive announcements in your own classes.");
        }

        entity.SetArchived(request.Archived);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteAnnouncementCommand(Guid AnnouncementId) : IRequest;

internal sealed class DeleteAnnouncementCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<DeleteAnnouncementCommand>
{
    public async Task Handle(DeleteAnnouncementCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.ClassAnnouncements
            .SingleOrDefaultAsync(a => a.Id == request.AnnouncementId, cancellationToken)
            ?? throw NotFoundException.For<ClassAnnouncement>(request.AnnouncementId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only delete announcements in your own classes.");
        }

        dbContext.ClassAnnouncements.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record UpdateMaterialCommand(
    Guid MaterialId,
    string ChapterName,
    string Title,
    MaterialType Type,
    string Url,
    string? Description,
    int SortOrder = 0,
    DateTimeOffset? UnlockAt = null,
    string? AttachmentsJson = null) : IRequest;

internal sealed class UpdateMaterialCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UpdateMaterialCommand>
{
    public async Task Handle(UpdateMaterialCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.LearningMaterials
            .SingleOrDefaultAsync(m => m.Id == request.MaterialId, cancellationToken)
            ?? throw NotFoundException.For<LearningMaterial>(request.MaterialId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only edit materials in your own classes.");
        }

        entity.Update(request.ChapterName, request.Title, request.Type, request.Url, request.Description, request.SortOrder, request.UnlockAt, request.AttachmentsJson);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ArchiveMaterialCommand(Guid MaterialId, bool Archived) : IRequest;

internal sealed class ArchiveMaterialCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<ArchiveMaterialCommand>
{
    public async Task Handle(ArchiveMaterialCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.LearningMaterials
            .SingleOrDefaultAsync(m => m.Id == request.MaterialId, cancellationToken)
            ?? throw NotFoundException.For<LearningMaterial>(request.MaterialId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only archive materials in your own classes.");
        }

        entity.SetArchived(request.Archived);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteMaterialCommand(Guid MaterialId) : IRequest;

internal sealed class DeleteMaterialCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<DeleteMaterialCommand>
{
    public async Task Handle(DeleteMaterialCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.LearningMaterials
            .SingleOrDefaultAsync(m => m.Id == request.MaterialId, cancellationToken)
            ?? throw NotFoundException.For<LearningMaterial>(request.MaterialId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only delete materials in your own classes.");
        }

        dbContext.LearningMaterials.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record UpdateAssignmentContentCommand(
    Guid AssignmentId,
    string Title,
    string? Description,
    string? AttachmentsJson = null) : IRequest;

internal sealed class UpdateAssignmentContentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UpdateAssignmentContentCommand>
{
    public async Task Handle(UpdateAssignmentContentCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.Assignments
            .SingleOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(request.AssignmentId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only edit assignments in your own classes.");
        }

        entity.UpdateContent(request.Title, request.Description, request.AttachmentsJson);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ArchiveAssignmentCommand(Guid AssignmentId, bool Archived) : IRequest;

internal sealed class ArchiveAssignmentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<ArchiveAssignmentCommand>
{
    public async Task Handle(ArchiveAssignmentCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.Assignments
            .SingleOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(request.AssignmentId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only archive assignments in your own classes.");
        }

        entity.SetArchived(request.Archived);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteAssignmentCommand(Guid AssignmentId) : IRequest;

internal sealed class DeleteAssignmentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<DeleteAssignmentCommand>
{
    public async Task Handle(DeleteAssignmentCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.Assignments
            .SingleOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(request.AssignmentId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only delete assignments in your own classes.");
        }

        dbContext.Assignments.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record CloneClassContentResultDto(
    int AnnouncementsCopied,
    int MaterialsCopied,
    int AssignmentsCopied,
    int LessonPlanItemsCopied);

public sealed record CloneClassContentCommand(
    Guid TargetClassGroupId,
    Guid SourceClassGroupId,
    bool IncludeAnnouncements = true,
    bool IncludeMaterials = true,
    bool IncludeAssignments = true,
    bool IncludeLessonPlan = false) : IRequest<CloneClassContentResultDto>;

internal sealed class CloneClassContentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CloneClassContentCommand, CloneClassContentResultDto>
{
    public async Task<CloneClassContentResultDto> Handle(CloneClassContentCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (request.TargetClassGroupId == request.SourceClassGroupId)
        {
            throw new DomainException("Source and target classes must be different.");
        }

        if (currentUser.Role == UserRole.Teacher)
        {
            var canSource = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, request.SourceClassGroupId, cancellationToken);
            var canTarget = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, request.TargetClassGroupId, cancellationToken);
            if (!canSource || !canTarget)
            {
                throw new ForbiddenException("You can only clone content between classes assigned to you.");
            }
        }

        // Dates keep their distance to the first day of class (B9): clearing them would open scheduled content at once.
        var starts = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.Id == request.SourceClassGroupId || c.Id == request.TargetClassGroupId)
            .ToDictionaryAsync(c => c.Id, c => c.StartDate, cancellationToken);
        if (!starts.TryGetValue(request.SourceClassGroupId, out var sourceStart)
            || !starts.TryGetValue(request.TargetClassGroupId, out var targetStart))
        {
            throw new NotFoundException("The source or target class was not found.");
        }

        var offset = ContentSnapshots.OffsetBetween(sourceStart, targetStart);
        var now = timeProvider.GetUtcNow();
        int annCount = 0, matCount = 0, assignCount = 0, planCount = 0;

        // The course page may hold the opening time instead of the record itself.
        var opening = (await (
            from i in dbContext.ClassContentItems.AsNoTracking()
            join sec in dbContext.ClassContentSections.AsNoTracking() on i.SectionId equals sec.Id
            where i.ClassGroupId == request.SourceClassGroupId && i.ReferenceId != null
            select new { i.Type, Reference = i.ReferenceId!.Value, Item = i.AvailableFrom, Section = sec.AvailableFrom })
            .ToListAsync(cancellationToken))
            .ToDictionary(x => (x.Type, x.Reference), x => x.Item > x.Section || x.Section is null ? x.Item : x.Section);

        if (request.IncludeAnnouncements)
        {
            var srcAnn = await dbContext.ClassAnnouncements
                .AsNoTracking()
                .Where(a => a.ClassGroupId == request.SourceClassGroupId && !a.IsArchived)
                .ToListAsync(cancellationToken);

            foreach (var a in srcAnn)
            {
                dbContext.ClassAnnouncements.Add(ClassAnnouncement.Create(
                    request.TargetClassGroupId,
                    userId,
                    a.Title,
                    a.Content,
                    a.IsPinned,
                    scheduledPublishAt: a.ScheduledPublishAt > now ? a.ScheduledPublishAt?.Add(offset) : null,
                    attachmentsJson: a.AttachmentsJson));
            }

            annCount = srcAnn.Count;
        }

        if (request.IncludeMaterials)
        {
            var srcMat = await dbContext.LearningMaterials
                .AsNoTracking()
                .Where(m => m.ClassGroupId == request.SourceClassGroupId && !m.IsArchived)
                .OrderBy(m => m.SortOrder)
                .ToListAsync(cancellationToken);

            var files = await LoadFileIdsAsync(FileOwnerType.Material, srcMat.Select(m => m.Id).ToList(), cancellationToken);
            foreach (var m in srcMat)
            {
                var copy = LearningMaterial.Create(
                    request.TargetClassGroupId,
                    m.ChapterName,
                    m.Title,
                    m.Type,
                    m.Url,
                    userId,
                    m.Description,
                    m.SortOrder,
                    (opening.GetValueOrDefault((ContentItemType.Material, m.Id)) ?? m.UnlockAt)?.Add(offset),
                    m.AttachmentsJson);
                dbContext.LearningMaterials.Add(copy);
                ContentSnapshots.AddUsages(dbContext, FileOwnerType.Material, copy.Id, files[m.Id].ToList());
            }

            matCount = srcMat.Count;
        }

        if (request.IncludeAssignments)
        {
            var srcAssign = await dbContext.Assignments
                .AsNoTracking()
                .Where(a => a.ClassGroupId == request.SourceClassGroupId && !a.IsArchived)
                .ToListAsync(cancellationToken);

            var files = await LoadFileIdsAsync(FileOwnerType.Assignment, srcAssign.Select(x => x.Id).ToList(), cancellationToken);
            foreach (var a in srcAssign)
            {
                var copy = ContentSnapshots.CreateAssignment(
                    request.TargetClassGroupId,
                    userId,
                    AssignmentSnapshot.From(a) with { OpensAt = opening.GetValueOrDefault((ContentItemType.Assignment, a.Id)) ?? a.OpensAt },
                    offset,
                    now);
                dbContext.Assignments.Add(copy);
                ContentSnapshots.AddUsages(dbContext, FileOwnerType.Assignment, copy.Id, files[a.Id].ToList());
            }

            assignCount = srcAssign.Count;
        }

        if (request.IncludeLessonPlan)
        {
            var srcPlan = await dbContext.LessonPlanItems
                .AsNoTracking()
                .Where(p => p.ClassGroupId == request.SourceClassGroupId)
                .OrderBy(p => p.OrderIndex)
                .ToListAsync(cancellationToken);

            foreach (var p in srcPlan)
            {
                dbContext.LessonPlanItems.Add(LessonPlanItem.Create(
                    request.TargetClassGroupId,
                    p.OrderIndex,
                    p.SessionNumber,
                    p.Title,
                    p.Objectives));
            }

            planCount = srcPlan.Count;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new CloneClassContentResultDto(annCount, matCount, assignCount, planCount);
    }

    private async Task<ILookup<Guid, Guid>> LoadFileIdsAsync(
        FileOwnerType type, List<Guid> ownerIds, CancellationToken cancellationToken) =>
        (await dbContext.FileAssetUsages.AsNoTracking()
            .Where(u => u.OwnerType == type && ownerIds.Contains(u.OwnerId))
            .OrderBy(u => u.SortOrder)
            .Select(u => new { u.OwnerId, u.FileAssetId })
            .ToListAsync(cancellationToken))
            .ToLookup(u => u.OwnerId, u => u.FileAssetId);
}

// --- 2. Session Logbook ("Sổ đầu bài") ---

public sealed record SessionLogbookEntryDto(
    Guid? LogbookId,
    Guid ClassSessionId,
    Guid ClassGroupId,
    string ClassName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    ClassSessionStatus SessionStatus,
    string? SessionTopicTitle,
    string? TopicTaught,
    string? LessonSummary,
    string? HomeworkAssigned,
    string? GeneralRemarks,
    bool ShareHomeworkWithStudents,
    DateTimeOffset? LoggedAt,
    IReadOnlyList<string> AbsentStudentNames,
    int PresentCount,
    int AbsentCount);

public sealed record GetClassLogbookQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<SessionLogbookEntryDto>>;

internal sealed class GetClassLogbookQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetClassLogbookQuery, IReadOnlyList<SessionLogbookEntryDto>>
{
    public async Task<IReadOnlyList<SessionLogbookEntryDto>> Handle(
        GetClassLogbookQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        var isNonStaff = currentUser.Role is UserRole.Student or UserRole.Parent;
        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only view logbooks for your own classes.");
            }
        }
        else if (currentUser.Role == UserRole.Student)
        {
            var enrolled = await dbContext.Enrollments
                .AsNoTracking()
                .AnyAsync(e => e.ClassGroupId == request.ClassGroupId && e.StudentId == userId && e.Status == EnrollmentStatus.Active, cancellationToken);
            if (!enrolled)
            {
                throw new ForbiddenException("You are not enrolled in this class.");
            }
        }
        else if (currentUser.Role == UserRole.Parent)
        {
            var canAccess = await ParentScopeHelper.CanAccessClassAsync(
                dbContext,
                userId,
                request.ClassGroupId,
                requireScheduleConsent: true,
                includeCompleted: false,
                cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You do not have access to this class logbook.");
            }
        }

        var sessions = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.ClassGroupId == request.ClassGroupId)
            .OrderByDescending(s => s.StartsAt)
            .Select(s => new { s.Id, s.StartsAt, s.EndsAt, s.Status, s.TopicTitle })
            .ToListAsync(cancellationToken);

        var sessionIds = sessions.Select(s => s.Id).ToList();
        var logbooks = sessionIds.Count == 0
            ? new Dictionary<Guid, SessionLogbook>()
            : await dbContext.SessionLogbooks
                .AsNoTracking()
                .Where(l => sessionIds.Contains(l.ClassSessionId))
                .ToDictionaryAsync(l => l.ClassSessionId, cancellationToken);

        var attendanceRows = isNonStaff || sessionIds.Count == 0
            ? []
            : await (
                from a in dbContext.AttendanceRecords.AsNoTracking()
                join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.StudentId equals u.Id
                where sessionIds.Contains(a.ClassSessionId)
                select new { a.ClassSessionId, a.Status, StudentName = u.FullName })
                .ToListAsync(cancellationToken);

        var attBySession = attendanceRows.GroupBy(a => a.ClassSessionId).ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<SessionLogbookEntryDto>(sessions.Count);
        foreach (var s in sessions)
        {
            logbooks.TryGetValue(s.Id, out var lb);
            if (isNonStaff && (lb is null || !lb.ShareHomeworkWithStudents))
            {
                continue;
            }

            var att = attBySession.GetValueOrDefault(s.Id, []);
            var absentNames = isNonStaff
                ? (IReadOnlyList<string>)[]
                : att.Where(a => a.Status == AttendanceStatus.Absent).Select(a => a.StudentName).OrderBy(n => n).ToList();

            result.Add(new SessionLogbookEntryDto(
                lb?.Id,
                s.Id,
                classGroup.Id,
                classGroup.Name,
                s.StartsAt,
                s.EndsAt,
                s.Status,
                s.TopicTitle,
                lb?.TopicTaught,
                lb?.LessonSummary,
                lb?.HomeworkAssigned,
                isNonStaff ? null : lb?.GeneralRemarks,
                lb?.ShareHomeworkWithStudents ?? true,
                lb?.LoggedAt,
                absentNames,
                isNonStaff ? 0 : att.Count(a => a.Status is AttendanceStatus.Present or AttendanceStatus.Late),
                isNonStaff ? 0 : absentNames.Count));
        }

        return result;
    }
}

public sealed record UpsertSessionLogbookCommand(
    Guid ClassSessionId,
    string TopicTaught,
    string LessonSummary,
    string? HomeworkAssigned,
    string? GeneralRemarks,
    bool ShareHomeworkWithStudents = true) : IRequest<Guid>;

internal sealed class UpsertSessionLogbookCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UpsertSessionLogbookCommand, Guid>
{
    public async Task<Guid> Handle(UpsertSessionLogbookCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var session = await dbContext.ClassSessions
            .Include(s => s.ClassGroup)
            .SingleOrDefaultAsync(s => s.Id == request.ClassSessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.ClassSessionId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var canLog = session.TeacherId == userId
                || session.SubstituteTeacherId == userId
                || session.ClassGroup.TeacherId == userId;
            if (!canLog)
            {
                throw new ForbiddenException("You can only record logbooks for sessions assigned to you.");
            }
        }

        var now = timeProvider.GetUtcNow();
        var existing = await dbContext.SessionLogbooks
            .SingleOrDefaultAsync(l => l.ClassSessionId == session.Id, cancellationToken);

        var hadSharedHomework = existing is not null
            && existing.ShareHomeworkWithStudents
            && !string.IsNullOrWhiteSpace(existing.HomeworkAssigned);
        var hasSharedHomeworkNow = request.ShareHomeworkWithStudents
            && !string.IsNullOrWhiteSpace(request.HomeworkAssigned);

        if (existing is not null)
        {
            existing.Update(
                request.TopicTaught,
                request.LessonSummary,
                request.HomeworkAssigned,
                request.GeneralRemarks,
                request.ShareHomeworkWithStudents,
                now);
        }
        else
        {
            existing = SessionLogbook.Create(
                session.Id,
                session.ClassGroupId,
                userId,
                request.TopicTaught,
                request.LessonSummary,
                request.HomeworkAssigned,
                request.GeneralRemarks,
                request.ShareHomeworkWithStudents,
                now);
            dbContext.SessionLogbooks.Add(existing);
        }

        // Notify enrolled students only when shared homework is newly published (avoid spam on minor edits)
        if (hasSharedHomeworkNow && !hadSharedHomework)
        {
            var enrolledStudentIds = await dbContext.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassGroupId == session.ClassGroupId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold))
                .Select(e => e.StudentId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var preview = request.HomeworkAssigned!.Trim();
            if (preview.Length > 140)
            {
                preview = preview[..137] + "...";
            }

            foreach (var studentId in enrolledStudentIds)
            {
                dbContext.Notifications.Add(Notification.Create(
                    studentId,
                    NotificationType.AssignmentDue,
                    $"Bài tập về nhà mới - {session.ClassGroup.Name}",
                    $"{request.TopicTaught.Trim()}: {preview}",
                    now,
                    "/student/schedule"));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return existing.Id;
    }
}

// --- 3. Lesson Plan / Syllabus (Pro: lms.lesson_plans) ---

public sealed record LessonPlanItemDto(
    Guid Id,
    Guid ClassGroupId,
    int OrderIndex,
    int SessionNumber,
    string Title,
    string? Objectives,
    Guid? LinkedMaterialId,
    Guid? LinkedAssignmentId,
    bool IsCompleted,
    DateTimeOffset? CompletedAt);

public sealed record ClassLessonPlanDto(
    Guid ClassGroupId,
    string ClassName,
    int TotalItems,
    int CompletedItems,
    int TaughtSessionsCount,
    int PlannedSessionsCount,
    IReadOnlyList<LessonPlanItemDto> Items,
    bool ShareLessonPlanWithStudents = false);

public sealed record SetClassLessonPlanSharingCommand(
    Guid ClassGroupId,
    bool ShareWithStudents) : IRequest;

internal sealed class SetClassLessonPlanSharingCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<SetClassLessonPlanSharingCommand>
{
    public async Task Handle(SetClassLessonPlanSharingCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("lms.lesson_plans", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var classGroup = await dbContext.ClassGroups
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only update lesson plan settings for your own classes.");
            }
        }

        classGroup.SetShareLessonPlanWithStudents(request.ShareWithStudents);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record GetClassLessonPlanQuery(Guid ClassGroupId) : IRequest<ClassLessonPlanDto>;

internal sealed class GetClassLessonPlanQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetClassLessonPlanQuery, ClassLessonPlanDto>
{
    public async Task<ClassLessonPlanDto> Handle(GetClassLessonPlanQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .Include(c => c.Course)
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only view lesson plans for your own classes.");
            }
        }

        var items = await dbContext.LessonPlanItems
            .AsNoTracking()
            .Where(i => i.ClassGroupId == request.ClassGroupId)
            .OrderBy(i => i.OrderIndex)
            .ThenBy(i => i.SessionNumber)
            .Select(i => new LessonPlanItemDto(
                i.Id,
                i.ClassGroupId,
                i.OrderIndex,
                i.SessionNumber,
                i.Title,
                i.Objectives,
                i.LinkedMaterialId,
                i.LinkedAssignmentId,
                i.IsCompleted,
                i.CompletedAt))
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var taughtSessions = await dbContext.ClassSessions
            .AsNoTracking()
            .CountAsync(
                s => s.ClassGroupId == request.ClassGroupId
                    && s.Status != ClassSessionStatus.Cancelled
                    && (s.Status == ClassSessionStatus.Completed || s.EndsAt <= now),
                cancellationToken);

        return new ClassLessonPlanDto(
            classGroup.Id,
            classGroup.Name,
            items.Count,
            items.Count(i => i.IsCompleted),
            taughtSessions,
            classGroup.Course.TotalSessions,
            items,
            classGroup.ShareLessonPlanWithStudents);
    }
}

public sealed record UpsertLessonPlanItemCommand(
    Guid ClassGroupId,
    Guid? ItemId,
    int OrderIndex,
    int SessionNumber,
    string Title,
    string? Objectives,
    Guid? LinkedMaterialId,
    Guid? LinkedAssignmentId) : IRequest<LessonPlanItemDto>;

internal sealed class UpsertLessonPlanItemCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<UpsertLessonPlanItemCommand, LessonPlanItemDto>
{
    public async Task<LessonPlanItemDto> Handle(UpsertLessonPlanItemCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("lms.lesson_plans", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, request.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only edit lesson plans for your own classes.");
        }

        LessonPlanItem entity;
        if (request.ItemId.HasValue)
        {
            entity = await dbContext.LessonPlanItems
                .SingleOrDefaultAsync(i => i.Id == request.ItemId.Value && i.ClassGroupId == request.ClassGroupId, cancellationToken)
                ?? throw NotFoundException.For<LessonPlanItem>(request.ItemId.Value);

            entity.Update(request.OrderIndex, request.SessionNumber, request.Title, request.Objectives, request.LinkedMaterialId, request.LinkedAssignmentId);
        }
        else
        {
            entity = LessonPlanItem.Create(
                request.ClassGroupId,
                request.OrderIndex,
                request.SessionNumber,
                request.Title,
                request.Objectives,
                request.LinkedMaterialId,
                request.LinkedAssignmentId);
            dbContext.LessonPlanItems.Add(entity);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new LessonPlanItemDto(
            entity.Id,
            entity.ClassGroupId,
            entity.OrderIndex,
            entity.SessionNumber,
            entity.Title,
            entity.Objectives,
            entity.LinkedMaterialId,
            entity.LinkedAssignmentId,
            entity.IsCompleted,
            entity.CompletedAt);
    }
}

public sealed record ToggleLessonPlanItemCompletedCommand(Guid ItemId, bool Completed) : IRequest;

internal sealed class ToggleLessonPlanItemCompletedCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements,
    TimeProvider timeProvider) : IRequestHandler<ToggleLessonPlanItemCompletedCommand>
{
    public async Task Handle(ToggleLessonPlanItemCompletedCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("lms.lesson_plans", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.LessonPlanItems
            .SingleOrDefaultAsync(i => i.Id == request.ItemId, cancellationToken)
            ?? throw NotFoundException.For<LessonPlanItem>(request.ItemId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only update lesson plans for your own classes.");
        }

        entity.SetCompleted(request.Completed, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteLessonPlanItemCommand(Guid ItemId) : IRequest;

internal sealed class DeleteLessonPlanItemCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<DeleteLessonPlanItemCommand>
{
    public async Task Handle(DeleteLessonPlanItemCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("lms.lesson_plans", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.LessonPlanItems
            .SingleOrDefaultAsync(i => i.Id == request.ItemId, cancellationToken)
            ?? throw NotFoundException.For<LessonPlanItem>(request.ItemId);

        if (currentUser.Role == UserRole.Teacher && !await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, entity.ClassGroupId, cancellationToken))
        {
            throw new ForbiddenException("You can only delete lesson plans for your own classes.");
        }

        dbContext.LessonPlanItems.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 4. Teacher Schedule Requests (Leave / Reschedule + Minimal Admin Approval Queue) ---

public sealed record TeacherScheduleRequestDto(
    Guid Id,
    Guid TeacherId,
    string TeacherName,
    Guid ClassSessionId,
    Guid ClassGroupId,
    string ClassName,
    DateTimeOffset SessionStartsAt,
    DateTimeOffset SessionEndsAt,
    TeacherScheduleRequestType RequestType,
    string Reason,
    Guid? ProposedSubstituteTeacherId,
    string? ProposedSubstituteTeacherName,
    DateTimeOffset? ProposedMakeupStartsAt,
    DateTimeOffset? ProposedMakeupEndsAt,
    TeacherScheduleRequestStatus Status,
    string? AdminNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

public sealed record GetTeacherScheduleRequestsQuery(bool AdminAll = false, TeacherScheduleRequestStatus? Status = null)
    : IRequest<IReadOnlyList<TeacherScheduleRequestDto>>;

internal sealed class GetTeacherScheduleRequestsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetTeacherScheduleRequestsQuery, IReadOnlyList<TeacherScheduleRequestDto>>
{
    public async Task<IReadOnlyList<TeacherScheduleRequestDto>> Handle(
        GetTeacherScheduleRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var query = dbContext.TeacherScheduleRequests.AsNoTracking();

        if (!request.AdminAll || currentUser.Role != UserRole.Admin)
        {
            query = query.Where(r => r.TeacherId == userId);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(r => r.Status == request.Status.Value);
        }

        return await (
            from r in query
            join s in dbContext.ClassSessions.AsNoTracking() on r.ClassSessionId equals s.Id
            join c in dbContext.ClassGroups.AsNoTracking() on r.ClassGroupId equals c.Id
            join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on r.TeacherId equals t.Id
            join sub in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
                on r.ProposedSubstituteTeacherId equals sub.Id into subJoin
            from subTeacher in subJoin.DefaultIfEmpty()
            orderby r.CreatedAt descending
            select new TeacherScheduleRequestDto(
                r.Id,
                r.TeacherId,
                t.FullName,
                r.ClassSessionId,
                r.ClassGroupId,
                c.Name,
                s.StartsAt,
                s.EndsAt,
                r.RequestType,
                r.Reason,
                r.ProposedSubstituteTeacherId,
                subTeacher != null ? subTeacher.FullName : null,
                r.ProposedMakeupStartsAt,
                r.ProposedMakeupEndsAt,
                r.Status,
                r.AdminNote,
                r.CreatedAt,
                r.ReviewedAt))
            .Take(100)
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateTeacherScheduleRequestCommand(
    Guid ClassSessionId,
    TeacherScheduleRequestType RequestType,
    string Reason,
    Guid? ProposedSubstituteTeacherId = null,
    DateTimeOffset? ProposedMakeupStartsAt = null,
    DateTimeOffset? ProposedMakeupEndsAt = null,
    Guid? ProposedClassroomId = null) : IRequest<Guid>;

internal sealed class CreateTeacherScheduleRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreateTeacherScheduleRequestCommand, Guid>
{
    public async Task<Guid> Handle(CreateTeacherScheduleRequestCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var session = await dbContext.ClassSessions
            .AsNoTracking()
            .Include(s => s.ClassGroup)
            .SingleOrDefaultAsync(s => s.Id == request.ClassSessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.ClassSessionId);

        if (currentUser.Role == UserRole.Teacher && session.TeacherId != teacherId && session.ClassGroup.TeacherId != teacherId)
        {
            throw new ForbiddenException("You can only submit leave/reschedule requests for your own teaching sessions.");
        }

        var entity = TeacherScheduleRequest.Create(
            teacherId,
            session.Id,
            session.ClassGroupId,
            request.RequestType,
            request.Reason,
            request.ProposedSubstituteTeacherId,
            request.ProposedMakeupStartsAt,
            request.ProposedMakeupEndsAt,
            request.ProposedClassroomId);

        dbContext.TeacherScheduleRequests.Add(entity);

        // Notify active Admins in this tenant.
        var now = timeProvider.GetUtcNow();
        var adminIds = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Admin && u.IsActive)
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        foreach (var adminId in adminIds)
        {
            dbContext.Notifications.Add(Notification.Create(
                adminId,
                NotificationType.System,
                $"Đề xuất {(request.RequestType == TeacherScheduleRequestType.Leave ? "xin nghỉ / dạy thay" : "đổi lịch / dạy bù")} - {session.ClassGroup.Name}",
                request.Reason,
                now,
                "/admin/schedule"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public sealed record ResolveTeacherScheduleRequestCommand(
    Guid RequestId,
    bool Approve,
    string? AdminNote,
    Guid? SubstituteTeacherId = null,
    DateTimeOffset? MakeupStartsAt = null,
    DateTimeOffset? MakeupEndsAt = null,
    Guid? MakeupClassroomId = null) : IRequest;

internal sealed class ResolveTeacherScheduleRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ResolveTeacherScheduleRequestCommand>
{
    public async Task Handle(ResolveTeacherScheduleRequestCommand request, CancellationToken cancellationToken)
    {
        var adminId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var entity = await dbContext.TeacherScheduleRequests
            .SingleOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken)
            ?? throw NotFoundException.For<TeacherScheduleRequest>(request.RequestId);

        entity.Resolve(request.Approve, adminId, request.AdminNote, now);

        if (request.Approve)
        {
            var session = await dbContext.ClassSessions
                .SingleOrDefaultAsync(s => s.Id == entity.ClassSessionId, cancellationToken);

            if (session is not null && session.Status != ClassSessionStatus.Cancelled)
            {
                var effectiveSubId = request.SubstituteTeacherId ?? entity.ProposedSubstituteTeacherId;
                var effectiveMakeupStart = request.MakeupStartsAt ?? entity.ProposedMakeupStartsAt;
                var effectiveMakeupEnd = request.MakeupEndsAt ?? entity.ProposedMakeupEndsAt;
                var effectiveRoomId = request.MakeupClassroomId ?? entity.ProposedClassroomId ?? session.ClassroomId;

                if (entity.RequestType == TeacherScheduleRequestType.Leave && effectiveSubId.HasValue)
                {
                    session.AssignSubstitute(effectiveSubId.Value, request.AdminNote ?? entity.Reason);
                }
                else if (entity.RequestType == TeacherScheduleRequestType.Reschedule
                    && effectiveMakeupStart.HasValue
                    && effectiveMakeupEnd.HasValue)
                {
                    session.Cancel($"Rescheduled: {entity.Reason}");
                    var makeup = ClassSession.CreateMakeup(
                        session.ClassGroupId,
                        effectiveRoomId,
                        effectiveSubId ?? session.TeacherId,
                        effectiveMakeupStart.Value,
                        effectiveMakeupEnd.Value,
                        originalSessionId: session.Id,
                        topicTitle: session.TopicTitle,
                        notes: request.AdminNote ?? entity.Reason);
                    dbContext.ClassSessions.Add(makeup);
                }
            }
        }

        dbContext.Notifications.Add(Notification.Create(
            entity.TeacherId,
            NotificationType.System,
            request.Approve ? "Yêu cầu đổi lịch / xin nghỉ đã được duyệt" : "Yêu cầu đổi lịch / xin nghỉ bị từ chối",
            string.IsNullOrWhiteSpace(request.AdminNote)
                ? (request.Approve ? "Quản trị viên đã chấp thuận yêu cầu của bạn." : "Yêu cầu của bạn chưa được chấp thuận.")
                : request.AdminNote,
            now,
            "/teacher/logbook"));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 5. My Teaching Hours (ADR-053: Read-Only, NO Pay Rates / NO Salary Amounts) ---

public sealed record TeacherTeachingHourSessionDto(
    Guid SessionId,
    Guid ClassGroupId,
    string ClassName,
    string ClassroomName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    decimal DurationHours,
    string? TopicTitle,
    bool IsMakeup,
    bool IsSubstitute);

public sealed record TeacherMonthlyTeachingHoursDto(
    int Year,
    int Month,
    int RegularSessionsCount,
    int SubstituteSessionsCount,
    int MakeupSessionsCount,
    int TotalSessionsCount,
    decimal TotalHours,
    IReadOnlyList<TeacherTeachingHourSessionDto> Sessions);

public sealed record GetMyTeachingHoursQuery(int Year, int Month) : IRequest<TeacherMonthlyTeachingHoursDto>;

internal sealed class GetMyTeachingHoursQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser) : IRequestHandler<GetMyTeachingHoursQuery, TeacherMonthlyTeachingHoursDto>
{
    public async Task<TeacherMonthlyTeachingHoursDto> Handle(
        GetMyTeachingHoursQuery request,
        CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (request.Year is < 2000 or > 2100 || request.Month is < 1 or > 12)
        {
            throw new DomainException("Year and Month must be valid calendar values.");
        }

        var (fromUtc, toUtc) = await PayrollMonth.GetRangeAsync(dbContext, tenantContext, request.Year, request.Month, cancellationToken);

        // Exact same source of truth as PayrollController (ClassSessions where Status != Cancelled),
        // strictly scoped to authenticated teacherId and NEVER querying TeacherPayRates.
        var rows = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s =>
                s.TeacherId == teacherId
                && s.Status != ClassSessionStatus.Cancelled
                && s.StartsAt >= fromUtc
                && s.StartsAt < toUtc)
            .OrderBy(s => s.StartsAt)
            .Select(s => new
            {
                s.Id,
                s.ClassGroupId,
                ClassName = s.ClassGroup.Name,
                ClassroomName = s.Classroom.Name,
                s.StartsAt,
                s.EndsAt,
                s.TopicTitle,
                s.IsMakeup,
                IsSubstitute = !s.IsMakeup && s.SubstituteTeacherId != null,
            })
            .ToListAsync(cancellationToken);

        var sessionDtos = rows.Select(s =>
        {
            var durationHours = Math.Round((decimal)(s.EndsAt - s.StartsAt).TotalHours, 2, MidpointRounding.AwayFromZero);
            return new TeacherTeachingHourSessionDto(
                s.Id,
                s.ClassGroupId,
                s.ClassName,
                s.ClassroomName,
                s.StartsAt,
                s.EndsAt,
                Math.Max(0m, durationHours),
                s.TopicTitle,
                s.IsMakeup,
                s.IsSubstitute);
        }).ToList();

        var makeupCount = sessionDtos.Count(s => s.IsMakeup);
        var subCount = sessionDtos.Count(s => s.IsSubstitute);
        var regularCount = sessionDtos.Count - makeupCount - subCount;
        var totalHours = Math.Round(sessionDtos.Sum(s => s.DurationHours), 2, MidpointRounding.AwayFromZero);

        return new TeacherMonthlyTeachingHoursDto(
            request.Year,
            request.Month,
            regularCount,
            subCount,
            makeupCount,
            sessionDtos.Count,
            totalHours,
            sessionDtos);
    }
}
