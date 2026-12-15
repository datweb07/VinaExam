using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Practice;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class PracticeSessionConfiguration : IEntityTypeConfiguration<PracticeSession>
{
    public void Configure(EntityTypeBuilder<PracticeSession> builder)
    {
        builder.ToTable("PracticeSessions");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Mode).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.Difficulty).HasConversion<string>().HasMaxLength(24);
        builder.Property(x => x.QuestionIdsJson).HasColumnType("text").IsRequired();
        builder.Property(x => x.AnswersJson).HasColumnType("text").IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.StartedAt });
    }
}

internal sealed class StudentMistakeNoteConfiguration : IEntityTypeConfiguration<StudentMistakeNote>
{
    public void Configure(EntityTypeBuilder<StudentMistakeNote> builder)
    {
        builder.ToTable("StudentMistakeNotes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PersonalNote).HasMaxLength(2000);

        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.QuestionId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.IsMastered, x.NextReviewAt });
    }
}
