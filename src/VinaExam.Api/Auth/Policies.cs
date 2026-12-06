using Microsoft.AspNetCore.Authorization;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Users;

namespace VinaExam.Api.Auth;

public static class Policies
{
    public const string SuperAdminOnly = "SuperAdminOnly";
    public const string AdminOnly = "AdminOnly";
    public const string TeacherOrAdmin = "TeacherOrAdmin";
    public const string StudentOnly = "StudentOnly";
    public const string ParentOnly = "ParentOnly";
}

/// <summary>
/// Resource-based authorization requirement: succeeds if the caller is an Admin or owns the resource
/// within the same tenant.
/// </summary>
public sealed class ResourceOwnerRequirement : IAuthorizationRequirement;

public sealed record OwnedResource(Guid OwnerId, Guid? TenantId = null);

internal sealed class ResourceOwnerAuthorizationHandler(ICurrentUser currentUser)
    : AuthorizationHandler<ResourceOwnerRequirement, OwnedResource>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ResourceOwnerRequirement requirement,
        OwnedResource resource)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Task.CompletedTask;
        }

        if (resource.TenantId.HasValue && currentUser.TenantId != resource.TenantId)
        {
            return Task.CompletedTask;
        }

        if (currentUser.Role == UserRole.Admin || currentUser.UserId.Value == resource.OwnerId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
