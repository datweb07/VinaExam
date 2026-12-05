using VinaExam.Domain.Common;

namespace VinaExam.Domain.Questions;

public sealed record QuestionOptionInput(string Content, bool IsCorrect);

public sealed class Question : Entity, IAuditableEntity, ISoftDeletable
{
    private readonly List<QuestionOption> _options = [];

    private Question()
    {
    }

    public Guid SubjectId { get; private set; }

    public Subject Subject { get; private set; } = null!;

    public Guid TopicId { get; private set; }

    public Topic Topic { get; private set; } = null!;

    public Difficulty Difficulty { get; private set; }

    public QuestionType Type { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public string? ImageUrl { get; private set; }

    public string? Explanation { get; private set; }

    public Guid CreatedByTeacherId { get; private set; }

    public IReadOnlyCollection<QuestionOption> Options => _options.AsReadOnly();

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Question Create(
        Guid subjectId,
        Guid topicId,
        Difficulty difficulty,
        QuestionType type,
        string content,
        Guid createdByTeacherId,
        IEnumerable<QuestionOptionInput> options,
        string? imageUrl = null,
        string? explanation = null)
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
        string? explanation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        ArgumentNullException.ThrowIfNull(options);

        TopicId = topicId;
        Difficulty = difficulty;
        Type = type;
        Content = content.Trim();
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();
        Explanation = string.IsNullOrWhiteSpace(explanation) ? null : explanation.Trim();
        ReplaceOptions(type, options);
    }

    public void SetImageUrl(string? imageUrl) =>
        ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim();

    private void ReplaceOptions(QuestionType type, IEnumerable<QuestionOptionInput> options)
    {
        var list = options.ToList();
        if (list.Count < 2)
        {
            throw new DomainException("A question must have at least 2 options.");
        }

        if (list.Any(o => string.IsNullOrWhiteSpace(o.Content)))
        {
            throw new DomainException("Option content cannot be empty.");
        }

        var correctCount = list.Count(o => o.IsCorrect);
        if (type == QuestionType.SingleChoice && correctCount != 1)
        {
            throw new DomainException("A single-choice question must have exactly 1 correct option.");
        }

        if (type == QuestionType.MultipleChoice && correctCount < 1)
        {
            throw new DomainException("A multiple-choice question must have at least 1 correct option.");
        }

        _options.Clear();
        for (var i = 0; i < list.Count; i++)
        {
            _options.Add(QuestionOption.Create(Id, list[i].Content, list[i].IsCorrect, i + 1));
        }
    }
}
