using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Tenancy;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end tests for public plan catalog, tenant entitlements, Locked tenant narrow-zone enforcement
/// (Admin allowed into recovery/entitlements/settings; Teacher/Student blocked), and SuperAdmin extend-trial/unlock.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class TrialAndEntitlementTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task PublicPlansEndpoint_ReturnsSeededFreeProMaxPlans()
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/v1/plans");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl?.Public.Should().BeTrue();
        response.Headers.CacheControl?.MaxAge.Should().Be(TimeSpan.FromSeconds(300));

        var plans = await response.Content.ReadFromJsonAsync<List<PublicPlanDto>>(JsonOptions);

        plans.Should().NotBeNull();
        plans!.Select(p => p.Code).Should().Contain(["free", "pro", "max"]);
        plans!.First(p => p.Code == "free").TrialDays.Should().Be(7);
        plans!.First(p => p.Code == "max").AiMonthlyRequests.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task LockedTenant_BlocksStudentAndOperationalApi_AllowsAdminNarrowZone_AndSuperAdminUnlockRestoresAccess()
    {
        // Lock the demo "sunshine" tenant directly to simulate expired 7-day trial.
        Guid sunshineId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenant = await db.Tenants.SingleAsync(t => t.Slug == "sunshine");
            sunshineId = tenant.Id;
            tenant.Lock("TrialExpired", DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
        }

        try
        {
            // 1. Student login on a Locked tenant MUST be rejected (401).
            using var studentClient = factory.CreateClient();
            var studentLoginRes = await studentClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "student@vinaexam.vn",
                password = "Student@123",
                tenantSlug = "sunshine",
            });
            studentLoginRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            // 2. Center Admin CAN still log in to the narrow recovery zone.
            using var adminClient = factory.CreateClient();
            var adminLoginRes = await adminClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "admin@sunshine.edu.vn",
                password = "Admin@123",
                tenantSlug = "sunshine",
            });
            adminLoginRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var adminAuth = (await adminLoginRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

            // 3. Admin CAN access narrow-zone endpoints (/tenants/entitlements, /tenants/settings, /plans).
            var entitlementsRes = await adminClient.GetAsync("/api/v1/tenants/entitlements");
            entitlementsRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var entitlements = (await entitlementsRes.Content.ReadFromJsonAsync<TenantEntitlementSnapshot>(JsonOptions))!;
            entitlements.TenantStatus.Should().Be(TenantStatus.Locked);
            entitlements.LockReason.Should().Be("TrialExpired");

            // 4. Admin is BLOCKED (403 TENANT_LOCKED) from operational endpoints (e.g. /exams).
            var examsRes = await adminClient.GetAsync("/api/v1/exams");
            examsRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            var examsBody = await examsRes.Content.ReadAsStringAsync();
            examsBody.Should().Contain("TENANT_LOCKED");

            // 5. SuperAdmin extends trial (+7 days) -> tenant unlocks automatically and operational APIs work again.
            using var superClient = factory.CreateClient();
            var superLoginRes = await superClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "superadmin@vinaexam.vn",
                password = "SuperAdmin@123",
                tenantSlug = "platform",
            });
            superLoginRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var superAuth = (await superLoginRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
            superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

            var extendRes = await superClient.PostAsJsonAsync($"/api/v1/platform/tenants/{sunshineId}/extend-trial", new
            {
                extraDays = 7,
            });
            extendRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

            // Verify Admin can now access operational API and Student can log in again.
            var examsAfterUnlock = await adminClient.GetAsync("/api/v1/exams");
            examsAfterUnlock.StatusCode.Should().Be(HttpStatusCode.OK);

            var studentLoginAfterUnlock = await studentClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "student@vinaexam.vn",
                password = "Student@123",
                tenantSlug = "sunshine",
            });
            studentLoginAfterUnlock.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            // Ensure sunshine tenant is left Active for any subsequent tests in the collection.
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenant = await db.Tenants.SingleAsync(t => t.Id == sunshineId);
            tenant.Unlock();
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task LockedTenant_AllowsAdminCsvAndIcalExports_AndBlocksOtherOperationalEndpoints()
    {
        Guid sunshineId;
        Guid examId;
        Guid classGroupId;

        // 1. Obtain Teacher token BEFORE locking so we can verify non-Admin tokens are rejected even on export routes.
        using var teacherClient = factory.CreateClient();
        var teacherLoginRes = await teacherClient.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "teacher@sunshine.edu.vn",
            password = "Teacher@123",
            tenantSlug = "sunshine",
        });
        teacherLoginRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var teacherAuth = (await teacherLoginRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        teacherClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", teacherAuth.AccessToken);

        using (var scope = factory.Services.CreateScope())
        {
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenant = await db.Tenants.SingleAsync(t => t.Slug == "sunshine");
            sunshineId = tenant.Id;

            tenantContext.SetTenant(sunshineId, tenant.Slug);
            examId = await db.Exams.Select(e => e.Id).FirstAsync();
            classGroupId = await db.ClassGroups.Select(c => c.Id).FirstAsync();

            tenant.Lock("TrialExpired", DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
        }

        try
        {
            using var adminClient = factory.CreateClient();
            var adminLoginRes = await adminClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "admin@sunshine.edu.vn",
                password = "Admin@123",
                tenantSlug = "sunshine",
            });
            adminLoginRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var adminAuth = (await adminLoginRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

            // 2. Center Admin CAN export exam report CSV, class gradebook CSV, and iCal schedule while Locked.
            var examCsvRes = await adminClient.GetAsync($"/api/v1/exams/{examId}/report/csv");
            examCsvRes.StatusCode.Should().Be(HttpStatusCode.OK);
            examCsvRes.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");

            var gradebookCsvRes = await adminClient.GetAsync($"/api/v1/classes/{classGroupId}/gradebook/csv");
            gradebookCsvRes.StatusCode.Should().Be(HttpStatusCode.OK);
            gradebookCsvRes.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");

            var icalRes = await adminClient.GetAsync("/api/v1/sessions/ical");
            icalRes.StatusCode.Should().Be(HttpStatusCode.OK);
            icalRes.Content.Headers.ContentType?.MediaType.Should().Be("text/calendar");

            // 3. Center Admin is STILL blocked from operational endpoints outside the narrow zone.
            foreach (var blockedPath in new[] { "/api/v1/exams", "/api/v1/classes", "/api/v1/questions" })
            {
                var blockedRes = await adminClient.GetAsync(blockedPath);
                blockedRes.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"path {blockedPath} must stay blocked");
                (await blockedRes.Content.ReadAsStringAsync()).Should().Contain("TENANT_LOCKED");
            }

            // 4. Non-Admin (Teacher) is blocked even on narrow-zone CSV export routes.
            var teacherExportRes = await teacherClient.GetAsync($"/api/v1/exams/{examId}/report/csv");
            teacherExportRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await teacherExportRes.Content.ReadAsStringAsync()).Should().Contain("TENANT_LOCKED");
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenant = await db.Tenants.SingleAsync(t => t.Id == sunshineId);
            tenant.Unlock();
            await db.SaveChangesAsync();
        }
    }
}
