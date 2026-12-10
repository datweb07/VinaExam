using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Privacy;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end integration tests for Phase 25 (A8 Personal Data Rights &amp; Tenant ZIP Export,
/// B4 PostgreSQL Advisory Locks, and B7 OpenAPI v1 Contract Guardrail).
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class Phase25DataRightsAndOpenApiTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task PersonalDataExport_ReturnsOwnData_WithoutSecrets()
    {
        using var studentClient = await CreateAuthenticatedClientAsync("student@vinaexam.vn", "Student@123", "sunshine");

        var response = await studentClient.GetAsync("/api/v1/privacy/my-data");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var rawJson = await response.Content.ReadAsStringAsync();
        rawJson.Should().NotContain("passwordHash", "password hashes must never appear in personal data exports");
        rawJson.Should().NotContain("twoFactorSecret", "2FA secrets must never appear in personal data exports");

        var export = JsonSerializer.Deserialize<PersonalDataExportDto>(rawJson, JsonOptions)!;
        export.Profile.Email.Should().Be("student@vinaexam.vn");
        export.Profile.Role.Should().Be("Student");
        export.ActiveSessions.Should().NotBeEmpty();
    }

    [Fact]
    public async Task AccountSelfAnonymization_AnonymizesPii_RevokesSessions_AndBlocksLogin()
    {
        // Create a disposable student account in sunshine tenant so shared seeded users stay intact.
        using var adminClient = await CreateAuthenticatedClientAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");
        var suffix = Random.Shared.Next(10000, 99999);
        var email = $"gdpr-student-{suffix}@sunshine.edu.vn";

        var createResp = await adminClient.PostAsJsonAsync("/api/v1/users", new
        {
            email,
            password = "User@12345",
            fullName = "GDPR Test Student",
            role = "Student",
        });
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);

        using var studentClient = await CreateAuthenticatedClientAsync(email, "User@12345", "sunshine");

        // Wrong password must fail with 401.
        var badPwdResp = await studentClient.PostAsJsonAsync("/api/v1/privacy/anonymize-me", new
        {
            confirmEmail = email,
            password = "WrongPassword@999",
        });
        badPwdResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Correct email + password anonymizes PII and revokes active refresh tokens.
        var okResp = await studentClient.PostAsJsonAsync("/api/v1/privacy/anonymize-me", new
        {
            confirmEmail = email,
            password = "User@12345",
        });
        okResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = (await okResp.Content.ReadFromJsonAsync<AnonymizeMyAccountResult>(JsonOptions))!;
        result.RevokedSessionCount.Should().BeGreaterThanOrEqualTo(1);

        // Subsequent login with old email must fail.
        using var anonClient = factory.CreateClient();
        anonClient.DefaultRequestHeaders.Add("X-Tenant-Slug", "sunshine");
        var reloginResp = await anonClient.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "User@12345",
        });
        reloginResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TenantFullDataExport_ReturnsValidZipArchive_AndWorksWhenTenantIsLocked()
    {
        // First verify normal Active tenant export produces a valid ZIP with all 7 JSON files.
        using var adminClient = await CreateAuthenticatedClientAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");
        var resp = await adminClient.GetAsync("/api/v1/tenants/export-data");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        resp.Content.Headers.ContentType!.MediaType.Should().Be("application/zip");

        var zipBytes = await resp.Content.ReadAsByteArrayAsync();
        using (var ms = new MemoryStream(zipBytes))
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Read))
        {
            var entryNames = archive.Entries.Select(e => e.FullName).ToHashSet();
            entryNames.Should().Contain(["manifest.json", "users.json", "subjects.json", "questions.json", "exams.json", "classes.json", "invoices.json"]);

            using var usersReader = new StreamReader(archive.GetEntry("users.json")!.Open());
            var usersJson = await usersReader.ReadToEndAsync();
            usersJson.Should().NotContain("passwordHash");
            usersJson.Should().Contain("admin@sunshine.edu.vn");
        }

        // Now temporarily lock the tenant, verify export STILL succeeds (anti-vendor lock-in), then restore Active!
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
        var tenant = await db.Tenants.SingleAsync(t => t.Slug == "sunshine");
        tenant.Lock("Phase 25 export-while-locked verification", DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();
        cache.RemoveByPrefix($"t:{tenant.Id}:");

        try
        {
            var lockedExportResp = await adminClient.GetAsync("/api/v1/tenants/export-data");
            lockedExportResp.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            tenant.Unlock();
            await db.SaveChangesAsync();
            cache.RemoveByPrefix($"t:{tenant.Id}:");
        }
    }

    [Fact]
    public async Task PostgresAdvisoryLock_PreventsConcurrentAcquisition_AndReleasesOnDispose()
    {
        var lockService = factory.Services.GetRequiredService<IDistributedLockService>();
        var lockName = $"test:phase25-advisory-{Guid.NewGuid():N}";

        await using (var firstHandle = await lockService.TryAcquireAsync(lockName))
        {
            firstHandle.Should().NotBeNull("first caller must acquire the PostgreSQL advisory lock");

            var secondHandle = await lockService.TryAcquireAsync(lockName);
            secondHandle.Should().BeNull("a second concurrent caller must be rejected while the lock is held");
        }

        // After disposing the first handle, the lock must be immediately acquirable again.
        await using var thirdHandle = await lockService.TryAcquireAsync(lockName);
        thirdHandle.Should().NotBeNull("lock must be released when the first handle is disposed");
    }

    [Fact]
    public async Task OpenApiContract_SwaggerV1Json_IsValidAndContainsAllCoreRouteGroups()
    {
        using var swaggerFactory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Swagger:Enabled", "true"));
        using var client = swaggerFactory.CreateClient();
        var response = await client.GetAsync("/swagger/v1/swagger.json");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("openapi").GetString().Should().StartWith("3.");

        var paths = doc.RootElement.GetProperty("paths")
            .EnumerateObject()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Guardrail: ensure core v1 API groups across Phases 1-25 remain present in OpenAPI contract.
        paths.Should().Contain("/api/v1/auth/login");
        paths.Should().Contain("/api/v1/auth/2fa/setup");
        paths.Should().Contain("/api/v1/auth/sessions");
        paths.Should().Contain("/api/v1/exams/{id}/live-monitor");
        paths.Should().Contain("/api/v1/exams/{id}/publish-results");
        paths.Should().Contain("/api/v1/verify/{code}");
        paths.Should().Contain("/api/v1/invoices/aging-report");
        paths.Should().Contain("/api/v1/payroll/summary");
        paths.Should().Contain("/api/v1/privacy/my-data");
        paths.Should().Contain("/api/v1/privacy/anonymize-me");
        paths.Should().Contain("/api/v1/tenants/export-data");
        paths.Count.Should().BeGreaterThanOrEqualTo(100, "VinaExam v1 OpenAPI surface should remain comprehensive");
    }

    [Fact]
    public async Task SuperAdmin_CanUpdateProfile_UploadAvatar_AndListActiveSessions()
    {
        using var superAdminClient = await CreateAuthenticatedClientAsync("superadmin@vinaexam.vn", "SuperAdmin@123", "platform");

        var profileResp = await superAdminClient.PutAsJsonAsync("/api/v1/auth/me", new { fullName = "Platform SuperAdmin" });
        profileResp.StatusCode.Should().Be(HttpStatusCode.OK, await profileResp.Content.ReadAsStringAsync());

        using var form = new MultipartFormDataContent();
        var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };
        using var fileContent = new ByteArrayContent(pngHeader);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(fileContent, "file", "superadmin-avatar.png");

        var avatarResp = await superAdminClient.PostAsync("/api/v1/auth/me/avatar", form);
        avatarResp.StatusCode.Should().Be(HttpStatusCode.OK, await avatarResp.Content.ReadAsStringAsync());

        var sessionsResp = await superAdminClient.GetAsync("/api/v1/auth/sessions");
        sessionsResp.StatusCode.Should().Be(HttpStatusCode.OK, await sessionsResp.Content.ReadAsStringAsync());
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password, string tenantSlug)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Slug", tenantSlug);
        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK, await loginResp.Content.ReadAsStringAsync());
        var auth = (await loginResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }
}
