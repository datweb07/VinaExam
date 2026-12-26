using VinaExam.Domain.Lms;

namespace VinaExam.Application.Common.Interfaces;

/// <summary>Keeps the tenant storage counter equal to the files that really exist, and enforces the plan limit.</summary>
public interface IStorageUsageService
{
    Task EnsureCapacityAsync(long additionalBytes, CancellationToken cancellationToken = default);

    /// <summary>Recomputes usage from the file tables; safe to call any time, so the counter cannot drift.</summary>
    Task<long> RefreshAsync(CancellationToken cancellationToken = default);
}

/// <summary>Validated uploads recorded as <see cref="FileAsset"/> rows.</summary>
public interface IFileAssetStore
{
    /// <summary>Validates, checks quota, stores the bytes and saves a private file readable only through the API.</summary>
    Task<FileAsset> UploadPrivateAsync(string fileName, byte[] content, CancellationToken cancellationToken = default);

    /// <summary>Stores an avatar or question image, removes the previous one and returns its public address.</summary>
    Task<string> ReplacePublicImageAsync(
        Stream content,
        string fileName,
        string folder,
        FileOwnerType ownerType,
        Guid ownerId,
        CancellationToken cancellationToken = default);

    /// <summary>Makes <paramref name="fileAssetIds"/> the exact list attached to the owner. Does not save.</summary>
    Task SetUsagesAsync(
        FileOwnerType ownerType,
        Guid ownerId,
        IReadOnlyList<Guid> fileAssetIds,
        CancellationToken cancellationToken = default);
}
