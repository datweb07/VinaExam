using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence;

/// <summary>
/// The single EF Core unit of work for the application. Entity mappings live in
/// <c>Persistence/Configurations</c> as <see cref="IEntityTypeConfiguration{TEntity}"/> classes (Fluent API).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IAppDbContext
{
    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<Subject> Subjects => Set<Subject>();

    public DbSet<Topic> Topics => Set<Topic>();

    public DbSet<Question> Questions => Set<Question>();

    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();

    public DbSet<Exam> Exams => Set<Exam>();

    public DbSet<ExamMatrixRule> ExamMatrixRules => Set<ExamMatrixRule>();

    public DbSet<ExamAccommodation> ExamAccommodations => Set<ExamAccommodation>();

    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();

    public DbSet<AttemptQuestion> AttemptQuestions => Set<AttemptQuestion>();

    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();

    public DbSet<SuspiciousActivityLog> SuspiciousActivityLogs => Set<SuspiciousActivityLog>();

    public DbSet<GradeAppeal> GradeAppeals => Set<GradeAppeal>();

    public DbSet<Course> Courses => Set<Course>();

    public DbSet<Classroom> Classrooms => Set<Classroom>();

    public DbSet<ClassGroup> ClassGroups => Set<ClassGroup>();

    public DbSet<ClassSession> ClassSessions => Set<ClassSession>();

    public DbSet<Enrollment> Enrollments => Set<Enrollment>();

    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();

    public DbSet<ProgressGrade> ProgressGrades => Set<ProgressGrade>();

    public DbSet<ParentStudentLink> ParentStudentLinks => Set<ParentStudentLink>();

    public DbSet<ClassAnnouncement> ClassAnnouncements => Set<ClassAnnouncement>();

    public DbSet<LearningMaterial> LearningMaterials => Set<LearningMaterial>();

    public DbSet<Assignment> Assignments => Set<Assignment>();

    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();

    public DbSet<GradebookWeightConfig> GradebookWeightConfigs => Set<GradebookWeightConfig>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    public DbSet<InvoiceInstallment> InvoiceInstallments => Set<InvoiceInstallment>();

    public DbSet<RefundApprovalRequest> RefundApprovalRequests => Set<RefundApprovalRequest>();

    public void ClearChangeTracker() => ChangeTracker.Clear();

    public void RestoreSoftDeleted(ISoftDeletable entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var entry = Entry(entity);
        entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue = false;
        entry.Property(nameof(ISoftDeletable.DeletedAt)).CurrentValue = null;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Npgsql 8 strictly requires Offset == 0 (UTC) when writing DateTimeOffset to PostgreSQL timestamptz.
        configurationBuilder.Properties<DateTimeOffset>()
            .HaveConversion<UtcDateTimeOffsetConverter>();

        base.ConfigureConventions(configurationBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        ApplySoftDeleteQueryFilters(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// Automatically adds <c>e =&gt; !e.IsDeleted</c> to every entity implementing <see cref="ISoftDeletable"/>
    /// so soft-deleted rows are hidden everywhere unless <c>IgnoreQueryFilters()</c> is explicitly called.
    /// </summary>
    private static void ApplySoftDeleteQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(ISoftDeletable).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var isDeletedProperty = Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted));
            var filter = Expression.Lambda(Expression.Not(isDeletedProperty), parameter);
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(filter);
        }
    }

    private sealed class UtcDateTimeOffsetConverter()
        : ValueConverter<DateTimeOffset, DateTimeOffset>(
            v => v.ToUniversalTime(),
            v => v.ToUniversalTime());
}
