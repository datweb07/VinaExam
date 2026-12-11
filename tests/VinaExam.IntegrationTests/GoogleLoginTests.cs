using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class GoogleLoginTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task ExistingUserAutoLinksAndNextLoginUsesSubEvenWhenGoogleEmailChanges()
    {
        var email = await SeedTenantUserAsync(UserRole.Teacher);
        using var client = factory.CreateClient();
        var firstNonce = await IssueNonceAsync(client);
        var first = await client.PostAsJsonAsync("/api/v1/auth/google",
            new LoginWithGoogleCommand(FakeGoogleTokenVerifier.Token(new GoogleIdentity("sub-stable", email, "Teacher", true, firstNonce)), "default"));

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await first.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        auth.User.Role.Should().Be(UserRole.Teacher);
        auth.User.HasPassword.Should().BeFalse();

        var secondNonce = await IssueNonceAsync(client);
        var second = await client.PostAsJsonAsync("/api/v1/auth/google",
            new LoginWithGoogleCommand(FakeGoogleTokenVerifier.Token(new GoogleIdentity("sub-stable", "changed@example.com", "Changed", true, secondNonce)), "default"));
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        (await second.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!.User.Id.Should().Be(auth.User.Id);
    }

    [Fact]
    public async Task PromotionToAdminRevokesGoogleLinkAndAdminCannotLoginWithOldLink()
    {
        var email = await SeedTenantUserAsync(UserRole.Teacher);
        using var client = factory.CreateClient();
        var nonce = await IssueNonceAsync(client);
        var signedIn = await client.PostAsJsonAsync("/api/v1/auth/google",
            new LoginWithGoogleCommand(FakeGoogleTokenVerifier.Token(new GoogleIdentity("promoted-sub", email, "Teacher", true, nonce)), "default"));
        signedIn.StatusCode.Should().Be(HttpStatusCode.OK);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenant = await db.Tenants.SingleAsync(t => t.Slug == Tenant.DefaultTenantSlug);
            scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(tenant.Id, tenant.Slug);
            var user = await db.Users.SingleAsync(u => u.Email == email);
            user.SetRole(UserRole.Admin);
            await db.SaveChangesAsync();
            (await db.UserExternalLogins.CountAsync(x => x.UserId == user.Id)).Should().Be(0);
        }

        var retryNonce = await IssueNonceAsync(client);
        var retry = await client.PostAsJsonAsync("/api/v1/auth/google",
            new LoginWithGoogleCommand(FakeGoogleTokenVerifier.Token(new GoogleIdentity("promoted-sub", email, "Teacher", true, retryNonce)), "default"));
        retry.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var body = JsonDocument.Parse(await retry.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("errorCode").GetString().Should().Be("auth.google_admin_not_allowed");
    }

    [Fact]
    public async Task UnverifiedEmailAndReusedNonceAreRejected()
    {
        var email = await SeedTenantUserAsync(UserRole.Student);
        using var client = factory.CreateClient();
        var nonce = await IssueNonceAsync(client);
        var token = FakeGoogleTokenVerifier.Token(new GoogleIdentity("unverified-sub", email, "Student", false, nonce));
        var unverified = await client.PostAsJsonAsync("/api/v1/auth/google", new LoginWithGoogleCommand(token, "default"));
        unverified.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var verifiedNonce = await IssueNonceAsync(client);
        var verifiedToken = FakeGoogleTokenVerifier.Token(new GoogleIdentity("verified-sub", email, "Student", true, verifiedNonce));
        var first = await client.PostAsJsonAsync("/api/v1/auth/google", new LoginWithGoogleCommand(verifiedToken, "default"));
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var replay = await client.PostAsJsonAsync("/api/v1/auth/google", new LoginWithGoogleCommand(verifiedToken, "default"));
        replay.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GoogleOnlyUser_CannotLoginWithPassword_CannotUnlinkWithoutPassword_AndAuditRedactsToken()
    {
        var email = await SeedTenantUserAsync(UserRole.Student);
        using var client = factory.CreateClient();
        var nonce = await IssueNonceAsync(client);
        var rawToken = FakeGoogleTokenVerifier.Token(new GoogleIdentity($"gonly-{Guid.NewGuid():N}", email, "Google Only", true, nonce));

        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/google", new LoginWithGoogleCommand(rawToken, "default"));
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await loginResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        auth.User.HasPassword.Should().BeFalse();

        // Password login with dummy string or arbitrary password must always fail with 401.
        var pwdAttempt = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginCommand(email, "Google-only-account-dummy-password", "default"));
        pwdAttempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Unlinking Google without a password must be blocked (auth.password_not_set).
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var unlinkResp = await client.DeleteAsync("/api/v1/auth/google");
        unlinkResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await unlinkResp.Content.ReadAsStringAsync()).Should().Contain("auth.password_not_set");

        // Audit logs must never persist raw Google ID tokens.
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        using (scope.ServiceProvider.GetRequiredService<ITenantContext>().BeginBypassScope("Verify Google audit redaction"))
        {
            var leaked = await db.AuditLogs.AnyAsync(a =>
                (a.NewValues != null && a.NewValues.Contains(rawToken))
                || (a.OldValues != null && a.OldValues.Contains(rawToken)));
            leaked.Should().BeFalse("raw Google ID tokens must never be persisted in AuditLogs");
        }
    }

    [Fact]
    public async Task SameGoogleSubjectAcrossTwoTenants_MapsToTwoIndependentUsers_AndPlatformSlugIsBlocked()
    {
        var sharedSub = $"multi-tenant-{Guid.NewGuid():N}";
        var emailA = await SeedTenantUserAsync(UserRole.Student, Tenant.DefaultTenantSlug);
        var emailB = await SeedTenantUserAsync(UserRole.Student, "sunshine");

        using var client = factory.CreateClient();

        // Platform slug must always be rejected.
        var platformResp = await client.PostAsJsonAsync("/api/v1/auth/google",
            new LoginWithGoogleCommand("fake-token", "platform"));
        platformResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Sign in on tenant A (default).
        var nonceA = await IssueNonceAsync(client, Tenant.DefaultTenantSlug);
        var respA = await client.PostAsJsonAsync("/api/v1/auth/google",
            new LoginWithGoogleCommand(FakeGoogleTokenVerifier.Token(new GoogleIdentity(sharedSub, emailA, "User A", true, nonceA)), Tenant.DefaultTenantSlug));
        respA.StatusCode.Should().Be(HttpStatusCode.OK);
        var authA = (await respA.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;

        // Sign in with the EXACT SAME Google sub on tenant B (sunshine).
        var nonceB = await IssueNonceAsync(client, "sunshine");
        var respB = await client.PostAsJsonAsync("/api/v1/auth/google",
            new LoginWithGoogleCommand(FakeGoogleTokenVerifier.Token(new GoogleIdentity(sharedSub, emailB, "User B", true, nonceB)), "sunshine"));
        respB.StatusCode.Should().Be(HttpStatusCode.OK);
        var authB = (await respB.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;

        authA.User.Id.Should().NotBe(authB.User.Id);
        authA.User.TenantId.Should().NotBeNull();
        authB.User.TenantId.Should().NotBeNull();
        authA.User.TenantId!.Value.Should().NotBe(authB.User.TenantId!.Value);
    }

    private async Task<string> SeedTenantUserAsync(UserRole role, string tenantSlug = Tenant.DefaultTenantSlug)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenant = await db.Tenants.SingleAsync(t => t.Slug == tenantSlug);
        scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(tenant.Id, tenant.Slug);
        var email = $"google-{Guid.NewGuid():N}@example.com";
        db.Users.Add(User.Create(email, "Google Test User", role));
        await db.SaveChangesAsync();
        return email;
    }

    private static async Task<string> IssueNonceAsync(HttpClient client, string tenantSlug = "default")
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/google/nonce", new IssueGoogleLoginNonceCommand(tenantSlug));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<GoogleLoginNonceDto>(JsonOptions))!.Nonce;
    }
}
