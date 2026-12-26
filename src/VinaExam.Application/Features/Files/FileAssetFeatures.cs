using System.Text.RegularExpressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Files;

public sealed record FileAssetDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Url,
    DateTimeOffset CreatedAt,
    int UsageCount = 0);

public static partial class FileAssetUrls
{
    public static string ContentUrl(Guid id) => $"/api/v1/files/{id}/content";

    /// <summary>The asset behind an internal file address, or null for an ordinary link.</summary>
    public static Guid? TryParse(string? url) =>
        url is not null && ContentUrlPattern().Match(url) is { Success: true } match ? Guid.Parse(match.Groups[1].Value) : null;

    [GeneratedRegex(@"^/api/v1/files/([0-9a-fA-F-]{36})/content$")]
    private static partial Regex ContentUrlPattern();
}

internal static class FileAssetQueries
{
    public static FileAssetDto ToDto(this FileAsset f, int usageCount = 0) =>
        new(f.Id, f.FileName, f.ContentType, f.SizeBytes, FileAssetUrls.ContentUrl(f.Id), f.CreatedAt, usageCount);

    /// <summary>Attached files grouped by owner, one query for any number of owners.</summary>
    public static async Task<ILookup<Guid, FileAssetDto>> GetAttachedFilesAsync(
        this IAppDbContext dbContext,
        FileOwnerType ownerType,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken cancellationToken)
    {
        if (ownerIds.Count == 0)
        {
            return Array.Empty<FileAssetDto>().ToLookup(_ => Guid.Empty);
        }

        var rows = await (
            from u in dbContext.FileAssetUsages.AsNoTracking()
            join f in dbContext.FileAssets.AsNoTracking() on u.FileAssetId equals f.Id
            where u.OwnerType == ownerType && ownerIds.Contains(u.OwnerId)
            orderby u.SortOrder
            select new { u.OwnerId, File = f })
            .ToListAsync(cancellationToken);
        return rows.ToLookup(r => r.OwnerId, r => r.File.ToDto());
    }
}

public sealed record UploadFileAssetCommand(string FileName, byte[] Content) : IRequest<FileAssetDto>;

internal sealed class UploadFileAssetCommandValidator : AbstractValidator<UploadFileAssetCommand>
{
    public UploadFileAssetCommandValidator()
    {
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(260);
        RuleFor(x => x.Content).NotEmpty();
    }
}

internal sealed class UploadFileAssetCommandHandler(IFileAssetStore store) : IRequestHandler<UploadFileAssetCommand, FileAssetDto>
{
    public async Task<FileAssetDto> Handle(UploadFileAssetCommand request, CancellationToken cancellationToken) =>
        (await store.UploadPrivateAsync(request.FileName, request.Content, cancellationToken)).ToDto();
}

public sealed record GetMyFilesQuery(string? Search, int Page = 1, int PageSize = 20) : IRequest<PagedResult<FileAssetDto>>;

internal sealed class GetMyFilesQueryValidator : AbstractValidator<GetMyFilesQuery>
{
    public GetMyFilesQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(200);
    }
}

internal sealed class GetMyFilesQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetMyFilesQuery, PagedResult<FileAssetDto>>
{
    public async Task<PagedResult<FileAssetDto>> Handle(GetMyFilesQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var query = dbContext.FileAssets.AsNoTracking()
            .Where(f => f.UploadedByUserId == userId
                && !dbContext.FileAssetUsages.Any(u => u.FileAssetId == f.Id
                    && (u.OwnerType == FileOwnerType.Avatar || u.OwnerType == FileOwnerType.QuestionImage)));
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
#pragma warning disable CA1304, CA1311, CA1862 // Translated to SQL lower().
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(f => f.FileName.ToLower().Contains(term));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(f => f.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(f => new { File = f, Usages = dbContext.FileAssetUsages.Count(u => u.FileAssetId == f.Id) })
            .ToListAsync(cancellationToken);
        return new PagedResult<FileAssetDto>(rows.Select(r => r.File.ToDto(r.Usages)).ToList(), request.Page, request.PageSize, total);
    }
}

public sealed record DeleteFileAssetCommand(Guid Id) : IRequest;

internal sealed class DeleteFileAssetCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileStorageService storage,
    IStorageUsageService usage) : IRequestHandler<DeleteFileAssetCommand>
{
    public async Task Handle(DeleteFileAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await dbContext.FileAssets.SingleOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<FileAsset>(request.Id);
        if (asset.UploadedByUserId != currentUser.UserId && currentUser.Role != UserRole.Admin)
        {
            throw NotFoundException.For<FileAsset>(request.Id);
        }

        var usages = await dbContext.FileAssetUsages.CountAsync(u => u.FileAssetId == asset.Id, cancellationToken);
        if (usages > 0)
        {
            throw new ConflictException($"This file is used in {usages} places. Remove it there first.", ErrorCodes.FileInUse);
        }

        await dbContext.FileAssets.Where(f => f.Id == asset.Id).ExecuteDeleteAsync(cancellationToken);
        await storage.DeleteAsync(asset.StorageKey, cancellationToken);
        await usage.RefreshAsync(cancellationToken);
    }
}

public sealed record OpenFileAssetQuery(Guid Id) : IRequest<AssignmentAttachmentDownloadDto>;

/// <summary>
/// Read permission follows the record the file is attached to: hiding a material on the course page closes its file
/// too, even for someone who kept the address.
/// </summary>
internal sealed class OpenFileAssetQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileStorageService storage,
    TimeProvider timeProvider) : IRequestHandler<OpenFileAssetQuery, AssignmentAttachmentDownloadDto>
{
    public async Task<AssignmentAttachmentDownloadDto> Handle(OpenFileAssetQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var asset = await dbContext.FileAssets.AsNoTracking()
            .SingleOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<FileAsset>(request.Id);

        if (asset.UploadedByUserId != userId
            && currentUser.Role != UserRole.Admin
            && !await CanReadThroughUsageAsync(asset.Id, userId, cancellationToken))
        {
            throw NotFoundException.For<FileAsset>(request.Id);
        }

        var stream = await storage.OpenReadAsync(asset.StorageKey, cancellationToken)
            ?? throw new NotFoundException($"Stored file '{request.Id}' was not found.");
        return new AssignmentAttachmentDownloadDto(stream, asset.FileName, asset.ContentType);
    }

    private async Task<bool> CanReadThroughUsageAsync(Guid assetId, Guid userId, CancellationToken cancellationToken)
    {
        var usages = await dbContext.FileAssetUsages.AsNoTracking()
            .Where(u => u.FileAssetId == assetId)
            .Select(u => new { u.OwnerType, u.OwnerId })
            .ToListAsync(cancellationToken);
        foreach (var usage in usages)
        {
            if (await CanReadOwnerAsync(usage.OwnerType, usage.OwnerId, userId, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<bool> CanReadOwnerAsync(FileOwnerType type, Guid ownerId, Guid userId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        switch (type)
        {
            case FileOwnerType.Material:
            {
                var classId = await dbContext.LearningMaterials.AsNoTracking()
                    .Where(m => m.Id == ownerId).Select(m => (Guid?)m.ClassGroupId).SingleOrDefaultAsync(cancellationToken);
                return classId.HasValue
                    && await CanReadClassAsync(classId.Value, userId, cancellationToken)
                    && (currentUser.Role == UserRole.Teacher
                        || (await dbContext.LearningMaterials.VisibleToLearners(dbContext, now).AnyAsync(m => m.Id == ownerId, cancellationToken)
                            && await IsUnlockedAsync(ContentItemType.Material, ownerId, classId.Value, userId, now, cancellationToken)));
            }

            case FileOwnerType.Assignment:
            {
                var classId = await dbContext.Assignments.AsNoTracking()
                    .Where(a => a.Id == ownerId).Select(a => (Guid?)a.ClassGroupId).SingleOrDefaultAsync(cancellationToken);
                if (!classId.HasValue || !await CanReadClassAsync(classId.Value, userId, cancellationToken))
                {
                    return false;
                }

                if (currentUser.Role == UserRole.Teacher)
                {
                    return true;
                }

                var visible = currentUser.Role == UserRole.Student
                    ? dbContext.Assignments.VisibleToStudent(dbContext, userId, now)
                    : dbContext.Assignments.VisibleToLearners(dbContext, now).Where(a => !a.OnlyForOverrides);
                return await visible.AnyAsync(a => a.Id == ownerId, cancellationToken)
                    && await IsUnlockedAsync(ContentItemType.Assignment, ownerId, classId.Value, userId, now, cancellationToken);
            }

            case FileOwnerType.Announcement:
            {
                var announcement = await dbContext.ClassAnnouncements.AsNoTracking()
                    .Where(a => a.Id == ownerId)
                    .Select(a => new { a.ClassGroupId, a.IsArchived, a.ScheduledPublishAt })
                    .SingleOrDefaultAsync(cancellationToken);
                return announcement is not null
                    && await CanReadClassAsync(announcement.ClassGroupId, userId, cancellationToken)
                    && (currentUser.Role == UserRole.Teacher
                        || (!announcement.IsArchived && (announcement.ScheduledPublishAt is null || announcement.ScheduledPublishAt <= now)));
            }

            case FileOwnerType.ContentPage:
            {
                var classId = await dbContext.ClassContentItems.AsNoTracking()
                    .Where(i => i.Id == ownerId).Select(i => (Guid?)i.ClassGroupId).SingleOrDefaultAsync(cancellationToken);
                if (!classId.HasValue || !await CanReadClassAsync(classId.Value, userId, cancellationToken))
                {
                    return false;
                }

                if (currentUser.Role == UserRole.Teacher)
                {
                    return true;
                }

                if (await ClassContentVisibility.BlockedItems(dbContext, now).AnyAsync(i => i.Id == ownerId, cancellationToken))
                {
                    return false;
                }

                if (currentUser.Role != UserRole.Student)
                {
                    return true;
                }

                var course = await CourseContentState.LoadAsync(dbContext, classId.Value, cancellationToken);
                var learner = (await LearnerCourseProgress.LoadAsync(dbContext, [course], [userId], now, cancellationToken))[userId];
                return course.Evaluate(learner, now).TryGetValue(ownerId, out var access) && access.CanOpen;
            }

            case FileOwnerType.ParentMessage:
                return await (
                    from m in dbContext.ParentTeacherMessages.AsNoTracking()
                    join t in dbContext.ParentTeacherThreads.AsNoTracking() on m.ThreadId equals t.Id
                    where m.Id == ownerId && (t.ParentUserId == userId || t.TeacherUserId == userId)
                    select m.Id)
                    .AnyAsync(cancellationToken);

            case FileOwnerType.SubmissionFeedback:
            {
                var row = await (
                    from s in dbContext.AssignmentSubmissions.AsNoTracking()
                    join a in dbContext.Assignments.AsNoTracking() on s.AssignmentId equals a.Id
                    where s.Id == ownerId
                    select new { Submission = s, Assignment = a })
                    .SingleOrDefaultAsync(cancellationToken);
                return row is not null
                    && (currentUser.Role == UserRole.Teacher
                        ? await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, row.Assignment.ClassGroupId, cancellationToken)
                        : row.Submission.StudentId == userId
                            && row.Submission.IsGradePublished
                            && row.Assignment.AreGradesVisibleToStudent(now));
            }

            case FileOwnerType.LeaveRequest:
            {
                var leave = await dbContext.StudentLeaveRequests.AsNoTracking()
                    .Where(l => l.Id == ownerId)
                    .Select(l => new { l.StudentId, l.ClassGroupId })
                    .SingleOrDefaultAsync(cancellationToken);
                if (leave is null)
                {
                    return false;
                }

                if (leave.StudentId == userId)
                {
                    return true;
                }

                if (currentUser.Role == UserRole.Parent)
                {
                    return await dbContext.ParentStudentLinks.AsNoTracking()
                        .AnyAsync(l => l.ParentId == userId && l.StudentId == leave.StudentId, cancellationToken);
                }

                return currentUser.Role == UserRole.Teacher
                    && await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, leave.ClassGroupId, cancellationToken);
            }

            default:
                return false;
        }
    }

    private async Task<bool> CanReadClassAsync(Guid classId, Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, classId, cancellationToken);
            return true;
        }
        catch (ForbiddenException)
        {
            return false;
        }
    }

    private async Task<bool> IsUnlockedAsync(
        ContentItemType type, Guid referenceId, Guid classId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        currentUser.Role != UserRole.Student
        || !(await LearnerContentLocks.GetLockedReferencesAsync(dbContext, userId, [classId], now, cancellationToken))
            .Contains((type, referenceId));
}
