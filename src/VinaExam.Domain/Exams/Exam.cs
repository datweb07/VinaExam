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
    decimal PointsPerQuestion,
    int? SectionOrder = null);

public sealed class Exam : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private readonly List<ExamMatrixRule> _matrixRules = [];
    private readonly List<ExamSection> _sections = [];
    private readonly List<ExamFixedQuestion> _fixedQuestions = [];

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

    public bool IsArchived { get; private set; }

    public bool IsTemplate { get; private set; }

    /// <summary>When enabled, students grant 1-time screen-share permission in the lobby so anomalies capture full-screen frames.</summary>
    public bool RequireScreenProctoring { get; private set; }

    public void SetRequireScreenProctoring(bool require) => RequireScreenProctoring = require;

    /// <summary>Optional maximum minutes after <see cref="StartsAt"/> during which a student may begin the exam.</summary>
    public int? LateEntryMinutes { get; private set; }

    /// <summary>Optional cooldown minutes required between consecutive completed attempts.</summary>
    public int CooldownMinutes { get; private set; }

    /// <summary>How a student's official exam score is computed across multiple attempts.</summary>
    public AttemptScoringMethod ScoringMethod { get; private set; } = AttemptScoringMethod.Highest;

    /// <summary>When the instructor explicitly published results for this exam (overrides Hidden policy).</summary>
    public DateTimeOffset? ResultsPublishedAt { get; private set; }

    public Guid? ResultsPublishedByUserId { get; private set; }

    public Guid CreatedByTeacherId { get; private set; }

    public IReadOnlyCollection<ExamMatrixRule> MatrixRules => _matrixRules.AsReadOnly();

    public IReadOnlyCollection<ExamSection> Sections => _sections.AsReadOnly();

    public IReadOnlyCollection<ExamFixedQuestion> FixedQuestions => _fixedQuestions.AsReadOnly();

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public int TotalQuestions => _matrixRules.Sum(r => r.QuestionCount) + _fixedQuestions.Count;

    public decimal TotalPoints => _matrixRules.Sum(r => r.QuestionCount * r.PointsPerQuestion) + _fixedQuestions.Sum(q => q.Points);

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
        Guid? assignedClassGroupId = null,
        int? lateEntryMinutes = null,
        int cooldownMinutes = 0,
        AttemptScoringMethod scoringMethod = AttemptScoringMethod.Highest,
        bool isTemplate = false,
        bool allowEmptyMatrix = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(matrixRules);

        ValidateScheduleAndPolicies(durationMinutes, passScore, startsAt, endsAt, maxAttempts, wrongAnswerPenaltyRatio, lateEntryMinutes, cooldownMinutes);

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
            LateEntryMinutes = lateEntryMinutes,
            CooldownMinutes = cooldownMinutes,
            ScoringMethod = scoringMethod,
            IsTemplate = isTemplate,
            CreatedByTeacherId = createdByTeacherId,
            IsPublished = false,
            IsArchived = false,
        };

        var rules = matrixRules.ToList();
        if (rules.Count > 0 || !allowEmptyMatrix)
        {
            exam.ReplaceMatrixRules(rules);
        }

        return exam;
    }

    private static void ValidateScheduleAndPolicies(
        int durationMinutes,
        decimal passScore,
        DateTimeOffset? startsAt,
        DateTimeOffset? endsAt,
        int maxAttempts,
        decimal wrongAnswerPenaltyRatio,
        int? lateEntryMinutes,
        int cooldownMinutes)
    {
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

        if (lateEntryMinutes.HasValue && lateEntryMinutes.Value <= 0)
        {
            throw new DomainException("Late entry minutes must be greater than zero when specified.");
        }

        if (cooldownMinutes < 0)
        {
            throw new DomainException("Retake cooldown minutes cannot be negative.");
        }
    }

    /// <summary>Full update allowed only when the exam has zero attempts.</summary>
    public void UpdateFull(
        string title,
        string? description,
        int durationMinutes,
        DateTimeOffset? startsAt,
        DateTimeOffset? endsAt,
        decimal passScore,
        bool shuffleQuestions,
        bool shuffleOptions,
        IEnumerable<ExamMatrixRuleInput> matrixRules,
        int maxAttempts,
        decimal wrongAnswerPenaltyRatio,
        ResultVisibilityPolicy resultPolicy,
        bool showCorrectAnswers,
        string? accessCode,
        Guid? assignedClassGroupId,
        int? lateEntryMinutes,
        int cooldownMinutes,
        AttemptScoringMethod scoringMethod,
        bool isTemplate,
        IReadOnlyList<ExamSectionInput>? sections = null,
        IReadOnlyList<ExamFixedQuestionInput>? fixedQuestions = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ValidateScheduleAndPolicies(durationMinutes, passScore, startsAt, endsAt, maxAttempts, wrongAnswerPenaltyRatio, lateEntryMinutes, cooldownMinutes);

        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        DurationMinutes = durationMinutes;
        StartsAt = startsAt;
        EndsAt = endsAt;
        PassScore = passScore;
        ShuffleQuestions = shuffleQuestions;
        ShuffleOptions = shuffleOptions;
        MaxAttempts = maxAttempts;
        WrongAnswerPenaltyRatio = wrongAnswerPenaltyRatio;
        ResultPolicy = resultPolicy;
        ShowCorrectAnswers = showCorrectAnswers;
        AccessCode = string.IsNullOrWhiteSpace(accessCode) ? null : accessCode.Trim();
        AssignedClassGroupId = assignedClassGroupId;
        LateEntryMinutes = lateEntryMinutes;
        CooldownMinutes = cooldownMinutes;
        ScoringMethod = scoringMethod;
        IsTemplate = isTemplate;

        // Callers that do not know about parts and picked questions leave them as they are.
        if (sections is null && fixedQuestions is null)
        {
            ReplaceMatrixRules(matrixRules);
            return;
        }

        SetStructure(
            sections ?? _sections.OrderBy(s => s.DisplayOrder).Select(s => new ExamSectionInput(s.Title, s.Instructions)).ToList(),
            fixedQuestions ?? _fixedQuestions.OrderBy(q => q.DisplayOrder).Select(q => new ExamFixedQuestionInput(q.QuestionId, q.Points, q.SectionOrder)).ToList(),
            matrixRules.ToList());
    }

    /// <summary>Safe update allowed after attempts exist - never alters matrix, duration, or pass score.</summary>
    public void UpdateSafeFields(
        string title,
        string? description,
        DateTimeOffset? endsAt,
        int maxAttempts,
        ResultVisibilityPolicy resultPolicy,
        bool showCorrectAnswers,
        string? accessCode,
        int? lateEntryMinutes,
        int cooldownMinutes,
        AttemptScoringMethod scoringMethod,
        bool isTemplate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ValidateScheduleAndPolicies(DurationMinutes, PassScore, StartsAt, endsAt, maxAttempts, WrongAnswerPenaltyRatio, lateEntryMinutes, cooldownMinutes);

        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        EndsAt = endsAt;
        MaxAttempts = maxAttempts;
        ResultPolicy = resultPolicy;
        ShowCorrectAnswers = showCorrectAnswers;
        AccessCode = string.IsNullOrWhiteSpace(accessCode) ? null : accessCode.Trim();
        LateEntryMinutes = lateEntryMinutes;
        CooldownMinutes = cooldownMinutes;
        ScoringMethod = scoringMethod;
        IsTemplate = isTemplate;
    }

    public void Archive() => IsArchived = true;

    public void Unarchive() => IsArchived = false;

    public Exam Duplicate(Guid newOwnerTeacherId, string? newTitle = null, bool asTemplate = false)
    {
        var copyTitle = string.IsNullOrWhiteSpace(newTitle) ? $"{Title} (Copy)" : newTitle.Trim();
        var copiedRules = _matrixRules
            .Select(r => new ExamMatrixRuleInput(r.TopicId, r.Difficulty, r.QuestionCount, r.PointsPerQuestion, r.SectionOrder))
            .ToList();

        var copy = Create(
            SubjectId,
            copyTitle,
            DurationMinutes,
            0m,
            newOwnerTeacherId,
            copiedRules,
            Description,
            StartsAt,
            EndsAt,
            ShuffleQuestions,
            ShuffleOptions,
            MaxAttempts,
            WrongAnswerPenaltyRatio,
            ResultPolicy,
            ShowCorrectAnswers,
            AccessCode,
            AssignedClassGroupId,
            LateEntryMinutes,
            CooldownMinutes,
            ScoringMethod,
            asTemplate,
            allowEmptyMatrix: true);
        copy.CopyStructure(this, PassScore);
        return copy;
    }

    /// <summary>Takes over the parts, hand-picked questions and matrix of another exam, then the pass score they allow.</summary>
    public void CopyStructure(Exam source, decimal passScore)
    {
        ArgumentNullException.ThrowIfNull(source);
        PassScore = 0m;
        SetStructure(
            source.Sections.OrderBy(s => s.DisplayOrder).Select(s => new ExamSectionInput(s.Title, s.Instructions)).ToList(),
            source.FixedQuestions.OrderBy(q => q.DisplayOrder).Select(q => new ExamFixedQuestionInput(q.QuestionId, q.Points, q.SectionOrder)).ToList(),
            source.MatrixRules.Select(r => new ExamMatrixRuleInput(r.TopicId, r.Difficulty, r.QuestionCount, r.PointsPerQuestion, r.SectionOrder)).ToList());
        PassScore = passScore;
    }

    public bool IsLateEntryClosed(DateTimeOffset now) =>
        StartsAt.HasValue
        && LateEntryMinutes.HasValue
        && now > StartsAt.Value.AddMinutes(LateEntryMinutes.Value);

    /// <summary>
    /// Computes the server-enforced expiration timestamp: <c>min(startedAt + durationMinutes, EndsAt)</c>.
    /// </summary>
    public DateTimeOffset CalculateEffectiveExpiresAt(DateTimeOffset startedAt, int durationMinutes)
    {
        if (durationMinutes <= 0)
        {
            throw new DomainException("Duration must be greater than zero.");
        }

        var nominalExpiresAt = startedAt.AddMinutes(durationMinutes);
        if (!EndsAt.HasValue)
        {
            return nominalExpiresAt;
        }

        return EndsAt.Value < nominalExpiresAt ? EndsAt.Value : nominalExpiresAt;
    }

    public void ReplaceMatrixRules(IEnumerable<ExamMatrixRuleInput> matrixRules)
    {
        ArgumentNullException.ThrowIfNull(matrixRules);

        var rules = matrixRules.ToList();
        if (rules.Count == 0 && _fixedQuestions.Count == 0)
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

        // A caller that does not know about parts must not move a rule out of its part.
        var sectionByRule = _matrixRules.ToDictionary(r => (r.TopicId, r.Difficulty), r => r.SectionOrder);
        _matrixRules.Clear();
        foreach (var rule in rules)
        {
            _matrixRules.Add(ExamMatrixRule.Create(Id, rule.TopicId, rule.Difficulty, rule.QuestionCount, rule.PointsPerQuestion,
                rule.SectionOrder ?? sectionByRule.GetValueOrDefault((rule.TopicId, rule.Difficulty)) ?? (_sections.Count > 0 ? 0 : null)));
        }

        if (PassScore > TotalPoints)
        {
            throw new DomainException($"Pass score ({PassScore}) cannot exceed total exam points ({TotalPoints}).");
        }
    }

    /// <summary>
    /// Sets the parts, the hand-picked questions and the matrix together. With parts, everything belongs to one of them.
    /// </summary>
    public void SetStructure(
        IReadOnlyList<ExamSectionInput> sections,
        IReadOnlyList<ExamFixedQuestionInput> fixedQuestions,
        IReadOnlyList<ExamMatrixRuleInput> matrixRules)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(fixedQuestions);
        ArgumentNullException.ThrowIfNull(matrixRules);
        var orders = fixedQuestions.Select(q => q.SectionOrder).Concat(matrixRules.Select(r => r.SectionOrder)).ToList();
        if (sections.Count == 0 ? orders.Any(o => o.HasValue) : orders.Any(o => o is null || o < 0 || o >= sections.Count))
        {
            throw new DomainException("Every question and matrix rule must belong to a part of this exam.");
        }

        if (sections.Where((_, index) => !orders.Contains(index)).Any())
        {
            throw new DomainException("Every part needs at least one question or matrix rule.");
        }

        if (fixedQuestions.Select(q => q.QuestionId).Distinct().Count() != fixedQuestions.Count)
        {
            throw new DomainException("A question can be picked only once in an exam.");
        }

        _sections.Clear();
        _sections.AddRange(sections.Select((s, index) => ExamSection.Create(Id, index, s.Title, s.Instructions)));
        _fixedQuestions.Clear();
        _fixedQuestions.AddRange(fixedQuestions.Select((q, index) => ExamFixedQuestion.Create(Id, q.QuestionId, q.Points, index, q.SectionOrder)));
        _matrixRules.Clear();
        ReplaceMatrixRules(matrixRules);
    }

    public void Publish()
    {
        if (_matrixRules.Count == 0 && _fixedQuestions.Count == 0)
        {
            throw new DomainException("Cannot publish an exam without matrix rules.");
        }

        IsPublished = true;
    }

    public void Unpublish() => IsPublished = false;

    public bool IsWithinWindow(DateTimeOffset now) =>
        (!StartsAt.HasValue || now >= StartsAt.Value)
        && (!EndsAt.HasValue || now <= EndsAt.Value);

    public bool PublishResults(Guid actorUserId, DateTimeOffset now)
    {
        if (ResultsPublishedAt.HasValue)
        {
            return false;
        }

        ResultsPublishedAt = now;
        ResultsPublishedByUserId = actorUserId;
        return true;
    }

    /// <summary>
    /// Determines whether a student may view graded results at <paramref name="now"/> under
    /// <see cref="ResultPolicy"/>, <see cref="EndsAt"/>, and explicit <see cref="ResultsPublishedAt"/>.
    /// Instructors and Admins always bypass this restriction.
    /// </summary>
    public bool AreResultsVisibleToStudent(DateTimeOffset now) =>
        ResultsPublishedAt.HasValue
        || ResultPolicy switch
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
