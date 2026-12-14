using System.Globalization;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Platform;

public sealed record ExportPlatformTenantsCsvQuery(
    string? Search = null,
    TenantStatus? Status = null,
    string? PlanCode = null,
    bool ExpiringSoon = false,
    bool NearLimit = false,
    string? SortBy = null,
    bool SortDesc = false) : IRequest<byte[]>;

internal sealed class ExportPlatformTenantsCsvQueryHandler(ISender sender)
    : IRequestHandler<ExportPlatformTenantsCsvQuery, byte[]>
{
    public async Task<byte[]> Handle(ExportPlatformTenantsCsvQuery request, CancellationToken cancellationToken)
    {
        var tenants = await sender.Send(
            new GetPlatformTenantsQuery(
                request.Search,
                request.Status,
                request.PlanCode,
                request.ExpiringSoon,
                request.NearLimit,
                request.SortBy,
                request.SortDesc),
            cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("Id,Name,Slug,Status,PlanCode,PlanName,PlanType,TrialEndsAtUtc,PlanExpiresAtUtc,UserCount,MaxUsers,StorageUsedMb,MaxStorageMb,ExamCount,PreventAutoPurge,LockedAtUtc,LastActivityAtUtc,CreatedAtUtc,ContactEmail");

        foreach (var t in tenants)
        {
            var storageUsedMb = (t.StorageUsedBytes / (1024d * 1024d)).ToString("0.00", CultureInfo.InvariantCulture);
            var maxStorageMb = (t.MaxStorageBytes / (1024d * 1024d)).ToString("0.00", CultureInfo.InvariantCulture);

            sb.Append(PlatformCsvHelper.Escape(t.Id.ToString())).Append(',')
                .Append(PlatformCsvHelper.Escape(t.Name)).Append(',')
                .Append(PlatformCsvHelper.Escape(t.Slug)).Append(',')
                .Append(PlatformCsvHelper.Escape(t.Status.ToString())).Append(',')
                .Append(PlatformCsvHelper.Escape(t.PlanCode)).Append(',')
                .Append(PlatformCsvHelper.Escape(t.PlanName)).Append(',')
                .Append(PlatformCsvHelper.Escape(t.PlanType.ToString())).Append(',')
                .Append(PlatformCsvHelper.Escape(t.TrialEndsAt?.ToString("O") ?? string.Empty)).Append(',')
                .Append(PlatformCsvHelper.Escape(t.PlanExpiresAt?.ToString("O") ?? string.Empty)).Append(',')
                .Append(t.UserCount.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(t.MaxUsers.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(storageUsedMb).Append(',')
                .Append(maxStorageMb).Append(',')
                .Append(t.ExamCount.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(t.PreventAutoPurge ? "true" : "false").Append(',')
                .Append(PlatformCsvHelper.Escape(t.LockedAt?.ToString("O") ?? string.Empty)).Append(',')
                .Append(PlatformCsvHelper.Escape(t.LastActivityAt?.ToString("O") ?? string.Empty)).Append(',')
                .Append(PlatformCsvHelper.Escape(t.CreatedAt.ToString("O"))).Append(',')
                .AppendLine(PlatformCsvHelper.Escape(t.ContactEmail ?? string.Empty));
        }

        return PlatformCsvHelper.ToUtf8BomBytes(sb.ToString());
    }
}

public sealed record ExportPlatformAuditLogsCsvQuery(
    Guid? TenantId = null,
    string? Action = null,
    string? EntityName = null,
    string? ActorEmail = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null) : IRequest<byte[]>;

internal sealed class ExportPlatformAuditLogsCsvQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<ExportPlatformAuditLogsCsvQuery, byte[]>
{
    private const int MaxExportRows = 5000;

    public async Task<byte[]> Handle(ExportPlatformAuditLogsCsvQuery request, CancellationToken cancellationToken)
    {
        using (tenantContext.BeginBypassScope("SuperAdmin exporting platform audit logs to CSV"))
        {
            var query = dbContext.AuditLogs.AsNoTracking();

            if (request.TenantId.HasValue)
            {
                query = query.Where(a => a.TenantId == request.TenantId.Value);
            }

            if (!string.IsNullOrWhiteSpace(request.Action))
            {
                var action = request.Action.Trim();
                query = query.Where(a => a.Action == action);
            }

            if (!string.IsNullOrWhiteSpace(request.EntityName))
            {
                var entityName = request.EntityName.Trim();
                query = query.Where(a => a.EntityName == entityName);
            }

            if (!string.IsNullOrWhiteSpace(request.ActorEmail))
            {
                var actorEmail = request.ActorEmail.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862
                query = query.Where(a => a.UserEmail != null && a.UserEmail.ToLower().Contains(actorEmail));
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

            var logs = await query
                .OrderByDescending(a => a.OccurredAt)
                .ThenByDescending(a => a.Id)
                .Take(MaxExportRows)
                .Select(a => new
                {
                    a.OccurredAt,
                    a.UserEmail,
                    a.Action,
                    a.EntityName,
                    a.EntityId,
                    a.TenantId,
                    a.IpAddress,
                    a.TraceId,
                    a.OldValues,
                    a.NewValues,
                })
                .ToListAsync(cancellationToken);

            var sb = new StringBuilder();
            sb.AppendLine("OccurredAtUtc,ActorEmail,Action,EntityName,EntityId,TenantId,IpAddress,TraceId,OldValues,NewValues");

            foreach (var log in logs)
            {
                sb.Append(PlatformCsvHelper.Escape(log.OccurredAt.ToString("O"))).Append(',')
                    .Append(PlatformCsvHelper.Escape(log.UserEmail ?? "System")).Append(',')
                    .Append(PlatformCsvHelper.Escape(log.Action)).Append(',')
                    .Append(PlatformCsvHelper.Escape(log.EntityName)).Append(',')
                    .Append(PlatformCsvHelper.Escape(log.EntityId)).Append(',')
                    .Append(PlatformCsvHelper.Escape(log.TenantId?.ToString() ?? string.Empty)).Append(',')
                    .Append(PlatformCsvHelper.Escape(log.IpAddress ?? string.Empty)).Append(',')
                    .Append(PlatformCsvHelper.Escape(log.TraceId ?? string.Empty)).Append(',')
                    .Append(PlatformCsvHelper.Escape(log.OldValues ?? string.Empty)).Append(',')
                    .AppendLine(PlatformCsvHelper.Escape(log.NewValues ?? string.Empty));
            }

            return PlatformCsvHelper.ToUtf8BomBytes(sb.ToString());
        }
    }
}

internal static class PlatformCsvHelper
{
    public static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        // Defend against spreadsheet formula injection (=, +, -, @, tab, CR).
        var sanitized = value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? $"'{value}"
            : value;

        if (sanitized.Contains(',') || sanitized.Contains('"') || sanitized.Contains('\n') || sanitized.Contains('\r'))
        {
            return $"\"{sanitized.Replace("\"", "\"\"")}\"";
        }

        return sanitized;
    }

    public static byte[] ToUtf8BomBytes(string csvContent)
    {
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(csvContent);
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }
}
