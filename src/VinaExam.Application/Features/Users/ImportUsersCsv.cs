using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Onboarding;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Users;

public sealed record UserImportRowError(int RowNumber, string Message);

public sealed record ImportUsersResult(
    int ImportedCount,
    int FailedCount,
    IReadOnlyList<UserImportRowError> Errors,
    int InvitedCount = 0);

public sealed record ImportUsersCsvCommand(
    Stream CsvStream,
    bool SendInvitations = false,
    string? PublicBaseUrl = null) : IRequest<ImportUsersResult>;

internal sealed partial class ImportUsersCsvCommandHandler(
    IAppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<ImportUsersCsvCommand, ImportUsersResult>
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

            if (!request.SendInvitations && (password.Length < 8 || !password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit)))
            {
                errors.Add(new UserImportRowError(lineNumber, "Password must be >= 8 chars with upper, lower, and digit."));
                continue;
            }

            if (!Enum.TryParse<UserRole>(roleRaw, ignoreCase: true, out var role) || !Enum.IsDefined(role) || role == UserRole.SuperAdmin)
            {
                errors.Add(new UserImportRowError(lineNumber, $"Invalid role '{roleRaw}'. Allowed: Admin, Teacher, Student, Parent."));
                continue;
            }

            currentUser.EnsureCanManageAccount(role);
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

        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        var activeUserCount = await dbContext.Users.CountAsync(cancellationToken);
        if (activeUserCount + parsedRows.Count > tenant.MaxUsers)
        {
            return new ImportUsersResult(
                0,
                parsedRows.Count,
                [new UserImportRowError(0, $"Importing {parsedRows.Count} user(s) would exceed the organization plan limit ({tenant.MaxUsers} max users; currently {activeUserCount}).")]);
        }

        if (request.SendInvitations)
        {
            var now = timeProvider.GetUtcNow();
            var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
                ? "http://localhost:5173"
                : request.PublicBaseUrl.TrimEnd('/');

            foreach (var row in parsedRows)
            {
                var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
                var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);
                var invitation = TenantInvitation.Create(
                    row.Email,
                    row.FullName,
                    row.Role,
                    tokenHash,
                    now,
                    now.AddDays(7),
                    currentUser.UserId);
                dbContext.TenantInvitations.Add(invitation);

                var inviteLink = string.Equals(tenant.Slug, Tenant.DefaultTenantSlug, StringComparison.OrdinalIgnoreCase)
                    ? $"{baseUrl}/{tenant.DefaultLocale}/accept-invite?token={rawToken}"
                    : $"{baseUrl}/t/{tenant.Slug}/{tenant.DefaultLocale}/accept-invite?token={rawToken}";

                var emailPayload = new EmailOutboxPayload(
                    row.Email,
                    $"[{tenant.Name}] Lời mời tham gia / Invitation to join {tenant.Name}",
                    $"<p>Xin chào {System.Net.WebUtility.HtmlEncode(row.FullName)},</p>" +
                    $"<p>Bạn được mời tham gia <strong>{System.Net.WebUtility.HtmlEncode(tenant.Name)}</strong> với vai trò <strong>{row.Role}</strong>.</p>" +
                    $"<p><a href=\"{inviteLink}\">{inviteLink}</a></p>");

                dbContext.OutboxMessages.Add(OutboxMessage.Create(
                    EmailOutboxPayload.OutboxType,
                    JsonSerializer.Serialize(emailPayload),
                    now));
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            return new ImportUsersResult(0, 0, [], InvitedCount: parsedRows.Count);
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
