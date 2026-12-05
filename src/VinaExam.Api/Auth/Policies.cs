using Microsoft.AspNetCore.Authorization;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Users;

namespace VinaExam.Api.Auth;

public static class Policies
{
    public const string AdminOnly = "AdminOnly";
    public const string TeacherOrAdmin = "TeacherOrAdmin";
    public const string StudentOnly = "StudentOnly";
    public const string ParentOnly = "ParentOnly";
}

/// <summary>
/// Resource-based authorization requirement: succeeds if the caller is an Admin or owns the resource.
/// Reusable across modules (user profile, teacher's class, student's exam attempt).
/// </summary>
public sealed class ResourceOwnerRequirement : IAuthorizationRequirement;

public sealed record OwnedResource(Guid OwnerId);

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

        if (currentUser.Role == UserRole.Admin || currentUser.UserId.Value == resource.OwnerId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
