using System.Security.Cryptography;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

public sealed record AssignmentAttachmentDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string DownloadUrl,
    DateTimeOffset CreatedAt);

public sealed record AssignmentAttachmentDownloadDto(
    Stream Content,
    string FileName,
    string ContentType);

public static class AssignmentAttachmentValidator
{
    public const int MaxFilesPerAssignment = 5;
    public const long MaxFileSizeBytes = 10L * 1024L * 1024L; // 10 MB

    private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".txt"] = "text/plain",
        [".zip"] = "application/zip",
    };

    public static (string SafeFileName, string NormalizedContentType) ValidateOrThrow(
        string? rawFileName,
        byte[] bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            throw new DomainException("Uploaded file cannot be empty.", ErrorCodes.ValidationFailed);
        }

        if (bytes.Length > MaxFileSizeBytes)
        {
            throw new DomainException(
                $"File exceeds the maximum allowed size of {MaxFileSizeBytes / (1024 * 1024)} MB.",
                ErrorCodes.FileTooLarge);
        }

        var fileName = Path.GetFileName(rawFileName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new DomainException("File name is required.", ErrorCodes.ValidationFailed);
        }

        if (fileName.Length > 200)
        {
            var extTrim = Path.GetExtension(fileName);
            fileName = fileName[..Math.Max(1, 200 - extTrim.Length)] + extTrim;
        }

        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.TryGetValue(ext, out var canonicalMime))
        {
            throw new DomainException(
                $"File type '{ext}' is not allowed. Supported types: pdf, docx, jpg, jpeg, png, webp, txt, zip.",
                ErrorCodes.FileTypeNotAllowed);
        }

        if (!MatchesMagicBytes(ext, bytes))
        {
            throw new DomainException(
                $"File content does not match the declared '{ext}' format or failed safety inspection.",
                ErrorCodes.FileTypeNotAllowed);
        }

        return (fileName, canonicalMime);
    }

    public static bool MatchesMagicBytes(string ext, ReadOnlySpan<byte> bytes)
    {
        // Reject Windows PE (MZ) and Linux ELF executables regardless of extension
        if (bytes.Length >= 2 && bytes[0] == 0x4D && bytes[1] == 0x5A)
        {
            return false;
        }

        if (bytes.Length >= 4 && bytes[0] == 0x7F && bytes[1] == 0x45 && bytes[2] == 0x4C && bytes[3] == 0x46)
        {
            return false;
        }

        return ext switch
        {
            ".pdf" => bytes.Length >= 5
                && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46 && bytes[4] == 0x2D, // %PDF-
            ".png" => bytes.Length >= 8
                && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
                && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A,
            ".jpg" or ".jpeg" => bytes.Length >= 3
                && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            ".webp" => bytes.Length >= 12
                && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 // RIFF
                && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50, // WEBP
            ".docx" or ".zip" => bytes.Length >= 4
                && bytes[0] == 0x50 && bytes[1] == 0x4B && (bytes[2] == 0x03 || bytes[2] == 0x05 || bytes[2] == 0x07),
            ".txt" => !bytes[..Math.Min(bytes.Length, 4096)].Contains((byte)0x00),
            _ => false,
        };
    }

    public static string ComputeSha256Hex(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}

public sealed record UploadAssignmentAttachmentCommand(
    Guid AssignmentId,
    string FileName,
    string ContentType,
    byte[] Content) : IRequest<AssignmentAttachmentDto>;

internal sealed class UploadAssignmentAttachmentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IEntitlementService entitlements,
    IFileStorageService fileStorage,
    ISignedAttachmentUrlService signedUrlService,
    TimeProvider timeProvider) : IRequestHandler<UploadAssignmentAttachmentCommand, AssignmentAttachmentDto>
{
    public async Task<AssignmentAttachmentDto> Handle(
        UploadAssignmentAttachmentCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        var (safeFileName, canonicalMime) = AssignmentAttachmentValidator.ValidateOrThrow(
            request.FileName,
            request.Content);

        var assignment = await (
            from a in dbContext.Assignments.AsNoTracking()
            join e in dbContext.Enrollments.AsNoTracking() on a.ClassGroupId equals e.ClassGroupId
            where a.Id == request.AssignmentId
                && e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
            select a)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Assignment '{request.AssignmentId}' was not found.");

        var now = timeProvider.GetUtcNow();
        if (now > assignment.DueAt && !assignment.AllowLateSubmission)
        {
            throw new DomainException("Late submissions are not allowed for this assignment.");
        }

        var existingSub = await dbContext.AssignmentSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.AssignmentId == assignment.Id && s.StudentId == studentId,
                cancellationToken);

        if (existingSub is not null)
        {
            if (existingSub.Status == AssignmentSubmissionStatus.Graded)
            {
                throw new DomainException("This assignment has already been graded and cannot be modified.");
            }

            if (!assignment.AllowResubmission)
            {
                throw new DomainException("Resubmission is disabled for this assignment.");
            }
        }

        var sha256 = AssignmentAttachmentValidator.ComputeSha256Hex(request.Content);

        var currentAttachments = await dbContext.AssignmentSubmissionAttachments
            .AsNoTracking()
            .Where(a => a.AssignmentId == assignment.Id && a.StudentId == studentId)
            .ToListAsync(cancellationToken);

        // Idempotent retry: if exact same file hash + name is already attached, return it without re-uploading.
        var duplicate = currentAttachments.FirstOrDefault(
            a => string.Equals(a.Sha256Hash, sha256, StringComparison.OrdinalIgnoreCase)
                && string.Equals(a.FileName, safeFileName, StringComparison.OrdinalIgnoreCase));
        if (duplicate is not null)
        {
            return new AssignmentAttachmentDto(
                duplicate.Id,
                duplicate.FileName,
                duplicate.ContentType,
                duplicate.SizeBytes,
                signedUrlService.CreateDownloadUrl(duplicate.Id, tenantId, studentId),
                duplicate.CreatedAt);
        }

        if (currentAttachments.Count >= AssignmentAttachmentValidator.MaxFilesPerAssignment)
        {
            throw new DomainException(
                $"Maximum {AssignmentAttachmentValidator.MaxFilesPerAssignment} files allowed per assignment submission.",
                ErrorCodes.AssignmentAttachmentLimitExceeded);
        }

        var entitlementSnapshot = await entitlements.GetCurrentEntitlementsAsync(cancellationToken);
        var currentTenantStorageUsed = await dbContext.AssignmentSubmissionAttachments
            .AsNoTracking()
            .SumAsync(a => (long?)a.SizeBytes, cancellationToken) ?? 0L;

        if (entitlementSnapshot.MaxStorageBytes > 0
            && currentTenantStorageUsed + request.Content.LongLength > entitlementSnapshot.MaxStorageBytes)
        {
            throw new DomainException(
                "Organization storage quota has been exceeded. Please contact your administrator.",
                ErrorCodes.StorageQuotaExceeded);
        }

        await using var stream = new MemoryStream(request.Content, writable: false);
        var stored = await fileStorage.UploadAsync(
            stream,
            safeFileName,
            canonicalMime,
            "private-submissions",
            cancellationToken);

        var entity = AssignmentSubmissionAttachment.Create(
            assignment.Id,
            studentId,
            existingSub?.Id,
            safeFileName,
            canonicalMime,
            request.Content.LongLength,
            stored.PublicId,
            sha256);

        dbContext.AssignmentSubmissionAttachments.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new AssignmentAttachmentDto(
            entity.Id,
            entity.FileName,
            entity.ContentType,
            entity.SizeBytes,
            signedUrlService.CreateDownloadUrl(entity.Id, tenantId, studentId),
            entity.CreatedAt);
    }
}

public sealed record DeleteAssignmentAttachmentCommand(
    Guid AssignmentId,
    Guid AttachmentId) : IRequest;

internal sealed class DeleteAssignmentAttachmentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileStorageService fileStorage) : IRequestHandler<DeleteAssignmentAttachmentCommand>
{
    public async Task Handle(DeleteAssignmentAttachmentCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var attachment = await dbContext.AssignmentSubmissionAttachments
            .FirstOrDefaultAsync(
                a => a.Id == request.AttachmentId
                    && a.AssignmentId == request.AssignmentId
                    && a.StudentId == studentId,
                cancellationToken)
            ?? throw new NotFoundException($"Attachment '{request.AttachmentId}' was not found.");

        var existingSub = await dbContext.AssignmentSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.AssignmentId == request.AssignmentId && s.StudentId == studentId,
                cancellationToken);

        if (existingSub is not null && existingSub.Status == AssignmentSubmissionStatus.Graded)
        {
            throw new DomainException("Cannot remove attachments after the assignment has been graded.");
        }

        var storageKey = attachment.StorageKey;
        dbContext.AssignmentSubmissionAttachments.Remove(attachment);
        await dbContext.SaveChangesAsync(cancellationToken);

        await fileStorage.DeleteAsync(storageKey, cancellationToken);
    }
}

public sealed record DownloadAssignmentAttachmentQuery(
    Guid AttachmentId,
    long ExpiresUnixSeconds,
    string Signature) : IRequest<AssignmentAttachmentDownloadDto>;

internal sealed class DownloadAssignmentAttachmentQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ISignedAttachmentUrlService signedUrlService,
    IFileStorageService fileStorage) : IRequestHandler<DownloadAssignmentAttachmentQuery, AssignmentAttachmentDownloadDto>
{
    public async Task<AssignmentAttachmentDownloadDto> Handle(
        DownloadAssignmentAttachmentQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        if (!signedUrlService.Validate(
            request.AttachmentId,
            tenantId,
            userId,
            request.ExpiresUnixSeconds,
            request.Signature))
        {
            throw new ForbiddenException("Download link is invalid or has expired.");
        }

        var attachment = await dbContext.AssignmentSubmissionAttachments
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.AttachmentId, cancellationToken)
            ?? throw new NotFoundException($"Attachment '{request.AttachmentId}' was not found.");

        var isStaff = currentUser.Role is UserRole.Teacher or UserRole.Admin;
        if (!isStaff && attachment.StudentId != userId)
        {
            // Allow teammates in the same study group to download group-assignment attachments
            var isTeammate = await (
                from a in dbContext.Assignments.AsNoTracking()
                join g in dbContext.ClassStudyGroups.AsNoTracking() on a.ClassGroupId equals g.ClassGroupId
                join m1 in dbContext.ClassStudyGroupMembers.AsNoTracking() on g.Id equals m1.StudyGroupId
                join m2 in dbContext.ClassStudyGroupMembers.AsNoTracking() on g.Id equals m2.StudyGroupId
                where a.Id == attachment.AssignmentId
                    && a.IsGroupAssignment
                    && m1.StudentId == attachment.StudentId
                    && m2.StudentId == userId
                select g.Id)
                .AnyAsync(cancellationToken);

            if (!isTeammate)
            {
                throw new ForbiddenException("You do not have permission to download this attachment.");
            }
        }

        var stream = await fileStorage.OpenReadAsync(attachment.StorageKey, cancellationToken)
            ?? throw new NotFoundException($"Stored file for attachment '{request.AttachmentId}' was not found.");

        return new AssignmentAttachmentDownloadDto(stream, attachment.FileName, attachment.ContentType);
    }
}
