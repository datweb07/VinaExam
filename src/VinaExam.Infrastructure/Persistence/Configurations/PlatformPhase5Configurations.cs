using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class SupportAccessSessionConfiguration : IEntityTypeConfiguration<SupportAccessSession>
{
    public void Configure(EntityTypeBuilder<SupportAccessSession> builder)
    {
        builder.ToTable("SupportAccessSessions");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.ImpersonatorEmail).HasMaxLength(256).IsRequired();
        builder.Property(s => s.TargetTenantSlug).HasMaxLength(64).IsRequired();
        builder.Property(s => s.TargetAdminEmail).HasMaxLength(256).IsRequired();
        builder.Property(s => s.Reason).HasMaxLength(500).IsRequired();
        builder.Property(s => s.TicketCode).HasMaxLength(64).IsRequired();
        builder.Property(s => s.RevokedReason).HasMaxLength(300);

        builder.HasIndex(s => new { s.TargetTenantId, s.RevokedAt, s.ExpiresAt });
        builder.HasIndex(s => s.StartedAt);
    }
}

internal sealed class PlatformSecurityResolutionConfiguration : IEntityTypeConfiguration<PlatformSecurityResolution>
{
    public void Configure(EntityTypeBuilder<PlatformSecurityResolution> builder)
    {
        builder.ToTable("PlatformSecurityResolutions");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.ResolutionNote).HasMaxLength(1000).IsRequired();
        builder.Property(r => r.ResolvedByEmail).HasMaxLength(256).IsRequired();

        builder.HasIndex(r => r.AuditLogId).IsUnique();
    }
}

internal sealed class LegalDocumentVersionConfiguration : IEntityTypeConfiguration<LegalDocumentVersion>
{
    public void Configure(EntityTypeBuilder<LegalDocumentVersion> builder)
    {
        builder.ToTable("LegalDocumentVersions");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.DocType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(v => v.Version).HasMaxLength(32).IsRequired();
        builder.Property(v => v.Summary).HasMaxLength(1000).IsRequired();
        builder.Property(v => v.CreatedByEmail).HasMaxLength(256).IsRequired();

        builder.HasIndex(v => new { v.DocType, v.Version }).IsUnique();
    }
}

internal sealed class TenantLegalConsentConfiguration : IEntityTypeConfiguration<TenantLegalConsent>
{
    public void Configure(EntityTypeBuilder<TenantLegalConsent> builder)
    {
        builder.ToTable("TenantLegalConsents");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.DocType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(c => c.Version).HasMaxLength(32).IsRequired();
        builder.Property(c => c.AcceptedByEmail).HasMaxLength(256).IsRequired();
        builder.Property(c => c.IpAddress).HasMaxLength(64);

        builder.HasIndex(c => new { c.TenantId, c.DocumentVersionId }).IsUnique();
    }
}

internal sealed class PlatformAuditChainEntryConfiguration : IEntityTypeConfiguration<PlatformAuditChainEntry>
{
    public void Configure(EntityTypeBuilder<PlatformAuditChainEntry> builder)
    {
        builder.ToTable("PlatformAuditChainEntries");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Action).HasMaxLength(100).IsRequired();
        builder.Property(e => e.ActorEmail).HasMaxLength(256).IsRequired();
        builder.Property(e => e.EntityName).HasMaxLength(100).IsRequired();
        builder.Property(e => e.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(e => e.PayloadSummary).HasMaxLength(1000).IsRequired();
        builder.Property(e => e.PreviousHash).HasMaxLength(64).IsRequired();
        builder.Property(e => e.EntryHash).HasMaxLength(64).IsRequired();

        builder.HasIndex(e => e.SequenceNumber).IsUnique();
    }
}
