using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Users;
using VinaExam.Infrastructure.Auth;

namespace VinaExam.Api.Auth;

/// <summary>
/// Allows a center administrator, or a staff member whose permission set contains the named permission.
/// A grant limited to branches works only on endpoints marked <see cref="BranchAware"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireStaffPermissionAttribute : AuthorizeAttribute
{
    public RequireStaffPermissionAttribute(string permission, bool branchAware = false)
    {
        Permission = permission;
        BranchAware = branchAware;
        Policy = StaffPermissionRequirement.PolicyName(permission, branchAware);
    }

    public string Permission { get; }

    public bool BranchAware { get; }
}

/// <summary>
/// For lists every role can read: with <c>?centerScope=true</c> a permitted staff member sees the center's records
/// instead of only their own.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CenterScopeAttribute(string permission) : Attribute, IAsyncAuthorizationFilter
{
    public string Permission { get; } = permission;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.HttpContext.Request.Query["centerScope"] != "true" || context.HttpContext.User.IsInRole(nameof(UserRole.Admin)))
        {
            return;
        }

        var authorization = context.HttpContext.RequestServices.GetRequiredService<IAuthorizationService>();
        var result = await authorization.AuthorizeAsync(
            context.HttpContext.User, context.HttpContext, StaffPermissionRequirement.PolicyName(Permission, branchAware: true));
        if (!result.Succeeded)
        {
            context.Result = new Microsoft.AspNetCore.Mvc.ForbidResult();
        }
    }
}

public sealed record StaffPermissionRequirement(string Permission, bool BranchAware) : IAuthorizationRequirement
{
    public static string PolicyName(string permission, bool branchAware) => $"staff:{permission}{(branchAware ? ":branch" : string.Empty)}";

    /// <summary>Money and account access need two-factor sign-in when it is delegated.</summary>
    public static bool NeedsTwoFactor(string permission) =>
        permission.StartsWith("finance.", StringComparison.Ordinal) || permission == StaffPermissions.UsersManage;
}

public static class StaffPermissionPolicies
{
    public static AuthorizationBuilder AddStaffPermissionPolicies(this AuthorizationBuilder builder)
    {
        foreach (var permission in StaffPermissions.All)
        {
            foreach (var branchAware in new[] { false, true })
            {
                builder.AddPolicy(
                    StaffPermissionRequirement.PolicyName(permission, branchAware),
                    p => p.RequireAuthenticatedUser().AddRequirements(new StaffPermissionRequirement(permission, branchAware)));
            }
        }

        return builder;
    }
}

/// <summary>
/// Lets an action marked <see cref="RequireStaffPermissionAttribute"/> live in an admin-only controller. The staff rule is part
/// of the same policy, so this alone never grants access; unmarked actions in the controller stay admin-only.
/// </summary>
internal sealed class DelegatedAdminActionHandler(IHttpContextAccessor httpContextAccessor) : AuthorizationHandler<RolesAuthorizationRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, RolesAuthorizationRequirement requirement)
    {
        if (requirement.AllowedRoles.SequenceEqual([nameof(UserRole.Admin)])
            && context.Requirements.OfType<StaffPermissionRequirement>().Any()
            && context.User.IsInRole(nameof(UserRole.Teacher))
            && httpContextAccessor.HttpContext?.GetEndpoint()?.Metadata.GetMetadata<RequireStaffPermissionAttribute>() is not null)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

internal sealed class StaffPermissionAuthorizationHandler(
    IHttpContextAccessor httpContextAccessor,
    IStaffPermissionService permissions,
    IAppDbContext dbContext) : AuthorizationHandler<StaffPermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        StaffPermissionRequirement requirement)
    {
        if (context.User.IsInRole(nameof(UserRole.Admin)))
        {
            context.Succeed(requirement);
            return;
        }

        // Permission sets are for staff accounts. Students, parents and platform accounts never gain access through them.
        var http = httpContextAccessor.HttpContext;
        if (http is null
            || !context.User.IsInRole(nameof(UserRole.Teacher))
            || !Guid.TryParse(context.User.FindFirst("sub")?.Value
                ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var userId))
        {
            return;
        }

        var grant = (await permissions.GetGrantsAsync(userId, http.RequestAborted))
            .SingleOrDefault(g => g.Permission == requirement.Permission);
        if (grant is null)
        {
            return;
        }

        var account = await dbContext.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Role, u.TwoFactorEnabled })
            .SingleOrDefaultAsync(http.RequestAborted);
        if (account is not { Role: UserRole.Teacher }
            || (StaffPermissionRequirement.NeedsTwoFactor(requirement.Permission) && !account.TwoFactorEnabled))
        {
            return;
        }

        // Delegated staff look after student and parent accounts only, so nobody can raise their own access.
        if (requirement.Permission == StaffPermissions.UsersManage
            && http.Request.RouteValues.TryGetValue("id", out var rawTarget)
            && Guid.TryParse(rawTarget?.ToString(), out var targetId)
            && !await dbContext.Users.AnyAsync(
                u => u.Id == targetId && (u.Role == UserRole.Student || u.Role == UserRole.Parent), http.RequestAborted))
        {
            return;
        }

        if (grant.BranchIds is not null
            && (!requirement.BranchAware || !await IsInScopeAsync(http, grant.BranchIds)))
        {
            return;
        }

        http.Features.Set(new StaffDelegation(grant.Permission, grant.BranchIds));
        context.Succeed(requirement);
    }

    /// <summary>A record named in the address must belong to one of the caller's branches. Lists filter themselves.</summary>
    private async Task<bool> IsInScopeAsync(HttpContext http, IReadOnlyList<Guid> branchIds)
    {
        var token = http.RequestAborted;
        Guid? Route(string name) =>
            http.Request.RouteValues.TryGetValue(name, out var raw) && Guid.TryParse(raw?.ToString(), out var id) ? id : null;

        if (Route("branchId") is { } branchId)
        {
            return branchIds.Contains(branchId);
        }

        if (Route("leadId") is { } leadId)
        {
            return await dbContext.AdmissionLeads.AnyAsync(l => l.Id == leadId && branchIds.Contains(l.BranchId!.Value), token);
        }

        var classId = Route("classId");
        if (Route("sessionId") is { } sessionId)
        {
            classId = await dbContext.ClassSessions.Where(s => s.Id == sessionId).Select(s => (Guid?)s.ClassGroupId).SingleOrDefaultAsync(token);
        }
        else if (Route("enrollmentId") is { } enrollmentId)
        {
            classId = await dbContext.Enrollments.Where(e => e.Id == enrollmentId).Select(e => (Guid?)e.ClassGroupId).SingleOrDefaultAsync(token);
        }
        else if (Route("requestId") is { } requestId)
        {
            classId = await dbContext.StudentEnrollmentRequests.Where(r => r.Id == requestId).Select(r => r.TargetClassGroupId ?? r.FromClassGroupId).SingleOrDefaultAsync(token);
        }
        else if (Route("invoiceId") is { } invoiceId)
        {
            classId = await dbContext.Invoices.Where(i => i.Id == invoiceId).Select(i => i.ClassGroupId).SingleOrDefaultAsync(token);
        }
        else if (!classId.HasValue)
        {
            // No record in the address. Any other ID means an endpoint nobody has checked for branches yet.
            return http.Request.RouteValues.Keys.All(k => !k.EndsWith("id", StringComparison.OrdinalIgnoreCase));
        }

        return classId.HasValue
            && await dbContext.ClassGroups.AnyAsync(c => c.Id == classId && branchIds.Contains(c.BranchId!.Value), token);
    }
}
