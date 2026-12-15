using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using VinaExam.Api.Auth;
using VinaExam.Api.Controllers.V1;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;

namespace VinaExam.UnitTests.Application.TeacherPortal;

public sealed class TeacherPortalPhase2Tests
{
    [Fact]
    public void TeacherDashboard_CacheKey_IncludesTenantAndUserIds()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var teacher1 = Guid.NewGuid();
        var teacher2 = Guid.NewGuid();

        var keyA1 = CacheKeys.TeacherDashboard(tenantA, teacher1);
        var keyA2 = CacheKeys.TeacherDashboard(tenantA, teacher2);
        var keyB1 = CacheKeys.TeacherDashboard(tenantB, teacher1);

        keyA1.Should().StartWith($"t:{tenantA:N}:teacher-dashboard:");
        keyA1.Should().NotBe(keyA2);
        keyA1.Should().NotBe(keyB1);
    }

    [Fact]
    public void TeacherPortalController_GetDashboard_HasHttpGetRouteAndTeacherOrAdminPolicy()
    {
        var controllerAuth = typeof(TeacherPortalController).GetCustomAttribute<AuthorizeAttribute>();
        controllerAuth.Should().NotBeNull();
        controllerAuth!.Policy.Should().Be(Policies.TeacherOrAdmin);

        var method = typeof(TeacherPortalController).GetMethod(nameof(TeacherPortalController.GetDashboard));
        method.Should().NotBeNull();
        var httpGet = method!.GetCustomAttribute<HttpGetAttribute>();
        httpGet.Should().NotBeNull();
        httpGet!.Template.Should().Be("dashboard");
    }

    [Fact]
    public async Task GetTeacherDashboard_ThrowsUnauthorized_WhenUserIdMissing()
    {
        var dbContext = Substitute.For<IAppDbContext>();
        var currentUser = Substitute.For<ICurrentUser>();
        var tenantContext = Substitute.For<ITenantContext>();
        var cache = Substitute.For<ICacheService>();
        currentUser.UserId.Returns((Guid?)null);

        var handlerType = typeof(GetTeacherDashboardQuery).Assembly
            .GetType("VinaExam.Application.Features.TeacherPortal.GetTeacherDashboardQueryHandler")!;
        var handler = Activator.CreateInstance(handlerType, dbContext, currentUser, tenantContext, cache, TimeProvider.System)!;
        var handleMethod = handlerType.GetMethod("Handle")!;

        var act = async () =>
        {
            var task = (Task<TeacherDashboardDto>)handleMethod.Invoke(
                handler,
                [new GetTeacherDashboardQuery(), CancellationToken.None])!;
            await task;
        };

        await act.Should().ThrowAsync<UnauthorizedException>();
    }
}
