using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CenterCare;

public sealed record StudentRecordFields(
    string? StudentCode,
    DateOnly? DateOfBirth,
    string? Phone,
    string? School,
    string? Grade,
    string? GuardianName,
    string? GuardianPhone,
    string? EmergencyContactName,
    string? EmergencyContactPhone);

public sealed class StudentRecordFieldsValidator : AbstractValidator<StudentRecordFields>
{
    private const string PhonePattern = @"^[0-9+()\-. ]{8,20}$";

    public StudentRecordFieldsValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.StudentCode).MaximumLength(40);
        RuleFor(x => x.DateOfBirth)
            .Must(d => d is null || (d.Value.Year >= 1930 && d.Value <= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime)))
            .WithMessage("The date of birth is not valid.");
        RuleFor(x => x.Phone).Matches(PhonePattern).When(x => !string.IsNullOrWhiteSpace(x.Phone));
        RuleFor(x => x.School).MaximumLength(200);
        RuleFor(x => x.Grade).MaximumLength(40);
        RuleFor(x => x.GuardianName).MaximumLength(200);
        RuleFor(x => x.GuardianPhone).Matches(PhonePattern).When(x => !string.IsNullOrWhiteSpace(x.GuardianPhone));
        RuleFor(x => x.EmergencyContactName).MaximumLength(200);
        RuleFor(x => x.EmergencyContactPhone).Matches(PhonePattern).When(x => !string.IsNullOrWhiteSpace(x.EmergencyContactPhone));
    }
}

public sealed record GetStudentRecordQuery(Guid StudentId) : IRequest<StudentRecordFields>;

internal sealed class GetStudentRecordQueryHandler(IAppDbContext dbContext) : IRequestHandler<GetStudentRecordQuery, StudentRecordFields>
{
    public async Task<StudentRecordFields> Handle(GetStudentRecordQuery request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Users.AnyAsync(u => u.Id == request.StudentId && u.Role == UserRole.Student, cancellationToken))
        {
            throw NotFoundException.For<User>(request.StudentId);
        }

        var r = await dbContext.StudentRecords.AsNoTracking()
            .SingleOrDefaultAsync(x => x.StudentId == request.StudentId, cancellationToken);
        return new StudentRecordFields(
            r?.StudentCode, r?.DateOfBirth, r?.Phone, r?.School, r?.Grade,
            r?.GuardianName, r?.GuardianPhone, r?.EmergencyContactName, r?.EmergencyContactPhone);
    }
}

public sealed record UpdateStudentRecordCommand(Guid StudentId, StudentRecordFields Fields) : IRequest;

public sealed class UpdateStudentRecordCommandValidator : AbstractValidator<UpdateStudentRecordCommand>
{
    public UpdateStudentRecordCommandValidator(TimeProvider timeProvider) =>
        RuleFor(x => x.Fields).NotNull().SetValidator(new StudentRecordFieldsValidator(timeProvider));
}

internal sealed class UpdateStudentRecordCommandHandler(IAppDbContext dbContext) : IRequestHandler<UpdateStudentRecordCommand>
{
    public async Task Handle(UpdateStudentRecordCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Users.AnyAsync(u => u.Id == request.StudentId && u.Role == UserRole.Student, cancellationToken))
        {
            throw NotFoundException.For<User>(request.StudentId);
        }

        var record = await dbContext.StudentRecords.SingleOrDefaultAsync(x => x.StudentId == request.StudentId, cancellationToken);
        if (record is null)
        {
            record = StudentRecord.Create(request.StudentId);
            dbContext.StudentRecords.Add(record);
        }

        var code = request.Fields.StudentCode?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(code)
            && await dbContext.StudentRecords.AnyAsync(x => x.StudentCode == code && x.StudentId != request.StudentId, cancellationToken))
        {
            throw new ConflictException($"Student code '{code}' is already in use.");
        }

        record.Apply(request.Fields);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record StudentImportRow(string Email, string FullName, StudentRecordFields Fields);

public sealed record StudentImportRowResult(int Row, string Email, string Action, string? Error);

public sealed record StudentImportResult(int Created, int Updated, int Invalid, bool Applied, IReadOnlyList<StudentImportRowResult> Rows);

/// <summary>Columns are mapped in the browser. A dry run reports every row; nothing is saved while any row is wrong.</summary>
public sealed record ImportStudentRecordsCommand(IReadOnlyList<StudentImportRow> Rows, bool DryRun) : IRequest<StudentImportResult>;

public sealed class ImportStudentRecordsCommandValidator : AbstractValidator<ImportStudentRecordsCommand>
{
    public const int MaxRows = 1000;

    public ImportStudentRecordsCommandValidator() =>
        RuleFor(x => x.Rows).NotEmpty().Must(r => r is null || r.Count <= MaxRows).WithMessage($"Import at most {MaxRows} rows at a time.");
}

internal sealed class ImportStudentRecordsCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    IOptions<TenantSignupOptions> options,
    TimeProvider timeProvider) : IRequestHandler<ImportStudentRecordsCommand, StudentImportResult>
{
    public async Task<StudentImportResult> Handle(ImportStudentRecordsCommand request, CancellationToken cancellationToken)
    {
        var emails = request.Rows.Select(r => User.NormalizeEmail(r.Email ?? string.Empty)).ToList();
        var codes = request.Rows.Select(r => r.Fields?.StudentCode?.Trim().ToUpperInvariant()).Where(c => !string.IsNullOrEmpty(c)).ToList();
        var users = (await dbContext.Users.IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => emails.Contains(u.NormalizedEmail))
            .ToListAsync(cancellationToken)).ToDictionary(u => u.NormalizedEmail);
        var userIds = users.Values.Select(u => u.Id).ToList();
        var records = (await dbContext.StudentRecords.Where(r => userIds.Contains(r.StudentId)).ToListAsync(cancellationToken))
            .ToDictionary(r => r.StudentId);
        var codeOwners = await dbContext.StudentRecords.AsNoTracking()
            .Where(r => codes.Contains(r.StudentCode))
            .ToDictionaryAsync(r => r.StudentCode!, r => r.StudentId, cancellationToken);

        var validator = new StudentRecordFieldsValidator(timeProvider);
        var emailRule = new InlineValidator<string>();
        emailRule.RuleFor(x => x).NotEmpty().EmailAddress().MaximumLength(256);
        var seenEmails = new HashSet<string>();
        var seenCodes = new HashSet<string>();
        var results = new List<StudentImportRowResult>();
        for (var i = 0; i < request.Rows.Count; i++)
        {
            var row = request.Rows[i];
            var existing = users.GetValueOrDefault(emails[i]);
            var code = row.Fields?.StudentCode?.Trim().ToUpperInvariant();
            var error = !emailRule.Validate(row.Email ?? string.Empty).IsValid ? "email"
                : string.IsNullOrWhiteSpace(row.FullName) || row.FullName.Length > 200 ? "fullName"
                : row.Fields is null ? "fields"
                : !seenEmails.Add(emails[i]) ? "duplicateEmail"
                : existing is { IsDeleted: true } ? "deletedAccount"
                : existing is not null && existing.Role != UserRole.Student ? "notStudent"
                : !string.IsNullOrEmpty(code) && (!seenCodes.Add(code)
                    || (codeOwners.TryGetValue(code, out var owner) && owner != existing?.Id)) ? "duplicateCode"
                : validator.Validate(row.Fields) is { IsValid: false } invalid ? char.ToLowerInvariant(invalid.Errors[0].PropertyName[0]) + invalid.Errors[0].PropertyName[1..]
                : null;
            results.Add(new StudentImportRowResult(i + 1, row.Email ?? string.Empty, existing is null ? "create" : "update", error));
        }

        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants.AsNoTracking().SingleAsync(t => t.Id == tenantId, cancellationToken);
        var newCount = results.Count(r => r.Error is null && r.Action == "create");
        if (await dbContext.Users.CountAsync(cancellationToken) + newCount > tenant.MaxUsers)
        {
            throw new ConflictException($"This import would exceed the plan limit of {tenant.MaxUsers} users.");
        }

        var invalidCount = results.Count(r => r.Error is not null);
        var apply = !request.DryRun && invalidCount == 0;
        if (apply)
        {
            Apply(request, emails, users, records, tenant);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new StudentImportResult(newCount, results.Count(r => r.Error is null && r.Action == "update"), invalidCount, apply, results);
    }

    private void Apply(
        ImportStudentRecordsCommand request,
        List<string> emails,
        Dictionary<string, User> users,
        Dictionary<Guid, StudentRecord> records,
        Tenant tenant)
    {
        var now = timeProvider.GetUtcNow();
        for (var i = 0; i < request.Rows.Count; i++)
        {
            var row = request.Rows[i];
            if (!users.TryGetValue(emails[i], out var student))
            {
                student = User.Create(row.Email, row.FullName, UserRole.Student);
                dbContext.Users.Add(student);
                AddWelcomeEmail(student, tenant, now);
            }

            if (!records.TryGetValue(student.Id, out var record))
            {
                record = StudentRecord.Create(student.Id);
                dbContext.StudentRecords.Add(record);
            }

            record.Apply(row.Fields);
        }
    }

    private void AddWelcomeEmail(User student, Tenant tenant, DateTimeOffset now)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        dbContext.PasswordResetTokens.Add(
            PasswordResetToken.Create(student.Id, ForgotPasswordCommandHandler.ComputeSha256(token), now, now.AddDays(7)));
        var link = $"{PublicLinks.Base(options.Value, tenant.Slug, tenant.DefaultLocale)}/reset-password?token={token}";
        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(new EmailOutboxPayload(
                student.Email,
                $"[{tenant.Name}] Thiết lập mật khẩu học viên / Set your password",
                $"<p>Xin chào <strong>{System.Net.WebUtility.HtmlEncode(student.FullName)}</strong>,</p>"
                + "<p>Trung tâm đã tạo tài khoản học viên cho bạn. Đặt mật khẩu trong 7 ngày tại:</p>"
                + $"<p><a href=\"{link}\">{link}</a></p>")),
            now));
    }
}

internal static class StudentRecordExtensions
{
    public static void Apply(this StudentRecord record, StudentRecordFields f) => record.Update(
        f.StudentCode, f.DateOfBirth, f.Phone, f.School, f.Grade,
        f.GuardianName, f.GuardianPhone, f.EmergencyContactName, f.EmergencyContactPhone);
}

internal static class PublicLinks
{
    public static string Base(TenantSignupOptions options, string slug, string locale)
    {
        var root = options.PublicBaseUrl.TrimEnd('/');
        return string.Equals(slug, Tenant.DefaultTenantSlug, StringComparison.OrdinalIgnoreCase)
            ? $"{root}/{locale}"
            : $"{root}/t/{slug}/{locale}";
    }
}
