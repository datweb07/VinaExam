using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Infrastructure.Storage;

/// <summary>
/// Local filesystem fake/dev implementation of <see cref="IFileStorageService"/>.
/// Used when <c>Storage:Provider = Local</c> so the project runs completely offline in Docker.
/// </summary>
internal sealed class LocalFileStorageService(
    IOptions<StorageOptions> options,
    ITenantContext tenantContext) : IFileStorageService
{
    private readonly StorageOptions _options = options.Value;

    public async Task<StoredFileResult> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        string folder,
        CancellationToken cancellationToken = default)
    {
        var safeFolder = SanitizeSegment(folder);
        var tenantPrefix = GetTenantPrefix();
        var ext = Path.GetExtension(fileName);
        var storedName = $"{Guid.NewGuid():N}{ext}";
        var rootPath = Path.GetFullPath(_options.LocalBasePath);
        var targetDir = Path.Combine(rootPath, tenantPrefix, safeFolder);
        Directory.CreateDirectory(targetDir);

        var fullPath = Path.Combine(targetDir, storedName);
        await using (var fs = File.Create(fullPath))
        {
            await content.CopyToAsync(fs, cancellationToken);
        }

        var publicId = $"{tenantPrefix.Replace('\\', '/')}/{safeFolder}/{storedName}";
        var baseUrl = _options.PublicBaseUrl.TrimEnd('/');
        return new StoredFileResult($"{baseUrl}/{publicId}", publicId);
    }

    public Task<Stream?> OpenReadAsync(string publicId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicId))
        {
            return Task.FromResult<Stream?>(null);
        }

        var expectedPrefix = $"{GetTenantPrefix().Replace('\\', '/')}/";
        if (!tenantContext.IsBypassed
            && !publicId.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new VinaExam.Domain.Common.ForbiddenException("Cannot read files belonging to another tenant.");
        }

        var rootPath = Path.GetFullPath(_options.LocalBasePath);
        var fullPath = Path.GetFullPath(Path.Combine(rootPath, publicId));
        if (!fullPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string publicId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicId))
        {
            return Task.CompletedTask;
        }

        var expectedPrefix = $"{GetTenantPrefix().Replace('\\', '/')}/";
        if (!tenantContext.IsBypassed
            && !publicId.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new VinaExam.Domain.Common.ForbiddenException("Cannot delete files belonging to another tenant.");
        }

        var rootPath = Path.GetFullPath(_options.LocalBasePath);
        var fullPath = Path.GetFullPath(Path.Combine(rootPath, publicId));
        if (fullPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    private string GetTenantPrefix() =>
        tenantContext.CurrentTenantId.HasValue
            ? Path.Combine("tenants", tenantContext.CurrentTenantId.Value.ToString("N"))
            : "platform";

    private static string SanitizeSegment(string value)
    {
        var chars = value.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray();
        return chars.Length == 0 ? "files" : new string(chars);
    }
}
