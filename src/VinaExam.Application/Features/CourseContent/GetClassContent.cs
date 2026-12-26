using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Files;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CourseContent;

// StudentId: Required for parents: which child to show.
// AsStudent: Staff preview. Shows the page a learner with no progress sees and records nothing.
public sealed record GetClassContentQuery(Guid ClassGroupId, Guid? StudentId = null, bool AsStudent = false)
    : IRequest<ClassContentDto>;

internal sealed class GetClassContentQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetClassContentQuery, ClassContentDto>
{
    public async Task<ClassContentDto> Handle(GetClassContentQuery request, CancellationToken cancellationToken)
    {
        var viewer = await ContentViewer.ResolveAsync(
            dbContext, currentUser, request.ClassGroupId, request.StudentId, request.AsStudent, cancellationToken);
        await ClassContentSynchronizer.EnsureSyncedAsync(dbContext, tenantContext, [request.ClassGroupId], cancellationToken);

        var now = timeProvider.GetUtcNow();
        var course = await CourseContentState.LoadAsync(dbContext, request.ClassGroupId, cancellationToken);
        var header = await (
            from c in dbContext.ClassGroups.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on c.TeacherId equals u.Id into teachers
            from teacher in teachers.DefaultIfEmpty()
            where c.Id == request.ClassGroupId
            select new { c.Code, c.Name, CourseName = c.Course.Name, TeacherName = teacher.FullName })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);
        var version = await dbContext.ClassContentLayouts.AsNoTracking()
            .Where(l => l.ClassGroupId == request.ClassGroupId)
            .Select(l => l.Version)
            .SingleOrDefaultAsync(cancellationToken);
        var builder = await ContentDtoBuilder.CreateAsync(dbContext, course, viewer, now, cancellationToken);
        var sections = builder.BuildSections();
        var groups = viewer.IsLearnerView
            ? []
            : await dbContext.ClassStudyGroups.AsNoTracking()
                .Where(g => g.ClassGroupId == request.ClassGroupId)
                .OrderBy(g => g.Name)
                .Select(g => new ContentStudyGroupDto(g.Id, g.Name))
                .ToListAsync(cancellationToken);

        if (currentUser.Role == UserRole.Student)
        {
            await TouchAsync(viewer.StudentId, request.ClassGroupId, now, cancellationToken);
        }

        var (tracked, completed, next) = viewer.IsLearnerView ? builder.Summary() : (0, 0, null);
        return new ClassContentDto(
            request.ClassGroupId,
            header.Code,
            header.Name,
            header.CourseName,
            header.TeacherName ?? string.Empty,
            version == 0 ? 1 : version,
            viewer.CanEdit,
            viewer.IsLearnerView,
            tracked,
            completed,
            ContentDtoBuilder.Percent(completed, tracked),
            next,
            sections,
            groups);
    }

    private async Task TouchAsync(Guid studentId, Guid classId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var updated = await dbContext.StudentCoursePreferences
            .Where(p => p.StudentId == studentId && p.ClassGroupId == classId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.LastOpenedAt, now), cancellationToken);
        if (updated > 0)
        {
            return;
        }

        var preference = StudentCoursePreference.Create(studentId, classId);
        preference.Touch(now);
        dbContext.StudentCoursePreferences.Add(preference);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (!cancellationToken.IsCancellationRequested)
        {
            dbContext.ClearChangeTracker(); // Two tabs opened the course at once; either row is fine.
        }
    }
}

public sealed record GetContentItemQuery(Guid ClassGroupId, Guid ItemId, Guid? StudentId = null, bool AsStudent = false)
    : IRequest<ContentItemDto>;

internal sealed class GetContentItemQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetContentItemQuery, ContentItemDto>
{
    public async Task<ContentItemDto> Handle(GetContentItemQuery request, CancellationToken cancellationToken)
    {
        var viewer = await ContentViewer.ResolveAsync(
            dbContext, currentUser, request.ClassGroupId, request.StudentId, request.AsStudent, cancellationToken);
        var course = await CourseContentState.LoadAsync(dbContext, request.ClassGroupId, cancellationToken);
        var builder = await ContentDtoBuilder.CreateAsync(dbContext, course, viewer, timeProvider.GetUtcNow(), cancellationToken);
        var item = builder.BuildItem(request.ItemId, includePageBody: true)
            ?? throw NotFoundException.For<ClassContentItem>(request.ItemId);
        return viewer.IsLearnerView && item.LockReason != ContentLockReason.None
            ? throw new ForbiddenException("This content is still locked.", ErrorCodes.ContentLocked)
            : item;
    }
}

/// <summary>Who is looking at the page and through whose eyes.</summary>
internal sealed record ContentViewer(Guid StudentId, bool IsLearnerView, bool CanEdit, bool ShowScores, bool IsPreview)
{
    public static async Task<ContentViewer> ResolveAsync(
        IAppDbContext dbContext,
        ICurrentUser currentUser,
        Guid classId,
        Guid? studentId,
        bool asStudent,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (!await dbContext.ClassGroups.AnyAsync(c => c.Id == classId, cancellationToken))
        {
            throw NotFoundException.For<ClassGroup>(classId);
        }

        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, classId, cancellationToken);
        switch (currentUser.Role)
        {
            case UserRole.Student:
                return new ContentViewer(userId, true, false, true, false);
            case UserRole.Parent:
            {
                var childId = studentId ?? throw new DomainException("Choose which child to show.", ErrorCodes.ValidationFailed);
                var link = await ParentScopeHelper.RequireLinkedChildAsync(dbContext, userId, childId, cancellationToken);
                var classIds = await ParentScopeHelper.GetAccessibleClassIdsAsync(
                    dbContext, userId, childId, requireScheduleConsent: true, includeCompleted: true, cancellationToken);
                if (!classIds.Contains(classId))
                {
                    throw new ForbiddenException("You do not have access to this class.");
                }

                return new ContentViewer(childId, true, false, link.ShareGradesConsent, false);
            }

            case UserRole.Teacher or UserRole.Admin:
            {
                var canEdit = await TeacherScopeHelper.HasClassPermissionAsync(
                    dbContext, userId, currentUser.Role == UserRole.Admin, classId, ClassTaCapability.ManageMaterials, cancellationToken);
                return new ContentViewer(Guid.Empty, asStudent, canEdit, true, asStudent);
            }

            default:
                throw new ForbiddenException("You do not have access to this class.");
        }
    }
}

internal sealed class ContentDtoBuilder
{
    private readonly CourseContentState _course;
    private readonly ContentViewer _viewer;
    private readonly DateTimeOffset _now;
    private readonly LearnerCourseProgress? _learner;
    private readonly IReadOnlyDictionary<Guid, LearnerItemAccess>? _access;
    private readonly Dictionary<Guid, AssignmentSchedule> _schedules;
    private readonly Dictionary<Guid, AssignmentSubmissionStatus> _submissions;
    private readonly ILookup<Guid, FileAssetDto> _files;

    private ContentDtoBuilder(
        CourseContentState course,
        ContentViewer viewer,
        DateTimeOffset now,
        LearnerCourseProgress? learner,
        Dictionary<Guid, AssignmentSchedule> schedules,
        Dictionary<Guid, AssignmentSubmissionStatus> submissions,
        ILookup<Guid, FileAssetDto> files)
    {
        _course = course;
        _viewer = viewer;
        _now = now;
        _learner = learner;
        _access = learner is null ? null : course.Evaluate(learner, now);
        _schedules = schedules;
        _submissions = submissions;
        _files = files;
    }

    public static async Task<ContentDtoBuilder> CreateAsync(
        IAppDbContext dbContext,
        CourseContentState course,
        ContentViewer viewer,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        LearnerCourseProgress? learner = null;
        Dictionary<Guid, AssignmentSchedule> schedules = [];
        Dictionary<Guid, AssignmentSubmissionStatus> submissions = [];
        if (viewer.IsPreview)
        {
            learner = new LearnerCourseProgress
            {
                StudentId = Guid.Empty,
                StudyGroupIds = new HashSet<Guid>(),
                ByItem = new Dictionary<Guid, LearnerItemProgress>(),
            };
        }
        else if (viewer.IsLearnerView)
        {
            learner = (await LearnerCourseProgress.LoadAsync(dbContext, [course], [viewer.StudentId], now, cancellationToken))[viewer.StudentId];
            schedules = await AssignmentRules.GetSchedulesAsync(dbContext, course.Assignments.Values, viewer.StudentId, cancellationToken);
            var assignmentIds = course.Assignments.Keys.ToList();
            submissions = await dbContext.AssignmentSubmissions.AsNoTracking()
                .Where(s => s.StudentId == viewer.StudentId && assignmentIds.Contains(s.AssignmentId))
                .ToDictionaryAsync(s => s.AssignmentId, s => s.Status, cancellationToken);
        }

        var ownerIds = course.Items.Select(i => i.ReferenceId ?? i.Id).ToList();
        FileOwnerType[] ownerTypes = [FileOwnerType.Material, FileOwnerType.Assignment, FileOwnerType.ContentPage];
        var files = (await (
            from u in dbContext.FileAssetUsages.AsNoTracking()
            join f in dbContext.FileAssets.AsNoTracking() on u.FileAssetId equals f.Id
            where ownerTypes.Contains(u.OwnerType) && ownerIds.Contains(u.OwnerId)
            orderby u.SortOrder
            select new { u.OwnerId, File = f })
            .ToListAsync(cancellationToken))
            .ToLookup(r => r.OwnerId, r => r.File.ToDto());

        return new ContentDtoBuilder(course, viewer, now, learner, schedules, submissions, files);
    }

    public static int Percent(int completed, int tracked) => tracked == 0 ? 0 : (int)Math.Floor(completed * 100m / tracked);

    public List<ContentSectionDto> BuildSections()
    {
        var itemsBySection = _course.Items.ToLookup(i => i.SectionId);
        var result = new List<ContentSectionDto>(_course.Sections.Count);
        foreach (var section in _course.Sections)
        {
            if (_viewer.IsLearnerView)
            {
                if (section.IsHidden)
                {
                    continue;
                }

                if (section.AvailableFrom > _now)
                {
                    result.Add(new ContentSectionDto(section.Id, null, null, false, section.AvailableFrom, null, []));
                    continue;
                }
            }

            var items = itemsBySection[section.Id].Select(i => Build(i, includePageBody: false)).OfType<ContentItemDto>().ToList();
            result.Add(new ContentSectionDto(
                section.Id,
                section.Title,
                section.Description,
                section.IsHidden,
                section.AvailableFrom,
                section.LessonPlanItemId,
                items));
        }

        return result;
    }

    public ContentItemDto? BuildItem(Guid itemId, bool includePageBody) =>
        _course.Items.Find(i => i.Id == itemId) is { } item ? Build(item, includePageBody) : null;

    /// <summary>Tracked and completed counts over what the learner can see, and the first open unfinished item.</summary>
    public (int Tracked, int Completed, Guid? NextItemId) Summary()
    {
        var itemsBySection = _course.Items.ToLookup(i => i.SectionId);
        var listed = _course.Sections
            .SelectMany(s => itemsBySection[s.Id])
            .Where(i => i.CompletionRule != ContentCompletionRule.None && _access!.TryGetValue(i.Id, out var a) && a.IsListed)
            .ToList();
        return (
            listed.Count,
            listed.Count(i => _access![i.Id].IsCompleted),
            listed.Find(i => _access![i.Id] is { CanOpen: true, IsCompleted: false })?.Id);
    }

    private ContentItemDto? Build(ClassContentItem item, bool includePageBody)
    {
        LearnerItemAccess? access = null;
        if (_viewer.IsLearnerView && (!_access!.TryGetValue(item.Id, out access) || !access.IsListed))
        {
            return null;
        }

        var reason = access?.LockReason ?? ContentLockReason.None;
        var score = _viewer.ShowScores ? _learner?.ByItem.GetValueOrDefault(item.Id)?.VisibleScore : null;
        var isOpen = reason == ContentLockReason.None;
        var isNamed = reason != ContentLockReason.NotYetOpen;
        var referenceId = item.ReferenceId;
        var hiddenByReference = item.Type switch
        {
            ContentItemType.Material => referenceId is Guid m && (_course.Materials.GetValueOrDefault(m)?.IsArchived ?? true),
            ContentItemType.Assignment => referenceId is Guid a && (_course.Assignments.GetValueOrDefault(a)?.IsArchived ?? true),
            _ => false,
        };

        return new ContentItemDto(
            item.Id,
            item.SectionId,
            item.Type,
            isOpen ? referenceId : null,
            isNamed ? _course.TitleOf(item) : null,
            isOpen && (item.Type == ContentItemType.Label || includePageBody) ? item.Body : null,
            item.Indent,
            hiddenByReference ? ContentVisibility.Hidden : item.Visibility,
            _viewer.IsLearnerView
                ? null
                : item.AvailableFrom ?? (item.Type == ContentItemType.Material ? _course.Materials.GetValueOrDefault(referenceId!.Value)?.UnlockAt : null),
            item.AvailableUntil,
            item.CompletionRule,
            item.CompletionMinScore,
            _viewer.IsLearnerView ? null : item.RestrictedToStudyGroupId,
            reason,
            access?.OpensAt,
            access?.IsCompleted ?? false,
            isOpen ? score : null,
            isNamed ? BuildPrerequisites(item, access) : [],
            isOpen ? BuildMaterial(item) : null,
            isOpen ? BuildAssignment(item) : null,
            isOpen ? BuildExam(item) : null,
            isOpen ? BuildSession(item) : null,
            isOpen ? _files[referenceId ?? item.Id].ToList() : [],
            !_viewer.IsLearnerView && item.TemplateKey.HasValue);
    }

    private List<ContentPrerequisiteDto> BuildPrerequisites(ClassContentItem item, LearnerItemAccess? access)
    {
        if (access is not null)
        {
            return access.Prerequisites
                .Select(p => new ContentPrerequisiteDto(p.RequiredItemId, p.RequiredSectionId, TitleOfRequired(p.RequiredItemId, p.RequiredSectionId), p.MinScore, p.IsMet))
                .ToList();
        }

        return _course.Prerequisites
            .Where(p => p.ItemId == item.Id)
            .Select(p => new ContentPrerequisiteDto(p.RequiredItemId, p.RequiredSectionId, TitleOfRequired(p.RequiredItemId, p.RequiredSectionId), p.MinScore, false))
            .ToList();
    }

    private string? TitleOfRequired(Guid? itemId, Guid? sectionId)
    {
        if (sectionId.HasValue)
        {
            var section = _course.Sections.Find(s => s.Id == sectionId);
            return _viewer.IsLearnerView && section?.AvailableFrom > _now ? null : section?.Title;
        }

        if (_course.Items.Find(i => i.Id == itemId) is not { } item)
        {
            return null;
        }

        var isNamed = !_viewer.IsLearnerView
            || (_access!.TryGetValue(item.Id, out var access) && access.IsListed && access.LockReason != ContentLockReason.NotYetOpen);
        return isNamed ? _course.TitleOf(item) : null;
    }

    private ContentMaterialDto? BuildMaterial(ClassContentItem item) =>
        item.Type == ContentItemType.Material && _course.Materials.TryGetValue(item.ReferenceId!.Value, out var m)
            ? new ContentMaterialDto(m.Type, m.Url, m.Description)
            : null;

    private ContentAssignmentDto? BuildAssignment(ClassContentItem item)
    {
        if (item.Type != ContentItemType.Assignment || !_course.Assignments.TryGetValue(item.ReferenceId!.Value, out var a))
        {
            return null;
        }

        var schedule = _schedules.GetValueOrDefault(a.Id);
        AssignmentSubmissionStatus? status = null;
        if (_viewer.IsLearnerView)
        {
            // "Graded" before release would reveal that marking is finished, so show it as handed in.
            status = _submissions.GetValueOrDefault(a.Id, AssignmentSubmissionStatus.NotSubmitted);
            if (status == AssignmentSubmissionStatus.Graded && !a.AreGradesVisibleToStudent(_now))
            {
                status = AssignmentSubmissionStatus.Submitted;
            }
        }

        return new ContentAssignmentDto(schedule?.DueAt ?? a.DueAt, schedule?.CutoffAt ?? a.CutoffAt, a.MaxScore, a.IsDraft, status);
    }

    private ContentExamDto? BuildExam(ClassContentItem item) =>
        item.Type == ContentItemType.Exam && _course.Exams.TryGetValue(item.ReferenceId!.Value, out var e)
            ? new ContentExamDto(e.DurationMinutes, e.StartsAt, e.EndsAt, e.IsPublished, e.TotalPoints)
            : null;

    private ContentSessionDto? BuildSession(ClassContentItem item) =>
        item.Type == ContentItemType.OnlineSession && _course.Sessions.TryGetValue(item.ReferenceId!.Value, out var s)
            ? new ContentSessionDto(s.StartsAt, s.EndsAt, s.Status, s.HasOnlineLink)
            : null;
}
