using System.Text.RegularExpressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Users;

public sealed record UserImportRowError(int RowNumber, string Message);

public sealed record ImportUsersResult(
    int ImportedCount,
    int FailedCount,
    IReadOnlyList<UserImportRowError> Errors);

public sealed record ImportUsersCsvCommand(Stream CsvStream) : IRequest<ImportUsersResult>;

internal sealed partial class ImportUsersCsvCommandHandler(
    IAppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITenantContext tenantContext) : IRequestHandler<ImportUsersCsvCommand, ImportUsersResult>
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    public async Task<ImportUsersResult> Handle(ImportUsersCsvCommand request, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(request.CsvStream, leaveOpen: true);
        var errors = new List<UserImportRowError>();
        var parsedRows = new List<(string Email, string FullName, string Password, UserRole Role)>();
        var seenEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var existingEmailsList = await dbContext.Users
            .IncludeSoftDeletedForTenant(tenantContext)
            .AsNoTracking()
            .Select(u => u.NormalizedEmail)
            .ToListAsync(cancellationToken);
        var existingEmails = existingEmailsList.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var lineNumber = 0;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            // Skip header row if detected.
            if (lineNumber == 1 && line.StartsWith("Email", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var parts = line.Split(',');
            if (parts.Length < 4)
            {
                errors.Add(new UserImportRowError(lineNumber, "Expected 4 columns: Email,FullName,Password,Role."));
                continue;
            }

            var email = parts[0].Trim();
            var fullName = parts[1].Trim();
            var password = parts[2].Trim();
            var roleRaw = parts[3].Trim();

            if (!EmailRegex().IsMatch(email))
            {
                errors.Add(new UserImportRowError(lineNumber, $"Invalid email '{email}'."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(fullName))
            {
                errors.Add(new UserImportRowError(lineNumber, "FullName is required."));
                continue;
            }

            if (password.Length < 8 || !password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit))
            {
                errors.Add(new UserImportRowError(lineNumber, "Password must be >= 8 chars with upper, lower, and digit."));
                continue;
            }

            if (!Enum.TryParse<UserRole>(roleRaw, ignoreCase: true, out var role) || !Enum.IsDefined(role))
            {
                errors.Add(new UserImportRowError(lineNumber, $"Invalid role '{roleRaw}'. Allowed: Admin, Teacher, Student, Parent."));
                continue;
            }

            var normalized = User.NormalizeEmail(email);
            if (existingEmails.Contains(normalized) || !seenEmails.Add(normalized))
            {
                errors.Add(new UserImportRowError(lineNumber, $"Duplicate email '{email}'."));
                continue;
            }

            parsedRows.Add((email, fullName, password, role));
        }

        if (errors.Count > 0)
        {
            return new ImportUsersResult(0, errors.Count, errors);
        }

        if (parsedRows.Count == 0)
        {
            return new ImportUsersResult(0, 1, [new UserImportRowError(1, "CSV file contains no user rows.")]);
        }

        foreach (var row in parsedRows)
        {
            var user = User.Create(row.Email, row.FullName, row.Role);
            user.SetPasswordHash(passwordHasher.Hash(user, row.Password));
            dbContext.Users.Add(user);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new ImportUsersResult(parsedRows.Count, 0, []);
    }
}
