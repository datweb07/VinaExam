using VinaExam.Domain.Common;

namespace VinaExam.Domain.Questions;

public sealed record QuestionOptionInput(string Content, bool IsCorrect);

public sealed class Question : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private readonly List<QuestionOption> _options = [];

    private Question()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid SubjectId { get; private set; }

    public Subject Subject { get; private set; } = null!;

    public Guid TopicId { get; private set; }

    public Topic Topic { get; private set; } = null!;

    public Difficulty Difficulty { get; private set; }

    public QuestionType Type { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public string? ImageUrl { get; private set; }

    public string? Explanation { get; private set; }

    /// <summary>Normalized comma-separated tags (e.g. "algebra,midterm").</summary>
    public string? TagsCsv { get; private set; }

    /// <summary>Optional JSON metadata for FillInTheBlank, Matching, Ordering, or Essay settings.</summary>
    public string? MetadataJson { get; private set; }

    public int UsageCount { get; private set; }

    public Guid CreatedByTeacherId { get; private set; }

    public IReadOnlyCollection<QuestionOption> Options => _options.AsReadOnly();

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public IReadOnlyList<string> GetTags() =>
        string.IsNullOrWhiteSpace(TagsCsv)
            ? []
            : TagsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

    public static string? NormalizeTags(IEnumerable<string>? tags)
    {
        if (tags is null)
        {
            return null;
        }

        var cleaned = tags
            .Select(t => t.Trim().ToLowerInvariant())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return cleaned.Count == 0 ? null : string.Join(',', cleaned);
    }

    public static Question Create(
        Guid subjectId,
        Guid topicId,
        Difficulty difficulty,
        QuestionType type,
        string content,
        Guid createdByTeacherId,
        IEnumerable<QuestionOptionInput> options,
        string? imageUrl = null,
        string? explanation = null,
        IEnumerable<string>? tags = null,
        string? metadataJson = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentNullException.ThrowIfNull(options);

        var question = new Question
        {
            SubjectId = subjectId,
            TopicId = topicId,
            Difficulty = difficulty,
            Type = type,
            Content = content.Trim(),
            ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim(),
            Explanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim(),
            TagsCsv = NormalizeTags(tags),
            MetadataJson = string.IsNullOrWhiteSpace(metadataJson) ? null : metadataJson.Trim(),
            CreatedByTeacherId = createdByTeacherId,
        };

        question.ReplaceOptions(type, options);
        return question;
    }

    public void Update(
        Guid topicId,
        Difficulty difficulty,
        QuestionType type,
        string content,
        IEnumerable<QuestionOptionInput> options,
        string? imageUrl,
        string? explanation,
        IEnumerable<string>? tags = null,
        string? metadataJson = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentNullException.ThrowIfNull(options);

        TopicId = topicId;
        Difficulty = difficulty;
        Type = type;
        Content = content.Trim();
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();
        Explanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim();
        TagsCsv = NormalizeTags(tags);
        MetadataJson = string.IsNullOrWhiteSpace(metadataJson) ? null : metadataJson.Trim();
        ReplaceOptions(type, options);
    }

    public void SetImageUrl(string? imageUrl) =>
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();

    public void IncrementUsage() => UsageCount++;

    private void ReplaceOptions(QuestionType type, IEnumerable<QuestionOptionInput> options)
    {
        var list = options.ToList();

        switch (type)
        {
            case QuestionType.SingleChoice:
            case QuestionType.TrueFalse:
                if (list.Count < 2)
                {
                    throw new DomainException("A question must have at least 2 options.");
                }

                if (list.Any(o => string.IsNullOrWhiteSpace(o.Content)))
                {
                    throw new DomainException("Option content cannot be empty.");
                }

                if (list.Count(o => o.IsCorrect) != 1)
                {
                    throw new DomainException("A single-choice or true/false question must have exactly 1 correct option.");
                }

                break;

            case QuestionType.MultipleChoice:
                if (list.Count < 2)
                {
                    throw new DomainException("A question must have at least 2 options.");
                }

                if (list.Any(o => string.IsNullOrWhiteSpace(o.Content)))
                {
                    throw new DomainException("Option content cannot be empty.");
                }

                if (!list.Any(o => o.IsCorrect))
                {
                    throw new DomainException("A multiple-choice question must have at least 1 correct option.");
                }

                break;

            case QuestionType.FillInTheBlank:
                if (list.Count < 1 || list.Any(o => string.IsNullOrWhiteSpace(o.Content)))
                {
                    throw new DomainException("A fill-in-the-blank question must specify at least 1 accepted answer.");
                }

                break;

            case QuestionType.Matching:
            case QuestionType.Ordering:
                if (list.Count < 2 || list.Any(o => string.IsNullOrWhiteSpace(o.Content)))
                {
                    throw new DomainException($"A {type} question must have at least 2 items.");
                }

                break;

            case QuestionType.Essay:
                // Essay questions are manually graded and do not require options.
                break;
        }

        _options.Clear();
        for (var i = 0; i < list.Count; i++)
        {
            _options.Add(QuestionOption.Create(Id, list[i].Content, list[i].IsCorrect, i + 1));
        }
    }
}
