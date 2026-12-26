using VinaExam.Domain.Common;

namespace VinaExam.Domain.Operations;

/// <summary>Contact and school details a center keeps about one student. Only fields the center needs to run classes.</summary>
public sealed class StudentRecord : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private StudentRecord()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid StudentId { get; private set; }

    public string? StudentCode { get; private set; }

    public DateOnly? DateOfBirth { get; private set; }

    public string? Phone { get; private set; }

    public string? School { get; private set; }

    public string? Grade { get; private set; }

    public string? GuardianName { get; private set; }

    public string? GuardianPhone { get; private set; }

    public string? EmergencyContactName { get; private set; }

    public string? EmergencyContactPhone { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentRecord Create(Guid studentId) => new() { StudentId = studentId };

    public void Update(
        string? studentCode,
        DateOnly? dateOfBirth,
        string? phone,
        string? school,
        string? grade,
        string? guardianName,
        string? guardianPhone,
        string? emergencyContactName,
        string? emergencyContactPhone)
    {
        StudentCode = Clean(studentCode)?.ToUpperInvariant();
        DateOfBirth = dateOfBirth;
        Phone = Clean(phone);
        School = Clean(school);
        Grade = Clean(grade);
        GuardianName = Clean(guardianName);
        GuardianPhone = Clean(guardianPhone);
        EmergencyContactName = Clean(emergencyContactName);
        EmergencyContactPhone = Clean(emergencyContactPhone);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public enum LeadActivityKind
{
    Call = 1,
    Message = 2,
    Meeting = 3,
    Note = 4,
}

/// <summary>One contact with a lead. Never edited, so the care history stays trustworthy.</summary>
public sealed class LeadActivity : Entity, ITenantEntity
{
    private LeadActivity()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid LeadId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public LeadActivityKind Kind { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static LeadActivity Create(Guid leadId, Guid authorUserId, LeadActivityKind kind, string content, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        return new LeadActivity { LeadId = leadId, AuthorUserId = authorUserId, Kind = kind, Content = content.Trim(), CreatedAt = now };
    }
}

public enum CashVoucherDirection
{
    Receipt = 1,
    Payment = 2,
}

/// <summary>Cash in or out that is not tuition. Kept apart from the tuition ledger; a mistake is voided, never edited.</summary>
public sealed class CashVoucher : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private CashVoucher()
    {
    }

    public Guid TenantId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public CashVoucherDirection Direction { get; private set; }

    public string Category { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public Guid? BranchId { get; private set; }

    public DateOnly OccurredOn { get; private set; }

    public string? Counterparty { get; private set; }

    public string? Description { get; private set; }

    public DateTimeOffset? VoidedAt { get; private set; }

    public string? VoidReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static CashVoucher Create(
        string code,
        CashVoucherDirection direction,
        string category,
        decimal amount,
        Guid? branchId,
        DateOnly occurredOn,
        string? counterparty,
        string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        if (amount <= 0 || amount != decimal.Truncate(amount))
        {
            throw new DomainException("The amount must be a whole number of VND above zero.");
        }

        return new CashVoucher
        {
            Code = code,
            Direction = direction,
            Category = category.Trim(),
            Amount = amount,
            BranchId = branchId,
            OccurredOn = occurredOn,
            Counterparty = string.IsNullOrWhiteSpace(counterparty) ? null : counterparty.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
        };
    }

    public void Void(string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (VoidedAt.HasValue)
        {
            throw new DomainException("This voucher has already been voided.");
        }

        VoidedAt = now;
        VoidReason = reason.Trim();
    }
}

/// <summary>A question a center asks parents to agree to, for one class or every class.</summary>
public sealed class ConsentForm : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private ConsentForm()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid? ClassGroupId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    /// <summary>Why the center asks, shown next to the question.</summary>
    public string Purpose { get; private set; } = string.Empty;

    public DateTimeOffset? ClosesAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ConsentForm Create(Guid? classGroupId, string title, string body, string purpose, DateTimeOffset? closesAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        return new ConsentForm
        {
            ClassGroupId = classGroupId,
            Title = title.Trim(),
            Body = body.Trim(),
            Purpose = purpose.Trim(),
            ClosesAt = closesAt?.ToUniversalTime(),
        };
    }

    public bool IsOpen(DateTimeOffset now) => ClosedAt is null && (ClosesAt is null || now < ClosesAt);

    public void Close(DateTimeOffset now) => ClosedAt ??= now;
}

/// <summary>One answer. Changing one's mind adds a new row, so who agreed and when is never lost.</summary>
public sealed class ConsentFormResponse : Entity, ITenantEntity
{
    private ConsentFormResponse()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ConsentFormId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid ParentUserId { get; private set; }

    public bool Agreed { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset RespondedAt { get; private set; }

    public static ConsentFormResponse Create(
        Guid formId, Guid studentId, Guid parentUserId, bool agreed, string? note, DateTimeOffset now) => new()
    {
        ConsentFormId = formId,
        StudentId = studentId,
        ParentUserId = parentUserId,
        Agreed = agreed,
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        RespondedAt = now,
    };
}

public enum CenterFeedbackStatus
{
    New = 1,
    InProgress = 2,
    Resolved = 3,
}

/// <summary>A suggestion or complaint from a parent to the center.</summary>
public sealed class CenterFeedback : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private CenterFeedback()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ParentUserId { get; private set; }

    public Guid? StudentId { get; private set; }

    public bool IsComplaint { get; private set; }

    public string Subject { get; private set; } = string.Empty;

    public CenterFeedbackStatus Status { get; private set; } = CenterFeedbackStatus.New;

    public DateTimeOffset LastMessageAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static CenterFeedback Create(Guid parentUserId, Guid? studentId, bool isComplaint, string subject, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        return new CenterFeedback
        {
            ParentUserId = parentUserId,
            StudentId = studentId,
            IsComplaint = isComplaint,
            Subject = subject.Trim(),
            LastMessageAt = now,
        };
    }

    public void RecordMessage(bool fromCenter, DateTimeOffset now)
    {
        LastMessageAt = now;
        if (Status == CenterFeedbackStatus.Resolved && !fromCenter)
        {
            Status = CenterFeedbackStatus.InProgress;
        }
        else if (Status == CenterFeedbackStatus.New && fromCenter)
        {
            Status = CenterFeedbackStatus.InProgress;
        }
    }

    public void SetStatus(CenterFeedbackStatus status) => Status = status;
}

public sealed class CenterFeedbackMessage : Entity, ITenantEntity
{
    private CenterFeedbackMessage()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid FeedbackId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public bool FromCenter { get; private set; }

    public string Body { get; private set; } = string.Empty;

    public DateTimeOffset SentAt { get; private set; }

    public static CenterFeedbackMessage Create(Guid feedbackId, Guid authorUserId, bool fromCenter, string body, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        return new CenterFeedbackMessage
        {
            FeedbackId = feedbackId,
            AuthorUserId = authorUserId,
            FromCenter = fromCenter,
            Body = body.Trim(),
            SentAt = now,
        };
    }
}

/// <summary>What a parent wants to hear about for one child. Everything is off until the parent turns it on.</summary>
public sealed class ChildAlertRule : Entity, ITenantEntity, IAuditableEntity
{
    private ChildAlertRule()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ParentUserId { get; private set; }

    public Guid StudentId { get; private set; }

    /// <summary>Alert when the child has this many absences in 30 days.</summary>
    public int? AbsencesInMonth { get; private set; }

    /// <summary>Alert when a published result is below this percentage.</summary>
    public int? ScoreBelowPercent { get; private set; }

    public bool OnMissingWork { get; private set; }

    /// <summary>Alert this many days before tuition is due.</summary>
    public int? FeeDueInDays { get; private set; }

    public bool WeeklyEmail { get; private set; }

    /// <summary>Lets the link in the weekly email switch it off without signing in.</summary>
    public Guid UnsubscribeToken { get; private set; } = Guid.NewGuid();

    public DateTimeOffset? LastWeeklyEmailAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ChildAlertRule Create(Guid parentUserId, Guid studentId) =>
        new() { ParentUserId = parentUserId, StudentId = studentId };

    public void Update(int? absencesInMonth, int? scoreBelowPercent, bool onMissingWork, int? feeDueInDays, bool weeklyEmail)
    {
        AbsencesInMonth = absencesInMonth;
        ScoreBelowPercent = scoreBelowPercent;
        OnMissingWork = onMissingWork;
        FeeDueInDays = feeDueInDays;
        WeeklyEmail = weeklyEmail;
    }

    public void StopWeeklyEmail() => WeeklyEmail = false;

    public void MarkWeeklyEmailSent(DateTimeOffset now) => LastWeeklyEmailAt = now;
}

/// <summary>Remembers which event was already reported, so the worker never sends the same alert twice.</summary>
public sealed class ChildAlertLog : Entity, ITenantEntity
{
    private ChildAlertLog()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid RuleId { get; private set; }

    public string EventKey { get; private set; } = string.Empty;

    public DateTimeOffset SentAt { get; private set; }

    public static ChildAlertLog Create(Guid ruleId, string eventKey, DateTimeOffset now) =>
        new() { RuleId = ruleId, EventKey = eventKey, SentAt = now };
}

/// <summary>What a student must reach before the center can issue a certificate for a course.</summary>
public sealed class CourseCertificateRule : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private CourseCertificateRule()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid CourseId { get; private set; }

    public int MinProgressPercent { get; private set; }

    public int MinAttendancePercent { get; private set; }

    public decimal MinAverageScore { get; private set; }

    public bool IsEnabled { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static CourseCertificateRule Create(Guid courseId) => new() { CourseId = courseId };

    public void Update(int minProgressPercent, int minAttendancePercent, decimal minAverageScore, bool isEnabled)
    {
        if (minProgressPercent is < 0 or > 100 || minAttendancePercent is < 0 or > 100 || minAverageScore is < 0 or > 10)
        {
            throw new DomainException("Percentages must be 0 to 100 and the score 0 to 10.");
        }

        MinProgressPercent = minProgressPercent;
        MinAttendancePercent = minAttendancePercent;
        MinAverageScore = minAverageScore;
        IsEnabled = isEnabled;
    }
}

/// <summary>An issued certificate. Names are copied, so later renames do not change what was issued.</summary>
public sealed class CourseCertificate : Entity, ITenantEntity, IAuditLogged
{
    private CourseCertificate()
    {
    }

    public Guid TenantId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public Guid StudentId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public string StudentName { get; private set; } = string.Empty;

    public string CourseName { get; private set; } = string.Empty;

    public DateTimeOffset IssuedAt { get; private set; }

    public Guid IssuedByUserId { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokeReason { get; private set; }

    public static CourseCertificate Issue(
        string code, Guid studentId, Guid classGroupId, string studentName, string courseName, Guid issuedBy, DateTimeOffset now) => new()
    {
        Code = code,
        StudentId = studentId,
        ClassGroupId = classGroupId,
        StudentName = studentName,
        CourseName = courseName,
        IssuedByUserId = issuedBy,
        IssuedAt = now,
    };

    public void Revoke(string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        RevokedAt ??= now;
        RevokeReason ??= reason.Trim();
    }
}

/// <summary>What changed in a release, shown inside the app to the roles it concerns. Written by the platform team.</summary>
public sealed class ReleaseNote : Entity, IAuditableEntity
{
    private ReleaseNote()
    {
    }

    public string Version { get; private set; } = string.Empty;

    public string TitleVi { get; private set; } = string.Empty;

    public string TitleEn { get; private set; } = string.Empty;

    public string BodyVi { get; private set; } = string.Empty;

    public string BodyEn { get; private set; } = string.Empty;

    /// <summary>Comma-separated role names; empty means everyone.</summary>
    public string Roles { get; private set; } = string.Empty;

    public DateTimeOffset? PublishedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ReleaseNote Create() => new();

    public void Update(
        string version, string titleVi, string titleEn, string bodyVi, string bodyEn, IEnumerable<string> roles, bool publish, DateTimeOffset now)
    {
        Version = version.Trim();
        TitleVi = titleVi.Trim();
        TitleEn = titleEn.Trim();
        BodyVi = bodyVi.Trim();
        BodyEn = bodyEn.Trim();
        Roles = string.Join(',', roles);
        PublishedAt = publish ? PublishedAt ?? now : null;
    }
}

/// <summary>What a center chooses to show the public before enrolling. Off until the center turns it on.</summary>
public sealed class AdmissionPage : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private AdmissionPage()
    {
    }

    public Guid TenantId { get; private set; }

    public bool IsEnabled { get; private set; }

    public string? Introduction { get; private set; }

    public string? Address { get; private set; }

    public string? Phone { get; private set; }

    public bool ShowSchedule { get; private set; } = true;

    public bool ShowTeachers { get; private set; }

    public bool ShowFees { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static AdmissionPage Create() => new();

    public void Update(
        bool isEnabled, string? introduction, string? address, string? phone, bool showSchedule, bool showTeachers, bool showFees)
    {
        IsEnabled = isEnabled;
        Introduction = string.IsNullOrWhiteSpace(introduction) ? null : introduction.Trim();
        Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        ShowSchedule = showSchedule;
        ShowTeachers = showTeachers;
        ShowFees = showFees;
    }
}
