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
        builder.Property(a => a.LatePenaltyPercentPerDay).HasPrecision(5, 2).HasDefaultValue(0m);
        builder.Property(a => a.AllowResubmission).HasDefaultValue(true);
        builder.Property(a => a.AllowedSubmissionKinds)
            .HasConversion<int>()
            .HasDefaultValue(AssignmentSubmissionKinds.Any)
            .ValueGeneratedNever();
        builder.Property(a => a.AllowedFileExtensions).HasMaxLength(200);
        builder.Property(a => a.MaxFiles).HasDefaultValue(Assignment.DefaultMaxFiles).ValueGeneratedNever();
        builder.Property(a => a.GradeReleasePolicy)
            .HasConversion<string>()
            .HasMaxLength(32)
            .HasDefaultValue(AssignmentGradeReleasePolicy.Immediate)
            .ValueGeneratedNever();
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
        builder.Property(s => s.LatePenaltyApplied).HasPrecision(10, 2).HasDefaultValue(0m);
        builder.Property(s => s.IsGradePublished).HasDefaultValue(true);
        builder.Property(s => s.SubmissionCount).HasDefaultValue(1).ValueGeneratedNever();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(s => new { s.TenantId, s.AssignmentId, s.StudentId }).IsUnique();
        builder.HasIndex(s => new { s.TenantId, s.AssignmentId, s.StudyGroupId });
    }
}

internal sealed class AssignmentSubmissionAttachmentConfiguration : IEntityTypeConfiguration<AssignmentSubmissionAttachment>
{
    public void Configure(EntityTypeBuilder<AssignmentSubmissionAttachment> builder)
    {
        builder.ToTable("AssignmentSubmissionAttachments");
        builder.Property(x => x.IsSuperseded).HasDefaultValue(false);
        builder.HasKey(a => a.Id);
        builder.Property(a => a.FileName).HasMaxLength(255).IsRequired();
        builder.Property(a => a.ContentType).HasMaxLength(120).IsRequired();
        builder.Property(a => a.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(a => a.Sha256Hash).HasMaxLength(64).IsRequired();
        builder.HasIndex(a => new { a.TenantId, a.AssignmentId, a.StudentId });
        builder.HasIndex(a => new { a.TenantId, a.SubmissionId });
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

internal sealed class GradingRubricConfiguration : IEntityTypeConfiguration<GradingRubric>
{
    public void Configure(EntityTypeBuilder<GradingRubric> builder)
    {
        builder.ToTable("GradingRubrics");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Title).HasMaxLength(200).IsRequired();
        builder.Property(r => r.Description).HasMaxLength(1000);
        builder.Property(r => r.MaxTotalPoints).HasPrecision(8, 2);
        builder.Property(r => r.CriteriaJson).IsRequired();
        builder.HasIndex(r => new { r.TenantId, r.CreatedByTeacherId });
        builder.HasIndex(r => new { r.TenantId, r.IsSharedWithTenant });
    }
}

internal sealed class CommentBankEntryConfiguration : IEntityTypeConfiguration<CommentBankEntry>
{
    public void Configure(EntityTypeBuilder<CommentBankEntry> builder)
    {
        builder.ToTable("CommentBankEntries");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Title).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Content).HasMaxLength(2000).IsRequired();
        builder.Property(c => c.Category).HasMaxLength(64).IsRequired();
        builder.Property(c => c.TagsCsv).HasMaxLength(500);
        builder.HasIndex(c => new { c.TenantId, c.OwnerTeacherId });
        builder.HasIndex(c => new { c.TenantId, c.IsSharedWithTenant });
    }
}

internal sealed class GradeChangeLogConfiguration : IEntityTypeConfiguration<GradeChangeLog>
{
    public void Configure(EntityTypeBuilder<GradeChangeLog> builder)
    {
        builder.ToTable("GradeChangeLogs");
        builder.HasKey(g => g.Id);
        builder.Property(g => g.TargetType).HasMaxLength(64).IsRequired();
        builder.Property(g => g.OldScore).HasPrecision(8, 2);
        builder.Property(g => g.NewScore).HasPrecision(8, 2);
        builder.Property(g => g.MaxScore).HasPrecision(8, 2);
        builder.Property(g => g.Reason).HasMaxLength(1000);
        builder.HasIndex(g => new { g.TenantId, g.TargetType, g.TargetId });
        builder.HasIndex(g => new { g.TenantId, g.StudentId, g.ChangedAt });
    }
}

internal sealed class SessionLogbookConfiguration : IEntityTypeConfiguration<SessionLogbook>
{
    public void Configure(EntityTypeBuilder<SessionLogbook> builder)
    {
        builder.ToTable("SessionLogbooks");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.TopicTaught).HasMaxLength(300).IsRequired();
        builder.Property(l => l.LessonSummary).HasMaxLength(4000).IsRequired();
        builder.Property(l => l.HomeworkAssigned).HasMaxLength(2000);
        builder.Property(l => l.GeneralRemarks).HasMaxLength(2000);
        builder.HasIndex(l => new { l.TenantId, l.ClassSessionId }).IsUnique();
        builder.HasIndex(l => new { l.TenantId, l.ClassGroupId, l.LoggedAt });
    }
}

internal sealed class LessonPlanItemConfiguration : IEntityTypeConfiguration<LessonPlanItem>
{
    public void Configure(EntityTypeBuilder<LessonPlanItem> builder)
    {
        builder.ToTable("LessonPlanItems");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Title).HasMaxLength(300).IsRequired();
        builder.Property(i => i.Objectives).HasMaxLength(2000);
        builder.HasIndex(i => new { i.TenantId, i.ClassGroupId, i.OrderIndex });
    }
}

internal sealed class TeacherScheduleRequestConfiguration : IEntityTypeConfiguration<TeacherScheduleRequest>
{
    public void Configure(EntityTypeBuilder<TeacherScheduleRequest> builder)
    {
        builder.ToTable("TeacherScheduleRequests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.RequestType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(r => r.Reason).HasMaxLength(1500).IsRequired();
        builder.Property(r => r.AdminNote).HasMaxLength(1000);
        builder.HasIndex(r => new { r.TenantId, r.Status, r.CreatedAt });
        builder.HasIndex(r => new { r.TenantId, r.TeacherId, r.CreatedAt });
    }
}

internal sealed class TeacherPrivateNoteConfiguration : IEntityTypeConfiguration<TeacherPrivateNote>
{
    public void Configure(EntityTypeBuilder<TeacherPrivateNote> builder)
    {
        builder.ToTable("TeacherPrivateNotes");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Content).HasMaxLength(2000).IsRequired();
        builder.Property(n => n.TagsCsv).HasMaxLength(300);
        builder.HasIndex(n => new { n.TenantId, n.AuthorTeacherId, n.StudentId });
    }
}

internal sealed class StudentReportCardConfiguration : IEntityTypeConfiguration<StudentReportCard>
{
    public void Configure(EntityTypeBuilder<StudentReportCard> builder)
    {
        builder.ToTable("StudentReportCards");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.PeriodLabel).HasMaxLength(100).IsRequired();
        builder.Property(r => r.AttendanceScore10).HasPrecision(5, 2);
        builder.Property(r => r.AssignmentScore10).HasPrecision(5, 2);
        builder.Property(r => r.ExamScore10).HasPrecision(5, 2);
        builder.Property(r => r.ProgressScore10).HasPrecision(5, 2);
        builder.Property(r => r.FinalScore10).HasPrecision(5, 2);
        builder.Property(r => r.AttendanceRatePercent).HasPrecision(5, 2);
        builder.Property(r => r.TeacherRemark).HasMaxLength(2000);
        builder.Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired()
            .HasDefaultValue(ReportCardStatus.Draft)
            .ValueGeneratedNever();
        builder.HasIndex(r => new { r.TenantId, r.ClassGroupId, r.PeriodLabel, r.StudentId }).IsUnique();
        builder.HasIndex(r => new { r.TenantId, r.StudentId, r.Status });
    }
}
