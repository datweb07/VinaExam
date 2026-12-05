using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds demo accounts (one per role) in Development so the system is usable immediately
/// after <c>docker compose up</c>. Idempotent: skips users that already exist.
/// </summary>
internal sealed partial class DevDataSeeder(
    AppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ILogger<DevDataSeeder> logger)
{
    private static readonly (string Email, string FullName, string Password, UserRole Role)[] DemoUsers =
    [
        ("admin@vinaexam.vn", "Quản trị viên Hệ thống", "Admin@123", UserRole.Admin),
        ("teacher@vinaexam.vn", "Nguyễn Văn Giáo Viên", "Teacher@123", UserRole.Teacher),
        ("student@vinaexam.vn", "Trần Thị Học Viên", "Student@123", UserRole.Student),
        ("parent@vinaexam.vn", "Trần Văn Phụ Huynh", "Parent@123", UserRole.Parent),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existingEmails = (await dbContext.Users
            .IgnoreQueryFilters()
            .Select(u => u.NormalizedEmail)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var added = 0;
        foreach (var (email, fullName, password, role) in DemoUsers)
        {
            if (existingEmails.Contains(User.NormalizeEmail(email)))
            {
                continue;
            }

            var user = User.Create(email, fullName, role);
            user.SetPasswordHash(passwordHasher.Hash(user, password));
            dbContext.Users.Add(user);
            added++;
        }

        if (added > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            LogSeededUsers(logger, added);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded {Count} development demo users")]
    private static partial void LogSeededUsers(ILogger logger, int count);
}
