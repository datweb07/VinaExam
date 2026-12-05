namespace VinaExam.Domain.Common;

/// <summary>
/// Entities that record who created/modified them and when.
/// Values are stamped automatically by the persistence layer, never by callers.
/// </summary>
public interface IAuditableEntity
{
    DateTimeOffset CreatedAt { get; }

    Guid? CreatedBy { get; }

    DateTimeOffset? UpdatedAt { get; }

    Guid? UpdatedBy { get; }
}
