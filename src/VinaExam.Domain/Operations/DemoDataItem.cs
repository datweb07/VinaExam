using VinaExam.Domain.Common;

namespace VinaExam.Domain.Operations;

/// <summary>Marks one record as sample data, so that the sample can be removed again without touching real data.</summary>
public sealed class DemoDataItem : Entity, ITenantEntity
{
    private DemoDataItem()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid BatchId { get; private set; }

    public string EntityName { get; private set; } = string.Empty;

    public Guid EntityId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static DemoDataItem Create(Guid batchId, string entityName, Guid entityId, DateTimeOffset now) =>
        new() { BatchId = batchId, EntityName = entityName, EntityId = entityId, CreatedAt = now };
}
