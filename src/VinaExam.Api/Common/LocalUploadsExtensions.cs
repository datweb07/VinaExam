using Microsoft.Extensions.Options;
using VinaExam.Infrastructure.Storage;

namespace VinaExam.Api.Common;

/// <summary>
/// Serves avatars and question images saved by the local storage provider, the way Cloudinary serves them in
/// production. Every other folder holds private files and stays reachable only through authorised endpoints.
/// </summary>
public static class LocalUploadsExtensions
{
    private static readonly string[] PublicFolders = ["avatars", "questions"];

    private static readonly Dictionary<string, string> ImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
    };

    public static void MapLocalUploads(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<StorageOptions>>().Value;
        if (string.Equals(options.Provider, "Cloudinary", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var root = Path.GetFullPath(options.LocalBasePath);
        app.MapGet("/uploads/tenants/{tenantId:guid}/{folder}/{fileName}", (Guid tenantId, string folder, string fileName) =>
                Serve(root, Path.Combine("tenants", tenantId.ToString("N")), folder, fileName))
            .AllowAnonymous()
            .ExcludeFromDescription();
        app.MapGet("/uploads/platform/{folder}/{fileName}", (string folder, string fileName) =>
                Serve(root, "platform", folder, fileName))
            .AllowAnonymous()
            .ExcludeFromDescription();
    }

    private static IResult Serve(string root, string scope, string folder, string fileName)
    {
        // Stored names are always "{guid:N}{ext}", so anything else (including "..") is refused.
        if (!PublicFolders.Contains(folder)
            || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _)
            || !ImageTypes.TryGetValue(Path.GetExtension(fileName), out var contentType))
        {
            return Results.NotFound();
        }

        var path = Path.Combine(root, scope, folder, Path.GetFileName(fileName));
        return File.Exists(path) ? Results.File(path, contentType) : Results.NotFound();
    }
}
