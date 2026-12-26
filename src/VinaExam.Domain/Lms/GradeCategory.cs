using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

/// <summary>
/// A grade group the center adds next to the four built-in ones (attendance, assignments, exams, other grades).
/// The weights of all groups of a class add up to 100.
/// </summary>
public sealed class GradeCategory : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    public const int MaxPerClass = 8;

    private GradeCategory()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public decimal Weight { get; private set; }

    public int DropLowest { get; private set; }

    public int DisplayOrder { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static GradeCategory Create(Guid classGroupId, string name, decimal weight, int dropLowest, int displayOrder)
    {
        var category = new GradeCategory { ClassGroupId = classGroupId };
        category.Update(name, weight, dropLowest, displayOrder);
        return category;
    }

    public void Update(string name, decimal weight, int dropLowest, int displayOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (weight is < 0m or > 100m)
        {
            throw new DomainException("A group weight must be between 0 and 100.");
        }

        if (dropLowest is < 0 or > GradebookWeightConfig.MaxDropLowest)
        {
            throw new DomainException($"The number of dropped grades must be between 0 and {GradebookWeightConfig.MaxDropLowest}.");
        }

        Name = name.Trim();
        Weight = weight;
        DropLowest = dropLowest;
        DisplayOrder = displayOrder;
    }
}
