using System.Globalization;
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
    public const string HttpClientName = "cloudinary-download";

    private readonly ITenantContext _tenantContext;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _rootFolder;

    public CloudinaryFileStorageService(
        IOptions<StorageOptions> options,
        ITenantContext tenantContext,
        IHttpClientFactory httpClientFactory)
    {
        _tenantContext = tenantContext;
        _httpClientFactory = httpClientFactory;
        _rootFolder = options.Value.CloudinaryRootFolder.Trim().Trim('/');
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
        var isImage = contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        if (isImage)
        {
            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(fileName, content),
                Folder = OwnPrefix + folder,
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

        var rawParams = new RawUploadParams
        {
            File = new FileDescription(fileName, content),
            Folder = OwnPrefix + folder,
            UseFilename = false,
            UniqueFilename = true,
        };
        var rawResult = await _cloudinary.UploadAsync(rawParams, "raw");
        if (rawResult.Error is not null || rawResult.SecureUrl is null)
        {
            throw new DomainException($"Cloudinary upload failed: {rawResult.Error?.Message ?? "unknown error"}.");
        }

        return new StoredFileResult(rawResult.SecureUrl.ToString(), rawResult.PublicId);
    }

    public async Task<Stream?> OpenReadAsync(string publicId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicId))
        {
            return null;
        }

        EnsureOwned(publicId, "read");

        // Raw files (PDF, Office, ZIP, audio) go through the signed API: public delivery of PDF and ZIP is blocked by
        // default on free Cloudinary accounts. The signed API needs a format for images, public delivery does not.
        var rawUrl = SignedRawDownloadUrl(publicId);
        var imageUrl = _cloudinary.Api.UrlImgUp.Secure(true).BuildUrl(publicId);
        return await TryOpenAsync(rawUrl, cancellationToken) ?? await TryOpenAsync(imageUrl, cancellationToken);
    }

    public async Task DeleteAsync(string publicId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicId))
        {
            return;
        }

        EnsureOwned(publicId, "delete");

        // Destroy only acts on the resource type it is given, and the public ID does not tell which one it is.
        foreach (var type in new[] { ResourceType.Raw, ResourceType.Image })
        {
            var result = await _cloudinary.DestroyAsync(new DeletionParams(publicId) { ResourceType = type, Invalidate = true });
            if (string.Equals(result.Result, "ok", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }
    }

    // Built by hand because the address made by the SDK's DownloadPrivate was refused for raw files.
    private string SignedRawDownloadUrl(string publicId)
    {
        var parameters = new SortedDictionary<string, object>(StringComparer.Ordinal)
        {
            ["public_id"] = publicId,
            ["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            ["type"] = "upload",
        };
        parameters["signature"] = _cloudinary.Api.SignParameters(parameters);
        parameters["api_key"] = _cloudinary.Api.Account.ApiKey;
        var query = string.Join('&', parameters.Select(p => $"{p.Key}={Uri.EscapeDataString((string)p.Value)}"));
        return $"https://api.cloudinary.com/v1_1/{_cloudinary.Api.Account.Cloud}/raw/download?{query}";
    }

    private string OwnPrefix => _tenantContext.CurrentTenantId.HasValue
        ? $"{_rootFolder}/tenants/{_tenantContext.CurrentTenantId.Value:N}/"
        : $"{_rootFolder}/platform/";

    private void EnsureOwned(string publicId, string action)
    {
        // Even a bypassed scope stays inside the configured root, so a local run can never touch production files.
        var requiredPrefix = _tenantContext.IsBypassed ? $"{_rootFolder}/" : OwnPrefix;
        if (!publicId.StartsWith(requiredPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenException($"Cannot {action} files belonging to another tenant.");
        }
    }

    private async Task<Stream?> TryOpenAsync(string url, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        // Files are at most 10 MB; buffering lets the connection be released before the response is written.
        var buffer = new MemoryStream();
        await response.Content.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        return buffer;
    }
}
