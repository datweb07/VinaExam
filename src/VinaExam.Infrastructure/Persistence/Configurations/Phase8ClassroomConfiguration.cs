using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Lms;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class ClassTeachingAssistantConfiguration : IEntityTypeConfiguration<ClassTeachingAssistant>
{
    public void Configure(EntityTypeBuilder<ClassTeachingAssistant> builder)
    {
        builder.ToTable("ClassTeachingAssistants");
        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.UserId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.UserId, x.IsActive });
    }
}

internal sealed class ConferenceSlotConfiguration : IEntityTypeConfiguration<ConferenceSlot>
{
    public void Configure(EntityTypeBuilder<ConferenceSlot> builder)
    {
        builder.ToTable("ConferenceSlots");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.LocationOrMeetingUrl).HasMaxLength(1000);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.ParentNote).HasMaxLength(1000);
        builder.Property(x => x.TeacherSummary).HasMaxLength(2000);
        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired()
            .HasDefaultValue(ConferenceSlotStatus.Open)
            .ValueGeneratedNever();

        builder.HasIndex(x => new { x.TenantId, x.TeacherId, x.StartsAt });
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.Status, x.StartsAt });
        builder.HasIndex(x => new { x.TenantId, x.BookedByParentUserId });
    }
}

internal sealed class ClassStudyGroupConfiguration : IEntityTypeConfiguration<ClassStudyGroup>
{
    public void Configure(EntityTypeBuilder<ClassStudyGroup> builder)
    {
        builder.ToTable("ClassStudyGroups");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);

        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.Name });
    }
}

internal sealed class ClassStudyGroupMemberConfiguration : IEntityTypeConfiguration<ClassStudyGroupMember>
{
    public void Configure(EntityTypeBuilder<ClassStudyGroupMember> builder)
    {
        builder.ToTable("ClassStudyGroupMembers");
        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.TenantId, x.StudyGroupId, x.StudentId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.StudentId });
    }
}

internal sealed class LearningOutcomeConfiguration : IEntityTypeConfiguration<LearningOutcome>
{
    public void Configure(EntityTypeBuilder<LearningOutcome> builder)
    {
        builder.ToTable("LearningOutcomes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);

        builder.HasIndex(x => new { x.TenantId, x.CourseId, x.Code }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.CourseId, x.DisplayOrder });
    }
}

internal sealed class LearningOutcomeMappingConfiguration : IEntityTypeConfiguration<LearningOutcomeMapping>
{
    public void Configure(EntityTypeBuilder<LearningOutcomeMapping> builder)
    {
        builder.ToTable("LearningOutcomeMappings");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TargetType)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(x => x.Weight).HasPrecision(6, 2).HasDefaultValue(1.0m);

        builder.HasIndex(x => new { x.TenantId, x.LearningOutcomeId, x.TargetType, x.TargetId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.TargetType, x.TargetId });
    }
}
