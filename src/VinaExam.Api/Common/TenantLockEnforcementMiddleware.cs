using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Api.Common;

/// <summary>
/// Enforces tenant lock status (<see cref="TenantStatus.Locked"/> or <see cref="TenantStatus.Suspended"/>)
/// on authenticated requests. When a tenant is <c>Locked</c> (trial or subscription expired),
/// regular users are blocked while Center Admins retain access to a narrow zone:
/// billing/upgrade, entitlements, profile/auth, and data export endpoints.
/// </summary>
internal sealed class TenantLockEnforcementMiddleware(RequestDelegate next)
{
    private static readonly string[] AdminNarrowZonePrefixes =
    [
        "/api/v1/auth/",
        "/api/v1/tenants/entitlements",
        "/api/v1/tenants/public/",
        "/api/v1/tenants/settings",
        "/api/v1/tenants/export-data",
        "/api/v1/plans",
        "/api/v1/platform-billing",
        "/api/v1/public/assistant",
    ];

    private static readonly string[] AdminNarrowZoneSuffixes =
    [
        "/report/csv",
        "/gradebook/csv",
        "/ical",
    ];

    private sealed record TenantLockSnapshot(TenantStatus Status, string? LockReason);

    public async Task InvokeAsync(
        HttpContext context,
        ICurrentUser currentUser,
        ITenantContext tenantContext,
        IAppDbContext dbContext,
        ICacheService cache,
        IOptions<CacheOptions> cacheOptions)
    {
        if (!currentUser.IsAuthenticated
            || currentUser.Role == UserRole.SuperAdmin
            || !tenantContext.CurrentTenantId.HasValue)
        {
            await next(context);
            return;
        }

        var tenantId = tenantContext.CurrentTenantId.Value;
        var tenant = await cache.GetOrCreateAsync(
            CacheKeys.TenantLockStatus(tenantId),
            ct => dbContext.Tenants
                .AsNoTracking()
                .Where(t => t.Id == tenantId)
                .Select(t => new TenantLockSnapshot(t.Status, t.LockReason))
                .SingleOrDefaultAsync(ct),
            TimeSpan.FromSeconds(cacheOptions.Value.TenantLockStatusTtlSeconds),
            context.RequestAborted);

        if (tenant is null || tenant.Status == TenantStatus.Active)
        {
            await next(context);
            return;
        }

        if (tenant.Status == TenantStatus.Suspended)
        {
            await WriteBlockedResponse(
                context,
                StatusCodes.Status403Forbidden,
                ErrorCodes.TenantSuspended,
                "Organization suspended",
                "This organization has been suspended by the platform administrator.");
            return;
        }

        // Tenant is Locked (TrialExpired or SubscriptionExpired).
        var path = context.Request.Path.Value ?? string.Empty;
        if (currentUser.Role == UserRole.Admin && IsAllowedInAdminNarrowZone(path, context.Request.Method))
        {
            await next(context);
            return;
        }

        await WriteBlockedResponse(
            context,
            StatusCodes.Status403Forbidden,
            ErrorCodes.TenantLocked,
            "Organization workspace is locked",
            currentUser.Role == UserRole.Admin
                ? "Your trial or subscription has expired. Please upgrade your plan to restore full access."
                : "Your organization workspace is temporarily locked. Please contact your center administrator.",
            tenant.LockReason);
    }

    private static bool IsAllowedInAdminNarrowZone(string path, string method)
    {
        if (AdminNarrowZonePrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var normalizedPath = path.TrimEnd('/');
        return HttpMethods.IsGet(method)
            && AdminNarrowZoneSuffixes.Any(s => normalizedPath.EndsWith(s, StringComparison.OrdinalIgnoreCase));
    }

    private static Task WriteBlockedResponse(
        HttpContext context,
        int statusCode,
        string errorCode,
        string title,
        string detail,
        string? lockReason = null)
    {
        context.Response.StatusCode = statusCode;

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path,
        };
        problem.Extensions["errorCode"] = errorCode;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        if (!string.IsNullOrWhiteSpace(lockReason))
        {
            problem.Extensions["lockReason"] = lockReason;
        }

        return context.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json; charset=utf-8",
            cancellationToken: context.RequestAborted);
    }
}
