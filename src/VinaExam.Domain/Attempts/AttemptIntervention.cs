using VinaExam.Domain.Common;

namespace VinaExam.Domain.Attempts;

public enum AttemptInterventionAction
{
    ExtendTimeAttempt = 1,
    ExtendTimeExam = 2,
    ForceSubmit = 3,
    ReopenAttempt = 4,
    RecordIncident = 5,
    AdjustScore = 6,
}

/// <summary>
/// Immutable, idempotent audit record of a proctor intervention performed during or after an exam.
/// </summary>
public sealed class AttemptIntervention : Entity, ITenantEntity, IAuditLogged
{
    private AttemptIntervention()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public Guid? AttemptId { get; private set; }

    public Guid? TargetStudentId { get; private set; }

    public AttemptInterventionAction Action { get; private set; }

    public int? DeltaMinutes { get; private set; }

    public decimal? ScoreDelta { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid PerformedByUserId { get; private set; }

    public DateTimeOffset PerformedAt { get; private set; }

    public string? IdempotencyKey { get; private set; }

    public static AttemptIntervention Create(
        Guid examId,
        Guid? attemptId,
        Guid? targetStudentId,
        AttemptInterventionAction action,
        string reason,
        Guid performedByUserId,
        DateTimeOffset performedAt,
        int? deltaMinutes = null,
        decimal? scoreDelta = null,
        string? idempotencyKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new AttemptIntervention
        {
            ExamId = examId,
            AttemptId = attemptId,
            TargetStudentId = targetStudentId,
            Action = action,
            DeltaMinutes = deltaMinutes,
            ScoreDelta = scoreDelta,
            Reason = reason.Trim(),
            PerformedByUserId = performedByUserId,
            PerformedAt = performedAt,
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
        };
    }
}
