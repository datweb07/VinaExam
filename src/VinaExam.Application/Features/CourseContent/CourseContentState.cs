using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.CourseContent;

internal sealed record ExamReference(
    Guid Id,
    string Title,
    string? Description,
    int DurationMinutes,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    bool IsPublished,
    bool IsArchived,
    decimal TotalPoints);

internal sealed record SessionReference(
    Guid Id,
    string? TopicTitle,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    ClassSessionStatus Status,
    bool HasOnlineLink);

internal sealed record DiscussionReference(Guid Id, string? Title, string Content, bool IsHidden);

/// <summary>Everything needed to render one course page, loaded with a fixed number of queries.</summary>
internal sealed class CourseContentState
{
    public required Guid ClassGroupId { get; init; }

    public required List<ClassContentSection> Sections { get; init; }

    public required List<ClassContentItem> Items { get; init; }

    public required List<ContentItemPrerequisite> Prerequisites { get; init; }

    public required Dictionary<Guid, LearningMaterial> Materials { get; init; }

    public required Dictionary<Guid, Assignment> Assignments { get; init; }

    public required Dictionary<Guid, ExamReference> Exams { get; init; }

    public required Dictionary<Guid, SessionReference> Sessions { get; init; }

    public required Dictionary<Guid, DiscussionReference> Discussions { get; init; }

    public required ILookup<Guid, AssignmentOverride> OverridesByAssignment { get; init; }

    public string? TitleOf(ClassContentItem item) => item.Type switch
    {
        ContentItemType.Material => Find(Materials, item)?.Title,
        ContentItemType.Assignment => Find(Assignments, item)?.Title,
        ContentItemType.Exam => Find(Exams, item)?.Title,
        ContentItemType.OnlineSession => Find(Sessions, item)?.TopicTitle,
        ContentItemType.DiscussionTopic => Find(Discussions, item)?.Title,
        _ => item.Title,
    };

    /// <summary>False when the referenced record was deleted, or (for learners) is a draft, archived or not theirs.</summary>
    public ContentReferenceState ReferenceStateFor(ClassContentItem item, Guid? studentId, IReadOnlySet<Guid> studyGroupIds)
    {
        switch (item.Type)
        {
            case ContentItemType.Material:
                return Find(Materials, item) is { IsArchived: false } material
                    ? new ContentReferenceState(true, material.UnlockAt)
                    : new ContentReferenceState(false);
            case ContentItemType.Assignment:
                return Find(Assignments, item) is { IsArchived: false, IsDraft: false } assignment
                        && (!assignment.OnlyForOverrides || OverridesByAssignment[assignment.Id].Any(o =>
                            (o.StudentId.HasValue && o.StudentId == studentId)
                            || (o.StudyGroupId is Guid groupId && studyGroupIds.Contains(groupId))))
                    ? new ContentReferenceState(true, assignment.OpensAt)
                    : new ContentReferenceState(false);
            case ContentItemType.Exam:
                return new ContentReferenceState(Find(Exams, item) is { IsPublished: true, IsArchived: false });
            case ContentItemType.OnlineSession:
                return new ContentReferenceState(
                    Find(Sessions, item) is { } session && session.Status != ClassSessionStatus.Cancelled);
            case ContentItemType.DiscussionTopic:
                return new ContentReferenceState(Find(Discussions, item) is { IsHidden: false });
            default:
                return new ContentReferenceState(true);
        }
    }

    public IReadOnlyDictionary<Guid, LearnerItemAccess> Evaluate(LearnerCourseProgress learner, DateTimeOffset now) =>
        CourseAccessEvaluator.Evaluate(
            Sections,
            Items,
            Prerequisites,
            learner.ByItem,
            learner.StudyGroupIds,
            Items.ToDictionary(i => i.Id, i => ReferenceStateFor(i, learner.StudentId, learner.StudyGroupIds)),
            now);

    public static async Task<CourseContentState> LoadAsync(
        IAppDbContext dbContext,
        Guid classGroupId,
        CancellationToken cancellationToken) =>
        (await LoadManyAsync(dbContext, [classGroupId], cancellationToken))[classGroupId];

    public static async Task<Dictionary<Guid, CourseContentState>> LoadManyAsync(
        IAppDbContext dbContext,
        IReadOnlyCollection<Guid> classIds,
        CancellationToken cancellationToken)
    {
        var sections = await dbContext.ClassContentSections.AsNoTracking()
            .Where(s => classIds.Contains(s.ClassGroupId))
            .OrderBy(s => s.SortOrder).ThenBy(s => s.CreatedAt)
            .ToListAsync(cancellationToken);
        var items = await dbContext.ClassContentItems.AsNoTracking()
            .Where(i => classIds.Contains(i.ClassGroupId))
            .OrderBy(i => i.SortOrder).ThenBy(i => i.CreatedAt)
            .ToListAsync(cancellationToken);
        var prerequisites = items.Count == 0
            ? []
            : await dbContext.ContentItemPrerequisites.AsNoTracking()
                .Where(p => classIds.Contains(p.ClassGroupId))
                .ToListAsync(cancellationToken);

        List<Guid> Ids(ContentItemType type) =>
            items.Where(i => i.Type == type && i.ReferenceId.HasValue).Select(i => i.ReferenceId!.Value).Distinct().ToList();

        var materialIds = Ids(ContentItemType.Material);
        var materials = materialIds.Count == 0
            ? []
            : await dbContext.LearningMaterials.AsNoTracking()
                .Where(m => materialIds.Contains(m.Id))
                .ToDictionaryAsync(m => m.Id, cancellationToken);

        var assignmentIds = Ids(ContentItemType.Assignment);
        var assignments = assignmentIds.Count == 0
            ? []
            : await dbContext.Assignments.AsNoTracking()
                .Where(a => assignmentIds.Contains(a.Id))
                .ToDictionaryAsync(a => a.Id, cancellationToken);
        var overrides = assignmentIds.Count == 0
            ? []
            : await dbContext.AssignmentOverrides.AsNoTracking()
                .Where(o => assignmentIds.Contains(o.AssignmentId))
                .ToListAsync(cancellationToken);

        var examIds = Ids(ContentItemType.Exam);
        var exams = examIds.Count == 0
            ? []
            : await dbContext.Exams.AsNoTracking()
                .Where(e => examIds.Contains(e.Id))
                .Select(e => new ExamReference(
                    e.Id, e.Title, e.Description, e.DurationMinutes, e.StartsAt, e.EndsAt, e.IsPublished, e.IsArchived,
                    e.MatrixRules.Sum(r => r.QuestionCount * r.PointsPerQuestion) + e.FixedQuestions.Sum(q => q.Points)))
                .ToDictionaryAsync(e => e.Id, cancellationToken);

        var sessionIds = Ids(ContentItemType.OnlineSession);
        var sessions = sessionIds.Count == 0
            ? []
            : await dbContext.ClassSessions.AsNoTracking()
                .Where(s => sessionIds.Contains(s.Id))
                .Select(s => new SessionReference(
                    s.Id, s.TopicTitle, s.StartsAt, s.EndsAt, s.Status, s.OnlineMeetingUrl != null))
                .ToDictionaryAsync(s => s.Id, cancellationToken);

        var discussionIds = Ids(ContentItemType.DiscussionTopic);
        var discussions = discussionIds.Count == 0
            ? []
            : await dbContext.ClassDiscussionPosts.AsNoTracking()
                .Where(d => discussionIds.Contains(d.Id))
                .Select(d => new DiscussionReference(d.Id, d.Title, d.Content, d.IsHiddenByModerator))
                .ToDictionaryAsync(d => d.Id, cancellationToken);

        return classIds.Distinct().ToDictionary(id => id, id => new CourseContentState
        {
            ClassGroupId = id,
            Sections = sections.Where(s => s.ClassGroupId == id).ToList(),
            Items = items.Where(i => i.ClassGroupId == id).ToList(),
            Prerequisites = prerequisites.Where(p => p.ClassGroupId == id).ToList(),
            Materials = materials,
            Assignments = assignments,
            Exams = exams,
            Sessions = sessions,
            Discussions = discussions,
            OverridesByAssignment = overrides.ToLookup(o => o.AssignmentId),
        });
    }

    private static T? Find<T>(Dictionary<Guid, T> source, ClassContentItem item)
        where T : class =>
        item.ReferenceId is Guid id ? source.GetValueOrDefault(id) : null;
}

/// <summary>One student's completion and visible scores for every item of the loaded classes.</summary>
internal sealed class LearnerCourseProgress
{
    public required Guid StudentId { get; init; }

    public required IReadOnlySet<Guid> StudyGroupIds { get; init; }

    public required IReadOnlyDictionary<Guid, LearnerItemProgress> ByItem { get; init; }

    /// <summary>Loads many students at once so the teacher progress table needs no query per row.</summary>
    public static async Task<Dictionary<Guid, LearnerCourseProgress>> LoadAsync(
        IAppDbContext dbContext,
        IReadOnlyCollection<CourseContentState> courses,
        IReadOnlyCollection<Guid> studentIds,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var items = courses.SelectMany(c => c.Items).ToList();
        var classIds = courses.Select(c => c.ClassGroupId).ToList();

        var materialIds = items.Where(i => i.Type == ContentItemType.Material).Select(i => i.ReferenceId).ToList();
        var ownItemIds = items.Where(i => i.Type != ContentItemType.Material).Select(i => (Guid?)i.Id).ToList();
        var marks = items.Count == 0
            ? []
            : await dbContext.StudentMaterialProgresses.AsNoTracking()
                .Where(p => studentIds.Contains(p.StudentId)
                    && p.IsCompleted
                    && (materialIds.Contains(p.LearningMaterialId) || ownItemIds.Contains(p.ContentItemId)))
                .Select(p => new { p.StudentId, Key = p.LearningMaterialId ?? p.ContentItemId })
                .ToListAsync(cancellationToken);
        var markSet = marks.Select(m => (m.StudentId, m.Key)).ToHashSet();

        var assignmentIds = items.Where(i => i.Type == ContentItemType.Assignment).Select(i => i.ReferenceId!.Value).Distinct().ToList();
        var submissions = assignmentIds.Count == 0
            ? []
            : (await dbContext.AssignmentSubmissions.AsNoTracking()
                .Where(s => studentIds.Contains(s.StudentId) && assignmentIds.Contains(s.AssignmentId))
                .Select(s => new { s.StudentId, s.AssignmentId, s.Status, s.Score, s.IsGradePublished })
                .ToListAsync(cancellationToken))
                .ToDictionary(s => (s.StudentId, s.AssignmentId));
        var assignmentById = courses.SelectMany(c => c.Assignments).DistinctBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value);

        var examIds = items.Where(i => i.Type == ContentItemType.Exam).Select(i => i.ReferenceId!.Value).Distinct().ToList();
        var attempts = examIds.Count == 0
            ? []
            : (await dbContext.ExamAttempts.AsNoTracking()
                .Where(a => studentIds.Contains(a.StudentId) && examIds.Contains(a.ExamId) && a.Status != AttemptStatus.InProgress)
                .GroupBy(a => new { a.StudentId, a.ExamId })
                .Select(g => new
                {
                    g.Key.StudentId,
                    g.Key.ExamId,

                    // Never let an unreleased result unlock content: that would tell the student they passed.
                    VisibleScore = g.Max(a =>
                        a.Exam.ResultsPublishedAt != null
                        || a.Exam.ResultPolicy == ResultVisibilityPolicy.Immediate
                        || (a.Exam.ResultPolicy == ResultVisibilityPolicy.AfterExamCloses
                            && (a.Exam.EndsAt == null || a.Exam.EndsAt <= now))
                            ? a.Score
                            : null),
                })
                .ToListAsync(cancellationToken))
                .ToDictionary(a => (a.StudentId, a.ExamId));

        var groups = (await (
            from m in dbContext.ClassStudyGroupMembers.AsNoTracking()
            join g in dbContext.ClassStudyGroups.AsNoTracking() on m.StudyGroupId equals g.Id
            where classIds.Contains(g.ClassGroupId) && studentIds.Contains(m.StudentId)
            select new { m.StudentId, m.StudyGroupId })
            .ToListAsync(cancellationToken))
            .ToLookup(m => m.StudentId, m => m.StudyGroupId);

        return studentIds.Distinct().ToDictionary(studentId => studentId, studentId =>
        {
            var byItem = new Dictionary<Guid, LearnerItemProgress>(items.Count);
            foreach (var item in items)
            {
                var marked = markSet.Contains((studentId, item.Type == ContentItemType.Material ? item.ReferenceId : item.Id));
                byItem[item.Id] = item.Type switch
                {
                    ContentItemType.Assignment => ForAssignment(item, marked),
                    ContentItemType.Exam => ForExam(item, marked),
                    _ => new LearnerItemProgress(marked),
                };
            }

            return new LearnerCourseProgress
            {
                StudentId = studentId,
                StudyGroupIds = groups[studentId].ToHashSet(),
                ByItem = byItem,
            };

            LearnerItemProgress ForAssignment(ClassContentItem item, bool marked)
            {
                var sub = submissions.GetValueOrDefault((studentId, item.ReferenceId!.Value));
                var isVisible = sub is { Status: AssignmentSubmissionStatus.Graded, IsGradePublished: true }
                    && assignmentById.TryGetValue(item.ReferenceId!.Value, out var assignment)
                    && assignment.AreGradesVisibleToStudent(now);
                return new LearnerItemProgress(
                    item.CompletionRule == ContentCompletionRule.Submit ? sub is not null : marked,
                    isVisible ? sub!.Score : null);
            }

            LearnerItemProgress ForExam(ClassContentItem item, bool marked)
            {
                var attempt = attempts.GetValueOrDefault((studentId, item.ReferenceId!.Value));
                return new LearnerItemProgress(
                    item.CompletionRule == ContentCompletionRule.Submit ? attempt is not null : marked,
                    attempt?.VisibleScore);
            }
        });
    }
}

/// <summary>Per-student locks (prerequisites, study groups) for handlers outside the course page.</summary>
internal static class LearnerContentLocks
{
    /// <summary>References the student may not open yet. Costs one query when no class uses such rules.</summary>
    public static async Task<HashSet<(ContentItemType Type, Guid ReferenceId)>> GetLockedReferencesAsync(
        IAppDbContext dbContext,
        Guid studentId,
        IReadOnlyCollection<Guid> classIds,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var restrictedClassIds = await dbContext.ClassContentItems.AsNoTracking()
            .Where(i => classIds.Contains(i.ClassGroupId)
                && (i.RestrictedToStudyGroupId != null || dbContext.ContentItemPrerequisites.Any(p => p.ItemId == i.Id)))
            .Select(i => i.ClassGroupId)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (restrictedClassIds.Count == 0)
        {
            return [];
        }

        var courses = await CourseContentState.LoadManyAsync(dbContext, restrictedClassIds, cancellationToken);
        var learner = (await LearnerCourseProgress.LoadAsync(dbContext, courses.Values, [studentId], now, cancellationToken))[studentId];

        var locked = new HashSet<(ContentItemType, Guid)>();
        var open = new HashSet<(ContentItemType, Guid)>();
        foreach (var course in courses.Values)
        {
            var access = course.Evaluate(learner, now);
            foreach (var item in course.Items.Where(i => i.ReferenceId.HasValue && access.ContainsKey(i.Id)))
            {
                (access[item.Id].CanOpen ? open : locked).Add((item.Type, item.ReferenceId!.Value));
            }
        }

        locked.ExceptWith(open); // An exam shared by two classes is usable through either of them.
        return locked;
    }

    public static async Task EnsureUnlockedAsync(
        IAppDbContext dbContext,
        Guid studentId,
        IReadOnlyCollection<Guid> classIds,
        ContentItemType type,
        Guid referenceId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var locked = await GetLockedReferencesAsync(dbContext, studentId, classIds, now, cancellationToken);
        if (locked.Contains((type, referenceId)))
        {
            throw new ForbiddenException(
                "This content is still locked. Finish the required steps on the course page first.",
                ErrorCodes.ContentLocked);
        }
    }
}
