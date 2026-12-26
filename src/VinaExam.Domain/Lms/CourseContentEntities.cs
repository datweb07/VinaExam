using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

public enum ContentItemType
{
    Material = 1,
    Assignment = 2,
    Exam = 3,
    Page = 4,
    Label = 5,
    DiscussionTopic = 6,
    OnlineSession = 7,
}

public enum ContentVisibility
{
    Visible = 1,
    Hidden = 2,

    /// <summary>Not listed on the course page but reachable from links and the per-type lists.</summary>
    LinkOnly = 3,
}

public enum ContentCompletionRule
{
    None = 0,
    Manual = 1,
    View = 2,
    Submit = 3,
    MinScore = 4,
}

/// <summary>
/// One row per class: optimistic version of the whole course layout. Every structural change must present the
/// version it was based on, so two teachers can never silently overwrite each other's order.
/// </summary>
public sealed class ClassContentLayout : Entity, ITenantEntity, IAuditableEntity
{
    private ClassContentLayout()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public int Version { get; private set; } = 1;

    public Guid? AppliedTemplateId { get; private set; }

    public int? AppliedTemplateVersion { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ClassContentLayout Create(Guid classGroupId) => new() { ClassGroupId = classGroupId };

    public void EnsureVersion(int expected)
    {
        if (expected != Version)
        {
            throw new ConflictException(
                "The course content was changed by someone else. Reload to see the latest version, then try again.",
                ErrorCodes.ConcurrencyConflict);
        }
    }

    public void Bump() => Version++;

    public void RecordTemplate(Guid templateId, int templateVersion)
    {
        AppliedTemplateId = templateId;
        AppliedTemplateVersion = templateVersion;
    }
}

/// <summary>A titled block ("Chương 1", "Tài liệu tham khảo") on a class course page.</summary>
public sealed class ClassContentSection : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    public const int MaxTitleLength = 200;

    private ClassContentSection()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsHidden { get; private set; }

    public DateTimeOffset? AvailableFrom { get; private set; }

    public Guid? LessonPlanItemId { get; private set; }

    /// <summary>Stable key of the template block this section came from; null for teacher-made sections.</summary>
    public Guid? TemplateKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static ClassContentSection Create(
        Guid classGroupId,
        string title,
        int sortOrder,
        string? description = null,
        bool isHidden = false,
        DateTimeOffset? availableFrom = null,
        Guid? lessonPlanItemId = null,
        Guid? templateKey = null)
    {
        var section = new ClassContentSection
        {
            ClassGroupId = classGroupId,
            SortOrder = Math.Max(0, sortOrder),
            LessonPlanItemId = lessonPlanItemId,
            TemplateKey = templateKey,
        };
        section.Update(title, description, isHidden, availableFrom);
        return section;
    }

    public void Update(string title, string? description, bool isHidden, DateTimeOffset? availableFrom)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        IsHidden = isHidden;
        AvailableFrom = availableFrom?.ToUniversalTime();
    }

    public void SetHidden(bool hidden) => IsHidden = hidden;

    public void MoveTo(int sortOrder) => SortOrder = Math.Max(0, sortOrder);

    public void ShiftDates(TimeSpan offset) => AvailableFrom = AvailableFrom?.Add(offset);

    public bool IsOpenAt(DateTimeOffset now) => !IsHidden && (AvailableFrom is null || AvailableFrom <= now);
}

/// <summary>
/// Places existing content (material, assignment, exam, ...) inside a section. Only pages and labels own their
/// text; every other type is a reference, so scores and submissions never depend on the layout.
/// </summary>
public sealed class ClassContentItem : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    public const int MaxIndent = 3;
    public const int MaxTitleLength = 250;

    private ClassContentItem()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid SectionId { get; private set; }

    public ContentItemType Type { get; private set; }

    public Guid? ReferenceId { get; private set; }

    public string? Title { get; private set; }

    /// <summary>Sanitized HTML; only pages and labels use it.</summary>
    public string? Body { get; private set; }

    public int SortOrder { get; private set; }

    public int Indent { get; private set; }

    public ContentVisibility Visibility { get; private set; } = ContentVisibility.Visible;

    public DateTimeOffset? AvailableFrom { get; private set; }

    public DateTimeOffset? AvailableUntil { get; private set; }

    public ContentCompletionRule CompletionRule { get; private set; }

    public decimal? CompletionMinScore { get; private set; }

    /// <summary>When set, only members of this teacher-managed study group can open the item.</summary>
    public Guid? RestrictedToStudyGroupId { get; private set; }

    public Guid? TemplateKey { get; private set; }

    /// <summary>Fingerprint of the content when the template last wrote it; a mismatch means a teacher edited it.</summary>
    public string? TemplateHash { get; private set; }

    /// <summary>True when removing the item also archived the referenced content, so restoring can undo it.</summary>
    public bool ArchivedReferenceOnRemoval { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static bool OwnsContent(ContentItemType type) => type is ContentItemType.Page or ContentItemType.Label;

    public static ContentCompletionRule DefaultRule(ContentItemType type) => type switch
    {
        ContentItemType.Material or ContentItemType.Page => ContentCompletionRule.Manual,
        ContentItemType.Assignment or ContentItemType.Exam => ContentCompletionRule.Submit,
        _ => ContentCompletionRule.None,
    };

    public static ClassContentItem CreateReference(
        Guid classGroupId,
        Guid sectionId,
        ContentItemType type,
        Guid referenceId,
        int sortOrder,
        ContentVisibility visibility = ContentVisibility.Visible,
        Guid? templateKey = null)
    {
        if (OwnsContent(type))
        {
            throw new DomainException("Pages and labels hold their own content and cannot reference another record.");
        }

        if (referenceId == Guid.Empty)
        {
            throw new DomainException("A content reference is required.");
        }

        return new ClassContentItem
        {
            ClassGroupId = classGroupId,
            SectionId = sectionId,
            Type = type,
            ReferenceId = referenceId,
            SortOrder = Math.Max(0, sortOrder),
            Visibility = visibility,
            CompletionRule = DefaultRule(type),
            TemplateKey = templateKey,
        };
    }

    public static ClassContentItem CreateOwned(
        Guid classGroupId,
        Guid sectionId,
        ContentItemType type,
        string? title,
        string? sanitizedBody,
        int sortOrder,
        ContentVisibility visibility = ContentVisibility.Visible,
        Guid? templateKey = null)
    {
        if (!OwnsContent(type))
        {
            throw new DomainException("Only pages and labels can hold their own content.");
        }

        var item = new ClassContentItem
        {
            ClassGroupId = classGroupId,
            SectionId = sectionId,
            Type = type,
            SortOrder = Math.Max(0, sortOrder),
            Visibility = visibility,
            CompletionRule = DefaultRule(type),
            TemplateKey = templateKey,
        };
        item.UpdateOwnedContent(title, sanitizedBody);
        return item;
    }

    public void UpdateOwnedContent(string? title, string? sanitizedBody)
    {
        if (!OwnsContent(Type))
        {
            throw new DomainException("Only pages and labels can hold their own content.");
        }

        var cleanTitle = string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        var cleanBody = string.IsNullOrWhiteSpace(sanitizedBody) ? null : sanitizedBody.Trim();
        if (cleanTitle is null && (Type == ContentItemType.Page || cleanBody is null))
        {
            throw new DomainException("A title is required.");
        }

        Title = cleanTitle;
        Body = cleanBody;
    }

    public void Configure(
        ContentVisibility visibility,
        DateTimeOffset? availableFrom,
        DateTimeOffset? availableUntil,
        ContentCompletionRule completionRule,
        decimal? completionMinScore,
        Guid? restrictedToStudyGroupId)
    {
        if (availableFrom.HasValue && availableUntil.HasValue && availableUntil <= availableFrom)
        {
            throw new DomainException("The closing time must be after the opening time.");
        }

        var scorable = Type is ContentItemType.Assignment or ContentItemType.Exam;
        if (completionRule is ContentCompletionRule.Submit or ContentCompletionRule.MinScore && !scorable)
        {
            throw new DomainException("Only assignments and exams can be completed by submitting or by score.");
        }

        if (completionRule == ContentCompletionRule.MinScore && completionMinScore is null or < 0m)
        {
            throw new DomainException("A minimum score of zero or more is required for this completion rule.");
        }

        Visibility = visibility;
        AvailableFrom = availableFrom?.ToUniversalTime();
        AvailableUntil = availableUntil?.ToUniversalTime();
        CompletionRule = completionRule;
        CompletionMinScore = completionRule == ContentCompletionRule.MinScore ? completionMinScore : null;
        RestrictedToStudyGroupId = restrictedToStudyGroupId;
    }

    public void SetVisibility(ContentVisibility visibility) => Visibility = visibility;

    public void MoveTo(Guid sectionId, int sortOrder, int indent)
    {
        SectionId = sectionId;
        SortOrder = Math.Max(0, sortOrder);
        Indent = Math.Clamp(indent, 0, MaxIndent);
    }

    public void RecordTemplate(Guid templateKey, string templateHash)
    {
        TemplateKey = templateKey;
        TemplateHash = templateHash;
    }

    public void MarkRemoval(bool archivedReference) => ArchivedReferenceOnRemoval = archivedReference;

    public void ShiftDates(TimeSpan offset)
    {
        AvailableFrom = AvailableFrom?.Add(offset);
        AvailableUntil = AvailableUntil?.Add(offset);
    }
}

/// <summary>
/// "Finish X first": exactly one of <see cref="RequiredItemId"/> or <see cref="RequiredSectionId"/> is set.
/// </summary>
public sealed class ContentItemPrerequisite : Entity, ITenantEntity
{
    private ContentItemPrerequisite()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid? RequiredItemId { get; private set; }

    public Guid? RequiredSectionId { get; private set; }

    public decimal? MinScore { get; private set; }

    public static ContentItemPrerequisite Create(
        Guid classGroupId,
        Guid itemId,
        Guid? requiredItemId,
        Guid? requiredSectionId,
        decimal? minScore)
    {
        if (requiredItemId.HasValue == requiredSectionId.HasValue)
        {
            throw new DomainException("A prerequisite must point to exactly one item or one section.");
        }

        if (minScore is < 0m)
        {
            throw new DomainException("The minimum score cannot be negative.");
        }

        return new ContentItemPrerequisite
        {
            ClassGroupId = classGroupId,
            ItemId = itemId,
            RequiredItemId = requiredItemId,
            RequiredSectionId = requiredSectionId,
            MinScore = requiredItemId.HasValue ? minScore : null,
        };
    }
}

/// <summary>Reusable course outline kept at <see cref="Course"/> level and applied to many classes.</summary>
public sealed class CourseContentTemplate : Entity, ITenantEntity, IAuditableEntity, IAuditLogged, ISoftDeletable
{
    private CourseContentTemplate()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid CourseId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public int Version { get; private set; } = 1;

    public string SnapshotJson { get; private set; } = "[]";

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static CourseContentTemplate Create(Guid courseId, string name, string snapshotJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new CourseContentTemplate { CourseId = courseId, Name = name.Trim(), SnapshotJson = snapshotJson };
    }

    public void Replace(string name, string snapshotJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
        SnapshotJson = snapshotJson;
        Version++;
    }
}

/// <summary>Personal pin/hide flags for the "Khóa học của tôi" page.</summary>
public sealed class StudentCoursePreference : Entity, ITenantEntity
{
    private StudentCoursePreference()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public bool IsPinned { get; private set; }

    public bool IsHidden { get; private set; }

    public DateTimeOffset? LastOpenedAt { get; private set; }

    public static StudentCoursePreference Create(Guid studentId, Guid classGroupId) =>
        new() { StudentId = studentId, ClassGroupId = classGroupId };

    public void Update(bool isPinned, bool isHidden)
    {
        IsPinned = isPinned;
        IsHidden = isHidden;
    }

    public void Touch(DateTimeOffset now) => LastOpenedAt = now;
}
