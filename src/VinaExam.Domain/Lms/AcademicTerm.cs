using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

/// <summary>A term of a school year. Classes may belong to one; reports and gradebook locks can be applied per term.</summary>
public sealed class AcademicTerm : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private AcademicTerm()
    {
    }

    public Guid TenantId { get; private set; }

    public string SchoolYear { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static AcademicTerm Create(string schoolYear, string name, DateOnly startDate, DateOnly endDate)
    {
        var term = new AcademicTerm();
        term.Update(schoolYear, name, startDate, endDate);
        return term;
    }

    public void Update(string schoolYear, string name, DateOnly startDate, DateOnly endDate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schoolYear);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (endDate <= startDate)
        {
            throw new DomainException("The term must end after it starts.");
        }

        SchoolYear = schoolYear.Trim();
        Name = name.Trim();
        StartDate = startDate;
        EndDate = endDate;
    }
}
