namespace VinaExam.Infrastructure.Storage;

/// <summary>
/// File storage configuration bound from the <c>Storage</c> section.
/// Set <c>Provider</c> to <c>Local</c> (dev/fake) or <c>Cloudinary</c>.
/// </summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string Provider { get; init; } = "Local";

    public string LocalBasePath { get; init; } = "uploads";

    public string PublicBaseUrl { get; init; } = "/uploads";

    public string? CloudinaryCloudName { get; init; }

    public string? CloudinaryApiKey { get; init; }

    public string? CloudinaryApiSecret { get; init; }

    /// <summary>First folder of every Cloudinary public ID. Use a separate one (e.g. vinaexam-dev) outside production.</summary>
    public string CloudinaryRootFolder { get; init; } = "vinaexam";
}
