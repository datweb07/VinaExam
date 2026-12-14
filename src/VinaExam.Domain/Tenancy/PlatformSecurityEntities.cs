using System.Security.Cryptography;
using System.Text;
using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

/// <summary>
/// Audited, time-boxed support impersonation session (ADR-040).
/// Read-only by default, requires tenant opt-in, ticket code, and reason; never issues refresh tokens.
/// </summary>
public sealed class SupportAccessSession : Entity
{
    public const int MaxSessionMinutes = 30;

    private SupportAccessSession()
    {
    }

    public Guid ImpersonatorUserId { get; private set; }

    public string ImpersonatorEmail { get; private set; } = string.Empty;

    public Guid TargetTenantId { get; private set; }

    public string TargetTenantSlug { get; private set; } = string.Empty;

    public Guid TargetAdminUserId { get; private set; }

    public string TargetAdminEmail { get; private set; } = string.Empty;

    public string Reason { get; private set; } = string.Empty;

    public string TicketCode { get; private set; } = string.Empty;

    public bool IsReadOnly { get; private set; } = true;

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokedReason { get; private set; }

    public bool IsActiveAt(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public static SupportAccessSession Start(
        Guid impersonatorUserId,
        string impersonatorEmail,
        Guid targetTenantId,
        string targetTenantSlug,
        Guid targetAdminUserId,
        string targetAdminEmail,
        string reason,
        string ticketCode,
        int durationMinutes,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentException.ThrowIfNullOrWhiteSpace(ticketCode);
        var clampedMinutes = Math.Clamp(durationMinutes, 5, MaxSessionMinutes);

        return new SupportAccessSession
        {
            ImpersonatorUserId = impersonatorUserId,
            ImpersonatorEmail = impersonatorEmail.Trim(),
            TargetTenantId = targetTenantId,
            TargetTenantSlug = targetTenantSlug.Trim(),
            TargetAdminUserId = targetAdminUserId,
            TargetAdminEmail = targetAdminEmail.Trim(),
            Reason = reason.Trim(),
            TicketCode = ticketCode.Trim(),
            IsReadOnly = true,
            StartedAt = now,
            ExpiresAt = now.AddMinutes(clampedMinutes),
        };
    }

    public void ElevateToWrite() => IsReadOnly = false;

    public void Extend(int extraMinutes, DateTimeOffset now)
    {
        if (RevokedAt.HasValue)
        {
            throw new DomainException("Cannot extend a revoked support access session.");
        }

        var clamped = Math.Clamp(extraMinutes, 5, MaxSessionMinutes);
        var baseTime = ExpiresAt > now ? ExpiresAt : now;
        ExpiresAt = baseTime.AddMinutes(clamped);
    }

    public void Revoke(string reason, DateTimeOffset now)
    {
        if (RevokedAt.HasValue)
        {
            return;
        }

        RevokedAt = now;
        RevokedReason = string.IsNullOrWhiteSpace(reason) ? "Revoked" : reason.Trim();
    }
}

/// <summary>Tracks SuperAdmin resolution notes on platform security center events.</summary>
public sealed class PlatformSecurityResolution : Entity
{
    private PlatformSecurityResolution()
    {
    }

    public Guid AuditLogId { get; private set; }

    public string ResolutionNote { get; private set; } = string.Empty;

    public string ResolvedByEmail { get; private set; } = string.Empty;

    public DateTimeOffset ResolvedAt { get; private set; }

    public static PlatformSecurityResolution Create(
        Guid auditLogId,
        string resolutionNote,
        string resolvedByEmail,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resolutionNote);
        return new PlatformSecurityResolution
        {
            AuditLogId = auditLogId,
            ResolutionNote = resolutionNote.Trim(),
            ResolvedByEmail = string.IsNullOrWhiteSpace(resolvedByEmail) ? "superadmin" : resolvedByEmail.Trim(),
            ResolvedAt = now,
        };
    }
}

public enum LegalDocumentType
{
    Terms = 1,
    Privacy = 2,
    BillingTerms = 3,
    Dpa = 4,
    Cookies = 5,
}

/// <summary>Versioned platform legal document (Terms, Privacy, Billing Terms, DPA, Cookies).</summary>
public sealed class LegalDocumentVersion : Entity
{
    private LegalDocumentVersion()
    {
    }

    public LegalDocumentType DocType { get; private set; }

    public string Version { get; private set; } = string.Empty;

    public string Summary { get; private set; } = string.Empty;

    public DateTimeOffset EffectiveAt { get; private set; }

    public bool RequiresReconsent { get; private set; }

    public bool IsActive { get; private set; } = true;

    public string CreatedByEmail { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static LegalDocumentVersion Create(
        LegalDocumentType docType,
        string version,
        string summary,
        DateTimeOffset effectiveAt,
        bool requiresReconsent,
        string createdByEmail,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);

        return new LegalDocumentVersion
        {
            DocType = docType,
            Version = version.Trim(),
            Summary = summary.Trim(),
            EffectiveAt = effectiveAt,
            RequiresReconsent = requiresReconsent,
            IsActive = true,
            CreatedByEmail = string.IsNullOrWhiteSpace(createdByEmail) ? "superadmin" : createdByEmail.Trim(),
            CreatedAt = now,
        };
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>Records when a tenant's Admin accepted a specific legal document version.</summary>
public sealed class TenantLegalConsent : Entity
{
    private TenantLegalConsent()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid DocumentVersionId { get; private set; }

    public LegalDocumentType DocType { get; private set; }

    public string Version { get; private set; } = string.Empty;

    public Guid? AcceptedByUserId { get; private set; }

    public string AcceptedByEmail { get; private set; } = string.Empty;

    public DateTimeOffset AcceptedAt { get; private set; }

    public string? IpAddress { get; private set; }

    public static TenantLegalConsent Record(
        Guid tenantId,
        LegalDocumentVersion docVersion,
        Guid? acceptedByUserId,
        string acceptedByEmail,
        string? ipAddress,
        DateTimeOffset now) =>
        new()
        {
            TenantId = tenantId,
            DocumentVersionId = docVersion.Id,
            DocType = docVersion.DocType,
            Version = docVersion.Version,
            AcceptedByUserId = acceptedByUserId,
            AcceptedByEmail = string.IsNullOrWhiteSpace(acceptedByEmail) ? "admin" : acceptedByEmail.Trim(),
            AcceptedAt = now,
            IpAddress = ipAddress,
        };
}

/// <summary>
/// Append-only tamper-evident platform audit chain entry with SHA-256 hash chaining (ADR-042).
/// </summary>
public sealed class PlatformAuditChainEntry : Entity
{
    public const string GenesisHash = "0000000000000000000000000000000000000000000000000000000000000000";

    private PlatformAuditChainEntry()
    {
    }

    public long SequenceNumber { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string ActorEmail { get; private set; } = string.Empty;

    public string EntityName { get; private set; } = string.Empty;

    public string EntityId { get; private set; } = string.Empty;

    public string PayloadSummary { get; private set; } = string.Empty;

    public string PreviousHash { get; private set; } = GenesisHash;

    public string EntryHash { get; private set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; private set; }

    public static PlatformAuditChainEntry Append(
        long sequenceNumber,
        string action,
        string actorEmail,
        string entityName,
        string entityId,
        string payloadSummary,
        string previousHash,
        DateTimeOffset occurredAt)
    {
        var prev = string.IsNullOrWhiteSpace(previousHash) ? GenesisHash : previousHash.Trim();
        var summary = payloadSummary.Length > 1000 ? payloadSummary[..1000] : payloadSummary;
        var hash = ComputeHash(sequenceNumber, action, actorEmail, entityName, entityId, summary, prev, occurredAt);

        return new PlatformAuditChainEntry
        {
            SequenceNumber = sequenceNumber,
            Action = action.Trim(),
            ActorEmail = string.IsNullOrWhiteSpace(actorEmail) ? "system" : actorEmail.Trim(),
            EntityName = entityName.Trim(),
            EntityId = entityId.Trim(),
            PayloadSummary = summary,
            PreviousHash = prev,
            EntryHash = hash,
            OccurredAt = occurredAt,
        };
    }

    public static string ComputeHash(
        long sequenceNumber,
        string action,
        string actorEmail,
        string entityName,
        string entityId,
        string payloadSummary,
        string previousHash,
        DateTimeOffset occurredAt)
    {
        var canonical = $"{sequenceNumber}|{action.Trim()}|{actorEmail.Trim()}|{entityName.Trim()}|{entityId.Trim()}|{payloadSummary}|{previousHash}|{occurredAt.ToUnixTimeMilliseconds()}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static bool VerifyChain(IReadOnlyList<PlatformAuditChainEntry> orderedEntries, out long? brokenAtSequence)
    {
        var expectedPrev = GenesisHash;
        foreach (var entry in orderedEntries)
        {
            if (!string.Equals(entry.PreviousHash, expectedPrev, StringComparison.OrdinalIgnoreCase))
            {
                brokenAtSequence = entry.SequenceNumber;
                return false;
            }

            var recomputed = ComputeHash(
                entry.SequenceNumber,
                entry.Action,
                entry.ActorEmail,
                entry.EntityName,
                entry.EntityId,
                entry.PayloadSummary,
                entry.PreviousHash,
                entry.OccurredAt);

            if (!string.Equals(entry.EntryHash, recomputed, StringComparison.OrdinalIgnoreCase))
            {
                brokenAtSequence = entry.SequenceNumber;
                return false;
            }

            expectedPrev = entry.EntryHash;
        }

        brokenAtSequence = null;
        return true;
    }
}
