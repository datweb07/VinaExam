using Microsoft.EntityFrameworkCore;

namespace VinaExam.Application.Common.Pagination;

/// <summary>Standard query parameters for paginated, searchable, sortable endpoints.</summary>
public abstract record PagedRequest
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public int Page { get; init; } = DefaultPage;

    public int PageSize { get; init; } = DefaultPageSize;

    public string? Search { get; init; }

    public string? SortBy { get; init; }

    public bool SortDesc { get; init; }

    /// <summary>
    /// Optional opaque keyset pagination cursor (returned as <see cref="PagedResult{T}.NextCursor"/>).
    /// When supplied on supported feeds (AuditLogs, Notifications, Invoices, Ledger), switches from
    /// O(offset) <c>Skip/Take</c> to O(1) keyset seek without executing a separate <c>COUNT(*)</c>.
    /// </summary>
    public string? Cursor { get; init; }

    public int NormalizedPage => Page < 1 ? DefaultPage : Page;

    public int NormalizedPageSize => Math.Clamp(PageSize, 1, MaxPageSize);
}

/// <summary>Standard paginated response envelope (supports both offset and additive keyset cursor navigation).</summary>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    string? NextCursor = null)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPreviousPage => Page > 1;

    public bool HasNextPage => NextCursor is not null || Page < TotalPages;
}

public static class PaginationExtensions
{
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = page < 1 ? PagedRequest.DefaultPage : page;
        var normalizedPageSize = Math.Clamp(pageSize, 1, PagedRequest.MaxPageSize);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = totalCount == 0
            ? []
            : await query
                .Skip((normalizedPage - 1) * normalizedPageSize)
                .Take(normalizedPageSize)
                .ToListAsync(cancellationToken);

        return new PagedResult<T>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    public static async Task<PagedResult<T>> ToPagedResultWithCursorAsync<T>(
        this IQueryable<T> query,
        int page,
        int pageSize,
        Func<T, (DateTimeOffset TimestampUtc, Guid Id)> cursorSelector,
        CancellationToken cancellationToken = default)
    {
        var result = await query.ToPagedResultAsync(page, pageSize, cancellationToken);
        if (!result.HasNextPage || result.Items.Count == 0)
        {
            return result;
        }

        var (ts, id) = cursorSelector(result.Items[^1]);
        return result with { NextCursor = KeysetCursor.Encode(ts, id) };
    }
}
