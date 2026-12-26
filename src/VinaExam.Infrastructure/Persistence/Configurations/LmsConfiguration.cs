using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Lms;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(1000);
        builder.Property(c => c.TuitionFee).HasPrecision(18, 2);

        builder.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
        builder.HasIndex(c => new { c.TenantId, c.DeletedAt })
            .IsDescending(false, true)
            .HasFilter("\"IsDeleted\" = true")
            .HasDatabaseName("IX_Courses_TenantId_DeletedAt_Trash_Partial");
    }
}

internal sealed class ClassroomConfiguration : IEntityTypeConfiguration<Classroom>
{
    public void Configure(EntityTypeBuilder<Classroom> builder)
    {
        builder.ToTable("Classrooms");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Code).HasMaxLength(32).IsRequired();
        builder.Property(r => r.Name).HasMaxLength(200).IsRequired();
        builder.Property(r => r.Location).HasMaxLength(200);

        builder.HasIndex(r => new { r.TenantId, r.Code }).IsUnique();
    }
}

internal sealed class ClassGroupConfiguration : IEntityTypeConfiguration<ClassGroup>
{
    public void Configure(EntityTypeBuilder<ClassGroup> builder)
    {
        builder.ToTable("ClassGroups");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(32).IsRequired()
            .HasDefaultValue(ClassGroupStatus.Active).ValueGeneratedNever();
        builder.Property(c => c.CancellationReason).HasMaxLength(500);

        builder.Property(c => c.AtRiskAbsenceThreshold).HasDefaultValue(3).IsRequired();
        builder.Property(c => c.AtRiskMinScore10).HasPrecision(5, 2).HasDefaultValue(5.0m).IsRequired();

        builder.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
        builder.HasIndex(c => new { c.TenantId, c.TeacherId });
        builder.HasIndex(c => new { c.TenantId, c.CourseId });
        builder.HasIndex(c => new { c.TenantId, c.StartDate })
            .IsDescending(false, true);
        builder.HasIndex(c => new { c.TenantId, c.DeletedAt })
            .IsDescending(false, true)
            .HasFilter("\"IsDeleted\" = true")
            .HasDatabaseName("IX_ClassGroups_TenantId_DeletedAt_Trash_Partial");

        builder.HasOne<AcademicTerm>().WithMany().HasForeignKey(c => c.AcademicTermId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.Course)
            .WithMany()
            .HasForeignKey(c => c.CourseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.Sessions)
            .WithOne(s => s.ClassGroup)
            .HasForeignKey(s => s.ClassGroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.Enrollments)
            .WithOne(e => e.ClassGroup)
            .HasForeignKey(e => e.ClassGroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(c => c.Sessions).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(c => c.Enrollments).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ClassSessionConfiguration : IEntityTypeConfiguration<ClassSession>
{
    public void Configure(EntityTypeBuilder<ClassSession> builder)
    {
        builder.ToTable("ClassSessions");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.TopicTitle).HasMaxLength(200);
        builder.Property(s => s.Notes).HasMaxLength(1000);
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(32).IsRequired()
            .HasDefaultValue(ClassSessionStatus.Scheduled).ValueGeneratedNever();
        builder.Property(s => s.IsMakeup).HasDefaultValue(false);
        builder.Property(s => s.CancelReason).HasMaxLength(500);
        builder.Property(s => s.OnlineMeetingUrl).HasMaxLength(1000);
        builder.Property(s => s.OnlineMeetingProvider).HasMaxLength(32);
        builder.Property(s => s.AutoAttendanceOnJoin).HasDefaultValue(true);
        builder.Property(s => s.JoinWindowMinutesBefore).HasDefaultValue(15);
        builder.Property(s => s.QrRotationSalt).HasMaxLength(64);

        // Hot indexes for ScheduleConflictDetector range queries & tenant-wide schedule views.
        builder.HasIndex(s => new { s.TenantId, s.ClassroomId, s.StartsAt, s.EndsAt });
        builder.HasIndex(s => new { s.TenantId, s.TeacherId, s.StartsAt, s.EndsAt });
        builder.HasIndex(s => new { s.TenantId, s.ClassGroupId, s.StartsAt });
        builder.HasIndex(s => new { s.TenantId, s.StartsAt, s.EndsAt });

        builder.HasOne(s => s.Classroom)
            .WithMany()
            .HasForeignKey(s => s.ClassroomId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("Enrollments");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(e => e.StatusReason).HasMaxLength(500);

        builder.HasIndex(e => new { e.TenantId, e.ClassGroupId, e.StudentId }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.StudentId, e.Status });
        builder.HasIndex(e => new { e.TenantId, e.ClassGroupId, e.Status });
    }
}

internal sealed class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("AttendanceRecords");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(a => a.Note).HasMaxLength(500);
        builder.Property(a => a.LateEditReason).HasMaxLength(500);

        builder.HasIndex(a => new { a.TenantId, a.ClassSessionId, a.StudentId }).IsUnique();
        builder.HasIndex(a => new { a.TenantId, a.StudentId });

        builder.HasOne(a => a.ClassSession)
            .WithMany()
            .HasForeignKey(a => a.ClassSessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ProgressGradeConfiguration : IEntityTypeConfiguration<ProgressGrade>
{
    public void Configure(EntityTypeBuilder<ProgressGrade> builder)
    {
        builder.ToTable("ProgressGrades");
        builder.HasKey(g => g.Id);

        builder.Property(g => g.Title).HasMaxLength(200).IsRequired();
        builder.Property(g => g.Score).HasPrecision(10, 2);
        builder.Property(g => g.MaxScore).HasPrecision(10, 2);
        builder.Property(g => g.Weight).HasPrecision(6, 2);
        builder.Property(g => g.Comment).HasMaxLength(1000);

        builder.HasIndex(g => new { g.TenantId, g.ClassGroupId, g.StudentId });
        builder.HasIndex(g => new { g.TenantId, g.StudentId });
        builder.HasIndex(g => new { g.TenantId, g.StudentId, g.GradedAt, g.Id })
            .IsDescending(false, false, true, true);

        builder.HasOne<GradeCategory>().WithMany().HasForeignKey(g => g.GradeCategoryId).OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(g => g.ClassGroup)
            .WithMany()
            .HasForeignKey(g => g.ClassGroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ParentStudentLinkConfiguration : IEntityTypeConfiguration<ParentStudentLink>
{
    public void Configure(EntityTypeBuilder<ParentStudentLink> builder)
    {
        builder.ToTable("ParentStudentLinks");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Relationship).HasMaxLength(64).IsRequired();
        builder.HasIndex(l => new { l.TenantId, l.ParentId, l.StudentId }).IsUnique();
        builder.HasIndex(l => new { l.TenantId, l.StudentId });
    }
}

internal sealed class TenantHolidayConfiguration : IEntityTypeConfiguration<TenantHoliday>
{
    public void Configure(EntityTypeBuilder<TenantHoliday> builder)
    {
        builder.ToTable("TenantHolidays");
        builder.HasKey(h => h.Id);

        builder.Property(h => h.Name).HasMaxLength(200).IsRequired();
        builder.HasIndex(h => new { h.TenantId, h.Date }).IsUnique();
    }
}

internal sealed class ContactBookEntryConfiguration : IEntityTypeConfiguration<ContactBookEntry>
{
    public void Configure(EntityTypeBuilder<ContactBookEntry> builder)
    {
        builder.ToTable("ContactBookEntries");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Category).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(c => c.Content).HasMaxLength(2000).IsRequired();

        builder.HasIndex(c => new { c.TenantId, c.ClassGroupId, c.StudentId, c.CreatedAt })
            .IsDescending(false, false, false, true);
        builder.HasIndex(c => new { c.TenantId, c.StudentId, c.CreatedAt })
            .IsDescending(false, false, true);
    }
}
