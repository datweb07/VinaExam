namespace VinaExam.Domain.Common;

/// <summary>
/// Base type for all entities.
/// </summary>
/// <remarks>
/// The <see cref="Id"/> is left empty until the entity is tracked by EF Core, which assigns a
/// sequential GUID on SQL Server. Sequential values keep the clustered index from fragmenting,
/// unlike <see cref="Guid.NewGuid"/>.
/// </remarks>
public abstract class Entity
{
    public Guid Id { get; protected set; }
}
