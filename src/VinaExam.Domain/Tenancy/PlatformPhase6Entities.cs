using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

/* ========================================================================== */
/* 6.1 Partner / Referral & Commission (ADR-043)                              */
/* ========================================================================== */

public enum PartnerCommissionStatus
{
    Pending = 0,
    Approved = 1,
    Paid = 2,
    Void = 3,
}

public sealed class PlatformPartner : Entity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string ContactEmail { get; private set; } = string.Empty;
    public decimal CommissionPercent { get; private set; }
    public bool IsActive { get; private set; } = true;
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private PlatformPartner() { }

    public static PlatformPartner Create(
        string code,
        string name,
        string contactEmail,
        decimal commissionPercent,
        string? notes,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Partner referral code is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Partner name is required.");
        if (commissionPercent < 0 || commissionPercent > 50)
            throw new DomainException("Commission percent must be between 0 and 50.");

        return new PlatformPartner
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ContactEmail = contactEmail.Trim(),
            CommissionPercent = Math.Round(commissionPercent, 2, MidpointRounding.AwayFromZero),
            IsActive = true,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedAt = now,
        };
    }

    public void Update(string name, string contactEmail, decimal commissionPercent, bool isActive, string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Partner name is required.");
        if (commissionPercent < 0 || commissionPercent > 50)
            throw new DomainException("Commission percent must be between 0 and 50.");

        Name = name.Trim();
        ContactEmail = contactEmail.Trim();
        CommissionPercent = Math.Round(commissionPercent, 2, MidpointRounding.AwayFromZero);
        IsActive = isActive;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}

public sealed class PartnerReferralCommission : Entity
{
    public Guid PartnerId { get; private set; }
    public Guid TenantId { get; private set; }
    public string TenantSlug { get; private set; } = string.Empty;
    public Guid? InvoiceId { get; private set; }
    public decimal InvoiceAmountVnd { get; private set; }
    public decimal CommissionRatePercent { get; private set; }
    public decimal CommissionAmountVnd { get; private set; }
    public PartnerCommissionStatus Status { get; private set; } = PartnerCommissionStatus.Pending;
    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    private PartnerReferralCommission() { }

    public static PartnerReferralCommission Record(
        Guid partnerId,
        Guid tenantId,
        string tenantSlug,
        Guid? invoiceId,
        decimal invoiceAmountVnd,
        decimal commissionRatePercent,
        string? note,
        DateTimeOffset now)
    {
        if (invoiceAmountVnd < 0)
            throw new DomainException("Invoice amount cannot be negative.");

        var commission = Math.Round(invoiceAmountVnd * commissionRatePercent / 100m, 0, MidpointRounding.AwayFromZero);
        return new PartnerReferralCommission
        {
            PartnerId = partnerId,
            TenantId = tenantId,
            TenantSlug = tenantSlug.Trim().ToLowerInvariant(),
            InvoiceId = invoiceId,
            InvoiceAmountVnd = invoiceAmountVnd,
            CommissionRatePercent = commissionRatePercent,
            CommissionAmountVnd = commission,
            Status = PartnerCommissionStatus.Pending,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedAt = now,
        };
    }

    public void SetStatus(PartnerCommissionStatus status, string? note, DateTimeOffset now)
    {
        Status = status;
        if (!string.IsNullOrWhiteSpace(note))
        {
            Note = note.Trim();
        }
        if (status == PartnerCommissionStatus.Paid)
        {
            PaidAt = now;
        }
    }
}

/* ========================================================================== */
/* 6.2 Lightweight Support Tickets (ADR-044)                                  */
/* ========================================================================== */

public enum SupportTicketPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Urgent = 3,
}

public enum SupportTicketStatus
{
    Open = 0,
    InProgress = 1,
    WaitingCustomer = 2,
    Resolved = 3,
    Closed = 4,
}

public sealed class PlatformSupportTicket : Entity
{
    public string TicketCode { get; private set; } = string.Empty;
    public Guid TenantId { get; private set; }
    public string TenantSlug { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string Category { get; private set; } = "General";
    public SupportTicketPriority Priority { get; private set; } = SupportTicketPriority.Normal;
    public SupportTicketStatus Status { get; private set; } = SupportTicketStatus.Open;
    public string ReporterEmail { get; private set; } = string.Empty;
    public string? AssignedToEmail { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }

    private PlatformSupportTicket() { }

    public static PlatformSupportTicket Create(
        Guid tenantId,
        string tenantSlug,
        string subject,
        string category,
        SupportTicketPriority priority,
        string reporterEmail,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(subject))
            throw new DomainException("Ticket subject is required.");

        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        return new PlatformSupportTicket
        {
            TicketCode = $"SUP-{now:yyyy}-{suffix}",
            TenantId = tenantId,
            TenantSlug = tenantSlug.Trim().ToLowerInvariant(),
            Subject = subject.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim(),
            Priority = priority,
            Status = SupportTicketStatus.Open,
            ReporterEmail = reporterEmail.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void UpdateMeta(
        SupportTicketStatus status,
        SupportTicketPriority priority,
        string? assignedToEmail,
        DateTimeOffset now)
    {
        Status = status;
        Priority = priority;
        AssignedToEmail = string.IsNullOrWhiteSpace(assignedToEmail) ? null : assignedToEmail.Trim();
        UpdatedAt = now;
        if (status is SupportTicketStatus.Resolved or SupportTicketStatus.Closed && !ResolvedAt.HasValue)
        {
            ResolvedAt = now;
        }
    }

    public void Touch(DateTimeOffset now) => UpdatedAt = now;

    /// <summary>The center answered, so the ticket is back in the support team's queue. Closed tickets stay closed.</summary>
    public void RecordCustomerReply(DateTimeOffset now)
    {
        if (Status == SupportTicketStatus.Closed)
            throw new DomainException("This ticket is closed. Please open a new one.");

        if (Status is SupportTicketStatus.WaitingCustomer or SupportTicketStatus.Resolved)
        {
            Status = SupportTicketStatus.Open;
            ResolvedAt = null;
        }

        UpdatedAt = now;
    }
}

public sealed class PlatformSupportTicketMessage : Entity
{
    public Guid TicketId { get; private set; }
    public string AuthorEmail { get; private set; } = string.Empty;
    public bool IsPlatformStaff { get; private set; }
    public bool IsInternalNote { get; private set; }
    public string Body { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }

    private PlatformSupportTicketMessage() { }

    public static PlatformSupportTicketMessage Create(
        Guid ticketId,
        string authorEmail,
        bool isPlatformStaff,
        bool isInternalNote,
        string body,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("Message body is required.");

        return new PlatformSupportTicketMessage
        {
            TicketId = ticketId,
            AuthorEmail = authorEmail.Trim(),
            IsPlatformStaff = isPlatformStaff,
            IsInternalNote = isInternalNote,
            Body = body.Trim(),
            CreatedAt = now,
        };
    }
}

/* ========================================================================== */
/* 6.3 Custom Domains & DNS Verification (ADR-045)                            */
/* ========================================================================== */

public enum CustomDomainStatus
{
    PendingVerification = 0,
    Verified = 1,
    Failed = 2,
    Revoked = 3,
}

public sealed class TenantCustomDomain : Entity
{
    public Guid TenantId { get; private set; }
    public string Hostname { get; private set; } = string.Empty;
    public string VerificationToken { get; private set; } = string.Empty;
    public CustomDomainStatus Status { get; private set; } = CustomDomainStatus.PendingVerification;
    public string TlsMode { get; private set; } = "CloudflareForSaaS";
    public DateTimeOffset? LastCheckedAt { get; private set; }
    public DateTimeOffset? VerifiedAt { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private TenantCustomDomain() { }

    public static TenantCustomDomain Register(Guid tenantId, string hostname, string? tlsMode, DateTimeOffset now)
    {
        var normalized = NormalizeHostname(hostname);
        return new TenantCustomDomain
        {
            TenantId = tenantId,
            Hostname = normalized,
            VerificationToken = $"vinaexam-verify={Guid.NewGuid():N}",
            Status = CustomDomainStatus.PendingVerification,
            TlsMode = string.IsNullOrWhiteSpace(tlsMode) ? "CloudflareForSaaS" : tlsMode.Trim(),
            CreatedAt = now,
        };
    }

    public static string NormalizeHostname(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            throw new DomainException("Hostname is required.");

        var clean = hostname.Trim().ToLowerInvariant();
        if (clean.StartsWith("https://", StringComparison.Ordinal)) clean = clean["https://".Length..];
        if (clean.StartsWith("http://", StringComparison.Ordinal)) clean = clean["http://".Length..];
        clean = clean.TrimEnd('/');

        if (clean.Contains('/') || clean.Contains(' ') || !clean.Contains('.') || clean.Length > 253)
            throw new DomainException("Invalid hostname format. Provide a domain like exam.center.edu.vn.");

        if (clean == "localhost" || clean.EndsWith(".localhost", StringComparison.Ordinal)
            || clean.EndsWith(".vercel.app", StringComparison.Ordinal)
            || clean.EndsWith(".onrender.com", StringComparison.Ordinal))
        {
            throw new DomainException("Platform hosting domains cannot be registered as tenant custom domains.");
        }

        return clean;
    }

    public void MarkVerified(DateTimeOffset now)
    {
        Status = CustomDomainStatus.Verified;
        LastCheckedAt = now;
        VerifiedAt = now;
        FailureReason = null;
    }

    public void MarkVerificationFailed(string reason, DateTimeOffset now)
    {
        Status = CustomDomainStatus.Failed;
        LastCheckedAt = now;
        FailureReason = reason.Trim();
    }

    public void Revoke(string reason, DateTimeOffset now)
    {
        Status = CustomDomainStatus.Revoked;
        LastCheckedAt = now;
        FailureReason = string.IsNullOrWhiteSpace(reason) ? "Revoked by SuperAdmin" : reason.Trim();
    }
}

/* ========================================================================== */
/* 6.5 Backup Status & Restore Drill Logs (ADR-047)                           */
/* ========================================================================== */

public enum BackupRunStatus
{
    Success = 0,
    Warning = 1,
    Failed = 2,
}

public sealed class PlatformBackupRecord : Entity
{
    public string Provider { get; private set; } = "GitHubActionsPgDump";
    public string Environment { get; private set; } = "Production";
    public BackupRunStatus Status { get; private set; } = BackupRunStatus.Success;
    public long SizeBytes { get; private set; }
    public int DurationSeconds { get; private set; }
    public string? StorageLocation { get; private set; }
    public string? ChecksumSha256 { get; private set; }
    public string? ErrorMessage { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; }

    private PlatformBackupRecord() { }

    public static PlatformBackupRecord Record(
        string provider,
        string environment,
        BackupRunStatus status,
        long sizeBytes,
        int durationSeconds,
        string? storageLocation,
        string? checksumSha256,
        string? errorMessage,
        DateTimeOffset now) =>
        new()
        {
            Provider = string.IsNullOrWhiteSpace(provider) ? "GitHubActionsPgDump" : provider.Trim(),
            Environment = string.IsNullOrWhiteSpace(environment) ? "Production" : environment.Trim(),
            Status = status,
            SizeBytes = Math.Max(0, sizeBytes),
            DurationSeconds = Math.Max(0, durationSeconds),
            StorageLocation = string.IsNullOrWhiteSpace(storageLocation) ? null : storageLocation.Trim(),
            ChecksumSha256 = string.IsNullOrWhiteSpace(checksumSha256) ? null : checksumSha256.Trim(),
            ErrorMessage = string.IsNullOrWhiteSpace(errorMessage) ? null : errorMessage.Trim(),
            RecordedAt = now,
        };
}

public sealed class PlatformRestoreDrillLog : Entity
{
    public Guid? BackupRecordId { get; private set; }
    public string PerformedByEmail { get; private set; } = string.Empty;
    public string TargetEnvironment { get; private set; } = "Staging";
    public int ActualRtoSeconds { get; private set; }
    public bool Passed { get; private set; }
    public string Notes { get; private set; } = string.Empty;
    public DateTimeOffset PerformedAt { get; private set; }

    private PlatformRestoreDrillLog() { }

    public static PlatformRestoreDrillLog Record(
        Guid? backupRecordId,
        string performedByEmail,
        string targetEnvironment,
        int actualRtoSeconds,
        bool passed,
        string notes,
        DateTimeOffset now) =>
        new()
        {
            BackupRecordId = backupRecordId,
            PerformedByEmail = performedByEmail.Trim(),
            TargetEnvironment = string.IsNullOrWhiteSpace(targetEnvironment) ? "Staging" : targetEnvironment.Trim(),
            ActualRtoSeconds = Math.Max(0, actualRtoSeconds),
            Passed = passed,
            Notes = notes.Trim(),
            PerformedAt = now,
        };
}

/* ========================================================================== */
/* 6.6 Public Status Page Incidents (ADR-048)                                 */
/* ========================================================================== */

public enum StatusIncidentSeverity
{
    Minor = 0,
    Major = 1,
    Critical = 2,
    Maintenance = 3,
}

public enum StatusIncidentState
{
    Investigating = 0,
    Identified = 1,
    Monitoring = 2,
    Resolved = 3,
}

public sealed class PlatformStatusIncident : Entity
{
    public string Title { get; private set; } = string.Empty;
    public string Component { get; private set; } = "Api";
    public StatusIncidentSeverity Severity { get; private set; } = StatusIncidentSeverity.Minor;
    public StatusIncidentState State { get; private set; } = StatusIncidentState.Investigating;
    public string Message { get; private set; } = string.Empty;
    public bool IsPublic { get; private set; } = true;
    public string CreatedByEmail { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }

    private PlatformStatusIncident() { }

    public static PlatformStatusIncident Create(
        string title,
        string component,
        StatusIncidentSeverity severity,
        string message,
        bool isPublic,
        string createdByEmail,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Incident title is required.");
        if (string.IsNullOrWhiteSpace(message))
            throw new DomainException("Incident message is required.");

        return new PlatformStatusIncident
        {
            Title = title.Trim(),
            Component = string.IsNullOrWhiteSpace(component) ? "Api" : component.Trim(),
            Severity = severity,
            State = StatusIncidentState.Investigating,
            Message = message.Trim(),
            IsPublic = isPublic,
            CreatedByEmail = createdByEmail.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void Update(StatusIncidentState state, string message, bool isPublic, DateTimeOffset now)
    {
        State = state;
        if (!string.IsNullOrWhiteSpace(message))
        {
            Message = message.Trim();
        }
        IsPublic = isPublic;
        UpdatedAt = now;
        if (state == StatusIncidentState.Resolved)
        {
            ResolvedAt ??= now;
        }
        else
        {
            ResolvedAt = null;
        }
    }
}
