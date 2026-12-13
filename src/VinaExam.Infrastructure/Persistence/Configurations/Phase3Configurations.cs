using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Operations;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("Branches");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.Phone).HasMaxLength(32);
        builder.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.TenantId, x.IsActive });
    }
}

internal sealed class AdmissionLeadConfiguration : IEntityTypeConfiguration<AdmissionLead>
{
    public void Configure(EntityTypeBuilder<AdmissionLead> builder)
    {
        builder.ToTable("AdmissionLeads");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FullName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Email).HasMaxLength(256);
        builder.Property(x => x.Phone).IsRequired().HasMaxLength(32);
        builder.Property(x => x.Source).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.LostReason).HasMaxLength(500);
        builder.HasIndex(x => new { x.TenantId, x.Status, x.NextFollowUpAt });
        builder.HasIndex(x => new { x.TenantId, x.BranchId });
    }
}

internal sealed class StaffPermissionSetConfiguration : IEntityTypeConfiguration<StaffPermissionSet>
{
    public void Configure(EntityTypeBuilder<StaffPermissionSet> builder)
    {
        builder.ToTable("StaffPermissionSets");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.PermissionsCsv).IsRequired().HasMaxLength(2000);
        builder.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

internal sealed class UserPermissionGrantConfiguration : IEntityTypeConfiguration<UserPermissionGrant>
{
    public void Configure(EntityTypeBuilder<UserPermissionGrant> builder)
    {
        builder.ToTable("UserPermissionGrants");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.PermissionSet)
            .WithMany()
            .HasForeignKey(x => x.PermissionSetId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.TenantId, x.UserId, x.PermissionSetId, x.BranchId }).IsUnique();
    }
}

internal sealed class RecurringBillingScheduleConfiguration : IEntityTypeConfiguration<RecurringBillingSchedule>
{
    public void Configure(EntityTypeBuilder<RecurringBillingSchedule> builder)
    {
        builder.ToTable("RecurringBillingSchedules");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(200);
        builder.Property(x => x.AmountVnd).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.TenantId, x.IsActive, x.NextRunDate });
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId });
    }
}
