using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace VinaExam.Api.Common;

/// <summary>
/// Computes a weak RFC 9110 ETag (<c>W/"&lt;sha256-16bytes&gt;"</c>) over 200 OK JSON responses
/// on GET/HEAD endpoints and short-circuits with <c>304 Not Modified</c> when the client's
/// <c>If-None-Match</c> header matches. Using a weak validator preserves compatibility with
/// Brotli/Gzip response compression while eliminating redundant payload transfers.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
internal sealed class ConditionalETagAttribute : Attribute, IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            await next();
            return;
        }

        if (context.Result is ObjectResult objectResult
            && objectResult.Value is not null
            && (objectResult.StatusCode is null or StatusCodes.Status200OK))
        {
            var jsonOptions = context.HttpContext.RequestServices
                .GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
            var bytes = JsonSerializer.SerializeToUtf8Bytes(objectResult.Value, jsonOptions);
            var hash = SHA256.HashData(bytes);
            var etag = $"W/\"{Convert.ToHexString(hash.AsSpan(0, 16))}\"";

            context.HttpContext.Response.Headers[HeaderNames.ETag] = etag;

            if (MatchesIfNoneMatch(request.Headers[HeaderNames.IfNoneMatch], etag))
            {
                context.Result = new StatusCodeResult(StatusCodes.Status304NotModified);
            }
        }

        await next();
    }

    internal static bool MatchesIfNoneMatch(string? ifNoneMatchHeader, string currentETag)
    {
        if (string.IsNullOrWhiteSpace(ifNoneMatchHeader))
        {
            return false;
        }

        var normalizedCurrent = NormalizeWeakTag(currentETag);

        foreach (var raw in ifNoneMatchHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (raw == "*")
            {
                return true;
            }

            if (string.Equals(NormalizeWeakTag(raw), normalizedCurrent, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string NormalizeWeakTag(string tag)
    {
        var trimmed = tag.Trim();
        return trimmed.StartsWith("W/", StringComparison.OrdinalIgnoreCase)
            ? trimmed[2..].Trim()
            : trimmed;
    }
}
