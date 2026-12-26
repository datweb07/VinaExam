using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.Domain.Attempts;

/// <summary>
/// Immutable snapshot of a question's order, points, and shuffled option IDs for a specific attempt.
/// </summary>
public sealed class AttemptQuestion : Entity, ITenantEntity
{
    private AttemptQuestion()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AttemptId { get; private set; }

    public Guid QuestionId { get; private set; }

    public Question Question { get; private set; } = null!;

    public int DisplayOrder { get; private set; }

    public decimal Points { get; private set; }

    /// <summary>Comma-separated ordered option GUIDs representing the shuffled order shown to the student.</summary>
    public string OptionOrderCsv { get; private set; } = string.Empty;

    /// <summary>Optional immutable <see cref="QuestionVersion"/> snapshot pinned when the attempt started.</summary>
    public Guid? QuestionVersionId { get; private set; }

    public int? SectionOrder { get; private set; }

    public static AttemptQuestion Create(
        Guid attemptId,
        Guid questionId,
        int displayOrder,
        decimal points,
        IReadOnlyList<Guid> orderedOptionIds,
        Guid? questionVersionId = null,
        int? sectionOrder = null)
    {
        ArgumentNullException.ThrowIfNull(orderedOptionIds);

        return new AttemptQuestion
        {
            AttemptId = attemptId,
            QuestionId = questionId,
            DisplayOrder = displayOrder,
            Points = points,
            OptionOrderCsv = string.Join(',', orderedOptionIds),
            QuestionVersionId = questionVersionId,
            SectionOrder = sectionOrder,
        };
    }

    public IReadOnlyList<Guid> GetOrderedOptionIds() =>
        string.IsNullOrWhiteSpace(OptionOrderCsv)
            ? []
            : OptionOrderCsv.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(Guid.Parse)
                .ToList();
}

/// <summary>Autosaved answer for one question in an attempt, plus graded outcome after submission.</summary>
public sealed class AttemptAnswer : Entity, ITenantEntity
{
    private AttemptAnswer()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AttemptId { get; private set; }

    public Guid QuestionId { get; private set; }

    /// <summary>Comma-separated sorted GUIDs of selected options.</summary>
    public string SelectedOptionIdsCsv { get; private set; } = string.Empty;

    /// <summary>Free-text or JSON answer for FillInTheBlank, Essay, Matching, or Ordering questions.</summary>
    public string? TextAnswer { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public decimal? EarnedPoints { get; private set; }

    public bool? IsCorrect { get; private set; }

    public bool RequiresManualGrading { get; private set; }

    public string? TeacherComment { get; private set; }

    public Guid? ManuallyGradedByTeacherId { get; private set; }

    public DateTimeOffset? ManuallyGradedAt { get; private set; }

    public static AttemptAnswer Create(
        Guid attemptId,
        Guid questionId,
        IEnumerable<Guid> selectedOptionIds,
        DateTimeOffset updatedAt,
        string? textAnswer = null)
    {
        var answer = new AttemptAnswer
        {
            AttemptId = attemptId,
            QuestionId = questionId,
        };
        answer.UpdateSelection(selectedOptionIds, updatedAt, textAnswer);
        return answer;
    }

    public void UpdateSelection(IEnumerable<Guid> selectedOptionIds, DateTimeOffset updatedAt, string? textAnswer = null)
    {
        ArgumentNullException.ThrowIfNull(selectedOptionIds);
        SelectedOptionIdsCsv = string.Join(',', selectedOptionIds.Distinct().OrderBy(id => id));
        TextAnswer = string.IsNullOrWhiteSpace(textAnswer) ? null : textAnswer.Trim();
        UpdatedAt = updatedAt;
    }

    public IReadOnlyList<Guid> GetSelectedOptionIds() =>
        string.IsNullOrWhiteSpace(SelectedOptionIdsCsv)
            ? []
            : SelectedOptionIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(Guid.Parse)
                .ToList();

    public void ApplyGrade(decimal earnedPoints, bool isCorrect, bool requiresManualGrading = false)
    {
        EarnedPoints = earnedPoints;
        IsCorrect = isCorrect;
        RequiresManualGrading = requiresManualGrading;
    }

    public void ApplyManualGrade(
        decimal earnedPoints,
        decimal maxPoints,
        string? comment,
        Guid teacherId,
        DateTimeOffset gradedAt)
    {
        if (earnedPoints < 0m || earnedPoints > maxPoints)
        {
            throw new DomainException($"Manual score ({earnedPoints}) must be between 0 and {maxPoints}.");
        }

        EarnedPoints = earnedPoints;
        IsCorrect = earnedPoints >= maxPoints && maxPoints > 0m;
        RequiresManualGrading = false;
        TeacherComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        ManuallyGradedByTeacherId = teacherId;
        ManuallyGradedAt = gradedAt;
    }
}

/// <summary>Server-timestamped anti-cheat signal reported by the client during an exam attempt.</summary>
public sealed class SuspiciousActivityLog : Entity, ITenantEntity
{
    private SuspiciousActivityLog()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AttemptId { get; private set; }

    public SuspiciousEventType EventType { get; private set; }

    public string? Details { get; private set; }

    public string? SnapshotDataUrl { get; private set; }

    public string? CaptureMode { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static SuspiciousActivityLog Create(
        Guid attemptId,
        SuspiciousEventType eventType,
        string? details,
        DateTimeOffset occurredAt,
        string? snapshotDataUrl = null,
        string? captureMode = null) =>
        new()
        {
            AttemptId = attemptId,
            EventType = eventType,
            Details = string.IsNullOrWhiteSpace(details) ? null : details.Trim(),
            SnapshotDataUrl = string.IsNullOrWhiteSpace(snapshotDataUrl) ? null : snapshotDataUrl.Trim(),
            CaptureMode = string.IsNullOrWhiteSpace(captureMode) ? null : captureMode.Trim(),
            OccurredAt = occurredAt,
        };

    public void AttachSnapshot(string snapshotDataUrl, string? captureMode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshotDataUrl);
        SnapshotDataUrl = snapshotDataUrl.Trim();
        CaptureMode = string.IsNullOrWhiteSpace(captureMode) ? "InTabSnapshot" : captureMode.Trim();
    }
}
