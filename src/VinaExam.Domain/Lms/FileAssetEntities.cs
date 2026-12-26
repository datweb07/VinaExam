using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

public enum FileOwnerType
{
    Material = 1,
    Assignment = 2,
    Announcement = 3,
    ParentMessage = 4,
    SubmissionFeedback = 5,
    LeaveRequest = 6,
    SupportTicket = 7,
    ContentPage = 8,
    Avatar = 9,
    QuestionImage = 10,
}

/// <summary>One stored file. Attaching it somewhere adds a <see cref="FileAssetUsage"/>, never another copy.</summary>
public sealed class FileAsset : Entity, ITenantEntity, IAuditableEntity, IAuditLogged, ISoftDeletable
{
    private FileAsset()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UploadedByUserId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    public string Sha256Hash { get; private set; } = string.Empty;

    [AuditMasked]
    public string StorageKey { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static FileAsset Create(
        Guid uploadedByUserId,
        string fileName,
        string contentType,
        long sizeBytes,
        string sha256Hash,
        string storageKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256Hash);
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        if (sizeBytes <= 0)
        {
            throw new DomainException("File size must be greater than zero.");
        }

        return new FileAsset
        {
            UploadedByUserId = uploadedByUserId,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            SizeBytes = sizeBytes,
            Sha256Hash = sha256Hash,
            StorageKey = storageKey,
        };
    }
}

/// <summary>Where a <see cref="FileAsset"/> is attached. Read permission is derived from the owner record.</summary>
public sealed class FileAssetUsage : Entity, ITenantEntity
{
    private FileAssetUsage()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid FileAssetId { get; private set; }

    public FileOwnerType OwnerType { get; private set; }

    public Guid OwnerId { get; private set; }

    public int SortOrder { get; private set; }

    public static FileAssetUsage Create(Guid fileAssetId, FileOwnerType ownerType, Guid ownerId, int sortOrder = 0) =>
        new()
        {
            FileAssetId = fileAssetId,
            OwnerType = ownerType,
            OwnerId = ownerId,
            SortOrder = Math.Max(0, sortOrder),
        };
}
