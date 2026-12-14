using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Onboarding;
using VinaExam.Application.Features.Platform;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end tests for SuperAdmin tenant lifecycle (create, invite admin, suspend revoking refresh tokens,
/// reactivate, limits) and tenant onboarding (invitations, class join codes, parent link codes).
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class PlatformAndOnboardingTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task SuperAdmin_CreatesTenant_InvitesAdmin_SuspendsRevokingSessions_AndReactivates()
    {
        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superAuth.User.Role.Should().Be(UserRole.SuperAdmin);
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        var slug = $"horizon-{Guid.NewGuid().ToString("N")[..6]}";
        var createRes = await superClient.PostAsJsonAsync("/api/v1/platform/tenants", new
        {
            name = "Horizon Academy",
            slug,
            contactEmail = "hi@horizon.edu.vn",
            maxUsers = 10,
            maxStorageBytes = 104_857_600L,
            initialAdminEmail = "founder@horizon.edu.vn",
            initialAdminName = "Founder Horizon",
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created, await createRes.Content.ReadAsStringAsync());
        var created = (await createRes.Content.ReadFromJsonAsync<CreateTenantResultDto>(JsonOptions))!;
        created.InitialAdminInviteLink.Should().Contain("token=");

        var rawToken = created.InitialAdminInviteLink!.Split("token=")[1];

        // Accept invitation -> auto activates & signs in as Admin of the new tenant.
        using var anonClient = factory.CreateClient();
        var acceptRes = await anonClient.PostAsJsonAsync("/api/v1/onboarding/invitations/accept", new
        {
            token = rawToken,
            fullName = "Founder Horizon",
            password = "Password@123",
        });
        acceptRes.StatusCode.Should().Be(HttpStatusCode.OK, await acceptRes.Content.ReadAsStringAsync());
        var adminAuth = (await acceptRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        adminAuth.User.Role.Should().Be(UserRole.Admin);
        adminAuth.User.TenantSlug.Should().Be(slug);

        // Suspend tenant -> refresh token must be revoked and login must fail.
        var suspendRes = await superClient.PostAsJsonAsync($"/api/v1/platform/tenants/{created.Tenant.Id}/suspend", new { reason = "Billing overdue" });
        suspendRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var refreshRes = await anonClient.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = adminAuth.RefreshToken });
        refreshRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var blockedLogin = await anonClient.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "founder@horizon.edu.vn",
            password = "Password@123",
            tenantSlug = slug,
        });
        blockedLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Reactivate tenant -> login works again.
        var activateRes = await superClient.PostAsync($"/api/v1/platform/tenants/{created.Tenant.Id}/activate", null);
        activateRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var restoredLogin = await LoginAsync(anonClient, "founder@horizon.edu.vn", "Password@123", slug);
        restoredLogin.User.TenantSlug.Should().Be(slug);
    }

    [Fact]
    public async Task Onboarding_ClassJoinCode_And_ParentLinkCode_WorkWithinTenant()
    {
        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@vinaexam.vn", "Admin@123", "default");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        // Create a class join code for IELTS-K01.
        var classes = await adminClient.GetFromJsonAsync<List<ClassGroupDto>>("/api/v1/classes", JsonOptions);
        var classGroup = classes!.First(c => c.Code == "IELTS-K01");

        var joinCodeRes = await adminClient.PostAsJsonAsync($"/api/v1/onboarding/classes/{classGroup.Id}/join-codes", new
        {
            expiresInDays = 7,
            maxUses = 5,
        });
        joinCodeRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var joinCode = (await joinCodeRes.Content.ReadFromJsonAsync<ClassJoinCodeDto>(JsonOptions))!;

        // Invite a new student & accept -> redeem class join code.
        var invRes = await adminClient.PostAsJsonAsync("/api/v1/onboarding/invitations", new
        {
            email = $"newstudent-{Guid.NewGuid().ToString("N")[..6]}@vinaexam.vn",
            fullName = "New Invited Student",
            role = "Student",
        });
        invRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var inv = (await invRes.Content.ReadFromJsonAsync<TenantInvitationDto>(JsonOptions))!;
        var rawToken = inv.InviteLink!.Split("token=")[1];

        using var studentClient = factory.CreateClient();
        var acceptRes = await studentClient.PostAsJsonAsync("/api/v1/onboarding/invitations/accept", new
        {
            token = rawToken,
            password = "Password@123",
        });
        acceptRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var studentAuth = (await acceptRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        studentClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentAuth.AccessToken);

        var redeemClassRes = await studentClient.PostAsJsonAsync("/api/v1/onboarding/join-class", new { code = joinCode.Code });
        redeemClassRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var joined = (await redeemClassRes.Content.ReadFromJsonAsync<JoinClassResultDto>(JsonOptions))!;
        joined.ClassGroupId.Should().Be(classGroup.Id);

        // Generate a parent link code for this student & redeem as parent@vinaexam.vn.
        var parentCodeRes = await adminClient.PostAsync($"/api/v1/onboarding/students/{studentAuth.User.Id}/parent-link-code", null);
        parentCodeRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var parentCode = (await parentCodeRes.Content.ReadFromJsonAsync<ParentLinkCodeDto>(JsonOptions))!;

        using var parentClient = factory.CreateClient();
        var parentAuth = await LoginAsync(parentClient, "parent@vinaexam.vn", "Parent@123", "default");
        parentClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", parentAuth.AccessToken);

        var linkRes = await parentClient.PostAsJsonAsync("/api/v1/onboarding/parent-link", new { code = parentCode.Code });
        linkRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var linked = (await linkRes.Content.ReadFromJsonAsync<ParentLinkResultDto>(JsonOptions))!;
        linked.StudentId.Should().Be(studentAuth.User.Id);
    }

    [Fact]
    public async Task PlatformNavBadges_EnforcesSuperAdminOnly_AndReturnsCountsForSuperAdmin()
    {
        using var anonClient = factory.CreateClient();
        var anonRes = await anonClient.GetAsync("/api/v1/platform/nav-badges");
        anonRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var nonSuperAccounts = new[]
        {
            ("admin@vinaexam.vn", "Admin@123"),
            ("teacher@vinaexam.vn", "Teacher@123"),
            ("student1@vinaexam.vn", "Student@123"),
            ("parent@vinaexam.vn", "Parent@123"),
        };

        foreach (var (email, password) in nonSuperAccounts)
        {
            using var client = factory.CreateClient();
            var auth = await LoginAsync(client, email, password, "default");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

            var forbiddenRes = await client.GetAsync("/api/v1/platform/nav-badges");
            forbiddenRes.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"role {auth.User.Role} must not access platform nav-badges");
        }

        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        var okRes = await superClient.GetAsync("/api/v1/platform/nav-badges");
        okRes.StatusCode.Should().Be(HttpStatusCode.OK, await okRes.Content.ReadAsStringAsync());

        var badges = (await okRes.Content.ReadFromJsonAsync<PlatformNavBadgesDto>(JsonOptions))!;
        badges.PendingSignupsCount.Should().BeGreaterThanOrEqualTo(0);
        badges.PendingInvoicesCount.Should().BeGreaterThanOrEqualTo(0);
        badges.PurgeQueueCount.Should().BeGreaterThanOrEqualTo(0);
        badges.SystemAlertsCount.Should().BeGreaterThanOrEqualTo(0);
        badges.FailedEmailsCount.Should().BeGreaterThanOrEqualTo(0);
        badges.StaleWorkersCount.Should().BeGreaterThanOrEqualTo(0);
    }

    private static async Task<AuthResponse> LoginAsync(
        HttpClient client,
        string email,
        string password,
        string tenantSlug)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password, tenantSlug }),
        };
        req.Headers.Add("X-Tenant-Slug", tenantSlug);
        var res = await client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.OK, await res.Content.ReadAsStringAsync());
        return (await res.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
    }
}
