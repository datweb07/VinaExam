namespace VinaExam.Domain.Common;

/// <summary>
/// Marks an entity as strictly belonging to a single tenant (center/school).
/// Enforced by EF Core global query filters and stamped automatically on insert.
/// </summary>
public interface ITenantEntity
{
    Guid TenantId { get; }
}

/// <summary>
/// Marks an entity that usually belongs to a tenant, but may also exist at platform scope
/// (<c>TenantId == null</c>), such as SuperAdmin users, platform audit logs, or system outbox emails.
/// </summary>
public interface IOptionalTenantEntity
{
    Guid? TenantId { get; }
}
