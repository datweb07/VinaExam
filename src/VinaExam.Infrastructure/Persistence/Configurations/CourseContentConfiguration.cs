using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Lms;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class ClassContentLayoutConfiguration : IEntityTypeConfiguration<ClassContentLayout>
{
    public void Configure(EntityTypeBuilder<ClassContentLayout> builder)
    {
        builder.ToTable("ClassContentLayouts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId }).IsUnique();
    }
}

internal sealed class ClassContentSectionConfiguration : IEntityTypeConfiguration<ClassContentSection>
{
    public void Configure(EntityTypeBuilder<ClassContentSection> builder)
    {
        builder.ToTable("ClassContentSections");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(ClassContentSection.MaxTitleLength).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.SortOrder });
        builder.HasOne<ClassGroup>().WithMany().HasForeignKey(x => x.ClassGroupId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClassContentItemConfiguration : IEntityTypeConfiguration<ClassContentItem>
{
    public void Configure(EntityTypeBuilder<ClassContentItem> builder)
    {
        builder.ToTable("ClassContentItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Visibility).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.CompletionRule).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.TemplateHash).HasMaxLength(64);
        builder.Property(x => x.CompletionMinScore).HasPrecision(10, 2);
        builder.Property(x => x.Title).HasMaxLength(ClassContentItem.MaxTitleLength);
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.SectionId, x.SortOrder });

        // A record appears at most once per class layout; also the lookup used by learner visibility checks.
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.Type, x.ReferenceId })
            .IsUnique()
            .HasFilter("\"ReferenceId\" IS NOT NULL AND NOT \"IsDeleted\"");
        builder.HasIndex(x => x.ReferenceId);
        builder.HasOne<ClassContentSection>().WithMany().HasForeignKey(x => x.SectionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ContentItemPrerequisiteConfiguration : IEntityTypeConfiguration<ContentItemPrerequisite>
{
    public void Configure(EntityTypeBuilder<ContentItemPrerequisite> builder)
    {
        builder.ToTable("ContentItemPrerequisites");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MinScore).HasPrecision(10, 2);
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId });
        builder.HasOne<ClassContentItem>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CourseContentTemplateConfiguration : IEntityTypeConfiguration<CourseContentTemplate>
{
    public void Configure(EntityTypeBuilder<CourseContentTemplate> builder)
    {
        builder.ToTable("CourseContentTemplates");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.SnapshotJson).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.TenantId, x.CourseId }).IsUnique().HasFilter("NOT \"IsDeleted\"");
        builder.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class StudentCoursePreferenceConfiguration : IEntityTypeConfiguration<StudentCoursePreference>
{
    public void Configure(EntityTypeBuilder<StudentCoursePreference> builder)
    {
        builder.ToTable("StudentCoursePreferences");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.ClassGroupId }).IsUnique();
    }
}

internal sealed class FileAssetConfiguration : IEntityTypeConfiguration<FileAsset>
{
    public void Configure(EntityTypeBuilder<FileAsset> builder)
    {
        builder.ToTable("FileAssets");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Sha256Hash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.UploadedByUserId, x.CreatedAt });
    }
}

internal sealed class FileAssetUsageConfiguration : IEntityTypeConfiguration<FileAssetUsage>
{
    public void Configure(EntityTypeBuilder<FileAssetUsage> builder)
    {
        builder.ToTable("FileAssetUsages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OwnerType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.OwnerType, x.OwnerId });
        builder.HasIndex(x => new { x.FileAssetId, x.OwnerType, x.OwnerId }).IsUnique();
        builder.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.FileAssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssignmentSubmissionVersionConfiguration : IEntityTypeConfiguration<AssignmentSubmissionVersion>
{
    public void Configure(EntityTypeBuilder<AssignmentSubmissionVersion> builder)
    {
        builder.ToTable("AssignmentSubmissionVersions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FilesJson).HasColumnType("jsonb").IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.AssignmentId, x.StudentId, x.VersionNumber }).IsUnique();
    }
}

internal sealed class AssignmentOverrideConfiguration : IEntityTypeConfiguration<AssignmentOverride>
{
    public void Configure(EntityTypeBuilder<AssignmentOverride> builder)
    {
        builder.ToTable("AssignmentOverrides");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.TenantId, x.AssignmentId, x.StudentId }).IsUnique().HasFilter("\"StudentId\" IS NOT NULL");
        builder.HasIndex(x => new { x.TenantId, x.AssignmentId, x.StudyGroupId }).IsUnique().HasFilter("\"StudyGroupId\" IS NOT NULL");
        builder.HasOne<Assignment>().WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SubmissionCommentConfiguration : IEntityTypeConfiguration<SubmissionComment>
{
    public void Configure(EntityTypeBuilder<SubmissionComment> builder)
    {
        builder.ToTable("SubmissionComments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Body).HasMaxLength(SubmissionComment.MaxBodyLength).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.AssignmentId, x.StudentId, x.CreatedAt });
        builder.HasOne<Assignment>().WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Cascade);
    }
}
