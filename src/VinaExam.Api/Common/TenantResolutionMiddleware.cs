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
/// Resolves <see cref="ITenantContext"/> on every HTTP request (runs after <c>UseAuthentication()</c>
/// and before <c>UseAuthorization()</c>).
/// <list type="bullet">
///   <item>Authenticated tenant users: tenant is taken STRICTLY from the signed JWT <c>tenant_id</c> claim (never from client headers/body). Conflicting <c>X-Tenant-Slug</c> returns 403.</item>
///   <item>Authenticated SuperAdmins: <c>CurrentTenantId</c> stays <c>null</c> (platform scope).</item>
///   <item>Anonymous requests (login, forgot-password, public tenant info): resolves slug from route <c>tenantSlug</c>, <c>X-Tenant-Slug</c> header, subdomain, or falls back to <c>default</c>.</item>
/// </list>
/// </summary>
internal sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public const string TenantSlugHeader = "X-Tenant-Slug";

    // Platform-level anonymous routes that intentionally operate outside any tenant workspace.
    private static readonly string[] TenantExemptPathPrefixes =
    [
        "/api/v1/public/assistant",
        "/api/v1/public/status",
    ];

    private sealed record TenantSlugLookup(Guid Id, string Slug, TenantStatus Status);

    public async Task InvokeAsync(
        HttpContext context,
        ICurrentUser currentUser,
        ITenantContext tenantContext,
        IAppDbContext dbContext,
        ICacheService cache,
        IOptions<CacheOptions> cacheOptions)
    {
        var requestPath = context.Request.Path.Value ?? string.Empty;
        if (TenantExemptPathPrefixes.Any(prefix => requestPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            tenantContext.ClearTenant();
            await next(context);
            return;
        }

        if (currentUser.IsAuthenticated)
        {
            if (currentUser.Role == UserRole.SuperAdmin && !currentUser.TenantId.HasValue)
            {
                tenantContext.ClearTenant();
                await next(context);
                return;
            }

            if (currentUser.TenantId.HasValue)
            {
                var headerSlug = context.Request.Headers[TenantSlugHeader].FirstOrDefault()?.Trim().ToLowerInvariant();
                if (!string.IsNullOrWhiteSpace(headerSlug)
                    && !string.IsNullOrWhiteSpace(currentUser.TenantSlug)
                    && !string.Equals(headerSlug, currentUser.TenantSlug, StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    var problem = new ProblemDetails
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Title = "Tenant context mismatch.",
                        Detail = "The requested organization does not match your authenticated session.",
                        Instance = context.Request.Path,
                    };
                    problem.Extensions["errorCode"] = ErrorCodes.TenantContextMismatch;
                    problem.Extensions["traceId"] = context.TraceIdentifier;
                    await context.Response.WriteAsJsonAsync(
                        problem,
                        options: null,
                        contentType: "application/problem+json; charset=utf-8",
                        cancellationToken: context.RequestAborted);
                    return;
                }

                tenantContext.SetTenant(currentUser.TenantId.Value, currentUser.TenantSlug);
                await next(context);
                return;
            }
        }

        // Anonymous request: first check verified custom domain (ADR-045), then route -> header -> subdomain -> default.
        var host = context.Request.Host.Host.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(host)
            && host != "localhost"
            && !host.EndsWith(".localhost", StringComparison.Ordinal)
            && !host.EndsWith(".vercel.app", StringComparison.Ordinal)
            && !host.EndsWith(".onrender.com", StringComparison.Ordinal))
        {
            var customTenant = await cache.GetOrCreateAsync(
                $"g:custom-domain:{host}",
                ct => dbContext.TenantCustomDomains
                    .AsNoTracking()
                    .Where(d => d.Hostname == host && d.Status == CustomDomainStatus.Verified)
                    .Join(
                        dbContext.Tenants.AsNoTracking(),
                        d => d.TenantId,
                        t => t.Id,
                        (_, t) => new TenantSlugLookup(t.Id, t.Slug, t.Status))
                    .FirstOrDefaultAsync(ct),
                TimeSpan.FromSeconds(cacheOptions.Value.TenantResolutionTtlSeconds),
                context.RequestAborted);

            if (customTenant is not null && customTenant.Status == TenantStatus.Active)
            {
                tenantContext.SetTenant(customTenant.Id, customTenant.Slug);
                await next(context);
                return;
            }
        }

        var slug = ResolveSlugFromRequest(context);
        if (!string.IsNullOrWhiteSpace(slug)
            && !string.Equals(slug, "platform", StringComparison.OrdinalIgnoreCase))
        {
            var tenant = await cache.GetOrCreateAsync(
                CacheKeys.TenantSlugResolution(slug),
                ct => dbContext.Tenants
                    .AsNoTracking()
                    .Where(t => t.Slug == slug)
                    .Select(t => new TenantSlugLookup(t.Id, t.Slug, t.Status))
                    .SingleOrDefaultAsync(ct),
                TimeSpan.FromSeconds(cacheOptions.Value.TenantResolutionTtlSeconds),
                context.RequestAborted);

            if (tenant is not null && tenant.Status == TenantStatus.Active)
            {
                tenantContext.SetTenant(tenant.Id, tenant.Slug);
            }
        }

        await next(context);
    }

    internal static string ResolveSlugFromRequest(HttpContext context)
    {
        if (context.Request.RouteValues.TryGetValue("tenantSlug", out var routeObj)
            && routeObj is string routeSlug
            && !string.IsNullOrWhiteSpace(routeSlug))
        {
            return routeSlug.Trim().ToLowerInvariant();
        }

        var headerSlug = context.Request.Headers[TenantSlugHeader].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(headerSlug))
        {
            return headerSlug.Trim().ToLowerInvariant();
        }

        var host = context.Request.Host.Host;
        var subdomain = ExtractSubdomain(host);
        if (!string.IsNullOrWhiteSpace(subdomain))
        {
            return subdomain;
        }

        return Tenant.DefaultTenantSlug;
    }

    internal static string? ExtractSubdomain(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        var normalized = host.Trim().ToLowerInvariant();
        if (normalized == "localhost"
            || System.Net.IPAddress.TryParse(normalized, out _)
            || normalized.EndsWith(".onrender.com", StringComparison.Ordinal)
            || normalized.EndsWith(".vercel.app", StringComparison.Ordinal))
        {
            return null;
        }

        var parts = normalized.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 3 && parts[0] is not ("www" or "api"))
        {
            return parts[0];
        }

        return null;
    }
}
