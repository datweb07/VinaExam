namespace VinaExam.Application.Common.Interfaces;

public sealed record StoredFileResult(string Url, string PublicId);

/// <summary>
/// Abstraction over file/image storage (Local Fake in dev, Cloudinary in production).
/// Selected via <c>Storage:Provider</c>.
/// </summary>
public interface IFileStorageService
{
    Task<StoredFileResult> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        string folder,
        CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(string publicId, CancellationToken cancellationToken = default);

    Task DeleteAsync(string publicId, CancellationToken cancellationToken = default);
}
