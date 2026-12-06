using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Onboarding;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end tests for optional per-tenant self-registration, email verification, admin approval/rejection,
/// user suspension revoking refresh tokens, and CAPTCHA rejection.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class SelfRegistrationAndApprovalTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task SelfRegistration_VerifyEmail_AdminApprove_ThenLoginAndSuspendWorks()
    {
        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@sunshine.edu.vn", "Admin@123", "sunshine");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        // 1. Enable self-registration with approval required for Sunshine tenant.
        var settingsRes = await adminClient.PutAsJsonAsync("/api/v1/registration/settings", new
        {
            allowSelfRegistration = true,
            requireApproval = true,
            allowedSelfRegRoles = "Student,Parent",
            allowedEmailDomains = (string?)null,
        });
        settingsRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. CAPTCHA failure must be rejected.
        using var anonClient = factory.CreateClient();
        var badCaptchaRes = await anonClient.PostAsJsonAsync("/api/v1/registration/register", new
        {
            email = $"badcap-{Guid.NewGuid().ToString("N")[..6]}@sunshine.edu.vn",
            fullName = "Bad Captcha",
            password = "Password@123",
            role = "Student",
            tenantSlug = "sunshine",
            captchaToken = "fail-captcha",
        });
        badCaptchaRes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 3. Self-register a new student in Sunshine.
        var email = $"selfreg-{Guid.NewGuid().ToString("N")[..6]}@sunshine.edu.vn";
        var regRes = await anonClient.PostAsJsonAsync("/api/v1/registration/register", new
        {
            email,
            fullName = "Self Registered Student",
            password = "Password@123",
            role = "Student",
            tenantSlug = "sunshine",
        });
        regRes.StatusCode.Should().Be(HttpStatusCode.Accepted, await regRes.Content.ReadAsStringAsync());
        var regBody = (await regRes.Content.ReadFromJsonAsync<SelfRegisterResultDto>(JsonOptions))!;
        regBody.VerificationLink.Should().Contain("token=");

        // Cannot login before verifying email.
        var preVerifyLogin = await anonClient.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "Password@123",
            tenantSlug = "sunshine",
        });
        preVerifyLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 4. Verify email -> status becomes PendingApproval.
        var rawToken = regBody.VerificationLink!.Split("token=")[1];
        var verifyRes = await anonClient.PostAsJsonAsync("/api/v1/registration/verify-email", new { token = rawToken });
        verifyRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyBody = (await verifyRes.Content.ReadFromJsonAsync<VerifyEmailResultDto>(JsonOptions))!;
        verifyBody.ResultingStatus.Should().Be(AccountStatus.PendingApproval);

        // Default tenant admin MUST NOT see Sunshine's pending applicant.
        using var defaultAdminClient = factory.CreateClient();
        var defaultAdmin = await LoginAsync(defaultAdminClient, "admin@vinaexam.vn", "Admin@123", "default");
        defaultAdminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", defaultAdmin.AccessToken);
        var defaultPending = await defaultAdminClient.GetFromJsonAsync<PendingApprovalsResponseDto>("/api/v1/registration/pending", JsonOptions);
        defaultPending!.Items.Should().NotContain(x => x.Email == email);

        // 5. Sunshine admin sees and approves the applicant.
        var sunshinePending = await adminClient.GetFromJsonAsync<PendingApprovalsResponseDto>("/api/v1/registration/pending", JsonOptions);
        var applicant = sunshinePending!.Items.Single(x => x.Email == email);

        var approveRes = await adminClient.PostAsJsonAsync("/api/v1/registration/approve", new { userIds = new[] { applicant.UserId } });
        approveRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 6. Approved user can now sign in.
        var studentAuth = await LoginAsync(anonClient, email, "Password@123", "sunshine");
        studentAuth.User.Email.Should().Be(email);

        // 7. Suspend user -> refresh token immediately revoked & login blocked.
        var suspendRes = await adminClient.PostAsJsonAsync($"/api/v1/users/{applicant.UserId}/suspend", new { reason = "Policy violation" });
        suspendRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var refreshAfterSuspend = await anonClient.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = studentAuth.RefreshToken });
        refreshAfterSuspend.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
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
