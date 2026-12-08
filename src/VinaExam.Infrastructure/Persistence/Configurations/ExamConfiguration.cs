using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Exams;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class ExamConfiguration : IEntityTypeConfiguration<Exam>
{
    public void Configure(EntityTypeBuilder<Exam> builder)
    {
        builder.ToTable("Exams");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Title).HasMaxLength(250).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(2000);
        builder.Property(e => e.PassScore).HasPrecision(10, 2);
        builder.Property(e => e.WrongAnswerPenaltyRatio).HasPrecision(5, 2);
        builder.Property(e => e.ResultPolicy).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.AccessCode).HasMaxLength(64);

        builder.HasIndex(e => new { e.TenantId, e.SubjectId, e.IsPublished });
        builder.HasIndex(e => new { e.TenantId, e.CreatedByTeacherId });
        builder.HasIndex(e => new { e.TenantId, e.IsPublished, e.CreatedAt, e.Id })
            .IsDescending(false, false, true, true);
        builder.HasIndex(e => new { e.TenantId, e.CreatedAt, e.Id })
            .IsDescending(false, true, true);
        builder.HasIndex(e => new { e.TenantId, e.AssignedClassGroupId });
        builder.HasIndex(e => new { e.TenantId, e.DeletedAt })
            .IsDescending(false, true)
            .HasFilter("\"IsDeleted\" = true")
            .HasDatabaseName("IX_Exams_TenantId_DeletedAt_Trash_Partial");

        builder.HasOne(e => e.Subject)
            .WithMany()
            .HasForeignKey(e => e.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(e => e.MatrixRules)
            .WithOne()
            .HasForeignKey(r => r.ExamId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(e => e.MatrixRules).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ExamMatrixRuleConfiguration : IEntityTypeConfiguration<ExamMatrixRule>
{
    public void Configure(EntityTypeBuilder<ExamMatrixRule> builder)
    {
        builder.ToTable("ExamMatrixRules");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Difficulty)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(r => r.PointsPerQuestion).HasPrecision(10, 2);

        builder.HasIndex(r => new { r.TenantId, r.ExamId, r.TopicId, r.Difficulty }).IsUnique();

        builder.HasOne(r => r.Topic)
            .WithMany()
            .HasForeignKey(r => r.TopicId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ExamAccommodationConfiguration : IEntityTypeConfiguration<ExamAccommodation>
{
    public void Configure(EntityTypeBuilder<ExamAccommodation> builder)
    {
        builder.ToTable("ExamAccommodations");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Reason).HasMaxLength(500);
        builder.HasIndex(a => new { a.TenantId, a.ExamId, a.StudentId }).IsUnique();
    }
}
