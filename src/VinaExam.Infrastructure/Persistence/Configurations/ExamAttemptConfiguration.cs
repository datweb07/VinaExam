using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Attempts;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class ExamAttemptConfiguration : IEntityTypeConfiguration<ExamAttempt>
{
    public void Configure(EntityTypeBuilder<ExamAttempt> builder)
    {
        builder.ToTable("ExamAttempts");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(a => a.Score).HasPrecision(10, 2);
        builder.Property(a => a.MaxScore).HasPrecision(10, 2);
        builder.Property(a => a.ReviewNotes).HasMaxLength(1000);
        builder.Property(a => a.ActiveSessionToken).HasMaxLength(64);
        builder.Property(a => a.LastClientIp).HasMaxLength(64);
        builder.Property(a => a.LastUserAgent).HasMaxLength(300);
        builder.Property(a => a.IncidentNotes).HasMaxLength(2000);
        builder.Property(a => a.ScoreAdjustmentDelta).HasPrecision(10, 2).HasDefaultValue(0m);
        builder.Property(a => a.ScoreAdjustmentReason).HasMaxLength(1000);
        builder.Property(a => a.VerificationCode).HasMaxLength(32);
        builder.Property(a => a.Version).IsRowVersion();

        builder.HasIndex(a => a.VerificationCode)
            .IsUnique()
            .HasFilter("\"VerificationCode\" IS NOT NULL")
            .HasDatabaseName("IX_ExamAttempts_VerificationCode_Unique");

        // Provider-independent single-active-attempt guarantee:
        // ActiveSlot == Guid.Empty while InProgress; set to Id once finalized.
        builder.HasIndex(a => new { a.TenantId, a.ExamId, a.StudentId, a.ActiveSlot }).IsUnique();

        // Hot index for AutoSubmitExpiredAttemptsWorker & analytics.
        builder.HasIndex(a => new { a.TenantId, a.Status, a.ExpiresAt });
        builder.HasIndex(a => new { a.TenantId, a.ExamId, a.Status });
        builder.HasIndex(a => new { a.TenantId, a.StudentId, a.Status, a.SubmittedAt, a.Id })
            .IsDescending(false, false, false, true, true);
        builder.HasIndex(a => new { a.TenantId, a.SuspicionScore, a.ExamId })
            .IsDescending(false, true, false)
            .HasFilter("\"FlaggedForReview\" = true OR \"SuspiciousEventCount\" > 0")
            .HasDatabaseName("IX_ExamAttempts_TenantId_Flagged_Partial");
        builder.HasIndex(a => new { a.Status, a.ExpiresAt, a.Id })
            .HasFilter("\"Status\" = 'InProgress'")
            .HasDatabaseName("IX_ExamAttempts_InProgress_ExpiresAt_Partial");

        builder.HasOne(a => a.Exam)
            .WithMany()
            .HasForeignKey(a => a.ExamId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(a => a.Questions)
            .WithOne()
            .HasForeignKey(q => q.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(a => a.Answers)
            .WithOne()
            .HasForeignKey(ans => ans.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(a => a.SuspiciousActivities)
            .WithOne()
            .HasForeignKey(s => s.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(a => a.Questions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(a => a.Answers).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(a => a.SuspiciousActivities).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class AttemptQuestionConfiguration : IEntityTypeConfiguration<AttemptQuestion>
{
    public void Configure(EntityTypeBuilder<AttemptQuestion> builder)
    {
        builder.ToTable("AttemptQuestions");
        builder.HasKey(q => q.Id);

        builder.Property(q => q.Points).HasPrecision(10, 2);
        builder.Property(q => q.OptionOrderCsv).HasMaxLength(1000).IsRequired();

        builder.HasIndex(q => new { q.TenantId, q.AttemptId, q.QuestionId }).IsUnique();
        builder.HasIndex(q => new { q.TenantId, q.QuestionVersionId });

        builder.HasOne(q => q.Question)
            .WithMany()
            .HasForeignKey(q => q.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AttemptAnswerConfiguration : IEntityTypeConfiguration<AttemptAnswer>
{
    public void Configure(EntityTypeBuilder<AttemptAnswer> builder)
    {
        builder.ToTable("AttemptAnswers");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.SelectedOptionIdsCsv).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.TextAnswer).HasMaxLength(8000);
        builder.Property(a => a.TeacherComment).HasMaxLength(2000);
        builder.Property(a => a.EarnedPoints).HasPrecision(10, 2);

        builder.HasIndex(a => new { a.TenantId, a.AttemptId, a.QuestionId }).IsUnique();
        builder.HasIndex(a => new { a.TenantId, a.RequiresManualGrading })
            .HasFilter("\"RequiresManualGrading\" = true OR \"ManuallyGradedAt\" IS NOT NULL")
            .HasDatabaseName("IX_AttemptAnswers_TenantId_ManualGrading_Partial");
    }
}

internal sealed class SuspiciousActivityLogConfiguration : IEntityTypeConfiguration<SuspiciousActivityLog>
{
    public void Configure(EntityTypeBuilder<SuspiciousActivityLog> builder)
    {
        builder.ToTable("SuspiciousActivityLogs");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.EventType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(s => s.Details).HasMaxLength(500);
        builder.Property(s => s.SnapshotDataUrl).HasMaxLength(200000);
        builder.Property(s => s.CaptureMode).HasMaxLength(32);

        builder.HasIndex(s => new { s.TenantId, s.AttemptId, s.OccurredAt });
    }
}

internal sealed class GradeAppealConfiguration : IEntityTypeConfiguration<GradeAppeal>
{
    public void Configure(EntityTypeBuilder<GradeAppeal> builder)
    {
        builder.ToTable("GradeAppeals");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(a => a.Reason).HasMaxLength(2000).IsRequired();
        builder.Property(a => a.TeacherResponse).HasMaxLength(2000);
        builder.Property(a => a.OriginalScore).HasPrecision(10, 2);
        builder.Property(a => a.AdjustedScore).HasPrecision(10, 2);

        builder.HasIndex(a => new { a.TenantId, a.Status, a.CreatedAt });
        builder.HasIndex(a => new { a.TenantId, a.AttemptId });
        builder.HasIndex(a => new { a.TenantId, a.StudentId, a.CreatedAt })
            .IsDescending(false, false, true);
    }
}

internal sealed class AttemptInterventionConfiguration : IEntityTypeConfiguration<AttemptIntervention>
{
    public void Configure(EntityTypeBuilder<AttemptIntervention> builder)
    {
        builder.ToTable("AttemptInterventions");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.Action).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(i => i.ScoreDelta).HasPrecision(10, 2);
        builder.Property(i => i.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(i => i.IdempotencyKey).HasMaxLength(128);

        builder.HasIndex(i => new { i.TenantId, i.ExamId, i.PerformedAt })
            .IsDescending(false, false, true);
        builder.HasIndex(i => new { i.TenantId, i.AttemptId, i.PerformedAt });
        builder.HasIndex(i => new { i.TenantId, i.IdempotencyKey })
            .IsUnique()
            .HasFilter("\"IdempotencyKey\" IS NOT NULL")
            .HasDatabaseName("IX_AttemptInterventions_TenantId_IdempotencyKey_Unique");
    }
}
