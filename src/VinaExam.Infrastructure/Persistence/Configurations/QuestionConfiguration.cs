using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Questions;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.ToTable("Questions");
        builder.HasKey(q => q.Id);

        builder.Property(q => q.Difficulty)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(q => q.Type)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(q => q.Content).HasMaxLength(4000).IsRequired();
        builder.Property(q => q.ImageUrl).HasMaxLength(1000);
        builder.Property(q => q.Explanation).HasMaxLength(4000);
        builder.Property(q => q.TagsCsv).HasMaxLength(500);
        builder.Property(q => q.MetadataJson).HasMaxLength(4000);
        builder.Property(q => q.CurrentVersion).HasDefaultValue(1);
        builder.Property(q => q.ApprovalStatus)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired()
            .HasDefaultValue(QuestionApprovalStatus.Approved)
            .ValueGeneratedNever();
        builder.Property(q => q.ReviewNotes).HasMaxLength(1000);
        builder.Property(q => q.ShareScope)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired()
            .HasDefaultValue(QuestionShareScope.Tenant)
            .ValueGeneratedNever();
        builder.Property(q => q.AudioUrl).HasMaxLength(1000);
        builder.Property(q => q.MaxAudioPlays).HasDefaultValue(2);

        // Hot index for exam matrix generation: filter by (SubjectId, TopicId, Difficulty, ApprovalStatus).
        builder.HasIndex(q => new { q.TenantId, q.FolderId });
        builder.HasIndex(q => new { q.TenantId, q.ShareScope });
        builder.HasIndex(q => new { q.TenantId, q.SubjectId, q.TopicId, q.Difficulty });
        builder.HasIndex(q => new { q.TenantId, q.SubjectId, q.TopicId, q.Difficulty, q.ApprovalStatus });
        builder.HasIndex(q => new { q.TenantId, q.PassageId });
        builder.HasIndex(q => new { q.TenantId, q.CreatedByTeacherId });
        builder.HasIndex(q => new { q.TenantId, q.SubjectId, q.TopicId, q.Type });
        builder.HasIndex(q => new { q.TenantId, q.CreatedAt, q.Id })
            .IsDescending(false, true, true)
            .HasFilter("\"IsDeleted\" = false")
            .HasDatabaseName("IX_Questions_TenantId_CreatedAt_Active_Partial");
        builder.HasIndex(q => new { q.TenantId, q.DeletedAt })
            .IsDescending(false, true)
            .HasFilter("\"IsDeleted\" = true")
            .HasDatabaseName("IX_Questions_TenantId_DeletedAt_Trash_Partial");

        builder.HasOne(q => q.Subject)
            .WithMany()
            .HasForeignKey(q => q.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(q => q.Topic)
            .WithMany()
            .HasForeignKey(q => q.TopicId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(q => q.Passage)
            .WithMany()
            .HasForeignKey(q => q.PassageId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(q => q.Options)
            .WithOne()
            .HasForeignKey(o => o.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(q => q.Options).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class QuestionOptionConfiguration : IEntityTypeConfiguration<QuestionOption>
{
    public void Configure(EntityTypeBuilder<QuestionOption> builder)
    {
        builder.ToTable("QuestionOptions");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Content).HasMaxLength(1000).IsRequired();

        builder.HasIndex(o => new { o.TenantId, o.QuestionId, o.DisplayOrder });
    }
}

internal sealed class QuestionFolderConfiguration : IEntityTypeConfiguration<QuestionFolder>
{
    public void Configure(EntityTypeBuilder<QuestionFolder> builder)
    {
        builder.ToTable("QuestionFolders");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Name).HasMaxLength(160).IsRequired();
        builder.Property(f => f.ShareScope)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired()
            .HasDefaultValue(QuestionShareScope.Private)
            .ValueGeneratedNever();
        builder.HasIndex(f => new { f.TenantId, f.OwnerTeacherId });
        builder.HasIndex(f => new { f.TenantId, f.SubjectId });
    }
}

internal sealed class QuestionVersionConfiguration : IEntityTypeConfiguration<QuestionVersion>
{
    public void Configure(EntityTypeBuilder<QuestionVersion> builder)
    {
        builder.ToTable("QuestionVersions");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.Difficulty).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(v => v.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(v => v.Content).HasMaxLength(4000).IsRequired();
        builder.Property(v => v.ImageUrl).HasMaxLength(1000);
        builder.Property(v => v.Explanation).HasMaxLength(4000);
        builder.Property(v => v.MetadataJson).HasMaxLength(4000);
        builder.Property(v => v.OptionsSnapshotJson).HasMaxLength(16000).IsRequired();

        builder.HasIndex(v => new { v.TenantId, v.QuestionId, v.VersionNumber }).IsUnique();
    }
}

internal sealed class QuestionPassageConfiguration : IEntityTypeConfiguration<QuestionPassage>
{
    public void Configure(EntityTypeBuilder<QuestionPassage> builder)
    {
        builder.ToTable("QuestionPassages");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Title).HasMaxLength(250).IsRequired();
        builder.Property(p => p.Content).HasMaxLength(16000).IsRequired();
        builder.Property(p => p.AudioUrl).HasMaxLength(1000);
        builder.Property(p => p.ImageUrl).HasMaxLength(1000);

        builder.HasIndex(p => new { p.TenantId, p.SubjectId, p.TopicId });
    }
}

internal sealed class QuestionIssueReportConfiguration : IEntityTypeConfiguration<QuestionIssueReport>
{
    public void Configure(EntityTypeBuilder<QuestionIssueReport> builder)
    {
        builder.ToTable("QuestionIssueReports");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(r => r.ResolutionNotes).HasMaxLength(1000);

        builder.HasIndex(r => new { r.TenantId, r.Status, r.CreatedAt })
            .IsDescending(false, false, true);
        builder.HasIndex(r => new { r.TenantId, r.QuestionId });
        builder.HasIndex(r => new { r.TenantId, r.AttemptId, r.QuestionId });
    }
}
