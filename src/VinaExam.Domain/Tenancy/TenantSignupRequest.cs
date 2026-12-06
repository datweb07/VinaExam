using System.Security.Cryptography;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Domain.Tenancy;

public enum TenantSignupStatus
{
    PendingEmailVerification = 1,
    PendingApproval = 2,
    Approved = 3,
    Rejected = 4,
    Expired = 5,
}

/// <summary>
/// Public organization signup application reviewed by SuperAdmin before provisioning a <see cref="Tenant"/>.
/// Global entity (exists outside any tenant). Never stores a password; the representative sets their
/// password via a one-time invitation link after approval.
/// </summary>
public sealed class TenantSignupRequest : Entity, IAuditableEntity, IAuditLogged
{
    public const int MaxVerificationResends = 3;

    private TenantSignupRequest()
    {
    }

    public string ReferenceCode { get; private set; } = string.Empty;

    public string CenterName { get; private set; } = string.Empty;

    public string OrganizationType { get; private set; } = "LanguageCenter";

    public int ExpectedStudents { get; private set; } = 100;

    public string Province { get; private set; } = string.Empty;

    public string? Website { get; private set; }

    public string DesiredSlug { get; private set; } = string.Empty;

    public string RepresentativeName { get; private set; } = string.Empty;

    public string RepresentativeEmail { get; private set; } = string.Empty;

    public string NormalizedEmail { get; private set; } = string.Empty;

    public string RepresentativePhone { get; private set; } = string.Empty;

    public string? Notes { get; private set; }

    public string PreferredLocale { get; private set; } = "vi";

    public string TermsVersion { get; private set; } = "v1.0";

    public DateTimeOffset TermsAcceptedAt { get; private set; }

    public TenantSignupStatus Status { get; private set; } = TenantSignupStatus.PendingEmailVerification;

    [AuditMasked]
    public string VerificationTokenHash { get; private set; } = string.Empty;

    public DateTimeOffset VerificationTokenExpiresAt { get; private set; }

    public int VerificationResendCount { get; private set; }

    public DateTimeOffset? LastVerificationSentAt { get; private set; }

    public Guid? ApprovedTenantId { get; private set; }

    public TenantPlanType? ApprovedPlanType { get; private set; }

    public string? RejectionReason { get; private set; }

    public Guid? ReviewedByUserId { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public uint Version { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static string GenerateReferenceCode(DateTimeOffset now)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> suffix = stackalloc char[6];
        for (var i = 0; i < suffix.Length; i++)
        {
            suffix[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        }

        return $"TSR-{now:yyyyMMdd}-{new string(suffix)}";
    }

    public static TenantSignupRequest Create(
        string centerName,
        string organizationType,
        int expectedStudents,
        string province,
        string? website,
        string desiredSlug,
        string representativeName,
        string representativeEmail,
        string representativePhone,
        string? notes,
        string termsVersion,
        string verificationTokenHash,
        DateTimeOffset now,
        string preferredLocale = "vi")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(centerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(province);
        ArgumentException.ThrowIfNullOrWhiteSpace(representativeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(representativeEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(representativePhone);
        ArgumentException.ThrowIfNullOrWhiteSpace(termsVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(verificationTokenHash);

        if (expectedStudents <= 0)
        {
            throw new DomainException("Expected students must be greater than zero.");
        }

        var normalizedSlug = Tenant.NormalizeSlug(desiredSlug);
        var trimmedEmail = representativeEmail.Trim();

        return new TenantSignupRequest
        {
            ReferenceCode = GenerateReferenceCode(now),
            CenterName = centerName.Trim(),
            OrganizationType = string.IsNullOrWhiteSpace(organizationType) ? "Other" : organizationType.Trim(),
            ExpectedStudents = expectedStudents,
            Province = province.Trim(),
            Website = string.IsNullOrWhiteSpace(website) ? null : website.Trim(),
            DesiredSlug = normalizedSlug,
            RepresentativeName = representativeName.Trim(),
            RepresentativeEmail = trimmedEmail,
            NormalizedEmail = User.NormalizeEmail(trimmedEmail),
            RepresentativePhone = representativePhone.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            PreferredLocale = string.Equals(preferredLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi",
            TermsVersion = termsVersion.Trim(),
            TermsAcceptedAt = now,
            Status = TenantSignupStatus.PendingEmailVerification,
            VerificationTokenHash = verificationTokenHash,
            VerificationTokenExpiresAt = now.AddHours(24),
            VerificationResendCount = 0,
            LastVerificationSentAt = now,
        };
    }

    public void RefreshVerificationToken(string newTokenHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newTokenHash);
        if (Status != TenantSignupStatus.PendingEmailVerification)
        {
            throw new DomainException("Verification email can only be resent while pending email verification.");
        }

        if (VerificationResendCount >= MaxVerificationResends)
        {
            throw new DomainException("Maximum verification email resend attempts reached.");
        }

        VerificationTokenHash = newTokenHash;
        VerificationTokenExpiresAt = now.AddHours(24);
        VerificationResendCount++;
        LastVerificationSentAt = now;
    }

    public void VerifyEmail(DateTimeOffset now)
    {
        if (Status != TenantSignupStatus.PendingEmailVerification)
        {
            throw new DomainException($"Cannot verify email when signup request status is '{Status}'.");
        }

        if (VerificationTokenExpiresAt <= now)
        {
            Status = TenantSignupStatus.Expired;
            throw new DomainException("Verification link has expired. Please request a new link or submit again.");
        }

        Status = TenantSignupStatus.PendingApproval;
    }

    public void Approve(Guid tenantId, TenantPlanType planType, Guid? reviewerId, DateTimeOffset now)
    {
        if (Status != TenantSignupStatus.PendingApproval)
        {
            throw new DomainException($"Only PendingApproval requests can be approved (current: '{Status}').");
        }

        Status = TenantSignupStatus.Approved;
        ApprovedTenantId = tenantId;
        ApprovedPlanType = planType;
        ReviewedByUserId = reviewerId;
        ReviewedAt = now;
        RejectionReason = null;
    }

    public void Reject(string reason, Guid? reviewerId, DateTimeOffset now)
    {
        if (Status != TenantSignupStatus.PendingApproval)
        {
            throw new DomainException($"Only PendingApproval requests can be rejected (current: '{Status}').");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Status = TenantSignupStatus.Rejected;
        RejectionReason = reason.Trim();
        ReviewedByUserId = reviewerId;
        ReviewedAt = now;
    }

    public void MarkExpired(DateTimeOffset now)
    {
        if (Status != TenantSignupStatus.PendingEmailVerification)
        {
            return;
        }

        Status = TenantSignupStatus.Expired;
        ReviewedAt = now;
    }
}

/// <summary>Audit trail of every status transition on a <see cref="TenantSignupRequest"/>.</summary>
public sealed class TenantSignupStatusHistory : Entity
{
    private TenantSignupStatusHistory()
    {
    }

    public Guid SignupRequestId { get; private set; }

    public TenantSignupStatus FromStatus { get; private set; }

    public TenantSignupStatus ToStatus { get; private set; }

    public string? Reason { get; private set; }

    public Guid? ChangedByUserId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static TenantSignupStatusHistory Create(
        Guid signupRequestId,
        TenantSignupStatus fromStatus,
        TenantSignupStatus toStatus,
        string? reason,
        Guid? changedByUserId,
        DateTimeOffset occurredAt) =>
        new()
        {
            SignupRequestId = signupRequestId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            ChangedByUserId = changedByUserId,
            OccurredAt = occurredAt,
        };
}
