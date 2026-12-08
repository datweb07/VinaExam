namespace VinaExam.Domain.Common;

/// <summary>
/// Base type for all entities.
/// </summary>
/// <remarks>
/// The <see cref="Id"/> is left empty until the entity is tracked by EF Core, which assigns a
/// sequential GUID (<c>SequentialGuidValueGenerator</c>) to keep B-tree primary-key indexes
/// from fragmenting as heavily as random <see cref="Guid.NewGuid"/> values.
/// </remarks>
public abstract class Entity
{
    public Guid Id { get; protected set; }
}
