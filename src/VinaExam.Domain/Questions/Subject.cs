using VinaExam.Domain.Common;

namespace VinaExam.Domain.Questions;

public sealed class Subject : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private readonly List<Topic> _topics = [];

    private Subject()
    {
    }

    public Guid TenantId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public IReadOnlyCollection<Topic> Topics => _topics.AsReadOnly();

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static string NormalizeCode(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return code.Trim().ToUpperInvariant();
    }

    public static Subject Create(string code, string name, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Subject
        {
            Code = NormalizeCode(code),
            Name = name.Trim(),
            Description = description?.Trim(),
        };
    }

    public void Update(string name, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public Topic AddTopic(string name, string? description = null)
    {
        var topic = Topic.Create(Id, name, description);
        _topics.Add(topic);
        return topic;
    }
}
