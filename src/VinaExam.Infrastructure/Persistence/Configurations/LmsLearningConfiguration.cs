using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Lms;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class ClassAnnouncementConfiguration : IEntityTypeConfiguration<ClassAnnouncement>
{
    public void Configure(EntityTypeBuilder<ClassAnnouncement> builder)
    {
        builder.ToTable("ClassAnnouncements");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Title).HasMaxLength(250).IsRequired();
        builder.Property(a => a.Content).HasMaxLength(4000).IsRequired();
        builder.HasIndex(a => new { a.TenantId, a.ClassGroupId, a.IsPinned, a.CreatedAt });
    }
}

internal sealed class LearningMaterialConfiguration : IEntityTypeConfiguration<LearningMaterial>
{
    public void Configure(EntityTypeBuilder<LearningMaterial> builder)
    {
        builder.ToTable("LearningMaterials");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.ChapterName).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Title).HasMaxLength(250).IsRequired();
        builder.Property(m => m.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(m => m.Url).HasMaxLength(1000).IsRequired();
        builder.Property(m => m.Description).HasMaxLength(1000);
        builder.HasIndex(m => new { m.TenantId, m.ClassGroupId, m.ChapterName });
    }
}

internal sealed class AssignmentConfiguration : IEntityTypeConfiguration<Assignment>
{
    public void Configure(EntityTypeBuilder<Assignment> builder)
    {
        builder.ToTable("Assignments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Title).HasMaxLength(250).IsRequired();
        builder.Property(a => a.Description).HasMaxLength(4000);
        builder.Property(a => a.MaxScore).HasPrecision(10, 2);
        builder.HasIndex(a => new { a.TenantId, a.ClassGroupId, a.DueAt });
    }
}

internal sealed class AssignmentSubmissionConfiguration : IEntityTypeConfiguration<AssignmentSubmission>
{
    public void Configure(EntityTypeBuilder<AssignmentSubmission> builder)
    {
        builder.ToTable("AssignmentSubmissions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.TextContent).HasMaxLength(8000);
        builder.Property(s => s.FileUrl).HasMaxLength(1000);
        builder.Property(s => s.Feedback).HasMaxLength(2000);
        builder.Property(s => s.Score).HasPrecision(10, 2);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(s => new { s.TenantId, s.AssignmentId, s.StudentId }).IsUnique();
    }
}

internal sealed class GradebookWeightConfigConfiguration : IEntityTypeConfiguration<GradebookWeightConfig>
{
    public void Configure(EntityTypeBuilder<GradebookWeightConfig> builder)
    {
        builder.ToTable("GradebookWeightConfigs");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.AttendanceWeight).HasPrecision(5, 2);
        builder.Property(w => w.AssignmentWeight).HasPrecision(5, 2);
        builder.Property(w => w.ExamWeight).HasPrecision(5, 2);
        builder.Property(w => w.ProgressWeight).HasPrecision(5, 2);
        builder.HasIndex(w => new { w.TenantId, w.ClassGroupId }).IsUnique();
    }
}
