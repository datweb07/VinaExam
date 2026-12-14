using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Api.Common;

/// <summary>
/// Enforces ADR-040 security boundaries on any request carrying a <c>support_session_id</c> claim:
/// 1) Verifies the support session is active (not expired/revoked) and the tenant is Active.
/// 2) Permanently blocks sensitive endpoints (passwords, 2FA, payment secrets, role changes, privacy/data export, platform APIs).
/// 3) Blocks all non-read HTTP methods while the session is in default read-only mode.
/// </summary>
public sealed class SupportAccessEnforcementMiddleware(RequestDelegate next)
{
    private static readonly JsonSerializerOptions ProblemJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(
        HttpContext context,
        IAppDbContext dbContext,
        TimeProvider timeProvider)
    {
        var sessionClaim = context.User.FindFirst("support_session_id")?.Value;
        if (string.IsNullOrWhiteSpace(sessionClaim))
        {
            await next(context);
            return;
        }

        if (!Guid.TryParse(sessionClaim, out var sessionId))
        {
            await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, ErrorCodes.AuthUnauthorized, "Invalid support access session token.");
            return;
        }

        if (IsPermanentlyForbiddenDuringImpersonation(context.Request.Path))
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status403Forbidden,
                ErrorCodes.SupportAccessForbiddenAction,
                "This sensitive action is strictly prohibited during a support impersonation session.");
            return;
        }

        var now = timeProvider.GetUtcNow();
        var session = await dbContext.SupportAccessSessions
            .SingleOrDefaultAsync(s => s.Id == sessionId, context.RequestAborted);

        if (session is null || !session.IsActiveAt(now))
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status401Unauthorized,
                ErrorCodes.AuthUnauthorized,
                "Support access session has expired or been revoked.");
            return;
        }

        var tenantStatus = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == session.TargetTenantId)
            .Select(t => t.Status)
            .SingleOrDefaultAsync(context.RequestAborted);

        if (tenantStatus != TenantStatus.Active)
        {
            session.Revoke($"Auto-revoked because tenant status changed to {tenantStatus}.", now);
            await dbContext.SaveChangesAsync(context.RequestAborted);
            await WriteProblemAsync(
                context,
                StatusCodes.Status401Unauthorized,
                ErrorCodes.AuthUnauthorized,
                "Support access session auto-revoked because the organization is no longer active.");
            return;
        }

        var isReadMethod = HttpMethods.IsGet(context.Request.Method)
            || HttpMethods.IsHead(context.Request.Method)
            || HttpMethods.IsOptions(context.Request.Method);

        if (session.IsReadOnly && !isReadMethod)
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status403Forbidden,
                ErrorCodes.SupportAccessReadOnlyViolation,
                "Support access session is currently read-only. Elevate session with explicit confirmation to perform write actions.");
            return;
        }

        await next(context);
    }

    internal static bool IsPermanentlyForbiddenDuringImpersonation(PathString path)
    {
        var value = path.Value ?? string.Empty;
        return value.StartsWith("/api/v1/platform", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/api/v1/auth/change-password", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/api/v1/auth/2fa", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/api/v1/tenants/settings/payment", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/api/v1/tenants/export-data", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/api/v1/privacy", StringComparison.OrdinalIgnoreCase)
            || value.Contains("/role", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task WriteProblemAsync(HttpContext context, int status, string errorCode, string detail)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json; charset=utf-8";
        var problem = new ProblemDetails
        {
            Status = status,
            Title = status == StatusCodes.Status401Unauthorized ? "Unauthorized." : "Forbidden.",
            Detail = detail,
            Instance = context.Request.Path,
        };
        problem.Extensions["errorCode"] = errorCode;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, ProblemJsonOptions), context.RequestAborted);
    }
}
