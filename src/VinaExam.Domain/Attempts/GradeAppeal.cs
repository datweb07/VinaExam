using VinaExam.Domain.Common;

namespace VinaExam.Domain.Attempts;

/// <summary>
/// Student grade appeal for an attempt (or a specific question within an attempt).
/// Audited automatically via <see cref="IAuditLogged"/>.
/// </summary>
public sealed class GradeAppeal : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private GradeAppeal()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AttemptId { get; private set; }

    public Guid? QuestionId { get; private set; }

    public Guid StudentId { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public AppealStatus Status { get; private set; } = AppealStatus.Pending;

    public decimal OriginalScore { get; private set; }

    public decimal? AdjustedScore { get; private set; }

    public string? TeacherResponse { get; private set; }

    public Guid? ResolvedByTeacherId { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static GradeAppeal Create(
        Guid attemptId,
        Guid studentId,
        decimal originalScore,
        string reason,
        Guid? questionId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new GradeAppeal
        {
            AttemptId = attemptId,
            QuestionId = questionId,
            StudentId = studentId,
            OriginalScore = originalScore,
            Reason = reason.Trim(),
            Status = AppealStatus.Pending,
        };
    }

    public void Resolve(
        bool approve,
        decimal? adjustedScore,
        string? teacherResponse,
        Guid teacherId,
        DateTimeOffset now)
    {
        if (Status != AppealStatus.Pending)
        {
            throw new DomainException("This grade appeal has already been resolved.");
        }

        if (approve && adjustedScore.HasValue && adjustedScore.Value < 0m)
        {
            throw new DomainException("Adjusted score cannot be negative.");
        }

        Status = approve ? AppealStatus.Approved : AppealStatus.Rejected;
        AdjustedScore = approve ? adjustedScore : null;
        TeacherResponse = string.IsNullOrWhiteSpace(teacherResponse) ? null : teacherResponse.Trim();
        ResolvedByTeacherId = teacherId;
        ResolvedAt = now;
    }
}
