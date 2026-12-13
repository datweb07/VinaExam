using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;

namespace VinaExam.Application.Features.AuditLogs;

public sealed record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string? UserEmail,
    string Action,
    string EntityName,
    string EntityId,
    string? OldValues,
    string? NewValues,
    string? IpAddress,
    string? TraceId,
    DateTimeOffset OccurredAt);

public sealed record GetAuditLogsQuery : PagedRequest, IRequest<PagedResult<AuditLogDto>>
{
    public string? EntityName { get; init; }

    public string? Action { get; init; }

    public Guid? UserId { get; init; }

    public string? ActorEmail { get; init; }

    public DateTimeOffset? FromUtc { get; init; }

    public DateTimeOffset? ToUtc { get; init; }
}

internal sealed class GetAuditLogsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetAuditLogsQuery, PagedResult<AuditLogDto>>
{
    public async Task<PagedResult<AuditLogDto>> Handle(GetAuditLogsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.EntityName))
        {
            var entity = request.EntityName.Trim();
            query = query.Where(a => a.EntityName == entity);
        }

        if (!string.IsNullOrWhiteSpace(request.Action))
        {
            var action = request.Action.Trim();
            query = query.Where(a => a.Action == action);
        }

        if (request.UserId.HasValue)
        {
            query = query.Where(a => a.UserId == request.UserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.ActorEmail))
        {
            var term = request.ActorEmail.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862
            query = query.Where(a => a.UserEmail != null && a.UserEmail.ToLower().Contains(term));
#pragma warning restore CA1304, CA1311, CA1862
        }

        if (request.FromUtc.HasValue)
        {
            query = query.Where(a => a.OccurredAt >= request.FromUtc.Value);
        }

        if (request.ToUtc.HasValue)
        {
            query = query.Where(a => a.OccurredAt <= request.ToUtc.Value);
        }

        // Keyset pagination path: O(1) seek on (OccurredAt DESC, Id DESC), skipping OFFSET and COUNT(*).
        if (string.IsNullOrWhiteSpace(request.SortBy)
            && KeysetCursor.TryDecode(request.Cursor, out var cursorTs, out var cursorId))
        {
            var pageSize = request.NormalizedPageSize;
            var batch = await query
                .Where(a => a.OccurredAt < cursorTs || (a.OccurredAt == cursorTs && a.Id.CompareTo(cursorId) < 0))
                .OrderByDescending(a => a.OccurredAt)
                .ThenByDescending(a => a.Id)
                .Take(pageSize + 1)
                .Select(a => new AuditLogDto(
                    a.Id,
                    a.UserId,
                    a.UserEmail,
                    a.Action,
                    a.EntityName,
                    a.EntityId,
                    a.OldValues,
                    a.NewValues,
                    a.IpAddress,
                    a.TraceId,
                    a.OccurredAt))
                .ToListAsync(cancellationToken);

            var hasNext = batch.Count > pageSize;
            if (hasNext)
            {
                batch.RemoveAt(batch.Count - 1);
            }

            var nextCursor = hasNext && batch.Count > 0
                ? KeysetCursor.Encode(batch[^1].OccurredAt, batch[^1].Id)
                : null;

            return new PagedResult<AuditLogDto>(batch, request.NormalizedPage, pageSize, TotalCount: -1, nextCursor);
        }

        var isDefaultDesc = string.IsNullOrWhiteSpace(request.SortBy);
        var ordered = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
        {
            ("ACTION", false) => query.OrderBy(a => a.Action).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
            ("ACTION", true) => query.OrderByDescending(a => a.Action).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
            ("ENTITYNAME", false) => query.OrderBy(a => a.EntityName).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
            ("ENTITYNAME", true) => query.OrderByDescending(a => a.EntityName).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
            ("USEREMAIL", false) => query.OrderBy(a => a.UserEmail).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
            ("USEREMAIL", true) => query.OrderByDescending(a => a.UserEmail).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
            ("OCCURREDAT", false) => query.OrderBy(a => a.OccurredAt).ThenBy(a => a.Id),
            _ => query.OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
        };

        var projected = ordered.Select(a => new AuditLogDto(
            a.Id,
            a.UserId,
            a.UserEmail,
            a.Action,
            a.EntityName,
            a.EntityId,
            a.OldValues,
            a.NewValues,
            a.IpAddress,
            a.TraceId,
            a.OccurredAt));

        return isDefaultDesc
            ? await projected.ToPagedResultWithCursorAsync(
                request.NormalizedPage,
                request.NormalizedPageSize,
                item => (item.OccurredAt, item.Id),
                cancellationToken)
            : await projected.ToPagedResultAsync(request.NormalizedPage, request.NormalizedPageSize, cancellationToken);
    }
}
