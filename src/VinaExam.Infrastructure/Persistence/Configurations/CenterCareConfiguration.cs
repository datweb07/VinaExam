using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Operations;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class StudentRecordConfiguration : IEntityTypeConfiguration<StudentRecord>
{
    public void Configure(EntityTypeBuilder<StudentRecord> builder)
    {
        builder.ToTable("StudentRecords");
        builder.Property(x => x.StudentCode).HasMaxLength(40);
        builder.Property(x => x.Phone).HasMaxLength(32);
        builder.Property(x => x.School).HasMaxLength(200);
        builder.Property(x => x.Grade).HasMaxLength(40);
        builder.Property(x => x.GuardianName).HasMaxLength(200);
        builder.Property(x => x.GuardianPhone).HasMaxLength(32);
        builder.Property(x => x.EmergencyContactName).HasMaxLength(200);
        builder.Property(x => x.EmergencyContactPhone).HasMaxLength(32);
        builder.HasIndex(x => new { x.TenantId, x.StudentId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.StudentCode }).IsUnique().HasFilter("\"StudentCode\" IS NOT NULL");
    }
}

internal sealed class LeadActivityConfiguration : IEntityTypeConfiguration<LeadActivity>
{
    public void Configure(EntityTypeBuilder<LeadActivity> builder)
    {
        builder.ToTable("LeadActivities");
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Content).HasMaxLength(2000);
        builder.HasIndex(x => new { x.TenantId, x.LeadId, x.CreatedAt });
    }
}

internal sealed class CashVoucherConfiguration : IEntityTypeConfiguration<CashVoucher>
{
    public void Configure(EntityTypeBuilder<CashVoucher> builder)
    {
        builder.ToTable("CashVouchers");
        builder.Property(x => x.Code).HasMaxLength(32);
        builder.Property(x => x.Direction).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.Category).HasMaxLength(100);
        builder.Property(x => x.Amount).HasPrecision(18, 0);
        builder.Property(x => x.Counterparty).HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.VoidReason).HasMaxLength(500);
        builder.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.OccurredOn });
    }
}

internal sealed class ConsentFormConfiguration : IEntityTypeConfiguration<ConsentForm>
{
    public void Configure(EntityTypeBuilder<ConsentForm> builder)
    {
        builder.ToTable("ConsentForms");
        builder.Property(x => x.Title).HasMaxLength(200);
        builder.Property(x => x.Body).HasMaxLength(4000);
        builder.Property(x => x.Purpose).HasMaxLength(1000);
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId });
    }
}

internal sealed class ConsentFormResponseConfiguration : IEntityTypeConfiguration<ConsentFormResponse>
{
    public void Configure(EntityTypeBuilder<ConsentFormResponse> builder)
    {
        builder.ToTable("ConsentFormResponses");
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.HasIndex(x => new { x.TenantId, x.ConsentFormId, x.StudentId, x.RespondedAt });
        builder.HasOne<ConsentForm>().WithMany().HasForeignKey(x => x.ConsentFormId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CenterFeedbackConfiguration : IEntityTypeConfiguration<CenterFeedback>
{
    public void Configure(EntityTypeBuilder<CenterFeedback> builder)
    {
        builder.ToTable("CenterFeedbacks");
        builder.Property(x => x.Subject).HasMaxLength(200);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(x => new { x.TenantId, x.Status, x.LastMessageAt });
        builder.HasIndex(x => new { x.TenantId, x.ParentUserId });
    }
}

internal sealed class CenterFeedbackMessageConfiguration : IEntityTypeConfiguration<CenterFeedbackMessage>
{
    public void Configure(EntityTypeBuilder<CenterFeedbackMessage> builder)
    {
        builder.ToTable("CenterFeedbackMessages");
        builder.Property(x => x.Body).HasMaxLength(4000);
        builder.HasIndex(x => new { x.TenantId, x.FeedbackId, x.SentAt });
        builder.HasOne<CenterFeedback>().WithMany().HasForeignKey(x => x.FeedbackId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ChildAlertRuleConfiguration : IEntityTypeConfiguration<ChildAlertRule>
{
    public void Configure(EntityTypeBuilder<ChildAlertRule> builder)
    {
        builder.ToTable("ChildAlertRules");
        builder.HasIndex(x => new { x.TenantId, x.ParentUserId, x.StudentId }).IsUnique();
        builder.HasIndex(x => x.UnsubscribeToken).IsUnique();
    }
}

internal sealed class ChildAlertLogConfiguration : IEntityTypeConfiguration<ChildAlertLog>
{
    public void Configure(EntityTypeBuilder<ChildAlertLog> builder)
    {
        builder.ToTable("ChildAlertLogs");
        builder.Property(x => x.EventKey).HasMaxLength(120);
        builder.HasIndex(x => new { x.TenantId, x.RuleId, x.EventKey }).IsUnique();
    }
}

internal sealed class CourseCertificateRuleConfiguration : IEntityTypeConfiguration<CourseCertificateRule>
{
    public void Configure(EntityTypeBuilder<CourseCertificateRule> builder)
    {
        builder.ToTable("CourseCertificateRules");
        builder.Property(x => x.MinAverageScore).HasPrecision(5, 2);
        builder.HasIndex(x => new { x.TenantId, x.CourseId }).IsUnique();
    }
}

internal sealed class CourseCertificateConfiguration : IEntityTypeConfiguration<CourseCertificate>
{
    public void Configure(EntityTypeBuilder<CourseCertificate> builder)
    {
        builder.ToTable("CourseCertificates");
        builder.Property(x => x.Code).HasMaxLength(32);
        builder.Property(x => x.StudentName).HasMaxLength(200);
        builder.Property(x => x.CourseName).HasMaxLength(200);
        builder.Property(x => x.RevokeReason).HasMaxLength(500);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.StudentId });
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.StudentId }).IsUnique().HasFilter("\"RevokedAt\" IS NULL");
    }
}

internal sealed class ReleaseNoteConfiguration : IEntityTypeConfiguration<ReleaseNote>
{
    public void Configure(EntityTypeBuilder<ReleaseNote> builder)
    {
        builder.ToTable("ReleaseNotes");
        builder.Property(x => x.Version).HasMaxLength(32);
        builder.Property(x => x.TitleVi).HasMaxLength(200);
        builder.Property(x => x.TitleEn).HasMaxLength(200);
        builder.Property(x => x.BodyVi).HasMaxLength(4000);
        builder.Property(x => x.BodyEn).HasMaxLength(4000);
        builder.Property(x => x.Roles).HasMaxLength(100);
        builder.HasIndex(x => x.PublishedAt);
    }
}

internal sealed class AdmissionPageConfiguration : IEntityTypeConfiguration<AdmissionPage>
{
    public void Configure(EntityTypeBuilder<AdmissionPage> builder)
    {
        builder.ToTable("AdmissionPages");
        builder.Property(x => x.Introduction).HasMaxLength(4000);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.Phone).HasMaxLength(32);
        builder.HasIndex(x => x.TenantId).IsUnique();
    }
}
