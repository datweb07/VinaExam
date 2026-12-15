using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

public enum AssignmentGradeReleasePolicy
{
    Immediate = 1,
    ManualBatch = 2,
    Scheduled = 3,
}

/// <summary>
/// Reusable scoring rubric (criteria x performance levels) attachable to assignments or essay grading.
/// </summary>
public sealed class GradingRubric : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private GradingRubric()
    {
    }

    public Guid TenantId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public Guid? SubjectId { get; private set; }

    public decimal MaxTotalPoints { get; private set; }

    /// <summary>Structured JSON array of criteria and point levels.</summary>
    public string CriteriaJson { get; private set; } = "[]";

    public Guid CreatedByTeacherId { get; private set; }

    public bool IsSharedWithTenant { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static GradingRubric Create(
        string title,
        decimal maxTotalPoints,
        string criteriaJson,
        Guid createdByTeacherId,
        Guid? subjectId = null,
        string? description = null,
        bool isSharedWithTenant = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(criteriaJson);
        if (maxTotalPoints <= 0m)
        {
            throw new DomainException("Rubric max total points must be greater than zero.");
        }

        return new GradingRubric
        {
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            SubjectId = subjectId,
            MaxTotalPoints = maxTotalPoints,
            CriteriaJson = criteriaJson.Trim(),
            CreatedByTeacherId = createdByTeacherId,
            IsSharedWithTenant = isSharedWithTenant,
        };
    }

    public void Update(
        string title,
        decimal maxTotalPoints,
        string criteriaJson,
        Guid? subjectId,
        string? description,
        bool isSharedWithTenant)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(criteriaJson);
        if (maxTotalPoints <= 0m)
        {
            throw new DomainException("Rubric max total points must be greater than zero.");
        }

        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SubjectId = subjectId;
        MaxTotalPoints = maxTotalPoints;
        CriteriaJson = criteriaJson.Trim();
        IsSharedWithTenant = isSharedWithTenant;
    }

    public GradingRubric CloneForTeacher(Guid teacherId, string? newTitle = null) =>
        Create(
            string.IsNullOrWhiteSpace(newTitle) ? $"{Title} (Copy)" : newTitle.Trim(),
            MaxTotalPoints,
            CriteriaJson,
            teacherId,
            SubjectId,
            Description,
            isSharedWithTenant: false);
}

/// <summary>
/// Reusable quick-insert teacher feedback snippet (personal or shared across tenant).
/// </summary>
public sealed class CommentBankEntry : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private CommentBankEntry()
    {
    }

    public Guid TenantId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Content { get; private set; } = string.Empty;

    public string Category { get; private set; } = "General";

    public string? TagsCsv { get; private set; }

    public Guid OwnerTeacherId { get; private set; }

    public bool IsSharedWithTenant { get; private set; }

    public int UsageCount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static CommentBankEntry Create(
        string title,
        string content,
        Guid ownerTeacherId,
        string? category = null,
        string? tagsCsv = null,
        bool isSharedWithTenant = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        return new CommentBankEntry
        {
            Title = title.Trim(),
            Content = content.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim(),
            TagsCsv = string.IsNullOrWhiteSpace(tagsCsv) ? null : tagsCsv.Trim(),
            OwnerTeacherId = ownerTeacherId,
            IsSharedWithTenant = isSharedWithTenant,
        };
    }

    public void Update(string title, string content, string? category, string? tagsCsv, bool isSharedWithTenant)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        Title = title.Trim();
        Content = content.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim();
        TagsCsv = string.IsNullOrWhiteSpace(tagsCsv) ? null : tagsCsv.Trim();
        IsSharedWithTenant = isSharedWithTenant;
    }

    public void IncrementUsage() => UsageCount++;
}

/// <summary>
/// Immutable per-grade change history record (old/new score, reason, actor, timestamp) for student and teacher audit lookup.
/// </summary>
public sealed class GradeChangeLog : Entity, ITenantEntity, IAuditableEntity
{
    private GradeChangeLog()
    {
    }

    public Guid TenantId { get; private set; }

    public string TargetType { get; private set; } = string.Empty;

    public Guid TargetId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid? ClassGroupId { get; private set; }

    public Guid? ExamId { get; private set; }

    public decimal? OldScore { get; private set; }

    public decimal NewScore { get; private set; }

    public decimal MaxScore { get; private set; }

    public string? Reason { get; private set; }

    public Guid ChangedByUserId { get; private set; }

    public bool WasPublishedAtChange { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static GradeChangeLog Record(
        string targetType,
        Guid targetId,
        Guid studentId,
        decimal? oldScore,
        decimal newScore,
        decimal maxScore,
        Guid changedByUserId,
        DateTimeOffset changedAt,
        bool wasPublishedAtChange,
        string? reason = null,
        Guid? classGroupId = null,
        Guid? examId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetType);

        return new GradeChangeLog
        {
            TargetType = targetType.Trim(),
            TargetId = targetId,
            StudentId = studentId,
            ClassGroupId = classGroupId,
            ExamId = examId,
            OldScore = oldScore,
            NewScore = newScore,
            MaxScore = maxScore,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            ChangedByUserId = changedByUserId,
            WasPublishedAtChange = wasPublishedAtChange,
            ChangedAt = changedAt,
        };
    }
}
