using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Subjects;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end tests for public organization signup (/signup), email verification,
/// SuperAdmin approval (atomic Tenant + Admin invite + starter seed provisioning),
/// rejection &amp; re-application, reserved/duplicate slug rejection, and RBAC boundary.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class TenantSignupWorkflowTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task FullFlow_Signup_VerifyEmail_SuperAdminApprove_AcceptInvite_AndLoginIntoNewTenant()
    {
        using var anonClient = factory.CreateClient();
        var slug = $"bright-{Guid.NewGuid().ToString("N")[..6]}";

        // 1. Reserved slug must be rejected.
        var reservedRes = await anonClient.PostAsJsonAsync("/api/v1/signup", new
        {
            centerName = "Reserved Test",
            organizationType = "School",
            expectedStudents = 100,
            province = "HCMC",
            desiredSlug = "admin",
            representativeName = "Test",
            representativeEmail = "res@bright.vn",
            representativePhone = "0909000111",
            acceptedTerms = true,
        });
        reservedRes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 2. Submit valid signup.
        var submitRes = await anonClient.PostAsJsonAsync("/api/v1/signup", new
        {
            centerName = "Bright Future Center",
            organizationType = "LanguageCenter",
            expectedStudents = 120,
            province = "TP. Ho Chi Minh",
            website = "https://bright.edu.vn",
            desiredSlug = slug,
            representativeName = "Tran Minh Founder",
            representativeEmail = $"founder@{slug}.edu.vn",
            representativePhone = "0909888777",
            acceptedTerms = true,
            termsVersion = "v1.0",
            preferredLocale = "vi",
        });
        submitRes.StatusCode.Should().Be(HttpStatusCode.Accepted, await submitRes.Content.ReadAsStringAsync());
        var submitted = (await submitRes.Content.ReadFromJsonAsync<SubmitTenantSignupResultDto>(JsonOptions))!;
        submitted.VerificationLink.Should().Contain("token=");

        // 3. Duplicate slug while pending must return 409 Conflict.
        var dupRes = await anonClient.PostAsJsonAsync("/api/v1/signup", new
        {
            centerName = "Duplicate Center",
            organizationType = "School",
            expectedStudents = 50,
            province = "Hanoi",
            desiredSlug = slug,
            representativeName = "Other",
            representativeEmail = $"other@{slug}.edu.vn",
            representativePhone = "0909111222",
            acceptedTerms = true,
        });
        dupRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 4. Verify representative email -> PendingApproval.
        var rawVerifyToken = submitted.VerificationLink!.Split("token=")[1];
        var verifyRes = await anonClient.PostAsJsonAsync("/api/v1/signup/verify-email", new { token = rawVerifyToken });
        verifyRes.StatusCode.Should().Be(HttpStatusCode.OK, await verifyRes.Content.ReadAsStringAsync());
        var verified = (await verifyRes.Content.ReadFromJsonAsync<VerifyTenantSignupResultDto>(JsonOptions))!;
        verified.ResultingStatus.Should().Be(TenantSignupStatus.PendingApproval);

        // 5. Tenant Admin A MUST NOT access SuperAdmin signup queue (403 Forbidden).
        using var tenantAdminClient = factory.CreateClient();
        var defaultAdmin = await LoginAsync(tenantAdminClient, "admin@vinaexam.vn", "Admin@123", "default");
        tenantAdminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", defaultAdmin.AccessToken);
        (await tenantAdminClient.GetAsync("/api/v1/platform/signups")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 6. SuperAdmin views & approves signup (Trial 14 days).
        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        var queue = await superClient.GetFromJsonAsync<TenantSignupListResponseDto>("/api/v1/platform/signups?status=PendingApproval", JsonOptions);
        var item = queue!.Items.Single(x => x.DesiredSlug == slug);

        var approveRes = await superClient.PostAsJsonAsync($"/api/v1/platform/signups/{item.Id}/approve", new
        {
            planType = "Trial",
            trialDays = 14,
            maxUsers = 150,
        });
        approveRes.StatusCode.Should().Be(HttpStatusCode.OK, await approveRes.Content.ReadAsStringAsync());
        var approved = (await approveRes.Content.ReadFromJsonAsync<ApproveTenantSignupResultDto>(JsonOptions))!;
        approved.TenantSlug.Should().Be(slug);
        approved.PlanType.Should().Be(TenantPlanType.Trial);
        approved.TrialEndsAt.Should().NotBeNull();
        approved.AdminInviteLink.Should().Contain("token=");

        // Idempotent second approve call MUST NOT create a duplicate tenant.
        var secondApprove = await superClient.PostAsJsonAsync($"/api/v1/platform/signups/{item.Id}/approve", new
        {
            planType = "Trial",
            trialDays = 14,
            maxUsers = 150,
        });
        secondApprove.StatusCode.Should().Be(HttpStatusCode.OK);
        var secondBody = (await secondApprove.Content.ReadFromJsonAsync<ApproveTenantSignupResultDto>(JsonOptions))!;
        secondBody.TenantId.Should().Be(approved.TenantId);

        // 7. Representative accepts invite, sets password, and sees seeded starter Subject in the new tenant!
        var inviteToken = approved.AdminInviteLink.Split("token=")[1];
        var acceptRes = await anonClient.PostAsJsonAsync("/api/v1/onboarding/invitations/accept", new
        {
            token = inviteToken,
            password = "Founder@123",
        });
        acceptRes.StatusCode.Should().Be(HttpStatusCode.OK, await acceptRes.Content.ReadAsStringAsync());
        var founderAuth = (await acceptRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        founderAuth.User.Role.Should().Be(UserRole.Admin);
        founderAuth.User.TenantSlug.Should().Be(slug);

        using var founderClient = factory.CreateClient();
        founderClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", founderAuth.AccessToken);
        var subjects = await founderClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        subjects.Should().Contain(s => s.Code == "GEN-01");
        subjects.Should().NotContain(s => s.Code == "IELTS-01");
    }

    [Fact]
    public async Task RejectSignup_AllowsReapplyingWithSameSlug()
    {
        using var anonClient = factory.CreateClient();
        var slug = $"reapply-{Guid.NewGuid().ToString("N")[..6]}";

        var submitRes = await anonClient.PostAsJsonAsync("/api/v1/signup", new
        {
            centerName = "Reapply Center",
            organizationType = "Other",
            expectedStudents = 30,
            province = "Da Nang",
            desiredSlug = slug,
            representativeName = "Le Thi C",
            representativeEmail = $"c@{slug}.vn",
            representativePhone = "0909333444",
            acceptedTerms = true,
        });
        submitRes.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var submitted = (await submitRes.Content.ReadFromJsonAsync<SubmitTenantSignupResultDto>(JsonOptions))!;

        var rawToken = submitted.VerificationLink!.Split("token=")[1];
        (await anonClient.PostAsJsonAsync("/api/v1/signup/verify-email", new { token = rawToken }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        var queue = await superClient.GetFromJsonAsync<TenantSignupListResponseDto>("/api/v1/platform/signups?status=PendingApproval", JsonOptions);
        var item = queue!.Items.Single(x => x.DesiredSlug == slug);

        var rejectRes = await superClient.PostAsJsonAsync($"/api/v1/platform/signups/{item.Id}/reject", new
        {
            reason = "Please provide official business license.",
        });
        rejectRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Applicant can now re-apply using the same slug.
        var reapplyRes = await anonClient.PostAsJsonAsync("/api/v1/signup", new
        {
            centerName = "Reapply Center (Revised)",
            organizationType = "Other",
            expectedStudents = 40,
            province = "Da Nang",
            desiredSlug = slug,
            representativeName = "Le Thi C",
            representativeEmail = $"c@{slug}.vn",
            representativePhone = "0909333444",
            acceptedTerms = true,
        });
        reapplyRes.StatusCode.Should().Be(HttpStatusCode.Accepted);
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
