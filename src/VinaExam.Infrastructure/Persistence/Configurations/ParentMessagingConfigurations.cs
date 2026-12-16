using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Lms;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class ParentTeacherThreadConfiguration : IEntityTypeConfiguration<ParentTeacherThread>
{
    public void Configure(EntityTypeBuilder<ParentTeacherThread> builder)
    {
        builder.ToTable("parent_teacher_threads");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Subject).HasMaxLength(200).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.ParentUserId, x.LastMessageAt });
        builder.HasIndex(x => new { x.TenantId, x.TeacherUserId, x.LastMessageAt });
        builder.HasIndex(x => new { x.TenantId, x.StudentId });
    }
}

internal sealed class ParentTeacherMessageConfiguration : IEntityTypeConfiguration<ParentTeacherMessage>
{
    public void Configure(EntityTypeBuilder<ParentTeacherMessage> builder)
    {
        builder.ToTable("parent_teacher_messages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Body).HasMaxLength(4000).IsRequired();
        builder.HasOne<ParentTeacherThread>()
            .WithMany()
            .HasForeignKey(x => x.ThreadId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.TenantId, x.ThreadId, x.SentAt });
    }
}
