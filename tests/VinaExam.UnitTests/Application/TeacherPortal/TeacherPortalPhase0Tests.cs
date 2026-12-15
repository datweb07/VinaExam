using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using NSubstitute;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Api.Controllers.V1;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;

namespace VinaExam.UnitTests.Application.TeacherPortal;

public sealed class TeacherPortalPhase0Tests
{
    [Fact]
    public void TeacherPortalController_EnforcesTeacherOrAdminPolicyAndRateLimiting()
    {
        var auth = typeof(TeacherPortalController).GetCustomAttribute<AuthorizeAttribute>();
        auth.Should().NotBeNull();
        auth!.Policy.Should().Be(Policies.TeacherOrAdmin);

        var rateLimit = typeof(TeacherPortalController).GetCustomAttribute<EnableRateLimitingAttribute>();
        rateLimit.Should().NotBeNull();
        rateLimit!.PolicyName.Should().Be(RateLimitSettings.ApiDefaultPolicyName);
    }

    [Fact]
    public async Task GetTeacherNavBadges_ThrowsUnauthorized_WhenUserIdMissing()
    {
        var dbContext = Substitute.For<IAppDbContext>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns((Guid?)null);

        var handlerType = typeof(GetTeacherNavBadgesQuery).Assembly
            .GetType("VinaExam.Application.Features.TeacherPortal.GetTeacherNavBadgesQueryHandler")!;
        var handler = Activator.CreateInstance(handlerType, dbContext, currentUser)!;
        var handleMethod = handlerType.GetMethod("Handle")!;

        var act = async () =>
        {
            var task = (Task<TeacherNavBadgesDto>)handleMethod.Invoke(
                handler,
                [new GetTeacherNavBadgesQuery(), CancellationToken.None])!;
            await task;
        };

        await act.Should().ThrowAsync<UnauthorizedException>();
    }
}
