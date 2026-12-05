using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.Domain.Exams;

public sealed record ExamMatrixRuleInput(
    Guid TopicId,
    Difficulty Difficulty,
    int QuestionCount,
    decimal PointsPerQuestion);

public sealed class Exam : Entity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private readonly List<ExamMatrixRule> _matrixRules = [];

    private Exam()
    {
    }

    public Guid SubjectId { get; private set; }

    public Subject Subject { get; private set; } = null!;

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public int DurationMinutes { get; private set; }

    public DateTimeOffset? StartsAt { get; private set; }

    public DateTimeOffset? EndsAt { get; private set; }

    public decimal PassScore { get; private set; }

    public bool ShuffleQuestions { get; private set; } = true;

    public bool ShuffleOptions { get; private set; } = true;

    public bool IsPublished { get; private set; }

    public Guid CreatedByTeacherId { get; private set; }

    public IReadOnlyCollection<ExamMatrixRule> MatrixRules => _matrixRules.AsReadOnly();

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public int TotalQuestions => _matrixRules.Sum(r => r.QuestionCount);

    public decimal TotalPoints => _matrixRules.Sum(r => r.QuestionCount * r.PointsPerQuestion);

    public static Exam Create(
        Guid subjectId,
        string title,
        int durationMinutes,
        decimal passScore,
        Guid createdByTeacherId,
        IEnumerable<ExamMatrixRuleInput> matrixRules,
        string? description = null,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        bool shuffleQuestions = true,
        bool shuffleOptions = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(matrixRules);

        if (durationMinutes <= 0)
        {
            throw new DomainException("Exam duration must be greater than zero.");
        }

        if (passScore < 0)
        {
            throw new DomainException("Pass score cannot be negative.");
        }

        if (startsAt.HasValue && endsAt.HasValue && endsAt.Value <= startsAt.Value)
        {
            throw new DomainException("Exam end time must be after start time.");
        }

        var exam = new Exam
        {
            SubjectId = subjectId,
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            DurationMinutes = durationMinutes,
            StartsAt = startsAt,
            EndsAt = endsAt,
            PassScore = passScore,
            ShuffleQuestions = shuffleQuestions,
            ShuffleOptions = shuffleOptions,
            CreatedByTeacherId = createdByTeacherId,
            IsPublished = false,
        };

        exam.ReplaceMatrixRules(matrixRules);
        return exam;
    }

    public void ReplaceMatrixRules(IEnumerable<ExamMatrixRuleInput> matrixRules)
    {
        ArgumentNullException.ThrowIfNull(matrixRules);

        var rules = matrixRules.ToList();
        if (rules.Count == 0)
        {
            throw new DomainException("Exam matrix must contain at least one rule.");
        }

        var duplicates = rules
            .GroupBy(r => (r.TopicId, r.Difficulty))
            .Where(g => g.Count() > 1)
            .ToList();

        if (duplicates.Count > 0)
        {
            throw new DomainException("Exam matrix cannot contain duplicate (Topic, Difficulty) rules.");
        }

        _matrixRules.Clear();
        foreach (var rule in rules)
        {
            _matrixRules.Add(ExamMatrixRule.Create(Id, rule.TopicId, rule.Difficulty, rule.QuestionCount, rule.PointsPerQuestion));
        }

        if (PassScore > TotalPoints)
        {
            throw new DomainException($"Pass score ({PassScore}) cannot exceed total exam points ({TotalPoints}).");
        }
    }

    public void Publish()
    {
        if (_matrixRules.Count == 0)
        {
            throw new DomainException("Cannot publish an exam without matrix rules.");
        }

        IsPublished = true;
    }

    public void Unpublish() => IsPublished = false;
}
