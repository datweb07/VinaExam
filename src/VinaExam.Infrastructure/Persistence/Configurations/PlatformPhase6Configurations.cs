using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class PlatformPartnerConfiguration : IEntityTypeConfiguration<PlatformPartner>
{
    public void Configure(EntityTypeBuilder<PlatformPartner> builder)
    {
        builder.ToTable("PlatformPartners");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(40);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(160);
        builder.Property(x => x.ContactEmail).IsRequired().HasMaxLength(200);
        builder.Property(x => x.CommissionPercent).HasPrecision(5, 2);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class PartnerReferralCommissionConfiguration : IEntityTypeConfiguration<PartnerReferralCommission>
{
    public void Configure(EntityTypeBuilder<PartnerReferralCommission> builder)
    {
        builder.ToTable("PartnerReferralCommissions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TenantSlug).IsRequired().HasMaxLength(120);
        builder.Property(x => x.InvoiceAmountVnd).HasPrecision(18, 2);
        builder.Property(x => x.CommissionRatePercent).HasPrecision(5, 2);
        builder.Property(x => x.CommissionAmountVnd).HasPrecision(18, 2);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.HasIndex(x => new { x.PartnerId, x.CreatedAt });
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class PlatformSupportTicketConfiguration : IEntityTypeConfiguration<PlatformSupportTicket>
{
    public void Configure(EntityTypeBuilder<PlatformSupportTicket> builder)
    {
        builder.ToTable("PlatformSupportTickets");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TicketCode).IsRequired().HasMaxLength(32);
        builder.Property(x => x.TenantSlug).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Subject).IsRequired().HasMaxLength(240);
        builder.Property(x => x.Category).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Priority).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.ReporterEmail).IsRequired().HasMaxLength(200);
        builder.Property(x => x.AssignedToEmail).HasMaxLength(200);
        builder.HasIndex(x => x.TicketCode).IsUnique();
        builder.HasIndex(x => new { x.Status, x.UpdatedAt });
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class PlatformSupportTicketMessageConfiguration : IEntityTypeConfiguration<PlatformSupportTicketMessage>
{
    public void Configure(EntityTypeBuilder<PlatformSupportTicketMessage> builder)
    {
        builder.ToTable("PlatformSupportTicketMessages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AuthorEmail).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Body).IsRequired().HasMaxLength(4000);
        builder.HasIndex(x => new { x.TicketId, x.CreatedAt });
    }
}

internal sealed class TenantCustomDomainConfiguration : IEntityTypeConfiguration<TenantCustomDomain>
{
    public void Configure(EntityTypeBuilder<TenantCustomDomain> builder)
    {
        builder.ToTable("TenantCustomDomains");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Hostname).IsRequired().HasMaxLength(253);
        builder.Property(x => x.VerificationToken).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.TlsMode).IsRequired().HasMaxLength(64);
        builder.Property(x => x.FailureReason).HasMaxLength(500);
        builder.HasIndex(x => x.Hostname).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class PlatformBackupRecordConfiguration : IEntityTypeConfiguration<PlatformBackupRecord>
{
    public void Configure(EntityTypeBuilder<PlatformBackupRecord> builder)
    {
        builder.ToTable("PlatformBackupRecords");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).IsRequired().HasMaxLength(80);
        builder.Property(x => x.Environment).IsRequired().HasMaxLength(40);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.StorageLocation).HasMaxLength(300);
        builder.Property(x => x.ChecksumSha256).HasMaxLength(128);
        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);
        builder.HasIndex(x => x.RecordedAt);
    }
}

internal sealed class PlatformRestoreDrillLogConfiguration : IEntityTypeConfiguration<PlatformRestoreDrillLog>
{
    public void Configure(EntityTypeBuilder<PlatformRestoreDrillLog> builder)
    {
        builder.ToTable("PlatformRestoreDrillLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PerformedByEmail).IsRequired().HasMaxLength(200);
        builder.Property(x => x.TargetEnvironment).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Notes).IsRequired().HasMaxLength(2000);
        builder.HasIndex(x => x.PerformedAt);
    }
}

internal sealed class PlatformStatusIncidentConfiguration : IEntityTypeConfiguration<PlatformStatusIncident>
{
    public void Configure(EntityTypeBuilder<PlatformStatusIncident> builder)
    {
        builder.ToTable("PlatformStatusIncidents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(240);
        builder.Property(x => x.Component).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Severity).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.State).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Message).IsRequired().HasMaxLength(2000);
        builder.Property(x => x.CreatedByEmail).IsRequired().HasMaxLength(200);
        builder.HasIndex(x => new { x.IsPublic, x.CreatedAt });
    }
}
