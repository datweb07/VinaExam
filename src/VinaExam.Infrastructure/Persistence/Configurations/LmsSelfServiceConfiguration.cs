using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Lms;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class StudentMaterialProgressConfiguration : IEntityTypeConfiguration<StudentMaterialProgress>
{
    public void Configure(EntityTypeBuilder<StudentMaterialProgress> builder)
    {
        builder.ToTable("StudentMaterialProgresses");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.LearningMaterialId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.ContentItemId })
            .IsUnique()
            .HasFilter("\"ContentItemId\" IS NOT NULL");
    }
}

internal sealed class ClassDiscussionPostConfiguration : IEntityTypeConfiguration<ClassDiscussionPost>
{
    public void Configure(EntityTypeBuilder<ClassDiscussionPost> builder)
    {
        builder.ToTable("ClassDiscussionPosts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AuthorDisplayName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.AuthorRole).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(240);
        builder.Property(x => x.Content).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.ModerationNote).HasMaxLength(500);
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.CreatedAt });
    }
}

internal sealed class StudentLeaveRequestConfiguration : IEntityTypeConfiguration<StudentLeaveRequest>
{
    public void Configure(EntityTypeBuilder<StudentLeaveRequest> builder)
    {
        builder.ToTable("StudentLeaveRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.AttachmentUrl).HasMaxLength(1000);
        builder.Property(x => x.MakeupPreference).HasMaxLength(500);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.ReviewNote).HasMaxLength(1000);
        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.CreatedAt });
        builder.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt });
    }
}

internal sealed class StudentEnrollmentRequestConfiguration : IEntityTypeConfiguration<StudentEnrollmentRequest>
{
    public void Configure(EntityTypeBuilder<StudentEnrollmentRequest> builder)
    {
        builder.ToTable("StudentEnrollmentRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RequestType).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Reason).HasMaxLength(2000);
        builder.Property(x => x.ReviewNote).HasMaxLength(1000);
        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.CreatedAt });
        builder.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt });
    }
}

internal sealed class ClassFeedbackSurveyConfiguration : IEntityTypeConfiguration<ClassFeedbackSurvey>
{
    public void Configure(EntityTypeBuilder<ClassFeedbackSurvey> builder)
    {
        builder.ToTable("ClassFeedbackSurveys");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StudentHash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Comment).HasMaxLength(2000);
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.StudentHash }).IsUnique();
    }
}
