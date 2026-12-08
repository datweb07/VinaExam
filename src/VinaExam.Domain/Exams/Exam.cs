using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.Domain.Exams;

public enum ResultVisibilityPolicy
{
    Immediate = 1,
    AfterExamCloses = 2,
    Hidden = 3,
}

public sealed record ExamMatrixRuleInput(
    Guid TopicId,
    Difficulty Difficulty,
    int QuestionCount,
    decimal PointsPerQuestion);

public sealed class Exam : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private readonly List<ExamMatrixRule> _matrixRules = [];

    private Exam()
    {
    }

    public Guid TenantId { get; private set; }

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

    /// <summary>Maximum number of attempts per student (0 = unlimited, default = 1).</summary>
    public int MaxAttempts { get; private set; } = 1;

    /// <summary>Optional negative marking ratio (0.00 to 1.00) deducted from question points on wrong answer.</summary>
    public decimal WrongAnswerPenaltyRatio { get; private set; }

    public ResultVisibilityPolicy ResultPolicy { get; private set; } = ResultVisibilityPolicy.Immediate;

    public bool ShowCorrectAnswers { get; private set; } = true;

    public string? AccessCode { get; private set; }

    public Guid? AssignedClassGroupId { get; private set; }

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
        bool shuffleOptions = true,
        int maxAttempts = 1,
        decimal wrongAnswerPenaltyRatio = 0m,
        ResultVisibilityPolicy resultPolicy = ResultVisibilityPolicy.Immediate,
        bool showCorrectAnswers = true,
        string? accessCode = null,
        Guid? assignedClassGroupId = null)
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

        if (maxAttempts < 0)
        {
            throw new DomainException("Max attempts cannot be negative.");
        }

        if (wrongAnswerPenaltyRatio < 0m || wrongAnswerPenaltyRatio > 1m)
        {
            throw new DomainException("Wrong answer penalty ratio must be between 0 and 1.");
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
            MaxAttempts = maxAttempts,
            WrongAnswerPenaltyRatio = wrongAnswerPenaltyRatio,
            ResultPolicy = resultPolicy,
            ShowCorrectAnswers = showCorrectAnswers,
            AccessCode = string.IsNullOrWhiteSpace(accessCode) ? null : accessCode.Trim(),
            AssignedClassGroupId = assignedClassGroupId,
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

    public bool IsWithinWindow(DateTimeOffset now) =>
        (!StartsAt.HasValue || now >= StartsAt.Value)
        && (!EndsAt.HasValue || now <= EndsAt.Value);

    /// <summary>
    /// Determines whether a student may view graded results at <paramref name="now"/> under
    /// <see cref="ResultPolicy"/> and <see cref="EndsAt"/>. Instructors and Admins always bypass this restriction.
    /// </summary>
    public bool AreResultsVisibleToStudent(DateTimeOffset now) => ResultPolicy switch
    {
        ResultVisibilityPolicy.Immediate => true,
        ResultVisibilityPolicy.AfterExamCloses => !EndsAt.HasValue || now >= EndsAt.Value,
        ResultVisibilityPolicy.Hidden => false,
        _ => false,
    };
}

/// <summary>
/// Per-student accommodation granting extra duration or extra attempts on an exam.
/// </summary>
public sealed class ExamAccommodation : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private ExamAccommodation()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public Guid StudentId { get; private set; }

    public int ExtraMinutes { get; private set; }

    public int ExtraAttempts { get; private set; }

    public string? Reason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ExamAccommodation Create(
        Guid examId,
        Guid studentId,
        int extraMinutes,
        int extraAttempts,
        string? reason = null)
    {
        if (extraMinutes < 0 || extraAttempts < 0)
        {
            throw new DomainException("Accommodation values cannot be negative.");
        }

        if (extraMinutes == 0 && extraAttempts == 0)
        {
            throw new DomainException("Accommodation must grant extra minutes or extra attempts.");
        }

        return new ExamAccommodation
        {
            ExamId = examId,
            StudentId = studentId,
            ExtraMinutes = extraMinutes,
            ExtraAttempts = extraAttempts,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
        };
    }

    public void Update(int extraMinutes, int extraAttempts, string? reason)
    {
        if (extraMinutes < 0 || extraAttempts < 0)
        {
            throw new DomainException("Accommodation values cannot be negative.");
        }

        ExtraMinutes = extraMinutes;
        ExtraAttempts = extraAttempts;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
