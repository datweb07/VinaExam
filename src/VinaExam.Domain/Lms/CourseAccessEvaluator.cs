namespace VinaExam.Domain.Lms;

public enum ContentLockReason
{
    None = 0,
    NotYetOpen = 1,
    Prerequisite = 2,
    Group = 3,
}

/// <summary>What one learner has done with one item.</summary>
public sealed record LearnerItemProgress(bool IsDone, decimal? VisibleScore = null);

/// <summary>State of the record an item points to: a draft or archived one is never listed for learners.</summary>
public sealed record ContentReferenceState(bool IsAvailable, DateTimeOffset? OpensAt = null);

public sealed record ContentPrerequisiteState(Guid? RequiredItemId, Guid? RequiredSectionId, decimal? MinScore, bool IsMet);

public sealed record LearnerItemAccess(
    bool IsListed,
    ContentLockReason LockReason,
    DateTimeOffset? OpensAt,
    bool IsCompleted,
    IReadOnlyList<ContentPrerequisiteState> Prerequisites)
{
    public bool CanOpen => IsListed && LockReason == ContentLockReason.None;
}

/// <summary>
/// Pure rules deciding what a learner may see and open on a course page. The same visibility rules exist as SQL
/// in <c>ClassContentVisibility</c> for the flat lists; keep both in step.
/// </summary>
public static class CourseAccessEvaluator
{
    public static IReadOnlyDictionary<Guid, LearnerItemAccess> Evaluate(
        IReadOnlyCollection<ClassContentSection> sections,
        IReadOnlyCollection<ClassContentItem> items,
        IReadOnlyCollection<ContentItemPrerequisite> prerequisites,
        IReadOnlyDictionary<Guid, LearnerItemProgress> progress,
        IReadOnlySet<Guid> studyGroupIds,
        IReadOnlyDictionary<Guid, ContentReferenceState> references,
        DateTimeOffset now)
    {
        var sectionById = sections.ToDictionary(s => s.Id);
        var itemById = items.ToDictionary(i => i.Id);
        var itemsBySection = items.ToLookup(i => i.SectionId);
        var prerequisitesByItem = prerequisites.ToLookup(p => p.ItemId);
        var result = new Dictionary<Guid, LearnerItemAccess>(items.Count);

        foreach (var item in items)
        {
            if (!sectionById.TryGetValue(item.SectionId, out var section))
            {
                continue;
            }

            var reference = ReferenceOf(item);
            var isListed = !section.IsHidden
                && reference.IsAvailable
                && item.Visibility != ContentVisibility.Hidden
                && (item.AvailableUntil is null || item.AvailableUntil > now);

            var opensAt = Latest(Latest(section.AvailableFrom, item.AvailableFrom), reference.OpensAt);
            var states = prerequisitesByItem[item.Id].Select(Resolve).OfType<ContentPrerequisiteState>().ToList();

            var reason = ContentLockReason.None;
            if (opensAt > now)
            {
                reason = ContentLockReason.NotYetOpen;
            }
            else if (item.RestrictedToStudyGroupId is Guid groupId && !studyGroupIds.Contains(groupId))
            {
                reason = ContentLockReason.Group;
            }
            else if (states.Any(s => !s.IsMet))
            {
                reason = ContentLockReason.Prerequisite;
            }

            result[item.Id] = new LearnerItemAccess(isListed, reason, opensAt > now ? opensAt : null, IsCompleted(item), states);
        }

        return result;

        bool IsCompleted(ClassContentItem item)
        {
            if (!progress.TryGetValue(item.Id, out var state))
            {
                return false;
            }

            return item.CompletionRule switch
            {
                ContentCompletionRule.None => false,
                ContentCompletionRule.MinScore => state.VisibleScore >= item.CompletionMinScore,
                _ => state.IsDone,
            };
        }

        // Null = the rule points at removed or hidden content nobody can finish, so it must not lock learners out.
        ContentPrerequisiteState? Resolve(ContentItemPrerequisite rule)
        {
            if (rule.RequiredItemId is Guid requiredItemId)
            {
                if (!itemById.TryGetValue(requiredItemId, out var required)
                    || IsUnreachable(required)
                    || (rule.MinScore is null && required.CompletionRule == ContentCompletionRule.None))
                {
                    return null;
                }

                var met = rule.MinScore is decimal minScore
                    ? progress.TryGetValue(requiredItemId, out var state) && state.VisibleScore >= minScore
                    : IsCompleted(required);
                return new ContentPrerequisiteState(requiredItemId, null, rule.MinScore, met);
            }

            var sectionId = rule.RequiredSectionId!.Value;
            if (!sectionById.TryGetValue(sectionId, out var requiredSection) || requiredSection.IsHidden)
            {
                return null;
            }

            var trackable = itemsBySection[sectionId]
                .Where(i => i.CompletionRule != ContentCompletionRule.None && !IsUnreachable(i))
                .ToList();
            return trackable.Count == 0
                ? null
                : new ContentPrerequisiteState(null, sectionId, null, trackable.All(IsCompleted));
        }

        ContentReferenceState ReferenceOf(ClassContentItem item) =>
            ClassContentItem.OwnsContent(item.Type)
                ? new ContentReferenceState(true)
                : references.GetValueOrDefault(item.Id) ?? new ContentReferenceState(false);

        bool IsUnreachable(ClassContentItem item) =>
            item.Visibility == ContentVisibility.Hidden
            || !ReferenceOf(item).IsAvailable
            || !sectionById.TryGetValue(item.SectionId, out var section)
            || section.IsHidden
            || (item.AvailableUntil <= now && !IsCompleted(item))
            || (item.RestrictedToStudyGroupId is Guid groupId && !studyGroupIds.Contains(groupId));
    }

    /// <summary>True when adding the given rules would make two items wait for each other.</summary>
    public static bool HasCycle(
        IReadOnlyCollection<ClassContentItem> items,
        IReadOnlyCollection<ContentItemPrerequisite> prerequisites)
    {
        var itemsBySection = items.ToLookup(i => i.SectionId, i => i.Id);
        var edges = prerequisites
            .SelectMany(p => p.RequiredItemId is Guid id
                ? [(p.ItemId, Required: id)]
                : itemsBySection[p.RequiredSectionId!.Value].Select(required => (p.ItemId, Required: required)))
            .ToLookup(e => e.ItemId, e => e.Required);

        var done = new HashSet<Guid>();
        var active = new HashSet<Guid>();
        return items.Any(i => Visit(i.Id));

        bool Visit(Guid id)
        {
            if (done.Contains(id))
            {
                return false;
            }

            if (!active.Add(id))
            {
                return true;
            }

            if (edges[id].Any(Visit))
            {
                return true;
            }

            active.Remove(id);
            done.Add(id);
            return false;
        }
    }

    private static DateTimeOffset? Latest(DateTimeOffset? a, DateTimeOffset? b) =>
        a is null ? b : b is null ? a : a > b ? a : b;
}
