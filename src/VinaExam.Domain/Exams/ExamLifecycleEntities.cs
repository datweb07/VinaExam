using VinaExam.Domain.Common;

namespace VinaExam.Domain.Exams;

/// <summary>How a student's official exam score is computed across multiple attempts.</summary>
public enum AttemptScoringMethod
{
    Highest = 1,
    Latest = 2,
    Average = 3,
}

/// <summary>Automated pre-exam reminder milestones.</summary>
public enum ExamReminderKind
{
    Hours24 = 1,
    Hour1 = 2,
}

/// <summary>Action taken by an instructor when regrading a question across submitted attempts.</summary>
public enum RegradeAction
{
    ChangeCorrectOptions = 1,
    AcceptMultipleOptions = 2,
    VoidQuestionAwardAll = 3,
}

/// <summary>
/// Assigns an <see cref="Exam"/> to a specific <c>ClassGroup</c> or individual <c>Student</c>.
/// Exactly one of <see cref="ClassGroupId"/> or <see cref="StudentId"/> is set.
/// </summary>
public sealed class ExamAssignment : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private ExamAssignment()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public Exam Exam { get; private set; } = null!;

    public Guid? ClassGroupId { get; private set; }

    public Guid? StudentId { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    public Guid AssignedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ExamAssignment ForClass(Guid examId, Guid classGroupId, Guid assignedByUserId, DateTimeOffset assignedAt)
    {
        if (classGroupId == Guid.Empty)
        {
            throw new DomainException("Class group ID is required.");
        }

        return new ExamAssignment
        {
            ExamId = examId,
            ClassGroupId = classGroupId,
            AssignedByUserId = assignedByUserId,
            AssignedAt = assignedAt,
        };
    }

    public static ExamAssignment ForStudent(Guid examId, Guid studentId, Guid assignedByUserId, DateTimeOffset assignedAt)
    {
        if (studentId == Guid.Empty)
        {
            throw new DomainException("Student ID is required.");
        }

        return new ExamAssignment
        {
            ExamId = examId,
            StudentId = studentId,
            AssignedByUserId = assignedByUserId,
            AssignedAt = assignedAt,
        };
    }
}

/// <summary>
/// Idempotency ledger ensuring each (Tenant, Exam, Student, ReminderKind) reminder is sent at most once.
/// </summary>
public sealed class ExamReminderDispatch : Entity, ITenantEntity
{
    private ExamReminderDispatch()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public Guid StudentId { get; private set; }

    public ExamReminderKind ReminderKind { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public static ExamReminderDispatch Create(
        Guid examId,
        Guid studentId,
        ExamReminderKind kind,
        DateTimeOffset sentAt) =>
        new()
        {
            ExamId = examId,
            StudentId = studentId,
            ReminderKind = kind,
            SentAt = sentAt,
        };
}

/// <summary>
/// Immutable audit record of a batch regrade operation executed on an exam for a specific question.
/// </summary>
public sealed class RegradeRun : Entity, ITenantEntity, IAuditLogged
{
    private RegradeRun()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public Guid QuestionId { get; private set; }

    public RegradeAction Action { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public string? NewCorrectOptionIdsCsv { get; private set; }

    public Guid TriggeredByUserId { get; private set; }

    public DateTimeOffset TriggeredAt { get; private set; }

    public int AffectedAttemptCount { get; private set; }

    public int ScoreChangedCount { get; private set; }

    public string SummaryJson { get; private set; } = "[]";

    public string? IdempotencyKey { get; private set; }

    public static RegradeRun Create(
        Guid examId,
        Guid questionId,
        RegradeAction action,
        string reason,
        IEnumerable<Guid>? newCorrectOptionIds,
        Guid triggeredByUserId,
        DateTimeOffset triggeredAt,
        int affectedAttemptCount,
        int scoreChangedCount,
        string summaryJson,
        string? idempotencyKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        var optCsv = newCorrectOptionIds is null
            ? null
            : string.Join(',', newCorrectOptionIds.Distinct().OrderBy(id => id));

        return new RegradeRun
        {
            ExamId = examId,
            QuestionId = questionId,
            Action = action,
            Reason = reason.Trim(),
            NewCorrectOptionIdsCsv = string.IsNullOrWhiteSpace(optCsv) ? null : optCsv,
            TriggeredByUserId = triggeredByUserId,
            TriggeredAt = triggeredAt,
            AffectedAttemptCount = affectedAttemptCount,
            ScoreChangedCount = scoreChangedCount,
            SummaryJson = string.IsNullOrWhiteSpace(summaryJson) ? "[]" : summaryJson,
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
        };
    }
}

/// <summary>Pure domain service computing a student's official score across multiple finished attempts.</summary>
public static class ExamScoringCalculator
{
    public static decimal? CalculateFinalScore(
        IReadOnlyList<decimal> chronologicalScores,
        AttemptScoringMethod method)
    {
        ArgumentNullException.ThrowIfNull(chronologicalScores);
        if (chronologicalScores.Count == 0)
        {
            return null;
        }

        return method switch
        {
            AttemptScoringMethod.Highest => chronologicalScores.Max(),
            AttemptScoringMethod.Latest => chronologicalScores[^1],
            AttemptScoringMethod.Average => Math.Round(chronologicalScores.Average(), 2, MidpointRounding.AwayFromZero),
            _ => chronologicalScores.Max(),
        };
    }
}
