using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Files;
using VinaExam.Application.Features.Lms;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Shared file library. Reading a file follows the permission of whatever it is attached to.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/files")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class FilesController(ISender sender) : ControllerBase
{
    private const long MaxRequestBytes = AssignmentAttachmentValidator.MaxFileSizeBytes + (1024 * 1024);

    // Types a browser can display without running anything from the file.
    private static readonly HashSet<string> InlineTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/jpeg", "image/png", "image/webp", "audio/mpeg", "audio/mp4", "text/plain",
    };

    [HttpPost]
    [EnableRateLimiting(RateLimitSettings.UploadPolicyName)]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<FileAssetDto>> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails { Title = "File is required.", Status = StatusCodes.Status400BadRequest });
        }

        await using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        var created = await sender.Send(new UploadFileAssetCommand(file.FileName, buffer.ToArray()), cancellationToken);
        return Created(created.Url, created);
    }

    [HttpGet("mine")]
    public async Task<ActionResult<PagedResult<FileAssetDto>>> Mine(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetMyFilesQuery(search, page, pageSize), cancellationToken));

    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> Content(Guid id, [FromQuery] bool download, CancellationToken cancellationToken)
    {
        var file = await sender.Send(new OpenFileAssetQuery(id), cancellationToken);
        var disposition = new ContentDispositionHeaderValue(download || !InlineTypes.Contains(file.ContentType) ? "attachment" : "inline");
        disposition.SetHttpFileName(file.FileName);
        Response.Headers[HeaderNames.ContentDisposition] = disposition.ToString();
        Response.Headers[HeaderNames.CacheControl] = "private, no-store";
        return File(file.Content, file.ContentType);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteFileAssetCommand(id), cancellationToken);
        return NoContent();
    }
}
