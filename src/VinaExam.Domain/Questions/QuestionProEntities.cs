using System.Text.Json;
using VinaExam.Domain.Common;

namespace VinaExam.Domain.Questions;

public sealed record QuestionOptionSnapshot(
    Guid OptionId,
    string Content,
    bool IsCorrect,
    int DisplayOrder);

/// <summary>
/// Immutable snapshot of a <see cref="Question"/> at a specific <see cref="VersionNumber"/>.
/// Historical <c>AttemptQuestion</c> rows reference this snapshot so editing a question never corrupts old exam results.
/// </summary>
public sealed class QuestionVersion : Entity, ITenantEntity
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private QuestionVersion()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid QuestionId { get; private set; }

    public int VersionNumber { get; private set; }

    public Difficulty Difficulty { get; private set; }

    public QuestionType Type { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public string? ImageUrl { get; private set; }

    public string? Explanation { get; private set; }

    public string? MetadataJson { get; private set; }

    public string OptionsSnapshotJson { get; private set; } = "[]";

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedByUserId { get; private set; }

    public static QuestionVersion CreateFromQuestion(
        Question question,
        int versionNumber,
        Guid? actorUserId,
        DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (versionNumber < 1)
        {
            throw new DomainException("Version number must be at least 1.");
        }

        var optionSnapshots = question.Options
            .OrderBy(o => o.DisplayOrder)
            .Select(o => new QuestionOptionSnapshot(o.Id, o.Content, o.IsCorrect, o.DisplayOrder))
            .ToList();

        return new QuestionVersion
        {
            QuestionId = question.Id,
            VersionNumber = versionNumber,
            Difficulty = question.Difficulty,
            Type = question.Type,
            Content = question.Content,
            ImageUrl = question.ImageUrl,
            Explanation = question.Explanation,
            MetadataJson = question.MetadataJson,
            OptionsSnapshotJson = JsonSerializer.Serialize(optionSnapshots, JsonOptions),
            CreatedAt = createdAt,
            CreatedByUserId = actorUserId,
        };
    }

    public IReadOnlyList<QuestionOptionSnapshot> GetOptions()
    {
        if (string.IsNullOrWhiteSpace(OptionsSnapshotJson))
        {
            return [];
        }

        return JsonSerializer.Deserialize<List<QuestionOptionSnapshot>>(OptionsSnapshotJson, JsonOptions) ?? [];
    }
}

/// <summary>
/// Shared reading passage or listening stimulus grouping multiple child <see cref="Question"/>s
/// that remain contiguous when shuffled during exam generation.
/// </summary>
public sealed class QuestionPassage : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private QuestionPassage()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid SubjectId { get; private set; }

    public Guid TopicId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Content { get; private set; } = string.Empty;

    public string? AudioUrl { get; private set; }

    public string? ImageUrl { get; private set; }

    public Guid CreatedByTeacherId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static QuestionPassage Create(
        Guid subjectId,
        Guid topicId,
        string title,
        string content,
        Guid createdByTeacherId,
        string? audioUrl = null,
        string? imageUrl = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        return new QuestionPassage
        {
            SubjectId = subjectId,
            TopicId = topicId,
            Title = title.Trim(),
            Content = content.Trim(),
            AudioUrl = string.IsNullOrWhiteSpace(audioUrl) ? null : audioUrl.Trim(),
            ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim(),
            CreatedByTeacherId = createdByTeacherId,
        };
    }

    public void Update(Guid topicId, string title, string content, string? audioUrl, string? imageUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        TopicId = topicId;
        Title = title.Trim();
        Content = content.Trim();
        AudioUrl = string.IsNullOrWhiteSpace(audioUrl) ? null : audioUrl.Trim();
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();
    }
}

/// <summary>
/// Student-submitted report flagging an ambiguous or incorrect question after viewing attempt results.
/// </summary>
public sealed class QuestionIssueReport : Entity, ITenantEntity, IAuditableEntity
{
    private QuestionIssueReport()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid QuestionId { get; private set; }

    public Guid ExamId { get; private set; }

    public Guid AttemptId { get; private set; }

    public Guid ReportedByStudentId { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public QuestionIssueStatus Status { get; private set; } = QuestionIssueStatus.Open;

    public string? ResolutionNotes { get; private set; }

    public Guid? ResolvedByUserId { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static QuestionIssueReport Create(
        Guid questionId,
        Guid examId,
        Guid attemptId,
        Guid reportedByStudentId,
        string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new QuestionIssueReport
        {
            QuestionId = questionId,
            ExamId = examId,
            AttemptId = attemptId,
            ReportedByStudentId = reportedByStudentId,
            Reason = reason.Trim(),
            Status = QuestionIssueStatus.Open,
        };
    }

    public void UpdateStatus(QuestionIssueStatus status, string? resolutionNotes, Guid actorUserId, DateTimeOffset now)
    {
        Status = status;
        ResolutionNotes = string.IsNullOrWhiteSpace(resolutionNotes) ? null : resolutionNotes.Trim();
        if (status is QuestionIssueStatus.Resolved or QuestionIssueStatus.Dismissed or QuestionIssueStatus.Reviewed)
        {
            ResolvedByUserId = actorUserId;
            ResolvedAt = now;
        }
    }
}
