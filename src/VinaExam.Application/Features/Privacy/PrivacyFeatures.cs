using System.IO.Compression;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Privacy;

// ---------------------------------------------------------------------------
// 1. Export My Personal Data (GDPR / Decree 13/2023/ND-CP)
// ---------------------------------------------------------------------------

public sealed record PersonalDataExportDto(
    DateTimeOffset ExportedAt,
    PersonalProfileSnapshot Profile,
    IReadOnlyList<PersonalEnrollmentSnapshot> Enrollments,
    IReadOnlyList<PersonalAttemptSnapshot> ExamAttempts,
    IReadOnlyList<PersonalInvoiceSnapshot> Invoices,
    IReadOnlyList<PersonalContactBookSnapshot> ContactBookEntries,
    IReadOnlyList<PersonalNotificationSnapshot> RecentNotifications,
    IReadOnlyList<PersonalSessionSnapshot> ActiveSessions,
    PersonalStudentRecordSnapshot? StudentRecord = null,
    IReadOnlyList<PersonalConsentAnswerSnapshot>? ConsentAnswers = null,
    IReadOnlyList<PersonalFeedbackSnapshot>? CenterFeedback = null,
    IReadOnlyList<PersonalCertificateSnapshot>? CourseCertificates = null);

public sealed record PersonalStudentRecordSnapshot(
    string? StudentCode, DateOnly? DateOfBirth, string? Phone, string? School, string? Grade,
    string? GuardianName, string? GuardianPhone, string? EmergencyContactName, string? EmergencyContactPhone);

public sealed record PersonalConsentAnswerSnapshot(string Title, string Purpose, bool Agreed, string? Note, DateTimeOffset RespondedAt);

public sealed record PersonalFeedbackSnapshot(string Subject, string Body, DateTimeOffset SentAt);

public sealed record PersonalCertificateSnapshot(string Code, string CourseName, DateTimeOffset IssuedAt);

public sealed record PersonalProfileSnapshot(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    string Status,
    bool TwoFactorEnabled,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset CreatedAt);

public sealed record PersonalEnrollmentSnapshot(
    Guid ClassGroupId,
    string ClassName,
    string Status,
    DateTimeOffset EnrolledAt);

public sealed record PersonalAttemptSnapshot(
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    string Status,
    decimal? Score,
    decimal MaxScore,
    DateTimeOffset StartedAt,
    DateTimeOffset? SubmittedAt);

public sealed record PersonalInvoiceSnapshot(
    Guid InvoiceId,
    string InvoiceCode,
    string Status,
    decimal NetAmount,
    decimal PaidAmount,
    decimal BalanceDue,
    DateOnly DueDate,
    DateTimeOffset CreatedAt);

public sealed record PersonalContactBookSnapshot(
    Guid Id,
    string Category,
    string Content,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ParentAcknowledgedAt);

public sealed record PersonalNotificationSnapshot(
    Guid Id,
    string Type,
    string Title,
    string Message,
    bool IsRead,
    DateTimeOffset CreatedAt);

public sealed record PersonalSessionSnapshot(
    Guid SessionId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    string? CreatedByIp);

public sealed record ExportMyPersonalDataQuery : IRequest<PersonalDataExportDto>;

internal sealed class ExportMyPersonalDataQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<ExportMyPersonalDataQuery, PersonalDataExportDto>
{
    public async Task<PersonalDataExportDto> Handle(ExportMyPersonalDataQuery request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            throw new UnauthorizedException("Authentication is required.");
        }

        var userId = currentUser.UserId.Value;
        var now = timeProvider.GetUtcNow();
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self personal data export")
            : null;

        var user = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new PersonalProfileSnapshot(
                u.Id,
                u.Email,
                u.FullName,
                u.Role.ToString(),
                u.Status.ToString(),
                u.TwoFactorEnabled,
                u.LastLoginAt,
                u.CreatedAt))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        var enrollments = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            where e.StudentId == userId
            orderby e.EnrolledAt descending
            select new PersonalEnrollmentSnapshot(e.ClassGroupId, c.Name, e.Status.ToString(), e.EnrolledAt))
            .ToListAsync(cancellationToken);

        var attempts = await (
            from a in dbContext.ExamAttempts.AsNoTracking()
            join ex in dbContext.Exams.AsNoTracking() on a.ExamId equals ex.Id
            where a.StudentId == userId
            orderby a.StartedAt descending
            select new PersonalAttemptSnapshot(
                a.Id,
                a.ExamId,
                ex.Title,
                a.Status.ToString(),
                a.Score,
                a.MaxScore,
                a.StartedAt,
                a.SubmittedAt))
            .Take(200)
            .ToListAsync(cancellationToken);

        var rawInvoices = await dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.StudentId == userId)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new
            {
                i.Id,
                i.InvoiceCode,
                Status = i.Status.ToString(),
                i.OriginalAmount,
                i.DiscountAmount,
                i.PaidAmount,
                i.DueDate,
                i.CreatedAt,
            })
            .Take(200)
            .ToListAsync(cancellationToken);

        var invoices = rawInvoices
            .Select(i =>
            {
                var net = i.OriginalAmount - i.DiscountAmount;
                var balance = Math.Max(0m, net - i.PaidAmount);
                return new PersonalInvoiceSnapshot(
                    i.Id,
                    i.InvoiceCode,
                    i.Status,
                    net,
                    i.PaidAmount,
                    balance,
                    i.DueDate,
                    i.CreatedAt);
            })
            .ToList();

        var contactEntries = await dbContext.ContactBookEntries
            .AsNoTracking()
            .Where(c => c.StudentId == userId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new PersonalContactBookSnapshot(
                c.Id,
                c.Category.ToString(),
                c.Content,
                c.CreatedAt,
                c.ParentAcknowledgedAt))
            .Take(200)
            .ToListAsync(cancellationToken);

        var notifications = await dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new PersonalNotificationSnapshot(
                n.Id,
                n.Type.ToString(),
                n.Title,
                n.Message,
                n.IsRead,
                n.CreatedAt))
            .Take(100)
            .ToListAsync(cancellationToken);

        var activeSessions = await dbContext.RefreshTokens
            .AsNoTracking()
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null && rt.ExpiresAt > now)
            .OrderByDescending(rt => rt.CreatedAt)
            .Select(rt => new PersonalSessionSnapshot(
                rt.Id,
                rt.CreatedAt,
                rt.ExpiresAt,
                rt.CreatedByIp))
            .ToListAsync(cancellationToken);

        var record = await dbContext.StudentRecords.AsNoTracking()
            .Where(r => r.StudentId == userId)
            .Select(r => new PersonalStudentRecordSnapshot(
                r.StudentCode, r.DateOfBirth, r.Phone, r.School, r.Grade,
                r.GuardianName, r.GuardianPhone, r.EmergencyContactName, r.EmergencyContactPhone))
            .SingleOrDefaultAsync(cancellationToken);
        var consentAnswers = await (
            from r in dbContext.ConsentFormResponses.AsNoTracking()
            join f in dbContext.ConsentForms.AsNoTracking() on r.ConsentFormId equals f.Id
            where r.StudentId == userId || r.ParentUserId == userId
            orderby r.RespondedAt descending
            select new PersonalConsentAnswerSnapshot(f.Title, f.Purpose, r.Agreed, r.Note, r.RespondedAt))
            .ToListAsync(cancellationToken);
        var feedback = await (
            from m in dbContext.CenterFeedbackMessages.AsNoTracking()
            join f in dbContext.CenterFeedbacks.AsNoTracking() on m.FeedbackId equals f.Id
            where m.AuthorUserId == userId
            orderby m.SentAt descending
            select new PersonalFeedbackSnapshot(f.Subject, m.Body, m.SentAt))
            .ToListAsync(cancellationToken);
        var certificates = await dbContext.CourseCertificates.AsNoTracking()
            .Where(c => c.StudentId == userId)
            .Select(c => new PersonalCertificateSnapshot(c.Code, c.CourseName, c.IssuedAt))
            .ToListAsync(cancellationToken);

        return new PersonalDataExportDto(
            now,
            user,
            enrollments,
            attempts,
            invoices,
            contactEntries,
            notifications,
            activeSessions,
            record,
            consentAnswers,
            feedback,
            certificates);
    }
}

// ---------------------------------------------------------------------------
// 2. Self-Anonymize / Delete Account Request
// ---------------------------------------------------------------------------

public sealed record AnonymizeMyAccountCommand(string ConfirmEmail, string Password) : IRequest<AnonymizeMyAccountResult>;

public sealed record AnonymizeMyAccountResult(
    Guid UserId,
    DateTimeOffset AnonymizedAt,
    int RevokedSessionCount);

public sealed class AnonymizeMyAccountCommandValidator : AbstractValidator<AnonymizeMyAccountCommand>
{
    public AnonymizeMyAccountCommandValidator()
    {
        RuleFor(x => x.ConfirmEmail).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

internal sealed class AnonymizeMyAccountCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : IRequestHandler<AnonymizeMyAccountCommand, AnonymizeMyAccountResult>
{
    public async Task<AnonymizeMyAccountResult> Handle(AnonymizeMyAccountCommand request, CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            throw new UnauthorizedException("Authentication is required.");
        }

        var userId = currentUser.UserId.Value;
        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        if (user.Role == UserRole.SuperAdmin)
        {
            throw new DomainException("Platform SuperAdmin accounts cannot be self-anonymized.");
        }

        if (!string.Equals(user.Email, request.ConfirmEmail.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("Confirmation email does not match your account email.");
        }

        if (user.PasswordHash is null || passwordHasher.Verify(user, user.PasswordHash, request.Password) == PasswordVerifyResult.Failed)
        {
            throw new UnauthorizedException("Invalid password confirmation.", ErrorCodes.AuthUnauthorized);
        }

        if (user.Role == UserRole.Admin)
        {
            var otherActiveAdmins = await dbContext.Users
                .AsNoTracking()
                .CountAsync(u => u.Role == UserRole.Admin && u.IsActive && u.Id != userId, cancellationToken);
            if (otherActiveAdmins == 0)
            {
                throw new DomainException(
                    "Cannot anonymize the sole active administrator of a center. Assign another admin first.");
            }
        }

        var now = timeProvider.GetUtcNow();
        user.AnonymizeForPrivacy(now);
        dbContext.StudentRecords.RemoveRange(
            await dbContext.StudentRecords.Where(r => r.StudentId == userId).ToListAsync(cancellationToken));
        dbContext.ChildAlertRules.RemoveRange(
            await dbContext.ChildAlertRules.Where(r => r.ParentUserId == userId || r.StudentId == userId).ToListAsync(cancellationToken));

        var activeTokens = await dbContext.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke(now, ipAddress: null, reason: "Account anonymized at user request");
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new AnonymizeMyAccountResult(user.Id, now, activeTokens.Count);
    }
}

// ---------------------------------------------------------------------------
// 3. Tenant Full Data Export (ZIP of JSON datasets, allowed even when Locked)
// ---------------------------------------------------------------------------

public sealed record TenantDataExportFile(
    string FileName,
    byte[] ZipBytes,
    int TotalRecords);

public sealed record ExportTenantDataQuery : IRequest<TenantDataExportFile>;

internal sealed class ExportTenantDataQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<ExportTenantDataQuery, TenantDataExportFile>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public async Task<TenantDataExportFile> Handle(ExportTenantDataQuery request, CancellationToken cancellationToken)
    {
        if (!tenantContext.CurrentTenantId.HasValue)
        {
            throw new DomainException("A tenant context is required to export organization data.");
        }

        var tenantId = tenantContext.CurrentTenantId.Value;
        var now = timeProvider.GetUtcNow();

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new { t.Id, t.Slug, t.Name, Status = t.Status.ToString(), t.CreatedAt })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");

        var users = await dbContext.Users
            .AsNoTracking()
            .OrderBy(u => u.CreatedAt)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.FullName,
                Role = u.Role.ToString(),
                Status = u.Status.ToString(),
                u.IsActive,
                u.TwoFactorEnabled,
                u.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var subjects = await dbContext.Subjects
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Code, s.Name, s.Description, s.CreatedAt })
            .ToListAsync(cancellationToken);

        var questions = await dbContext.Questions
            .AsNoTracking()
            .OrderBy(q => q.CreatedAt)
            .Select(q => new
            {
                q.Id,
                q.SubjectId,
                q.TopicId,
                Type = q.Type.ToString(),
                Difficulty = q.Difficulty.ToString(),
                ApprovalStatus = q.ApprovalStatus.ToString(),
                q.Content,
                q.CurrentVersion,
                q.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var exams = await dbContext.Exams
            .AsNoTracking()
            .OrderBy(e => e.CreatedAt)
            .Select(e => new
            {
                e.Id,
                e.SubjectId,
                e.Title,
                e.DurationMinutes,
                e.IsPublished,
                e.IsArchived,
                e.StartsAt,
                e.EndsAt,
                e.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var classes = await dbContext.ClassGroups
            .AsNoTracking()
            .OrderBy(c => c.CreatedAt)
            .Select(c => new
            {
                c.Id,
                c.CourseId,
                c.Name,
                Status = c.Status.ToString(),
                c.StartDate,
                c.EndDate,
                c.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var invoices = await dbContext.Invoices
            .AsNoTracking()
            .OrderBy(i => i.CreatedAt)
            .Select(i => new
            {
                i.Id,
                i.InvoiceCode,
                i.StudentId,
                Status = i.Status.ToString(),
                i.OriginalAmount,
                i.DiscountAmount,
                i.PaidAmount,
                i.DueDate,
                i.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var totalRecords = users.Count + subjects.Count + questions.Count + exams.Count + classes.Count + invoices.Count;

        var manifest = new
        {
            schemaVersion = "1.0",
            exportedAt = now,
            tenant,
            counts = new
            {
                users = users.Count,
                subjects = subjects.Count,
                questions = questions.Count,
                exams = exams.Count,
                classes = classes.Count,
                invoices = invoices.Count,
                total = totalRecords,
            },
        };

        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteJsonEntry(archive, "manifest.json", manifest);
            WriteJsonEntry(archive, "users.json", users);
            WriteJsonEntry(archive, "subjects.json", subjects);
            WriteJsonEntry(archive, "questions.json", questions);
            WriteJsonEntry(archive, "exams.json", exams);
            WriteJsonEntry(archive, "classes.json", classes);
            WriteJsonEntry(archive, "invoices.json", invoices);
        }

        var fileName = $"vinaexam-tenant-{tenant.Slug}-{now:yyyyMMdd}.zip";
        return new TenantDataExportFile(fileName, memoryStream.ToArray(), totalRecords);
    }

    private static void WriteJsonEntry<T>(ZipArchive archive, string entryName, T payload)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using var entryStream = entry.Open();
        JsonSerializer.Serialize(entryStream, payload, JsonOptions);
    }
}
