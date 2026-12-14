using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Api.Common;

/// <summary>
/// Enforces active global or tenant-scoped maintenance windows (ADR-038).
/// SuperAdmin is always allowed; read-only GET/HEAD/OPTIONS requests remain available;
/// in-progress exam autosave, submission, and heartbeat calls are strictly exempt so active exams are never disrupted.
/// </summary>
public sealed class PlatformMaintenanceMiddleware(RequestDelegate next)
{
    private static readonly JsonSerializerOptions ProblemJsonOptions = new(JsonSerializerDefaults.Web);

    private sealed record CachedMaintenanceItem(
        MaintenanceScope Scope,
        Guid? TenantId,
        string Message,
        DateTimeOffset? EstimatedEndsAt);

    public async Task InvokeAsync(
        HttpContext context,
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        ICacheService cache)
    {
        // Always allow SuperAdmin, read-only methods, auth, health checks, and in-progress exam operations.
        if (currentUser.Role == UserRole.SuperAdmin
            || HttpMethods.IsGet(context.Request.Method)
            || HttpMethods.IsHead(context.Request.Method)
            || HttpMethods.IsOptions(context.Request.Method)
            || IsExamSafeOrExemptPath(context.Request.Path))
        {
            await next(context);
            return;
        }

        var activeWindows = await cache.GetOrCreateAsync(
            CacheKeys.PlatformMaintenance,
            async ct => await dbContext.PlatformMaintenanceWindows
                .AsNoTracking()
                .Where(m => m.IsActive)
                .Select(m => new CachedMaintenanceItem(m.Scope, m.TenantId, m.Message, m.EstimatedEndsAt))
                .ToListAsync(ct),
            TimeSpan.FromSeconds(15),
            context.RequestAborted);

        if (activeWindows.Count == 0)
        {
            await next(context);
            return;
        }

        var currentTenantId = tenantContext.CurrentTenantId;
        var matched = activeWindows.FirstOrDefault(w =>
            w.Scope == MaintenanceScope.Global
            || (w.Scope == MaintenanceScope.Tenant && currentTenantId.HasValue && w.TenantId == currentTenantId.Value));

        if (matched is null)
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.ContentType = "application/problem+json; charset=utf-8";
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Platform maintenance in progress.",
            Detail = matched.Message,
            Instance = context.Request.Path,
        };
        problem.Extensions["errorCode"] = ErrorCodes.PlatformMaintenanceActive;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        if (matched.EstimatedEndsAt.HasValue)
        {
            problem.Extensions["estimatedEndsAtUtc"] = matched.EstimatedEndsAt.Value;
        }

        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, ProblemJsonOptions), context.RequestAborted);
    }

    internal static bool IsExamSafeOrExemptPath(PathString path)
    {
        var value = path.Value ?? string.Empty;
        return value.StartsWith("/health", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/api/v1/auth", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/api/v1/system", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/api/v1/webhooks", StringComparison.OrdinalIgnoreCase)
            // Never disrupt an in-progress exam: autosave, answer sync, submit, heartbeat/proctoring logs stay allowed.
            || value.StartsWith("/api/v1/attempts", StringComparison.OrdinalIgnoreCase);
    }
}
