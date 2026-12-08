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

        // Hot index for exam matrix generation: filter by (SubjectId, TopicId, Difficulty).
        builder.HasIndex(q => new { q.TenantId, q.SubjectId, q.TopicId, q.Difficulty });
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
