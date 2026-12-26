using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CourseContent;

/// <summary>Marks an item done (or not) for the signed-in student. Submit and score rules complete themselves.</summary>
public sealed record SetContentItemProgressCommand(Guid ClassGroupId, Guid ItemId, bool IsCompleted) : IRequest;

internal sealed class SetContentItemProgressCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SetContentItemProgressCommand>
{
    public async Task Handle(SetContentItemProgressCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (currentUser.Role != UserRole.Student)
        {
            throw new ForbiddenException("Only students have learning progress.");
        }

        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var course = await CourseContentState.LoadAsync(dbContext, request.ClassGroupId, cancellationToken);
        var learner = (await LearnerCourseProgress.LoadAsync(dbContext, [course], [studentId], now, cancellationToken))[studentId];
        var access = course.Evaluate(learner, now).GetValueOrDefault(request.ItemId);
        var item = course.Items.Find(i => i.Id == request.ItemId);
        if (item is null || access is not { IsListed: true })
        {
            throw NotFoundException.For<ClassContentItem>(request.ItemId);
        }

        if (!access.CanOpen)
        {
            throw new ForbiddenException("This content is still locked.", ErrorCodes.ContentLocked);
        }

        if (item.CompletionRule is not (ContentCompletionRule.Manual or ContentCompletionRule.View))
        {
            throw new DomainException("This item is completed automatically.");
        }

        // Materials keep using the row the "Tài liệu" page writes, so both places always show the same state.
        var existing = item.Type == ContentItemType.Material
            ? await dbContext.StudentMaterialProgresses.SingleOrDefaultAsync(
                p => p.StudentId == studentId && p.LearningMaterialId == item.ReferenceId, cancellationToken)
            : await dbContext.StudentMaterialProgresses.SingleOrDefaultAsync(
                p => p.StudentId == studentId && p.ContentItemId == item.Id, cancellationToken);
        if (existing is not null)
        {
            existing.Update(request.IsCompleted, existing.IsFavorite, now);
        }
        else
        {
            dbContext.StudentMaterialProgresses.Add(item.Type == ContentItemType.Material
                ? StudentMaterialProgress.Create(studentId, item.ReferenceId!.Value, request.IsCompleted, false, now)
                : StudentMaterialProgress.CreateForItem(studentId, item.Id, request.IsCompleted, now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- Teacher: students × items ---

public sealed record ContentProgressColumnDto(Guid ItemId, Guid SectionId, string? Title, ContentItemType Type);

public sealed record ContentProgressRowDto(
    Guid StudentId, string StudentName, string? AvatarUrl, int CompletedCount, int TrackedCount, int ProgressPercent, IReadOnlyList<Guid> CompletedItemIds);

public sealed record ContentProgressDto(IReadOnlyList<ContentProgressColumnDto> Columns, IReadOnlyList<ContentProgressRowDto> Rows);

public sealed record GetContentProgressQuery(Guid ClassGroupId) : IRequest<ContentProgressDto>;

internal sealed class GetContentProgressQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetContentProgressQuery, ContentProgressDto>
{
    public async Task<ContentProgressDto> Handle(GetContentProgressQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.Role is not (UserRole.Teacher or UserRole.Admin))
        {
            throw new ForbiddenException("You do not have access to this class.");
        }

        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var course = await CourseContentState.LoadAsync(dbContext, request.ClassGroupId, cancellationToken);
        var students = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on e.StudentId equals u.Id
            where e.ClassGroupId == request.ClassGroupId && e.Status == EnrollmentStatus.Active
            orderby u.FullName
            select new { u.Id, u.FullName, u.AvatarUrl })
            .ToListAsync(cancellationToken);
        var progress = await LearnerCourseProgress.LoadAsync(
            dbContext, [course], students.Select(s => s.Id).ToList(), now, cancellationToken);
        var sectionOrder = course.Sections.Select((s, index) => (s.Id, index)).ToDictionary(x => x.Id, x => x.index);
        var tracked = course.Items
            .Where(i => i.CompletionRule != ContentCompletionRule.None && sectionOrder.ContainsKey(i.SectionId))
            .OrderBy(i => sectionOrder[i.SectionId]).ThenBy(i => i.SortOrder)
            .ToList();

        var rows = students.Select(s =>
        {
            var access = course.Evaluate(progress[s.Id], now);
            var listed = tracked.Where(i => access[i.Id].IsListed).ToList();
            var done = listed.Where(i => access[i.Id].IsCompleted).Select(i => i.Id).ToList();
            return new ContentProgressRowDto(
                s.Id, s.FullName, s.AvatarUrl, done.Count, listed.Count, ContentDtoBuilder.Percent(done.Count, listed.Count), done);
        }).ToList();
        return new ContentProgressDto(
            tracked.Select(i => new ContentProgressColumnDto(i.Id, i.SectionId, course.TitleOf(i), i.Type)).ToList(),
            rows);
    }
}

// --- Student and parent: course list ---

public sealed record CourseCardDto(
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string CourseName,
    string TeacherName,
    DateOnly StartDate,
    DateOnly? EndDate,
    bool IsFinished,
    int TrackedCount,
    int CompletedCount,
    int ProgressPercent,
    Guid? NextItemId,
    string? NextItemTitle,
    bool IsPinned,
    bool IsHidden,
    DateTimeOffset? LastOpenedAt);

public sealed record GetMyCoursesQuery(Guid? StudentId = null) : IRequest<IReadOnlyList<CourseCardDto>>;

internal sealed class GetMyCoursesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetMyCoursesQuery, IReadOnlyList<CourseCardDto>>
{
    public async Task<IReadOnlyList<CourseCardDto>> Handle(GetMyCoursesQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var studentId = userId;
        if (currentUser.Role == UserRole.Parent)
        {
            studentId = request.StudentId ?? throw new DomainException("Choose which child to show.", ErrorCodes.ValidationFailed);
            var link = await ParentScopeHelper.RequireLinkedChildAsync(dbContext, userId, studentId, cancellationToken);
            if (!link.ShareScheduleConsent)
            {
                return [];
            }
        }
        else if (currentUser.Role != UserRole.Student)
        {
            throw new ForbiddenException("This list is for students and parents.");
        }

        var classes = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            join u in dbContext.Users.AsNoTracking() on c.TeacherId equals u.Id into teachers
            from teacher in teachers.DefaultIfEmpty()
            where e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold || e.Status == EnrollmentStatus.Completed)
            orderby c.StartDate descending, c.Name
            select new
            {
                c.Id, c.Code, c.Name, CourseName = c.Course.Name, TeacherName = teacher.FullName, c.StartDate, c.EndDate, c.Status, EnrollmentStatus = e.Status,
            })
            .ToListAsync(cancellationToken);
        if (classes.Count == 0)
        {
            return [];
        }

        var classIds = classes.Select(c => c.Id).Distinct().ToList();
        var now = timeProvider.GetUtcNow();
        await ClassContentSynchronizer.EnsureSyncedAsync(dbContext, tenantContext, classIds, cancellationToken);
        var courses = await CourseContentState.LoadManyAsync(dbContext, classIds, cancellationToken);
        var learner = (await LearnerCourseProgress.LoadAsync(dbContext, courses.Values, [studentId], now, cancellationToken))[studentId];
        var preferences = await dbContext.StudentCoursePreferences.AsNoTracking()
            .Where(p => p.StudentId == studentId && classIds.Contains(p.ClassGroupId))
            .ToDictionaryAsync(p => p.ClassGroupId, cancellationToken);

        return classes.DistinctBy(c => c.Id).Select(c =>
        {
            var course = courses[c.Id];
            var access = course.Evaluate(learner, now);
            var itemsBySection = course.Items.ToLookup(i => i.SectionId);
            var listed = course.Sections
                .SelectMany(s => itemsBySection[s.Id])
                .Where(i => i.CompletionRule != ContentCompletionRule.None && access[i.Id].IsListed)
                .ToList();
            var completed = listed.Count(i => access[i.Id].IsCompleted);
            var next = listed.Find(i => access[i.Id] is { CanOpen: true, IsCompleted: false });
            var preference = preferences.GetValueOrDefault(c.Id);
            return new CourseCardDto(
                c.Id,
                c.Code,
                c.Name,
                c.CourseName,
                c.TeacherName ?? string.Empty,
                c.StartDate,
                c.EndDate,
                c.EnrollmentStatus == EnrollmentStatus.Completed || c.Status == ClassGroupStatus.Completed,
                listed.Count,
                completed,
                ContentDtoBuilder.Percent(completed, listed.Count),
                next?.Id,
                next is null ? null : course.TitleOf(next),
                preference?.IsPinned ?? false,
                preference?.IsHidden ?? false,
                preference?.LastOpenedAt);
        }).ToList();
    }
}

public sealed record UpdateCoursePreferenceCommand(Guid ClassGroupId, bool IsPinned, bool IsHidden) : IRequest;

internal sealed class UpdateCoursePreferenceCommandValidator : AbstractValidator<UpdateCoursePreferenceCommand>
{
    public UpdateCoursePreferenceCommandValidator() => RuleFor(x => x.ClassGroupId).NotEmpty();
}

internal sealed class UpdateCoursePreferenceCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<UpdateCoursePreferenceCommand>
{
    public async Task Handle(UpdateCoursePreferenceCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var preference = await dbContext.StudentCoursePreferences
            .SingleOrDefaultAsync(p => p.StudentId == studentId && p.ClassGroupId == request.ClassGroupId, cancellationToken);
        if (preference is null)
        {
            preference = StudentCoursePreference.Create(studentId, request.ClassGroupId);
            dbContext.StudentCoursePreferences.Add(preference);
        }

        preference.Update(request.IsPinned, request.IsHidden);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- Teacher: choose existing content, removed content, permanent delete ---

public sealed record ContentCandidateDto(ContentItemType Type, Guid ReferenceId, string Title, DateTimeOffset? Date, bool IsAssignedToClass);

public sealed record RemovedContentDto(Guid Id, bool IsSection, ContentItemType? Type, string Title, DateTimeOffset? RemovedAt);

public sealed record ContentCandidatesDto(IReadOnlyList<ContentCandidateDto> Available, IReadOnlyList<RemovedContentDto> Removed);

public sealed record GetContentCandidatesQuery(Guid ClassGroupId) : IRequest<ContentCandidatesDto>;

internal sealed class GetContentCandidatesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetContentCandidatesQuery, ContentCandidatesDto>
{
    public async Task<ContentCandidatesDto> Handle(GetContentCandidatesQuery request, CancellationToken cancellationToken)
    {
        await ClassContentEditor.EnsureCanEditAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var classId = request.ClassGroupId;
        var userId = currentUser.UserId!.Value;
        var isAdmin = currentUser.Role == UserRole.Admin;
        var now = timeProvider.GetUtcNow();
        var items = await dbContext.ClassContentItems.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(i => i.ClassGroupId == classId)
            .ToListAsync(cancellationToken);
        var live = items.Where(i => !i.IsDeleted && i.ReferenceId.HasValue).Select(i => (i.Type, i.ReferenceId!.Value)).ToHashSet();

        var available = new List<ContentCandidateDto>();
        available.AddRange((await dbContext.Exams.AsNoTracking()
            .Where(e => !e.IsTemplate && !e.IsArchived && (isAdmin || e.CreatedByTeacherId == userId))
            .OrderByDescending(e => e.CreatedAt).Take(200)
            .Select(e => new
            {
                e.Id, e.Title, e.StartsAt,
                IsAssigned = e.AssignedClassGroupId == classId || dbContext.ExamAssignments.Any(a => a.ExamId == e.Id && a.ClassGroupId == classId),
            })
            .ToListAsync(cancellationToken))
            .Select(e => new ContentCandidateDto(ContentItemType.Exam, e.Id, e.Title, e.StartsAt, e.IsAssigned)));
        available.AddRange((await dbContext.ClassSessions.AsNoTracking()
            .Where(s => s.ClassGroupId == classId && s.Status != ClassSessionStatus.Cancelled && s.EndsAt >= now.AddDays(-7))
            .OrderBy(s => s.StartsAt).Take(100)
            .Select(s => new { s.Id, s.TopicTitle, s.StartsAt })
            .ToListAsync(cancellationToken))
            .Select(s => new ContentCandidateDto(ContentItemType.OnlineSession, s.Id, s.TopicTitle ?? string.Empty, s.StartsAt, true)));
        available.AddRange((await dbContext.ClassDiscussionPosts.AsNoTracking()
            .Where(d => d.ClassGroupId == classId && d.ParentPostId == null && !d.IsHiddenByModerator)
            .OrderByDescending(d => d.CreatedAt).Take(100)
            .Select(d => new { d.Id, d.Title, d.CreatedAt })
            .ToListAsync(cancellationToken))
            .Select(d => new ContentCandidateDto(ContentItemType.DiscussionTopic, d.Id, d.Title ?? string.Empty, d.CreatedAt, true)));

        var removedItems = items.Where(i => i.IsDeleted).ToList();
        var removedIds = removedItems.Where(i => i.ReferenceId.HasValue).Select(i => i.ReferenceId!.Value).ToList();
        var titles = (await dbContext.LearningMaterials.AsNoTracking().Where(m => removedIds.Contains(m.Id))
                .Select(m => new { m.Id, m.Title }).ToListAsync(cancellationToken))
            .Concat(await dbContext.Assignments.AsNoTracking().Where(a => removedIds.Contains(a.Id))
                .Select(a => new { a.Id, a.Title }).ToListAsync(cancellationToken))
            .Concat(await dbContext.Exams.AsNoTracking().Where(e => removedIds.Contains(e.Id))
                .Select(e => new { e.Id, e.Title }).ToListAsync(cancellationToken))
            .ToDictionary(x => x.Id, x => x.Title);
        var removedSections = await dbContext.ClassContentSections.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(s => s.ClassGroupId == classId && s.IsDeleted)
            .Select(s => new RemovedContentDto(s.Id, true, null, s.Title, s.DeletedAt))
            .ToListAsync(cancellationToken);
        var removed = removedItems
            .Select(i => new { Item = i, Title = i.ReferenceId is Guid r ? titles.GetValueOrDefault(r) : i.Title ?? string.Empty })
            .Where(x => x.Title is not null) // The record itself was deleted: that is restored from the recycle bin.
            .Select(x => new RemovedContentDto(x.Item.Id, false, x.Item.Type, x.Title!, x.Item.DeletedAt));

        return new ContentCandidatesDto(
            available.Where(a => !live.Contains((a.Type, a.ReferenceId))).ToList(),
            removedSections.Concat(removed).OrderByDescending(r => r.RemovedAt).Take(100).ToList());
    }
}

public sealed record ContentDeleteImpactDto(int Submissions, int GradedSubmissions, int Attempts, int CompletedStudents);

public sealed record GetContentDeleteImpactQuery(Guid ClassGroupId, Guid ItemId) : IRequest<ContentDeleteImpactDto>;

internal sealed class GetContentDeleteImpactQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetContentDeleteImpactQuery, ContentDeleteImpactDto>
{
    public async Task<ContentDeleteImpactDto> Handle(GetContentDeleteImpactQuery request, CancellationToken cancellationToken)
    {
        await ClassContentEditor.EnsureCanEditAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var item = await dbContext.ClassContentItems.AsNoTracking()
            .SingleOrDefaultAsync(i => i.Id == request.ItemId && i.ClassGroupId == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassContentItem>(request.ItemId);
        return await CountAsync(dbContext, item, cancellationToken);
    }

    public static async Task<ContentDeleteImpactDto> CountAsync(
        IAppDbContext dbContext, ClassContentItem item, CancellationToken cancellationToken)
    {
        var id = item.ReferenceId;
        var submissions = item.Type == ContentItemType.Assignment
            ? await dbContext.AssignmentSubmissions.CountAsync(s => s.AssignmentId == id, cancellationToken) : 0;
        var graded = submissions == 0
            ? 0
            : await dbContext.AssignmentSubmissions.CountAsync(
                s => s.AssignmentId == id && s.Status == AssignmentSubmissionStatus.Graded, cancellationToken);
        var attempts = item.Type == ContentItemType.Exam
            ? await dbContext.ExamAttempts.CountAsync(a => a.ExamId == id, cancellationToken) : 0;
        var completed = await dbContext.StudentMaterialProgresses.CountAsync(
            p => p.IsCompleted && (p.ContentItemId == item.Id || (item.Type == ContentItemType.Material && p.LearningMaterialId == id)),
            cancellationToken);
        return new ContentDeleteImpactDto(submissions, graded, attempts, completed);
    }
}

/// <summary>
/// Deletes the material or assignment behind an item. Student work is kept in the database and everything can be
/// restored from the centre's recycle bin; <paramref name="ConfirmedStudentWork"/> must match the current count.
/// </summary>
public sealed record DeleteContentRecordCommand(Guid ClassGroupId, int Version, Guid ItemId, int ConfirmedStudentWork)
    : IRequest<ContentChangeDto>;

internal sealed class DeleteContentRecordCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<DeleteContentRecordCommand, ContentChangeDto>
{
    public async Task<ContentChangeDto> Handle(DeleteContentRecordCommand request, CancellationToken cancellationToken)
    {
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.ClassGroupId, request.Version, cancellationToken);
        var item = editor.GetItem(request.ItemId);
        var impact = await GetContentDeleteImpactQueryHandler.CountAsync(dbContext, item, cancellationToken);
        if (impact.Submissions + impact.Attempts != request.ConfirmedStudentWork)
        {
            throw new ConflictException("The amount of student work changed. Check the new numbers before deleting.", ErrorCodes.ConcurrencyConflict);
        }

        switch (item.Type)
        {
            case ContentItemType.Material:
                dbContext.LearningMaterials.Remove(
                    await dbContext.LearningMaterials.SingleAsync(m => m.Id == item.ReferenceId, cancellationToken));
                break;
            case ContentItemType.Assignment:
                dbContext.Assignments.Remove(await dbContext.Assignments.SingleAsync(a => a.Id == item.ReferenceId, cancellationToken));
                break;
            default:
                throw new DomainException("Only materials and assignments can be deleted here. Remove this item from the page instead.");
        }

        await editor.RemoveItemsAsync([item], cancellationToken);
        return new ContentChangeDto(await editor.SaveAsync(cancellationToken));
    }
}
