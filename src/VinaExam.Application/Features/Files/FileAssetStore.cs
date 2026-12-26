using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Lms;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Files;

internal sealed class StorageUsageService(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    IEntitlementService entitlements) : IStorageUsageService
{
    public async Task EnsureCapacityAsync(long additionalBytes, CancellationToken cancellationToken = default)
    {
        if (!tenantContext.CurrentTenantId.HasValue)
        {
            return; // Platform staff files belong to no tenant and use no quota.
        }

        var limit = (await entitlements.GetCurrentEntitlementsAsync(cancellationToken)).MaxStorageBytes;
        if (limit > 0 && await SumAsync(cancellationToken) + additionalBytes > limit)
        {
            throw new DomainException(
                "Organization storage quota has been exceeded. Please contact your administrator.",
                ErrorCodes.StorageQuotaExceeded);
        }
    }

    public async Task<long> RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (tenantContext.CurrentTenantId is not Guid tenantId)
        {
            return 0L;
        }

        var total = await SumAsync(cancellationToken);
        await dbContext.Tenants
            .Where(t => t.Id == tenantId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.StorageUsedBytes, total), cancellationToken);
        return total;
    }

    /// <summary>Soft-deleted assets still occupy storage until purged, so they count.</summary>
    private async Task<long> SumAsync(CancellationToken cancellationToken)
    {
        var assets = await dbContext.FileAssets.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .SumAsync(f => (long?)f.SizeBytes, cancellationToken) ?? 0L;
        var submissions = await dbContext.AssignmentSubmissionAttachments.AsNoTracking()
            .SumAsync(a => (long?)a.SizeBytes, cancellationToken) ?? 0L;
        return assets + submissions;
    }
}

internal sealed class FileAssetStore(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IFileStorageService storage,
    IStorageUsageService usage) : IFileAssetStore
{
    public const string PrivateFolder = "private-files";

    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    public async Task<FileAsset> UploadPrivateAsync(
        string fileName,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        tenantContext.GetRequiredTenantId();
        var (safeName, contentType) = AssignmentAttachmentValidator.ValidateOrThrow(fileName, content);
        await usage.EnsureCapacityAsync(content.LongLength, cancellationToken);

        await using var stream = new MemoryStream(content, writable: false);
        var stored = await storage.UploadAsync(stream, safeName, contentType, PrivateFolder, cancellationToken);
        var asset = FileAsset.Create(
            userId,
            safeName,
            contentType,
            content.LongLength,
            AssignmentAttachmentValidator.ComputeSha256Hex(content),
            stored.PublicId);
        dbContext.FileAssets.Add(asset);
        await dbContext.SaveChangesAsync(cancellationToken);
        await usage.RefreshAsync(cancellationToken);
        return asset;
    }

    public async Task<string> ReplacePublicImageAsync(
        Stream content,
        string fileName,
        string folder,
        FileOwnerType ownerType,
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        string safeName;
        string contentType;
        if (extension == ".gif" && bytes.AsSpan().StartsWith("GIF8"u8))
        {
            (safeName, contentType) = (Path.GetFileName(fileName), "image/gif");
        }
        else
        {
            (safeName, contentType) = AssignmentAttachmentValidator.ValidateOrThrow(fileName, bytes);
            if (!ImageExtensions.Contains(extension))
            {
                throw new DomainException("Only JPEG, PNG, WebP, or GIF images are allowed.", ErrorCodes.FileTypeNotAllowed);
            }
        }

        await usage.EnsureCapacityAsync(bytes.LongLength, cancellationToken);
        await using var upload = new MemoryStream(bytes, writable: false);
        var stored = await storage.UploadAsync(upload, safeName, contentType, folder, cancellationToken);
        if (!tenantContext.CurrentTenantId.HasValue)
        {
            return stored.Url;
        }

        var previous = await (
            from u in dbContext.FileAssetUsages
            join f in dbContext.FileAssets on u.FileAssetId equals f.Id
            where u.OwnerType == ownerType && u.OwnerId == ownerId
            select new { Usage = u, Asset = f })
            .ToListAsync(cancellationToken);

        var asset = FileAsset.Create(
            currentUser.UserId ?? ownerId,
            safeName,
            contentType,
            bytes.LongLength,
            AssignmentAttachmentValidator.ComputeSha256Hex(bytes),
            stored.PublicId);
        dbContext.FileAssets.Add(asset);
        dbContext.FileAssetUsages.Add(FileAssetUsage.Create(asset.Id, ownerType, ownerId));
        dbContext.FileAssetUsages.RemoveRange(previous.Select(p => p.Usage));
        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var old in previous)
        {
            await storage.DeleteAsync(old.Asset.StorageKey, cancellationToken);
            await dbContext.FileAssets.Where(f => f.Id == old.Asset.Id).ExecuteDeleteAsync(cancellationToken);
        }

        await usage.RefreshAsync(cancellationToken);
        return stored.Url;
    }

    public async Task SetUsagesAsync(
        FileOwnerType ownerType,
        Guid ownerId,
        IReadOnlyList<Guid> fileAssetIds,
        CancellationToken cancellationToken = default)
    {
        var wanted = fileAssetIds.Distinct().ToList();
        if (wanted.Count > 20)
        {
            throw new DomainException("At most 20 files can be attached.");
        }

        var existing = await dbContext.FileAssetUsages
            .Where(u => u.OwnerType == ownerType && u.OwnerId == ownerId)
            .ToListAsync(cancellationToken);
        var added = wanted.Where(id => existing.All(e => e.FileAssetId != id)).ToList();
        if (added.Count > 0)
        {
            // Only one's own files can be newly attached; otherwise an ID would be enough to publish someone's file.
            var isAdmin = currentUser.Role == UserRole.Admin;
            var usable = await dbContext.FileAssets.AsNoTracking()
                .CountAsync(f => added.Contains(f.Id) && (isAdmin || f.UploadedByUserId == currentUser.UserId), cancellationToken);
            if (usable != added.Count)
            {
                throw new NotFoundException("One of the selected files was not found.");
            }
        }

        dbContext.FileAssetUsages.RemoveRange(existing.Where(e => !wanted.Contains(e.FileAssetId)));
        dbContext.FileAssetUsages.AddRange(
            added.Select(id => FileAssetUsage.Create(id, ownerType, ownerId, wanted.IndexOf(id))));
    }
}
