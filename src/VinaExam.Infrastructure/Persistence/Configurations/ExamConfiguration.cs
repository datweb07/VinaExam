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
        builder.Property(e => e.ScoringMethod).HasConversion<string>().HasMaxLength(32).IsRequired().HasDefaultValue(AttemptScoringMethod.Highest);
        builder.Property(e => e.AccessCode).HasMaxLength(64);
        builder.Property(e => e.IsArchived).HasDefaultValue(false);
        builder.Property(e => e.IsTemplate).HasDefaultValue(false);
        builder.Property(e => e.RequireScreenProctoring).HasDefaultValue(false);
        builder.Property(e => e.CooldownMinutes).HasDefaultValue(0);

        builder.HasIndex(e => new { e.TenantId, e.SubjectId, e.IsPublished });
        builder.HasIndex(e => new { e.TenantId, e.IsPublished, e.IsArchived, e.StartsAt })
            .HasFilter("\"IsPublished\" = true AND \"IsArchived\" = false AND \"StartsAt\" IS NOT NULL")
            .HasDatabaseName("IX_Exams_TenantId_UpcomingReminder_Partial");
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

        builder.HasMany(e => e.Sections).WithOne().HasForeignKey(s => s.ExamId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(e => e.Sections).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(e => e.FixedQuestions).WithOne().HasForeignKey(q => q.ExamId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(e => e.FixedQuestions).UsePropertyAccessMode(PropertyAccessMode.Field);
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

internal sealed class ExamAssignmentConfiguration : IEntityTypeConfiguration<ExamAssignment>
{
    public void Configure(EntityTypeBuilder<ExamAssignment> builder)
    {
        builder.ToTable("ExamAssignments");
        builder.HasKey(a => a.Id);

        builder.HasIndex(a => new { a.TenantId, a.ExamId, a.ClassGroupId })
            .IsUnique()
            .HasFilter("\"ClassGroupId\" IS NOT NULL")
            .HasDatabaseName("IX_ExamAssignments_TenantId_ExamId_ClassGroupId_Unique");

        builder.HasIndex(a => new { a.TenantId, a.ExamId, a.StudentId })
            .IsUnique()
            .HasFilter("\"StudentId\" IS NOT NULL")
            .HasDatabaseName("IX_ExamAssignments_TenantId_ExamId_StudentId_Unique");

        builder.HasIndex(a => new { a.TenantId, a.ClassGroupId });
        builder.HasIndex(a => new { a.TenantId, a.StudentId });

        builder.HasOne(a => a.Exam)
            .WithMany()
            .HasForeignKey(a => a.ExamId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ExamReminderDispatchConfiguration : IEntityTypeConfiguration<ExamReminderDispatch>
{
    public void Configure(EntityTypeBuilder<ExamReminderDispatch> builder)
    {
        builder.ToTable("ExamReminderDispatches");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.ReminderKind)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.HasIndex(d => new { d.TenantId, d.ExamId, d.StudentId, d.ReminderKind }).IsUnique();
    }
}

internal sealed class RegradeRunConfiguration : IEntityTypeConfiguration<RegradeRun>
{
    public void Configure(EntityTypeBuilder<RegradeRun> builder)
    {
        builder.ToTable("RegradeRuns");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Action).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(r => r.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(r => r.NewCorrectOptionIdsCsv).HasMaxLength(1000);
        builder.Property(r => r.SummaryJson).HasMaxLength(16000).IsRequired();
        builder.Property(r => r.IdempotencyKey).HasMaxLength(128);

        builder.HasIndex(r => new { r.TenantId, r.ExamId, r.TriggeredAt })
            .IsDescending(false, false, true);
        builder.HasIndex(r => new { r.TenantId, r.IdempotencyKey })
            .IsUnique()
            .HasFilter("\"IdempotencyKey\" IS NOT NULL")
            .HasDatabaseName("IX_RegradeRuns_TenantId_IdempotencyKey_Unique");
    }
}
