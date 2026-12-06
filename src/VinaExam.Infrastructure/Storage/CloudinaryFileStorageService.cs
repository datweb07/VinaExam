using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;

namespace VinaExam.Infrastructure.Storage;

/// <summary>
/// Cloudinary implementation of <see cref="IFileStorageService"/>, enabled when
/// <c>Storage:Provider = Cloudinary</c> with credentials from environment variables.
/// </summary>
internal sealed class CloudinaryFileStorageService : IFileStorageService
{
    private readonly Cloudinary _cloudinary;
    private readonly ITenantContext _tenantContext;

    public CloudinaryFileStorageService(IOptions<StorageOptions> options, ITenantContext tenantContext)
    {
        _tenantContext = tenantContext;
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.CloudinaryCloudName)
            || string.IsNullOrWhiteSpace(settings.CloudinaryApiKey)
            || string.IsNullOrWhiteSpace(settings.CloudinaryApiSecret))
        {
            throw new InvalidOperationException(
                "Cloudinary credentials (Storage__CloudinaryCloudName, Storage__CloudinaryApiKey, Storage__CloudinaryApiSecret) are required when Storage:Provider is Cloudinary.");
        }

        var account = new Account(
            settings.CloudinaryCloudName,
            settings.CloudinaryApiKey,
            settings.CloudinaryApiSecret);
        _cloudinary = new Cloudinary(account) { Api = { Secure = true } };
    }

    public async Task<StoredFileResult> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        string folder,
        CancellationToken cancellationToken = default)
    {
        var tenantScope = _tenantContext.CurrentTenantId.HasValue
            ? $"tenants/{_tenantContext.CurrentTenantId.Value:N}"
            : "platform";

        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(fileName, content),
            Folder = $"vinaexam/{tenantScope}/{folder}",
            UseFilename = false,
            UniqueFilename = true,
        };

        var result = await _cloudinary.UploadAsync(uploadParams, cancellationToken);
        if (result.Error is not null || result.SecureUrl is null)
        {
            throw new DomainException($"Cloudinary upload failed: {result.Error?.Message ?? "unknown error"}.");
        }

        return new StoredFileResult(result.SecureUrl.ToString(), result.PublicId);
    }

    public async Task DeleteAsync(string publicId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicId))
        {
            return;
        }

        var expectedPrefix = _tenantContext.CurrentTenantId.HasValue
            ? $"vinaexam/tenants/{_tenantContext.CurrentTenantId.Value:N}/"
            : "vinaexam/platform/";
        if (!_tenantContext.IsBypassed
            && !publicId.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenException("Cannot delete files belonging to another tenant.");
        }

        await _cloudinary.DestroyAsync(new DeletionParams(publicId));
    }
}
