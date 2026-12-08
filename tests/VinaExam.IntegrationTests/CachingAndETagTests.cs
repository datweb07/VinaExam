using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Subjects;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Tenancy;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end verification for Phase 20 (B2):
/// multi-tenant cache isolation (Tenant A vs B), immediate invalidation on branding/subject/status mutations,
/// Cache-Control headers on public catalog endpoints, and HTTP ETag / If-None-Match 304 Not Modified.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class CachingAndETagTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task Caching_CrossTenantIsolation_SubjectsAndEntitlementsNeverLeak_AndSecondCallHitsCacheWithZeroSql()
    {
        using var defaultClient = await CreateAuthenticatedClientAsync("admin@vinaexam.vn", "Admin@123", "default");
        using var sunshineClient = await CreateAuthenticatedClientAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");

        // Warm caches for both tenants.
        var defaultSubjects1 = await defaultClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        var sunshineSubjects1 = await sunshineClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);

        defaultSubjects1.Should().NotBeNull().And.Contain(s => s.Code == "IELTS-01");
        defaultSubjects1.Should().NotContain(s => s.Code == "TOEIC-01");
        sunshineSubjects1.Should().NotBeNull().And.Contain(s => s.Code == "TOEIC-01");
        sunshineSubjects1.Should().NotContain(s => s.Code == "IELTS-01");

        var defaultEnt1 = await defaultClient.GetFromJsonAsync<TenantEntitlementSnapshot>("/api/v1/tenants/entitlements", JsonOptions);
        var sunshineEnt1 = await sunshineClient.GetFromJsonAsync<TenantEntitlementSnapshot>("/api/v1/tenants/entitlements", JsonOptions);
        defaultEnt1!.TenantSlug.Should().Be("default");
        sunshineEnt1!.TenantSlug.Should().Be("sunshine");

        // Second call for BOTH tenants must hit IMemoryCache (0 SQL queries, including TenantLockEnforcementMiddleware!).
        using (var capture = factory.BeginSqlCapture())
        {
            var defaultSubjects2 = await defaultClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
            var sunshineSubjects2 = await sunshineClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
            var defaultEnt2 = await defaultClient.GetFromJsonAsync<TenantEntitlementSnapshot>("/api/v1/tenants/entitlements", JsonOptions);
            var sunshineEnt2 = await sunshineClient.GetFromJsonAsync<TenantEntitlementSnapshot>("/api/v1/tenants/entitlements", JsonOptions);

            defaultSubjects2.Should().Contain(s => s.Code == "IELTS-01").And.NotContain(s => s.Code == "TOEIC-01");
            sunshineSubjects2.Should().Contain(s => s.Code == "TOEIC-01").And.NotContain(s => s.Code == "IELTS-01");
            defaultEnt2!.TenantSlug.Should().Be("default");
            sunshineEnt2!.TenantSlug.Should().Be("sunshine");
            capture.CommandCount.Should().Be(0, "warmed lock status, entitlements, and subjects caches should serve all 4 requests with 0 SQL queries");
        }
    }

    [Fact]
    public async Task Caching_MutationsInvalidateImmediately_ForBrandingSubjectsAndTenantLockStatus()
    {
        using var sunshineAdmin = await CreateAuthenticatedClientAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");
        using var superAdmin = await CreateAuthenticatedClientAsync("superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        using var anonClient = factory.CreateClient();

        // 1. Warm public branding cache for sunshine.
        var initialBranding = await anonClient.GetFromJsonAsync<PublicTenantInfoDto>("/api/v1/tenants/public/sunshine", JsonOptions);
        initialBranding.Should().NotBeNull();
        var originalName = initialBranding!.Name;

        try
        {
            // Mutate branding -> cache MUST invalidate immediately (next anonymous GET sees updated name).
            var updatedName = $"Sunshine CacheTest {Guid.NewGuid():N}"[..32];
            var putRes = await sunshineAdmin.PutAsJsonAsync("/api/v1/tenants/settings/branding", new
            {
                name = updatedName,
                logoUrl = initialBranding.LogoUrl,
                accentColor = "#0f766e",
                timezone = initialBranding.Timezone,
                defaultLocale = initialBranding.DefaultLocale,
                contactEmail = "hello@sunshine.edu.vn",
                contactPhone = "028-3888-9999",
                fromName = "Sunshine Academy",
            });
            putRes.EnsureSuccessStatusCode();

            var refreshedBranding = await anonClient.GetFromJsonAsync<PublicTenantInfoDto>("/api/v1/tenants/public/sunshine", JsonOptions);
            refreshedBranding!.Name.Should().Be(updatedName, "public tenant branding cache must be invalidated immediately on PUT /settings/branding");

            // 2. Warm subject cache -> create a new subject (ZZZ prefix so seeded TOEIC stays index 0) -> next GET MUST include it immediately.
            _ = await sunshineAdmin.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
            var code = $"CH{Random.Shared.Next(1000, 9999)}";
            var createSubRes = await sunshineAdmin.PostAsJsonAsync("/api/v1/subjects", new
            {
                code,
                name = $"ZZZ Cache Invalidation Subject {code}",
                description = "Verifies immediate invalidation.",
            });
            createSubRes.StatusCode.Should().Be(HttpStatusCode.Created);

            var updatedSubjects = await sunshineAdmin.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
            updatedSubjects.Should().Contain(s => s.Code == code);

            // 3. Create a fresh temporary tenant, warm lock cache via SuperAdmin suspend/activate -> verify immediate invalidation.
            var tempSlug = $"cache-lock-{Guid.NewGuid():N}"[..24];
            var createTenantRes = await superAdmin.PostAsJsonAsync("/api/v1/platform/tenants", new
            {
                name = "Temp Cache Lock Center",
                slug = tempSlug,
                contactEmail = $"{tempSlug}@example.com",
                maxUsers = 50,
                maxStorageBytes = 104_857_600L,
            });
            createTenantRes.StatusCode.Should().Be(HttpStatusCode.Created);
            using var createdDoc = JsonDocument.Parse(await createTenantRes.Content.ReadAsStringAsync());
            var tempTenantId = createdDoc.RootElement.GetProperty("tenant").GetProperty("id").GetGuid();

            // Warm public branding cache for temp tenant (Status == Active).
            var pubActive = await anonClient.GetFromJsonAsync<PublicTenantInfoDto>($"/api/v1/tenants/public/{tempSlug}", JsonOptions);
            pubActive!.Status.Should().Be(TenantStatus.Active);

            // Suspend tenant -> cache MUST reflect Suspended immediately.
            var suspendRes = await superAdmin.PostAsJsonAsync($"/api/v1/platform/tenants/{tempTenantId}/suspend", new { reason = "Cache test" });
            suspendRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

            var pubSuspended = await anonClient.GetFromJsonAsync<PublicTenantInfoDto>($"/api/v1/tenants/public/{tempSlug}", JsonOptions);
            pubSuspended!.Status.Should().Be(TenantStatus.Suspended);

            // Reactivate -> cache MUST reflect Active immediately.
            var activateRes = await superAdmin.PostAsync($"/api/v1/platform/tenants/{tempTenantId}/activate", null);
            activateRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

            var pubReactivated = await anonClient.GetFromJsonAsync<PublicTenantInfoDto>($"/api/v1/tenants/public/{tempSlug}", JsonOptions);
            pubReactivated!.Status.Should().Be(TenantStatus.Active);
        }
        finally
        {
            await sunshineAdmin.PutAsJsonAsync("/api/v1/tenants/settings/branding", new
            {
                name = originalName,
                logoUrl = initialBranding.LogoUrl,
                accentColor = "#0f766e",
                timezone = initialBranding.Timezone,
                defaultLocale = initialBranding.DefaultLocale,
                contactEmail = "hello@sunshine.edu.vn",
                contactPhone = "028-3888-9999",
                fromName = "Sunshine Academy",
            });
        }
    }

    [Fact]
    public async Task ConditionalETag_ReturnsWeakETag_304OnIfNoneMatch_AndUpdatesAfterMutation()
    {
        using var anonClient = factory.CreateClient();
        using var adminClient = await CreateAuthenticatedClientAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");

        // 1. Public tenant endpoint has Cache-Control + weak ETag -> 304 on If-None-Match.
        var pubRes1 = await anonClient.GetAsync("/api/v1/tenants/public/default");
        pubRes1.StatusCode.Should().Be(HttpStatusCode.OK);
        pubRes1.Headers.CacheControl?.Public.Should().BeTrue();
        pubRes1.Headers.CacheControl?.MaxAge.Should().Be(TimeSpan.FromSeconds(60));
        var pubEtag = pubRes1.Headers.ETag?.ToString();
        pubEtag.Should().NotBeNullOrWhiteSpace().And.StartWith("W/\"");

        using (var condReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/tenants/public/default"))
        {
            condReq.Headers.TryAddWithoutValidation("If-None-Match", pubEtag);
            var condRes = await anonClient.SendAsync(condReq);
            condRes.StatusCode.Should().Be(HttpStatusCode.NotModified);
            (await condRes.Content.ReadAsStringAsync()).Should().BeEmpty();
        }

        // 2. Subjects list ETag returns 304 when unchanged, then 200 with a NEW ETag after creating a subject.
        var subRes1 = await adminClient.GetAsync("/api/v1/subjects");
        subRes1.StatusCode.Should().Be(HttpStatusCode.OK);
        var etag1 = subRes1.Headers.ETag?.ToString();
        etag1.Should().NotBeNullOrWhiteSpace();

        using (var condReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/subjects"))
        {
            condReq.Headers.TryAddWithoutValidation("If-None-Match", etag1);
            var condRes = await adminClient.SendAsync(condReq);
            condRes.StatusCode.Should().Be(HttpStatusCode.NotModified);
            (await condRes.Content.ReadAsStringAsync()).Should().BeEmpty();
        }

        var code = $"ET{Random.Shared.Next(1000, 9999)}";
        var createRes = await adminClient.PostAsJsonAsync("/api/v1/subjects", new
        {
            code,
            name = $"ZZZ ETag Change Subject {code}",
            description = "Triggers ETag change.",
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);

        using (var staleReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/subjects"))
        {
            staleReq.Headers.TryAddWithoutValidation("If-None-Match", etag1);
            var staleRes = await adminClient.SendAsync(staleReq);
            staleRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var etag2 = staleRes.Headers.ETag?.ToString();
            etag2.Should().NotBeNullOrWhiteSpace().And.NotBe(etag1);
        }
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password, string tenantSlug)
    {
        var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password, tenantSlug }),
        };
        if (!string.Equals(tenantSlug, "platform", StringComparison.OrdinalIgnoreCase))
        {
            req.Headers.Add("X-Tenant-Slug", tenantSlug);
        }

        var res = await client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.OK, await res.Content.ReadAsStringAsync());
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }
}
