namespace VinaExam.Domain.Common;

/// <summary>
/// Entities that are never physically deleted. A global query filter hides rows where
/// <see cref="IsDeleted"/> is <see langword="true"/>.
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }

    DateTimeOffset? DeletedAt { get; }
}
