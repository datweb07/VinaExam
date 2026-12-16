using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Lms;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class AssignmentExtensionRequestConfiguration : IEntityTypeConfiguration<AssignmentExtensionRequest>
{
    public void Configure(EntityTypeBuilder<AssignmentExtensionRequest> builder)
    {
        builder.ToTable("AssignmentExtensionRequests");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.TeacherNote).HasMaxLength(1000);

        builder.HasIndex(x => new { x.TenantId, x.AssignmentId, x.StudentId, x.CreatedAt })
            .IsDescending(false, false, false, true);
        builder.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt })
            .IsDescending(false, false, true);
    }
}

internal sealed class StudentSessionNoteConfiguration : IEntityTypeConfiguration<StudentSessionNote>
{
    public void Configure(EntityTypeBuilder<StudentSessionNote> builder)
    {
        builder.ToTable("StudentSessionNotes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Content).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.KeyTakeaways).HasMaxLength(1000);

        builder.HasIndex(x => new { x.TenantId, x.ClassSessionId, x.StudentId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.UpdatedAt });
    }
}

internal sealed class UserCalendarConnectionConfiguration : IEntityTypeConfiguration<UserCalendarConnection>
{
    public void Configure(EntityTypeBuilder<UserCalendarConnection> builder)
    {
        builder.ToTable("UserCalendarConnections");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Provider).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ExternalAccountEmail).HasMaxLength(256);
        builder.Property(x => x.CalendarId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.AccessToken).HasMaxLength(4096).IsRequired();
        builder.Property(x => x.RefreshToken).HasMaxLength(2048);
        builder.Property(x => x.LastSyncSummary).HasMaxLength(500);

        builder.HasIndex(x => new { x.TenantId, x.UserId, x.Provider }).IsUnique();
    }
}

internal sealed class StudentOutcomeGoalConfiguration : IEntityTypeConfiguration<StudentOutcomeGoal>
{
    public void Configure(EntityTypeBuilder<StudentOutcomeGoal> builder)
    {
        builder.ToTable("StudentOutcomeGoals");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TargetPercent).HasPrecision(5, 1);
        builder.Property(x => x.PersonalPlan).HasMaxLength(500);

        builder.HasIndex(x => new { x.TenantId, x.StudentId, x.LearningOutcomeId }).IsUnique();
    }
}

internal sealed class StudentSelfStudyGroupConfiguration : IEntityTypeConfiguration<StudentSelfStudyGroup>
{
    public void Configure(EntityTypeBuilder<StudentSelfStudyGroup> builder)
    {
        builder.ToTable("StudentSelfStudyGroups");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.StudyGoal).HasMaxLength(400);
        builder.Property(x => x.JoinCode).HasMaxLength(16).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.JoinCode }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.ClassGroupId, x.IsDeleted });
    }
}

internal sealed class StudentSelfStudyGroupMemberConfiguration : IEntityTypeConfiguration<StudentSelfStudyGroupMember>
{
    public void Configure(EntityTypeBuilder<StudentSelfStudyGroupMember> builder)
    {
        builder.ToTable("StudentSelfStudyGroupMembers");
        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.TenantId, x.SelfStudyGroupId, x.StudentId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.StudentId });
    }
}
