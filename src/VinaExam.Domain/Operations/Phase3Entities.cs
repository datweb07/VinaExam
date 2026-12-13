using VinaExam.Domain.Common;

namespace VinaExam.Domain.Operations;

// --- ADR-036: Multi-Branch (Chi nhánh / Cơ sở) ---

public sealed class Branch : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private Branch()
    {
    }

    public Guid TenantId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Address { get; private set; }

    public string? Phone { get; private set; }

    public Guid? ManagerUserId { get; private set; }

    public bool IsActive { get; private set; } = true;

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

    public static Branch Create(string code, string name, string? address = null, string? phone = null, Guid? managerUserId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Branch
        {
            Code = NormalizeCode(code),
            Name = name.Trim(),
            Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim(),
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            ManagerUserId = managerUserId,
            IsActive = true,
        };
    }

    public void Update(string name, string? address, string? phone, Guid? managerUserId, bool isActive)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
        Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        ManagerUserId = managerUserId;
        IsActive = isActive;
    }
}

// --- ADR-034: Admission Leads & Trial Pipeline ---

public enum LeadStatus
{
    New = 1,
    Contacted = 2,
    TrialScheduled = 3,
    TrialCompleted = 4,
    Converted = 5,
    Lost = 6,
}

public sealed class AdmissionLead : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private AdmissionLead()
    {
    }

    public Guid TenantId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    public string Phone { get; private set; } = string.Empty;

    public string Source { get; private set; } = "Direct";

    public LeadStatus Status { get; private set; } = LeadStatus.New;

    public Guid? InterestedCourseId { get; private set; }

    public Guid? TrialClassGroupId { get; private set; }

    public DateTimeOffset? TrialScheduledAt { get; private set; }

    public Guid? BranchId { get; private set; }

    public Guid? AssignedStaffUserId { get; private set; }

    public DateTimeOffset? NextFollowUpAt { get; private set; }

    public string? Notes { get; private set; }

    public string? LostReason { get; private set; }

    public Guid? ConvertedStudentId { get; private set; }

    public DateTimeOffset? ConvertedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static AdmissionLead Create(
        string fullName,
        string phone,
        string? email = null,
        string? source = null,
        Guid? interestedCourseId = null,
        Guid? branchId = null,
        Guid? assignedStaffUserId = null,
        DateTimeOffset? nextFollowUpAt = null,
        string? notes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(phone);

        return new AdmissionLead
        {
            FullName = fullName.Trim(),
            Phone = phone.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            Source = string.IsNullOrWhiteSpace(source) ? "Direct" : source.Trim(),
            Status = LeadStatus.New,
            InterestedCourseId = interestedCourseId,
            BranchId = branchId,
            AssignedStaffUserId = assignedStaffUserId,
            NextFollowUpAt = nextFollowUpAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    public void UpdatePipeline(
        LeadStatus status,
        Guid? interestedCourseId,
        Guid? trialClassGroupId,
        DateTimeOffset? trialScheduledAt,
        Guid? branchId,
        Guid? assignedStaffUserId,
        DateTimeOffset? nextFollowUpAt,
        string? notes,
        string? lostReason)
    {
        if (Status == LeadStatus.Converted && status != LeadStatus.Converted)
        {
            throw new DomainException("Cannot change status of an already converted lead.");
        }

        if (status == LeadStatus.Lost && string.IsNullOrWhiteSpace(lostReason))
        {
            throw new DomainException("A reason is required when marking a lead as Lost.");
        }

        Status = status;
        InterestedCourseId = interestedCourseId;
        TrialClassGroupId = trialClassGroupId;
        TrialScheduledAt = trialScheduledAt;
        BranchId = branchId;
        AssignedStaffUserId = assignedStaffUserId;
        NextFollowUpAt = nextFollowUpAt;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        LostReason = status == LeadStatus.Lost ? lostReason?.Trim() : null;
    }

    public void MarkConverted(Guid studentId, DateTimeOffset now)
    {
        if (Status == LeadStatus.Converted)
        {
            throw new DomainException("This lead has already been converted.");
        }

        Status = LeadStatus.Converted;
        ConvertedStudentId = studentId;
        ConvertedAt = now;
        NextFollowUpAt = null;
    }
}

// --- ADR-035: Granular Staff Permission Sets ---

public static class StaffPermissions
{
    public const string UsersRead = "users.read";
    public const string UsersManage = "users.manage";
    public const string AcademicClassesManage = "academic.classes.manage";
    public const string AcademicScheduleManage = "academic.schedule.manage";
    public const string AcademicCatalogManage = "academic.catalog.manage";
    public const string FinanceInvoicesRead = "finance.invoices.read";
    public const string FinancePaymentsWrite = "finance.payments.write";
    public const string FinanceRefundsApprove = "finance.refunds.approve";
    public const string FinancePayrollManage = "finance.payroll.manage";
    public const string FinanceLedgerRead = "finance.ledger.read";
    public const string LeadsManage = "leads.manage";
    public const string BranchManage = "branch.manage";
    public const string ReportsRead = "reports.read";
    public const string AnnouncementsSend = "announcements.send";

    public static readonly IReadOnlyList<string> All =
    [
        UsersRead,
        UsersManage,
        AcademicClassesManage,
        AcademicScheduleManage,
        AcademicCatalogManage,
        FinanceInvoicesRead,
        FinancePaymentsWrite,
        FinanceRefundsApprove,
        FinancePayrollManage,
        FinanceLedgerRead,
        LeadsManage,
        BranchManage,
        ReportsRead,
        AnnouncementsSend,
    ];
}

public sealed class StaffPermissionSet : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private StaffPermissionSet()
    {
    }

    public Guid TenantId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string PermissionsCsv { get; private set; } = string.Empty;

    public bool IsSystemPreset { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public IReadOnlyList<string> GetPermissions() =>
        PermissionsCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static StaffPermissionSet Create(
        string code,
        string name,
        IEnumerable<string> permissions,
        string? description = null,
        bool isSystemPreset = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var cleaned = permissions
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (cleaned.Count == 0)
        {
            throw new DomainException("At least one permission is required.");
        }

        return new StaffPermissionSet
        {
            Code = code.Trim().ToLowerInvariant(),
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            PermissionsCsv = string.Join(',', cleaned),
            IsSystemPreset = isSystemPreset,
        };
    }

    public void Update(string name, IEnumerable<string> permissions, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var cleaned = permissions
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (cleaned.Count == 0)
        {
            throw new DomainException("At least one permission is required.");
        }

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        PermissionsCsv = string.Join(',', cleaned);
    }
}

public sealed class UserPermissionGrant : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private UserPermissionGrant()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid PermissionSetId { get; private set; }

    public StaffPermissionSet PermissionSet { get; private set; } = null!;

    public Guid? BranchId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static UserPermissionGrant Create(Guid userId, Guid permissionSetId, Guid? branchId = null) =>
        new()
        {
            UserId = userId,
            PermissionSetId = permissionSetId,
            BranchId = branchId,
        };
}

// --- ADR-037: Recurring Billing Schedules ---

public sealed class RecurringBillingSchedule : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private RecurringBillingSchedule()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public decimal AmountVnd { get; private set; }

    public int BillingDayOfMonth { get; private set; } = 1;

    public int DueDaysAfterIssue { get; private set; } = 10;

    public DateOnly NextRunDate { get; private set; }

    public DateTimeOffset? LastRunAt { get; private set; }

    public bool AutoSendReminder { get; private set; } = true;

    public bool IsActive { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static RecurringBillingSchedule Create(
        Guid classGroupId,
        string title,
        decimal amountVnd,
        int billingDayOfMonth,
        int dueDaysAfterIssue,
        DateOnly nextRunDate,
        bool autoSendReminder = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (amountVnd <= 0)
        {
            throw new DomainException("Recurring billing amount must be greater than zero.");
        }

        if (billingDayOfMonth is < 1 or > 28)
        {
            throw new DomainException("Billing day of month must be between 1 and 28.");
        }

        if (dueDaysAfterIssue is < 1 or > 60)
        {
            throw new DomainException("Due days after issue must be between 1 and 60.");
        }

        return new RecurringBillingSchedule
        {
            ClassGroupId = classGroupId,
            Title = title.Trim(),
            AmountVnd = amountVnd,
            BillingDayOfMonth = billingDayOfMonth,
            DueDaysAfterIssue = dueDaysAfterIssue,
            NextRunDate = nextRunDate,
            AutoSendReminder = autoSendReminder,
            IsActive = true,
        };
    }

    public void Update(
        string title,
        decimal amountVnd,
        int billingDayOfMonth,
        int dueDaysAfterIssue,
        DateOnly nextRunDate,
        bool autoSendReminder,
        bool isActive)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (amountVnd <= 0)
        {
            throw new DomainException("Recurring billing amount must be greater than zero.");
        }

        if (billingDayOfMonth is < 1 or > 28)
        {
            throw new DomainException("Billing day of month must be between 1 and 28.");
        }

        if (dueDaysAfterIssue is < 1 or > 60)
        {
            throw new DomainException("Due days after issue must be between 1 and 60.");
        }

        Title = title.Trim();
        AmountVnd = amountVnd;
        BillingDayOfMonth = billingDayOfMonth;
        DueDaysAfterIssue = dueDaysAfterIssue;
        NextRunDate = nextRunDate;
        AutoSendReminder = autoSendReminder;
        IsActive = isActive;
    }

    public void AdvanceNextRun(DateTimeOffset ranAtUtc)
    {
        LastRunAt = ranAtUtc;
        var nextMonth = NextRunDate.AddMonths(1);
        var day = Math.Min(BillingDayOfMonth, DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month));
        NextRunDate = new DateOnly(nextMonth.Year, nextMonth.Month, day);
    }
}
