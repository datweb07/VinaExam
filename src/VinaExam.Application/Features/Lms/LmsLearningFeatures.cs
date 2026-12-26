using System.Globalization;
using System.Text;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Application.Features.Files;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

// --- Announcements ---

public sealed record ClassAnnouncementDto(
    Guid Id,
    Guid ClassGroupId,
    string AuthorName,
    string Title,
    string Content,
    bool IsPinned,
    DateTimeOffset CreatedAt,
    bool IsArchived = false,
    DateTimeOffset? ScheduledPublishAt = null,
    IReadOnlyList<FileAssetDto>? Files = null);

public sealed record GetClassAnnouncementsQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<ClassAnnouncementDto>>;

internal static class ClassAccessGuard
{
    public static async Task EnsureCanReadClassContentAsync(
        IAppDbContext dbContext,
        ICurrentUser currentUser,
        Guid classGroupId,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (currentUser.Role == UserRole.Student)
        {
            var enrolled = await dbContext.Enrollments
                .AsNoTracking()
                .AnyAsync(
                    e => e.ClassGroupId == classGroupId
                        && e.StudentId == userId
                        && (e.Status == EnrollmentStatus.Active
                            || e.Status == EnrollmentStatus.OnHold
                            || e.Status == EnrollmentStatus.Completed),
                    cancellationToken);
            if (!enrolled)
            {
                throw new ForbiddenException("You do not have access to this class.");
            }
        }
        else if (currentUser.Role == UserRole.Parent)
        {
            var canAccess = await ParentScopeHelper.CanAccessClassAsync(
                dbContext,
                userId,
                classGroupId,
                requireScheduleConsent: true,
                includeCompleted: true,
                cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You do not have access to this class.");
            }
        }
        else if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, classGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You do not have access to this class.");
            }
        }
    }
}

internal sealed class GetClassAnnouncementsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider)
    : IRequestHandler<GetClassAnnouncementsQuery, IReadOnlyList<ClassAnnouncementDto>>
{
    public async Task<IReadOnlyList<ClassAnnouncementDto>> Handle(
        GetClassAnnouncementsQuery request,
        CancellationToken cancellationToken)
    {
        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var isNonStaff = currentUser.Role is UserRole.Student or UserRole.Parent;
        var now = timeProvider.GetUtcNow();

        var query = from a in dbContext.ClassAnnouncements.AsNoTracking()
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.AuthorUserId equals u.Id
                    where a.ClassGroupId == request.ClassGroupId
                    select new { a, AuthorName = u.FullName };

        if (isNonStaff)
        {
            query = query.Where(x => !x.a.IsArchived && (x.a.ScheduledPublishAt == null || x.a.ScheduledPublishAt <= now));
        }

        var items = await query
            .OrderByDescending(x => x.a.IsPinned)
            .ThenByDescending(x => x.a.CreatedAt)
            .Select(x => new ClassAnnouncementDto(x.a.Id, x.a.ClassGroupId, x.AuthorName, x.a.Title, x.a.Content, x.a.IsPinned, x.a.CreatedAt, x.a.IsArchived, x.a.ScheduledPublishAt, null))
            .ToListAsync(cancellationToken);
        var files = await dbContext.GetAttachedFilesAsync(FileOwnerType.Announcement, items.Select(i => i.Id).ToList(), cancellationToken);
        return items.Select(i => i with { Files = files[i.Id].ToList() }).ToList();
    }
}

public sealed record CreateClassAnnouncementCommand(
    Guid ClassGroupId,
    string Title,
    string Content,
    bool IsPinned = false,
    IReadOnlyList<Guid>? FileIds = null) : IRequest<ClassAnnouncementDto>;

internal sealed class CreateClassAnnouncementCommandValidator : AbstractValidator<CreateClassAnnouncementCommand>
{
    public CreateClassAnnouncementCommandValidator()
    {
        RuleFor(x => x.ClassGroupId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(4000);
    }
}

internal sealed class CreateClassAnnouncementCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileAssetStore fileAssets) : IRequestHandler<CreateClassAnnouncementCommand, ClassAnnouncementDto>
{
    public async Task<ClassAnnouncementDto> Handle(
        CreateClassAnnouncementCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (!await dbContext.ClassGroups.AnyAsync(c => c.Id == request.ClassGroupId, cancellationToken))
        {
            throw NotFoundException.For<ClassGroup>(request.ClassGroupId);
        }

        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);

        var item = ClassAnnouncement.Create(request.ClassGroupId, userId, request.Title, request.Content, request.IsPinned);
        dbContext.ClassAnnouncements.Add(item);
        await fileAssets.SetUsagesAsync(FileOwnerType.Announcement, item.Id, request.FileIds ?? [], cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        var authorName = await dbContext.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        return new ClassAnnouncementDto(item.Id, item.ClassGroupId, authorName, item.Title, item.Content, item.IsPinned, item.CreatedAt);
    }
}

// --- Learning Materials ---

public sealed record LearningMaterialDto(
    Guid Id,
    Guid ClassGroupId,
    string ChapterName,
    string Title,
    MaterialType Type,
    string Url,
    string? Description,
    DateTimeOffset CreatedAt,
    int SortOrder = 0,
    DateTimeOffset? UnlockAt = null,
    bool IsArchived = false);

public sealed record GetLearningMaterialsQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<LearningMaterialDto>>;

internal sealed class GetLearningMaterialsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<GetLearningMaterialsQuery, IReadOnlyList<LearningMaterialDto>>
{
    public async Task<IReadOnlyList<LearningMaterialDto>> Handle(
        GetLearningMaterialsQuery request,
        CancellationToken cancellationToken)
    {
        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var isNonStaff = currentUser.Role is UserRole.Student or UserRole.Parent;
        var now = timeProvider.GetUtcNow();

        var query = dbContext.LearningMaterials
            .AsNoTracking()
            .Where(m => m.ClassGroupId == request.ClassGroupId);

        if (isNonStaff)
        {
            query = query.VisibleToLearners(dbContext, now);
        }

        return await query
            .OrderBy(m => m.ChapterName)
            .ThenBy(m => m.SortOrder)
            .ThenByDescending(m => m.CreatedAt)
            .Select(m => new LearningMaterialDto(
                m.Id, m.ClassGroupId, m.ChapterName, m.Title, m.Type, m.Url, m.Description, m.CreatedAt,
                m.SortOrder, m.UnlockAt, m.IsArchived))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateLearningMaterialCommand(
    Guid ClassGroupId,
    string ChapterName,
    string Title,
    MaterialType Type,
    string Url,
    string? Description,
    IReadOnlyList<Guid>? FileIds = null) : IRequest<LearningMaterialDto>;

internal sealed class CreateLearningMaterialCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileAssetStore fileAssets) : IRequestHandler<CreateLearningMaterialCommand, LearningMaterialDto>
{
    public async Task<LearningMaterialDto> Handle(
        CreateLearningMaterialCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var material = LearningMaterial.Create(
            request.ClassGroupId,
            request.ChapterName,
            request.Title,
            request.Type,
            request.Url,
            userId,
            request.Description);

        dbContext.LearningMaterials.Add(material);
        await fileAssets.SetUsagesAsync(FileOwnerType.Material, material.Id, request.FileIds ?? [], cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new LearningMaterialDto(
            material.Id,
            material.ClassGroupId,
            material.ChapterName,
            material.Title,
            material.Type,
            material.Url,
            material.Description,
            material.CreatedAt);
    }
}

// --- Assignments & Submissions ---

public sealed record AssignmentDto(
    Guid Id,
    Guid ClassGroupId,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    decimal MaxScore,
    bool AllowLateSubmission,
    int SubmissionCount,
    AssignmentSubmissionStatus? MyStatus,
    decimal? MyScore,
    decimal LatePenaltyPercentPerDay = 0m,
    bool AllowResubmission = true,
    Guid? RubricId = null,
    AssignmentGradeReleasePolicy GradeReleasePolicy = AssignmentGradeReleasePolicy.Immediate,
    DateTimeOffset? GradesPublishedAt = null,
    string? RubricTitle = null,
    string? RubricCriteriaJson = null,
    bool IsArchived = false,
    AssignmentSettingsDto? Settings = null);

/// <summary>Submission settings a teacher edits together; staff-only fields stay out of learner responses.</summary>
public sealed record AssignmentSettingsDto(
    bool IsDraft = false,
    DateTimeOffset? OpensAt = null,
    DateTimeOffset? CutoffAt = null,
    AssignmentSubmissionKinds AllowedSubmissionKinds = AssignmentSubmissionKinds.Any,
    IReadOnlyList<string>? AllowedFileExtensions = null,
    int MaxFiles = Assignment.DefaultMaxFiles,
    int MaxSubmissions = 0,
    bool OnlyForOverrides = false)
{
    public static AssignmentSettingsDto From(Assignment assignment) => new(
        assignment.IsDraft,
        assignment.OpensAt,
        assignment.CutoffAt,
        assignment.AllowedSubmissionKinds,
        assignment.AllowedFileExtensions?.Split(','),
        assignment.MaxFiles,
        assignment.MaxSubmissions,
        assignment.OnlyForOverrides);

    public void ApplyTo(Assignment assignment) => assignment.ConfigureSubmission(
        IsDraft, OpensAt, CutoffAt, AllowedSubmissionKinds, AllowedFileExtensions, MaxFiles, MaxSubmissions, OnlyForOverrides);
}

public sealed record AssignmentSubmissionDto(
    Guid Id,
    Guid AssignmentId,
    Guid StudentId,
    string StudentName,
    string? TextContent,
    string? FileUrl,
    AssignmentSubmissionStatus Status,
    DateTimeOffset SubmittedAt,
    decimal? Score,
    string? Feedback,
    decimal LatePenaltyApplied = 0m,
    string? RubricScoresJson = null,
    bool IsGradePublished = true,
    DateTimeOffset? GradedAt = null,
    IReadOnlyList<AssignmentAttachmentDto>? Attachments = null);

public sealed record GetClassAssignmentsQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<AssignmentDto>>;

internal sealed class GetClassAssignmentsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetClassAssignmentsQuery, IReadOnlyList<AssignmentDto>>
{
    public async Task<IReadOnlyList<AssignmentDto>> Handle(
        GetClassAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var isStudent = currentUser.Role == UserRole.Student;
        var isParent = currentUser.Role == UserRole.Parent;
        var isNonStaff = isStudent || isParent;

        var assignmentsQuery = dbContext.Assignments
            .AsNoTracking()
            .Where(a => a.ClassGroupId == request.ClassGroupId);

        if (isNonStaff)
        {
            assignmentsQuery = isStudent
                ? assignmentsQuery.VisibleToStudent(dbContext, currentUser.UserId!.Value, now)
                : assignmentsQuery.VisibleToLearners(dbContext, now).Where(a => !a.OnlyForOverrides);
        }

        var assignments = await assignmentsQuery
            .OrderByDescending(a => a.DueAt)
            .ToListAsync(cancellationToken);

        var ids = assignments.Select(a => a.Id).ToList();
        var submissions = isParent || ids.Count == 0
            ? []
            : await dbContext.AssignmentSubmissions
                .AsNoTracking()
                .Where(s => ids.Contains(s.AssignmentId))
                .Select(s => new { s.AssignmentId, s.StudentId, s.Status, s.Score, s.IsGradePublished })
                .ToListAsync(cancellationToken);

        var rubricIds = assignments.Where(a => a.RubricId.HasValue).Select(a => a.RubricId!.Value).Distinct().ToList();
        var rubrics = rubricIds.Count == 0
            ? new Dictionary<Guid, (string Title, string CriteriaJson)>()
            : await dbContext.GradingRubrics
                .AsNoTracking()
                .Where(r => rubricIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, r => (r.Title, r.CriteriaJson), cancellationToken);

        return assignments.Select(a =>
        {
            var mine = isStudent && currentUser.UserId.HasValue
                ? submissions.FirstOrDefault(s => s.AssignmentId == a.Id && s.StudentId == currentUser.UserId.Value)
                : null;
            var visibleToStudent = !isStudent || (a.AreGradesVisibleToStudent(now) && (mine?.IsGradePublished ?? true));
            var rubricInfo = a.RubricId.HasValue && rubrics.TryGetValue(a.RubricId.Value, out var ri) ? ri : default;

            return new AssignmentDto(
                a.Id,
                a.ClassGroupId,
                a.Title,
                a.Description,
                a.DueAt,
                a.MaxScore,
                a.AllowLateSubmission,
                isNonStaff ? 0 : submissions.Count(s => s.AssignmentId == a.Id),
                isParent ? null : (mine?.Status ?? AssignmentSubmissionStatus.NotSubmitted),
                isParent ? null : (visibleToStudent ? mine?.Score : null),
                a.LatePenaltyPercentPerDay,
                a.AllowResubmission,
                a.RubricId,
                a.GradeReleasePolicy,
                a.GradesPublishedAt,
                rubricInfo.Title,
                isNonStaff ? null : rubricInfo.CriteriaJson,
                a.IsArchived,
                isNonStaff ? null : AssignmentSettingsDto.From(a));
        }).ToList();
    }
}

public sealed record CreateAssignmentCommand(
    Guid ClassGroupId,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    decimal MaxScore,
    bool AllowLateSubmission,
    decimal LatePenaltyPercentPerDay = 0m,
    bool AllowResubmission = true,
    Guid? RubricId = null,
    AssignmentGradeReleasePolicy GradeReleasePolicy = AssignmentGradeReleasePolicy.Immediate,
    DateTimeOffset? GradesPublishedAt = null,
    AssignmentSettingsDto? Settings = null) : IRequest<AssignmentDto>;

internal sealed class CreateAssignmentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<CreateAssignmentCommand, AssignmentDto>
{
    public async Task<AssignmentDto> Handle(CreateAssignmentCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only create assignments in your own classes.");
            }
        }

        if (request.RubricId.HasValue)
        {
            await entitlements.EnsureFeatureAsync("grading.rubrics", cancellationToken);
        }

        var item = Assignment.Create(
            request.ClassGroupId,
            request.Title,
            request.DueAt,
            request.MaxScore,
            request.AllowLateSubmission,
            teacherId,
            request.Description,
            request.LatePenaltyPercentPerDay,
            request.AllowResubmission,
            request.RubricId,
            request.GradeReleasePolicy,
            request.GradesPublishedAt);

        request.Settings?.ApplyTo(item);
        dbContext.Assignments.Add(item);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new AssignmentDto(
            item.Id,
            item.ClassGroupId,
            item.Title,
            item.Description,
            item.DueAt,
            item.MaxScore,
            item.AllowLateSubmission,
            0,
            null,
            null,
            item.LatePenaltyPercentPerDay,
            item.AllowResubmission,
            item.RubricId,
            item.GradeReleasePolicy,
            item.GradesPublishedAt,
            Settings: AssignmentSettingsDto.From(item));
    }
}

public sealed record SubmitAssignmentCommand(Guid AssignmentId, string? TextContent, string? FileUrl)
    : IRequest<AssignmentSubmissionDto>;

internal sealed class SubmitAssignmentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ISignedAttachmentUrlService signedUrlService,
    TimeProvider timeProvider) : IRequestHandler<SubmitAssignmentCommand, AssignmentSubmissionDto>
{
    public async Task<AssignmentSubmissionDto> Handle(
        SubmitAssignmentCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var tenantId = tenantContext.GetRequiredTenantId();
        var now = timeProvider.GetUtcNow();
        var assignment = await dbContext.Assignments
            .AsNoTracking()
            .VisibleToStudent(dbContext, studentId, now)
            .SingleOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(request.AssignmentId);

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.ClassGroupId == assignment.ClassGroupId
                    && e.StudentId == studentId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                cancellationToken);
        if (!isEnrolled)
        {
            throw new ForbiddenException("You must be enrolled in this class to submit this assignment.");
        }

        await LearnerContentLocks.EnsureUnlockedAsync(
            dbContext, studentId, [assignment.ClassGroupId], ContentItemType.Assignment, assignment.Id, now, cancellationToken);
        var schedule = await AssignmentRules.GetScheduleAsync(dbContext, assignment, studentId, cancellationToken);
        AssignmentRules.EnsureCanSubmit(assignment, schedule, existing: null, now);

        var attachments = await dbContext.AssignmentSubmissionAttachments
            .Current()
            .Where(a => a.AssignmentId == request.AssignmentId && a.StudentId == studentId)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(cancellationToken);

        var studentName = await dbContext.Users.AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        assignment.EnsureKindsAllowed(request.TextContent, request.FileUrl, attachments.Count > 0);
        AssignmentSubmission submission;
        List<AssignmentSubmission> written = [];

        if (assignment.IsGroupAssignment)
        {
            var myGroup = await (
                from m in dbContext.ClassStudyGroupMembers.AsNoTracking()
                join g in dbContext.ClassStudyGroups.AsNoTracking() on m.StudyGroupId equals g.Id
                where m.StudentId == studentId && g.ClassGroupId == assignment.ClassGroupId
                select new { g.Id, g.Name })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new DomainException("You have not been assigned to a study group for this class yet.");

            var memberIds = await dbContext.ClassStudyGroupMembers
                .AsNoTracking()
                .Where(m => m.StudyGroupId == myGroup.Id)
                .Select(m => m.StudentId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var groupSubs = await dbContext.AssignmentSubmissions
                .Where(s => s.AssignmentId == assignment.Id && memberIds.Contains(s.StudentId))
                .ToDictionaryAsync(s => s.StudentId, cancellationToken);

            if (groupSubs.Values.Any(s => s.Status == AssignmentSubmissionStatus.Graded))
            {
                throw new DomainException("This group assignment has already been graded and cannot be resubmitted.");
            }

            if (groupSubs.Count > 0 && !assignment.AllowResubmission)
            {
                throw new ConflictException("Your study group has already submitted this assignment.");
            }

            foreach (var groupSub in groupSubs.Values)
            {
                AssignmentRules.EnsureCanSubmit(assignment, schedule, groupSub, now);
            }

            // Include attachments already uploaded by any group member when checking hasAttachments
            var hasGroupAttachments = attachments.Count > 0 || await dbContext.AssignmentSubmissionAttachments
                .AsNoTracking()
                .Current()
                .AnyAsync(a => a.AssignmentId == assignment.Id && memberIds.Contains(a.StudentId), cancellationToken);

            AssignmentSubmission? callerSub = null;
            foreach (var memberId in memberIds)
            {
                if (groupSubs.TryGetValue(memberId, out var existingMemberSub))
                {
                    existingMemberSub.Resubmit(
                        schedule.DueAt,
                        assignment.AllowLateSubmission,
                        now,
                        request.TextContent,
                        request.FileUrl,
                        hasAttachments: hasGroupAttachments);
                    existingMemberSub.SetStudyGroup(myGroup.Id);
                    existingMemberSub.SetSubmittedBy(studentId);
                    written.Add(existingMemberSub);
                    if (memberId == studentId)
                    {
                        callerSub = existingMemberSub;
                    }
                }
                else
                {
                    var createdMemberSub = AssignmentSubmission.Submit(
                        assignment.Id,
                        memberId,
                        schedule.DueAt,
                        assignment.AllowLateSubmission,
                        now,
                        request.TextContent,
                        request.FileUrl,
                        hasAttachments: hasGroupAttachments);
                    createdMemberSub.SetStudyGroup(myGroup.Id);
                    createdMemberSub.SetSubmittedBy(studentId);
                    dbContext.AssignmentSubmissions.Add(createdMemberSub);
                    written.Add(createdMemberSub);
                    if (memberId == studentId)
                    {
                        callerSub = createdMemberSub;
                    }
                }

                if (memberId != studentId)
                {
                    dbContext.Notifications.Add(Notification.Create(
                        memberId,
                        NotificationType.AssignmentDue,
                        $"Nhóm {myGroup.Name} đã nộp bài - {assignment.Title}",
                        $"{studentName} đã nộp bài tập nhóm \"{assignment.Title}\" thay cho nhóm {myGroup.Name}.",
                        now,
                        "/student/assignments"));
                }
            }

            submission = callerSub!;
        }
        else
        {
            var existing = await dbContext.AssignmentSubmissions
                .SingleOrDefaultAsync(s => s.AssignmentId == request.AssignmentId && s.StudentId == studentId, cancellationToken);

            if (existing is not null)
            {
                AssignmentRules.EnsureCanSubmit(assignment, schedule, existing, now);
                existing.Resubmit(
                    schedule.DueAt,
                    assignment.AllowLateSubmission,
                    now,
                    request.TextContent,
                    request.FileUrl,
                    hasAttachments: attachments.Count > 0);
                existing.SetSubmittedBy(studentId);
                submission = existing;
            }
            else
            {
                submission = AssignmentSubmission.Submit(
                    assignment.Id,
                    studentId,
                    schedule.DueAt,
                    assignment.AllowLateSubmission,
                    now,
                    request.TextContent,
                    request.FileUrl,
                    hasAttachments: attachments.Count > 0);
                submission.SetSubmittedBy(studentId);
                dbContext.AssignmentSubmissions.Add(submission);
            }

            written.Add(submission);
        }

        foreach (var att in attachments)
        {
            if (att.SubmissionId != submission.Id)
            {
                att.AttachToSubmission(submission.Id);
            }
        }

        // History: one immutable copy per submission, so later edits never erase what was handed in.
        var filesJson = AssignmentRules.SerializeFiles(attachments);
        foreach (var item in written)
        {
            dbContext.AssignmentSubmissionVersions.Add(AssignmentSubmissionVersion.Capture(item, studentId, filesJson));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var attachmentDtos = attachments
            .Select(a => new AssignmentAttachmentDto(
                a.Id,
                a.FileName,
                a.ContentType,
                a.SizeBytes,
                signedUrlService.CreateDownloadUrl(a.Id, tenantId, studentId),
                a.CreatedAt))
            .ToList();

        return new AssignmentSubmissionDto(
            submission.Id,
            submission.AssignmentId,
            submission.StudentId,
            studentName,
            submission.TextContent,
            submission.FileUrl,
            submission.Status,
            submission.SubmittedAt,
            submission.Score,
            submission.Feedback,
            submission.LatePenaltyApplied,
            submission.RubricScoresJson,
            submission.IsGradePublished,
            submission.GradedAt,
            attachmentDtos);
    }
}

public sealed record GetAssignmentSubmissionsQuery(Guid AssignmentId)
    : IRequest<IReadOnlyList<AssignmentSubmissionDto>>;

internal sealed class GetAssignmentSubmissionsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ISignedAttachmentUrlService signedUrlService)
    : IRequestHandler<GetAssignmentSubmissionsQuery, IReadOnlyList<AssignmentSubmissionDto>>
{
    public async Task<IReadOnlyList<AssignmentSubmissionDto>> Handle(
        GetAssignmentSubmissionsQuery request,
        CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        if (currentUser.Role == UserRole.Teacher)
        {
            var classId = await dbContext.Assignments
                .AsNoTracking()
                .Where(a => a.Id == request.AssignmentId)
                .Select(a => (Guid?)a.ClassGroupId)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw NotFoundException.For<Assignment>(request.AssignmentId);

            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, callerId, classId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only view submissions for your own classes.");
            }
        }

        var rows = await (
            from s in dbContext.AssignmentSubmissions.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on s.StudentId equals u.Id
            where s.AssignmentId == request.AssignmentId
            orderby s.SubmittedAt
            select new
            {
                s.Id,
                s.AssignmentId,
                s.StudentId,
                u.FullName,
                s.TextContent,
                s.FileUrl,
                s.Status,
                s.SubmittedAt,
                s.Score,
                s.Feedback,
                s.LatePenaltyApplied,
                s.RubricScoresJson,
                s.IsGradePublished,
                s.GradedAt,
            })
            .ToListAsync(cancellationToken);

        var attachmentsByStudent = (await dbContext.AssignmentSubmissionAttachments
            .AsNoTracking()
            .Current()
            .Where(a => a.AssignmentId == request.AssignmentId)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(cancellationToken))
            .GroupBy(a => a.StudentId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<AssignmentAttachmentDto>)g.Select(a => new AssignmentAttachmentDto(
                    a.Id,
                    a.FileName,
                    a.ContentType,
                    a.SizeBytes,
                    signedUrlService.CreateDownloadUrl(a.Id, tenantId, callerId),
                    a.CreatedAt)).ToList());

        return rows.Select(s => new AssignmentSubmissionDto(
            s.Id,
            s.AssignmentId,
            s.StudentId,
            s.FullName,
            s.TextContent,
            s.FileUrl,
            s.Status,
            s.SubmittedAt,
            s.Score,
            s.Feedback,
            s.LatePenaltyApplied,
            s.RubricScoresJson,
            s.IsGradePublished,
            s.GradedAt,
            attachmentsByStudent.TryGetValue(s.StudentId, out var list) ? list : [])).ToList();
    }
}

public sealed record GradeAssignmentSubmissionCommand(
    Guid SubmissionId,
    decimal Score,
    string? Feedback,
    string? RubricScoresJson = null,
    string? ChangeReason = null,
    bool? PublishImmediately = null) : IRequest;

internal sealed class GradeAssignmentSubmissionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GradeAssignmentSubmissionCommand>
{
    public async Task Handle(GradeAssignmentSubmissionCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var submission = await dbContext.AssignmentSubmissions
            .SingleOrDefaultAsync(s => s.Id == request.SubmissionId, cancellationToken)
            ?? throw NotFoundException.For<AssignmentSubmission>(request.SubmissionId);

        var assignment = await dbContext.Assignments
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == submission.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(submission.AssignmentId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, assignment.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only grade submissions in your own classes.");
            }
        }

        await GradebookLock.EnsureOpenAsync(dbContext, assignment.ClassGroupId, cancellationToken);
        var oldScore = submission.Score;
        var wasAlreadyPublished = submission.Status == AssignmentSubmissionStatus.Graded
            && submission.IsGradePublished
            && assignment.AreGradesVisibleToStudent(now);

        if (wasAlreadyPublished && oldScore.HasValue && oldScore.Value != request.Score && string.IsNullOrWhiteSpace(request.ChangeReason))
        {
            throw new DomainException("A reason is required when modifying a grade that has already been published to the student.");
        }

        var schedule = await AssignmentRules.GetScheduleAsync(dbContext, assignment, submission.StudentId, cancellationToken);
        var latePenalty = assignment.ComputeLatePenalty(submission.SubmittedAt, request.Score, schedule.DueAt);
        var publishNow = request.PublishImmediately ?? assignment.AreGradesVisibleToStudent(now);

        submission.Grade(
            request.Score,
            assignment.MaxScore,
            request.Feedback,
            teacherId,
            now,
            request.RubricScoresJson,
            latePenalty,
            publishNow);

        dbContext.GradeChangeLogs.Add(GradeChangeLog.Record(
            "AssignmentSubmission",
            submission.Id,
            submission.StudentId,
            oldScore,
            submission.Score ?? 0m,
            assignment.MaxScore,
            teacherId,
            now,
            wasAlreadyPublished,
            request.ChangeReason,
            classGroupId: assignment.ClassGroupId));

        if (publishNow && wasAlreadyPublished && oldScore != submission.Score)
        {
            dbContext.Notifications.Add(Notification.Create(
                submission.StudentId,
                NotificationType.GradePublished,
                $"Điểm bài tập đã được cập nhật - {assignment.Title}",
                $"Điểm mới: {submission.Score}/{assignment.MaxScore}. Lý do: {request.ChangeReason}",
                now,
                "/student/assignments"));
        }

        // Propagate group grade to all teammates in the same study group
        if (assignment.IsGroupAssignment && submission.StudyGroupId.HasValue)
        {
            var teammateSubs = await dbContext.AssignmentSubmissions
                .Where(s => s.AssignmentId == assignment.Id
                    && s.StudyGroupId == submission.StudyGroupId.Value
                    && s.Id != submission.Id)
                .ToListAsync(cancellationToken);

            foreach (var mateSub in teammateSubs)
            {
                var mateOldScore = mateSub.Score;
                mateSub.Grade(
                    request.Score,
                    assignment.MaxScore,
                    request.Feedback,
                    teacherId,
                    now,
                    request.RubricScoresJson,
                    latePenalty,
                    publishNow);

                dbContext.GradeChangeLogs.Add(GradeChangeLog.Record(
                    "AssignmentSubmission",
                    mateSub.Id,
                    mateSub.StudentId,
                    mateOldScore,
                    mateSub.Score ?? 0m,
                    assignment.MaxScore,
                    teacherId,
                    now,
                    wasAlreadyPublished,
                    string.IsNullOrWhiteSpace(request.ChangeReason) ? "Group grade synced" : request.ChangeReason,
                    classGroupId: assignment.ClassGroupId));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- Gradebook & CSV Export ---

public sealed record GradebookWeightsDto(
    decimal AttendanceWeight,
    decimal AssignmentWeight,
    decimal ExamWeight,
    decimal ProgressWeight);

public sealed record GradebookRowDto(
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    decimal AttendanceScore10,
    decimal AssignmentScore10,
    decimal ExamScore10,
    decimal ProgressScore10,
    decimal FinalScore10,
    IReadOnlyList<GradeCategoryScoreDto>? CategoryScores = null);

public sealed record ClassGradebookDto(
    Guid ClassGroupId,
    string ClassName,
    GradebookWeightsDto Weights,
    IReadOnlyList<GradebookRowDto> Rows,
    GradebookOptionsDto Options,
    IReadOnlyList<GradeCategoryDto>? Categories = null);

public sealed record GetClassGradebookQuery(Guid ClassGroupId) : IRequest<ClassGradebookDto>;

internal sealed class GetClassGradebookQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext)
    : IRequestHandler<GetClassGradebookQuery, ClassGradebookDto>
{
    public async Task<ClassGradebookDto> Handle(GetClassGradebookQuery request, CancellationToken cancellationToken)
    {
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.Id == request.ClassGroupId)
            .Select(c => new { c.Id, c.Name })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only view gradebooks for classes assigned to you.");
            }
        }

        var config = await dbContext.GradebookWeightConfigs
            .AsNoTracking()
            .SingleOrDefaultAsync(w => w.ClassGroupId == request.ClassGroupId, cancellationToken);

        var weights = config is not null
            ? new GradebookWeightsDto(config.AttendanceWeight, config.AssignmentWeight, config.ExamWeight, config.ProgressWeight)
            : new GradebookWeightsDto(10m, 30m, 40m, 20m);
        var options = GradebookOptionsDto.From(config);
        var categories = (await GradeCategories.ByClassAsync(dbContext, [request.ClassGroupId], cancellationToken)).GetValueOrDefault(request.ClassGroupId) ?? [];
        var categoryDtos = categories.Select(c => new GradeCategoryDto(c.Id, c.Name, c.Weight, c.DropLowest)).ToList();

        var students = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals u.Id
            where e.ClassGroupId == request.ClassGroupId && e.Status == EnrollmentStatus.Active
            orderby u.FullName
            select new { e.StudentId, u.FullName, u.Email })
            .ToListAsync(cancellationToken);

        if (students.Count == 0)
        {
            return new ClassGradebookDto(classGroup.Id, classGroup.Name, weights, [], options, categoryDtos);
        }

        var studentIds = students.Select(s => s.StudentId).ToList();

        var attendance = await (
            from a in dbContext.AttendanceRecords.AsNoTracking()
            join s in dbContext.ClassSessions.AsNoTracking() on a.ClassSessionId equals s.Id
            where s.ClassGroupId == request.ClassGroupId && studentIds.Contains(a.StudentId)
            select new { a.StudentId, a.Status })
            .ToListAsync(cancellationToken);

        var assignmentScores = await (
            from sub in dbContext.AssignmentSubmissions.AsNoTracking()
            join asg in dbContext.Assignments.AsNoTracking() on sub.AssignmentId equals asg.Id
            where asg.ClassGroupId == request.ClassGroupId && studentIds.Contains(sub.StudentId) && sub.Score != null
            select new { sub.StudentId, Ratio = asg.MaxScore > 0 ? (sub.Score!.Value / asg.MaxScore) * 10m : 0m })
            .ToListAsync(cancellationToken);

        // Fix AUDIT-V2 gradebook bug: only include exam attempts for exams assigned to THIS class
        // (via either legacy Exam.AssignedClassGroupId or Phase 21 ExamAssignments).
        var classExamIds = await dbContext.Exams
            .AsNoTracking()
            .Where(e => e.AssignedClassGroupId == request.ClassGroupId
                || dbContext.ExamAssignments.Any(a => a.ExamId == e.Id && a.ClassGroupId == request.ClassGroupId))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        var examScores = classExamIds.Count == 0
            ? []
            : await dbContext.ExamAttempts.AsNoTracking()
                .Where(a => studentIds.Contains(a.StudentId)
                    && classExamIds.Contains(a.ExamId)
                    && a.Status != AttemptStatus.InProgress
                    && a.MaxScore > 0)
                .Select(a => new { a.StudentId, Ratio = ((a.Score ?? 0m) / a.MaxScore) * 10m })
                .ToListAsync(cancellationToken);

        var progressGrades = await dbContext.ProgressGrades.AsNoTracking()
            .Where(g => g.ClassGroupId == request.ClassGroupId && studentIds.Contains(g.StudentId) && g.MaxScore > 0 && !g.IsExempt)
            .Select(g => new { g.StudentId, Ratio = (g.Score / g.MaxScore) * 10m, g.Weight, g.GradeCategoryId })
            .ToListAsync(cancellationToken);

        var attendanceByStudent = attendance.ToLookup(a => a.StudentId);
        var assignmentByStudent = assignmentScores.ToLookup(a => a.StudentId, a => a.Ratio);
        var examByStudent = examScores.ToLookup(e => e.StudentId, e => e.Ratio);
        var progressByStudent = progressGrades.ToLookup(p => p.StudentId, p => (CategoryId: p.GradeCategoryId, Score10: p.Ratio, p.Weight));

        var rows = students.Select(st =>
        {
            var stAtt = attendanceByStudent[st.StudentId].ToList();
            var attScore10 = stAtt.Count == 0
                ? 10m
                : Math.Round(
                    stAtt.Count(a => a.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused)
                    / (decimal)stAtt.Count * 10m,
                    2,
                    MidpointRounding.AwayFromZero);

            var asgScore10 = GradebookCalculator.Average(
                assignmentByStudent[st.StudentId].Select(ratio => (ratio, 1m)), options.DropLowestAssignments);

            var stExam = examByStudent[st.StudentId].ToList();
            var examScore10 = stExam.Count == 0 ? 0m : Math.Round(stExam.Average(), 2, MidpointRounding.AwayFromZero);

            var progScore10 = GradebookCalculator.Average(
                progressByStudent[st.StudentId].Where(p => p.CategoryId is null).Select(p => (p.Score10, p.Weight)), options.DropLowestProgress);
            var categoryScores = GradeCategories.Score(categories, progressByStudent[st.StudentId].ToList());

            var final10 = GradebookCalculator.ComputeFinalScore(
                attScore10,
                asgScore10,
                examScore10,
                progScore10,
                weights.AttendanceWeight,
                weights.AssignmentWeight,
                weights.ExamWeight,
                weights.ProgressWeight,
                GradeCategories.Weighted(categories, categoryScores));

            return new GradebookRowDto(
                st.StudentId,
                st.FullName,
                st.Email,
                attScore10,
                asgScore10,
                examScore10,
                progScore10,
                final10,
                categoryScores);
        }).ToList();

        return new ClassGradebookDto(classGroup.Id, classGroup.Name, weights, rows, options, categoryDtos);
    }
}

public sealed record UpdateGradebookWeightsCommand(
    Guid ClassGroupId,
    decimal AttendanceWeight,
    decimal AssignmentWeight,
    decimal ExamWeight,
    decimal ProgressWeight) : IRequest<GradebookWeightsDto>;

internal sealed class UpdateGradebookWeightsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<UpdateGradebookWeightsCommand, GradebookWeightsDto>
{
    public async Task<GradebookWeightsDto> Handle(
        UpdateGradebookWeightsCommand request,
        CancellationToken cancellationToken)
    {
        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only configure gradebook weights for classes assigned to you.");
            }
        }

        await GradebookLock.EnsureOpenAsync(dbContext, request.ClassGroupId, cancellationToken);
        var otherGroups = await dbContext.GradeCategories.Where(c => c.ClassGroupId == request.ClassGroupId).SumAsync(c => c.Weight, cancellationToken);
        var existing = await dbContext.GradebookWeightConfigs
            .SingleOrDefaultAsync(w => w.ClassGroupId == request.ClassGroupId, cancellationToken);

        if (existing is not null)
        {
            existing.Update(request.AttendanceWeight, request.AssignmentWeight, request.ExamWeight, request.ProgressWeight, otherGroups);
        }
        else
        {
            existing = GradebookWeightConfig.Create(
                request.ClassGroupId,
                request.AttendanceWeight,
                request.AssignmentWeight,
                request.ExamWeight,
                request.ProgressWeight,
                otherGroups);
            dbContext.GradebookWeightConfigs.Add(existing);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new GradebookWeightsDto(existing.AttendanceWeight, existing.AssignmentWeight, existing.ExamWeight, existing.ProgressWeight);
    }
}

public sealed record ExportClassGradebookCsvQuery(Guid ClassGroupId) : IRequest<(string FileName, byte[] Content)>;

internal sealed class ExportClassGradebookCsvQueryHandler(ISender sender)
    : IRequestHandler<ExportClassGradebookCsvQuery, (string FileName, byte[] Content)>
{
    public async Task<(string FileName, byte[] Content)> Handle(
        ExportClassGradebookCsvQuery request,
        CancellationToken cancellationToken)
    {
        var book = await sender.Send(new GetClassGradebookQuery(request.ClassGroupId), cancellationToken);
        var sb = new StringBuilder();
        var categories = book.Categories ?? [];
        sb.Append("StudentName,Email,Attendance10,Assignment10,Exam10,Progress10,");
        foreach (var category in categories)
        {
            sb.Append(Platform.PlatformCsvHelper.Escape(category.Name)).Append(',');
        }

        sb.AppendLine("Final10");
        foreach (var r in book.Rows)
        {
            sb.AppendLine(string.Join(',',
                $"\"{r.StudentName.Replace("\"", "\"\"", StringComparison.Ordinal)}\"",
                r.StudentEmail,
                r.AttendanceScore10.ToString(CultureInfo.InvariantCulture),
                r.AssignmentScore10.ToString(CultureInfo.InvariantCulture),
                r.ExamScore10.ToString(CultureInfo.InvariantCulture),
                r.ProgressScore10.ToString(CultureInfo.InvariantCulture),
                string.Concat((r.CategoryScores ?? []).Select(s => s.Score10.ToString(CultureInfo.InvariantCulture) + ",")) + r.FinalScore10.ToString(CultureInfo.InvariantCulture)));
        }

        return ($"gradebook-{book.ClassGroupId:N}.csv", Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray());
    }
}

// --- Waitlist & iCal (.ics) Export ---

public sealed record AddToWaitlistCommand(Guid ClassGroupId, Guid StudentId) : IRequest<EnrollmentDto>;

internal sealed class AddToWaitlistCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<AddToWaitlistCommand, EnrollmentDto>
{
    public async Task<EnrollmentDto> Handle(AddToWaitlistCommand request, CancellationToken cancellationToken)
    {
        var student = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.StudentId && u.Role == UserRole.Student, cancellationToken)
            ?? throw new NotFoundException($"Student '{request.StudentId}' was not found.");

        var exists = await dbContext.Enrollments.AnyAsync(
            e => e.ClassGroupId == request.ClassGroupId && e.StudentId == request.StudentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Waitlisted),
            cancellationToken);
        if (exists)
        {
            throw new ConflictException("Student is already active or waitlisted in this class.");
        }

        var entry = Enrollment.CreateWaitlisted(request.ClassGroupId, request.StudentId, timeProvider.GetUtcNow());
        dbContext.Enrollments.Add(entry);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new EnrollmentDto(entry.Id, entry.ClassGroupId, entry.StudentId, student.FullName, entry.Status, entry.EnrolledAt);
    }
}

public sealed record ExportSessionsICalQuery(Guid? ClassGroupId = null) : IRequest<(string FileName, byte[] Content)>;

internal sealed class ExportSessionsICalQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext)
    : IRequestHandler<ExportSessionsICalQuery, (string FileName, byte[] Content)>
{
    public async Task<(string FileName, byte[] Content)> Handle(
        ExportSessionsICalQuery request,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.CurrentTenantId;
        var tenantInfo = tenantId.HasValue
            ? await dbContext.Tenants
                .AsNoTracking()
                .Where(t => t.Id == tenantId.Value)
                .Select(t => new { t.Name, t.Slug })
                .SingleOrDefaultAsync(cancellationToken)
            : null;
        var brandName = tenantInfo?.Name ?? "VinaExam";
        var brandSlug = tenantInfo?.Slug ?? "vinaexam";

        var query = dbContext.ClassSessions.AsNoTracking();
        if (currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            var enrolledClassIds = await dbContext.Enrollments
                .AsNoTracking()
                .Where(e =>
                    e.StudentId == studentId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold))
                .Select(e => e.ClassGroupId)
                .ToListAsync(cancellationToken);
            query = query.Where(s => enrolledClassIds.Contains(s.ClassGroupId));
        }
        else if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            query = query.Where(s => s.TeacherId == teacherId || s.SubstituteTeacherId == teacherId);
        }
        else if (currentUser.Role == UserRole.Parent)
        {
            var parentId = currentUser.UserId ?? Guid.Empty;
            var accessibleClassIds = await ParentScopeHelper.GetAccessibleClassIdsAsync(
                dbContext,
                parentId,
                studentIdFilter: null,
                requireScheduleConsent: true,
                includeCompleted: false,
                cancellationToken);
            query = query.Where(s => accessibleClassIds.Contains(s.ClassGroupId));
        }

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(s => s.ClassGroupId == request.ClassGroupId.Value);
        }

        var sessions = await query
            .OrderBy(s => s.StartsAt)
            .Select(s => new
            {
                s.Id,
                ClassName = s.ClassGroup.Name,
                ClassroomName = s.Classroom.Name,
                s.TopicTitle,
                s.StartsAt,
                s.EndsAt,
            })
            .ToListAsync(cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("BEGIN:VCALENDAR");
        sb.AppendLine("VERSION:2.0");
        sb.AppendLine(CultureInfo.InvariantCulture, $"PRODID:-//{brandName}//Schedule//EN");
        sb.AppendLine(CultureInfo.InvariantCulture, $"X-WR-CALNAME:{brandName}");

        foreach (var s in sessions)
        {
            sb.AppendLine("BEGIN:VEVENT");
            sb.AppendLine(CultureInfo.InvariantCulture, $"UID:{s.Id}@{brandSlug}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"DTSTART:{s.StartsAt.UtcDateTime:yyyyMMddTHHmmssZ}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"DTEND:{s.EndsAt.UtcDateTime:yyyyMMddTHHmmssZ}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"SUMMARY:{s.ClassName}{(string.IsNullOrWhiteSpace(s.TopicTitle) ? string.Empty : $" - {s.TopicTitle}")}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"LOCATION:{s.ClassroomName}");
            sb.AppendLine("END:VEVENT");
        }

        sb.AppendLine("END:VCALENDAR");
        return ($"{brandSlug}-schedule.ics", Encoding.UTF8.GetBytes(sb.ToString()));
    }
}
