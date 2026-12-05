using Microsoft.EntityFrameworkCore;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Common.Interfaces;

/// <summary>
/// Application-level database abstraction backed directly by EF Core's DbContext.
/// Avoids redundant generic repositories while keeping Application independent of SQL Server.
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<AuditLog> AuditLogs { get; }

    DbSet<Subject> Subjects { get; }

    DbSet<Topic> Topics { get; }

    DbSet<Question> Questions { get; }

    DbSet<QuestionOption> QuestionOptions { get; }

    DbSet<Exam> Exams { get; }

    DbSet<ExamMatrixRule> ExamMatrixRules { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
