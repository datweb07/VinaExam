using VinaExam.Domain.Common;

namespace VinaExam.Domain.Questions;

public enum QuestionShareScope
{
    Private = 1,
    Subject = 2,
    Tenant = 3,
}

/// <summary>
/// Logical folder / collection for organizing questions inside a tenant.
/// </summary>
public sealed class QuestionFolder : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private QuestionFolder()
    {
    }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public Guid? SubjectId { get; private set; }

    public Guid? ParentFolderId { get; private set; }

    public Guid OwnerTeacherId { get; private set; }

    public QuestionShareScope ShareScope { get; private set; } = QuestionShareScope.Private;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static QuestionFolder Create(
        string name,
        Guid ownerTeacherId,
        Guid? subjectId = null,
        Guid? parentFolderId = null,
        QuestionShareScope shareScope = QuestionShareScope.Private)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new QuestionFolder
        {
            Name = name.Trim(),
            OwnerTeacherId = ownerTeacherId,
            SubjectId = subjectId,
            ParentFolderId = parentFolderId,
            ShareScope = shareScope,
        };
    }

    public void Update(string name, Guid? subjectId, QuestionShareScope shareScope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
        SubjectId = subjectId;
        ShareScope = shareScope;
    }
}
