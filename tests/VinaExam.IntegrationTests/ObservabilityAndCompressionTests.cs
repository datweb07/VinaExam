using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Common;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end verification for Phase 19.4:
/// Correlation ID (<c>X-Request-Id</c>), protected detailed health checks + worker heartbeats,
/// protected <c>/api/v1/system/metrics</c>, Brotli/Gzip response compression, and stable <c>errorCode</c> values.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class ObservabilityAndCompressionTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task CorrelationId_EchoesValidClientHeader_AndReplacesUnsafeHeader_MatchingProblemDetailsTraceId()
    {
        using var client = factory.CreateClient();

        // 1. Valid client X-Request-Id is echoed in response header and ProblemDetails.traceId.
        const string validId = "client-req-2026_01.ok";
        using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/does-not-exist"))
        {
            req.Headers.Add(CorrelationIdMiddleware.HeaderName, validId);
            var res = await client.SendAsync(req);

            res.StatusCode.Should().Be(HttpStatusCode.NotFound);
            res.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Should().ContainSingle().Which.Should().Be(validId);

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            doc.RootElement.GetProperty("traceId").GetString().Should().Be(validId);
        }

        // 2. Malformed/oversized client X-Request-Id is discarded and replaced with a clean server-generated ID.
        var badId = new string('x', 80);
        using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/system/info"))
        {
            req.Headers.Add(CorrelationIdMiddleware.HeaderName, badId);
            var res = await client.SendAsync(req);

            res.StatusCode.Should().Be(HttpStatusCode.OK);
            var returnedId = res.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single();
            returnedId.Should().NotBe(badId);
            CorrelationIdMiddleware.IsValidCorrelationId(returnedId).Should().BeTrue();
        }
    }

    [Fact]
    public async Task HealthChecks_HideDetailsWithoutKey_AndExposeDatabaseAndWorkersWithValidDiagnosticsKey()
    {
        const string diagKey = "Internal-Diag-Secret-Key-2026";
        using var customFactory = factory.WithWebHostBuilder(b =>
            b.UseSetting("Observability:DiagnosticsApiKey", diagKey));
        using var client = customFactory.CreateClient();

        // 1. /health/live stays minimal and fast.
        var liveRes = await client.GetAsync("/health/live");
        liveRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var liveBody = await liveRes.Content.ReadAsStringAsync();
        liveBody.Should().Contain("\"status\":\"Healthy\"").And.NotContain("\"checks\"");

        // 2. /health/ready without key hides internal checks.
        var readyAnonRes = await client.GetAsync("/health/ready");
        readyAnonRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var readyAnonBody = await readyAnonRes.Content.ReadAsStringAsync();
        readyAnonBody.Should().Contain("\"status\":\"Healthy\"").And.NotContain("\"database\"").And.NotContain("\"workers\"");

        // 3. /health/ready with wrong key still hides internal checks.
        using (var wrongReq = new HttpRequestMessage(HttpMethod.Get, "/health/ready"))
        {
            wrongReq.Headers.Add(HealthCheckResponseWriter.DiagnosticsKeyHeader, "wrong-key");
            var wrongRes = await client.SendAsync(wrongReq);
            wrongRes.StatusCode.Should().Be(HttpStatusCode.OK);
            (await wrongRes.Content.ReadAsStringAsync()).Should().NotContain("\"workers\"");
        }

        // 4. /health/ready with valid X-Diagnostics-Key exposes database + all 5 background workers.
        using (var authReq = new HttpRequestMessage(HttpMethod.Get, "/health/ready"))
        {
            authReq.Headers.Add(HealthCheckResponseWriter.DiagnosticsKeyHeader, diagKey);
            var authRes = await client.SendAsync(authReq);
            authRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var detailed = await authRes.Content.ReadAsStringAsync();
            detailed.Should().Contain("\"database\"").And.Contain("\"workers\"");
            detailed.Should().Contain("OutboxEmailWorker");
            detailed.Should().Contain("AutoSubmitExpiredAttemptsWorker");
        }
    }

    [Fact]
    public async Task SystemMetricsEndpoint_RequiresSuperAdminOrDiagnosticsKey_AndReturnsCounters()
    {
        const string diagKey = "Metrics-Secret-Key-2026";
        using var customFactory = factory.WithWebHostBuilder(b =>
            b.UseSetting("Observability:DiagnosticsApiKey", diagKey));
        using var client = customFactory.CreateClient();

        // 1. Anonymous caller -> 401 with AUTH_UNAUTHORIZED.
        var anonRes = await client.GetAsync("/api/v1/system/metrics");
        anonRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonRes.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.AuthUnauthorized);

        // 2. Regular Student -> 403 with AUTH_FORBIDDEN.
        var studentAuth = await LoginAsync(client, "student@vinaexam.vn", "Student@123", "default");
        using (var studentReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/system/metrics"))
        {
            studentReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentAuth.AccessToken);
            var studentRes = await client.SendAsync(studentReq);
            studentRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await studentRes.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.AuthForbidden);
        }

        // 3. SuperAdmin -> 200 with full metrics snapshot.
        var superAuth = await LoginAsync(client, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        using (var superReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/system/metrics"))
        {
            superReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);
            var superRes = await client.SendAsync(superReq);
            superRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var snapshot = await superRes.Content.ReadFromJsonAsync<MetricsSnapshotDto>(JsonOptions);
            snapshot.Should().NotBeNull();
            snapshot!.Workers.Should().NotBeEmpty();
        }

        // 4. Valid X-Diagnostics-Key -> 200 and reflects incremented counters.
        customFactory.Services.GetRequiredService<VinaExamMetrics>().RecordWebhookResult("tenant", succeeded: true);
        using (var keyReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/system/metrics"))
        {
            keyReq.Headers.Add(HealthCheckResponseWriter.DiagnosticsKeyHeader, diagKey);
            var keyRes = await client.SendAsync(keyReq);
            keyRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var snapshot = await keyRes.Content.ReadFromJsonAsync<MetricsSnapshotDto>(JsonOptions);
            snapshot!.WebhooksProcessed.Should().BeGreaterThanOrEqualTo(1);
        }
    }

    [Fact]
    public async Task ResponseCompression_CompressesJsonWithBrotliAndGzip_AndReducesPayloadBytes()
    {
        using var client = factory.CreateClient();

        // 1. Baseline uncompressed JSON size for GET /api/v1/plans.
        using var rawReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/plans");
        var rawRes = await client.SendAsync(rawReq);
        rawRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var rawBytes = await rawRes.Content.ReadAsByteArrayAsync();
        rawBytes.Length.Should().BeGreaterThan(500);

        // 2. Brotli compression.
        using var brReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/plans");
        brReq.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
        var brRes = await client.SendAsync(brReq);
        brRes.StatusCode.Should().Be(HttpStatusCode.OK);
        brRes.Content.Headers.ContentEncoding.Should().Contain("br");
        var brBytes = await brRes.Content.ReadAsByteArrayAsync();
        brBytes.Length.Should().BeLessThan(rawBytes.Length, "Brotli must shrink JSON payloads");

        using (var brStream = new BrotliStream(new MemoryStream(brBytes), CompressionMode.Decompress))
        using (var reader = new StreamReader(brStream))
        {
            var decompressed = await reader.ReadToEndAsync();
            decompressed.Should().Contain("\"code\":\"pro\"");
        }

        // 3. Gzip compression.
        using var gzipReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/plans");
        gzipReq.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));
        var gzipRes = await client.SendAsync(gzipReq);
        gzipRes.StatusCode.Should().Be(HttpStatusCode.OK);
        gzipRes.Content.Headers.ContentEncoding.Should().Contain("gzip");
        var gzipBytes = await gzipRes.Content.ReadAsByteArrayAsync();
        gzipBytes.Length.Should().BeLessThan(rawBytes.Length, "Gzip must shrink JSON payloads");
    }

    [Fact]
    public async Task ProblemDetails_IncludesStableErrorCodes_AcrossValidationNotFoundAndTenantMismatch()
    {
        using var client = factory.CreateClient();

        // 1. Validation error -> 400 + VALIDATION_FAILED.
        var badLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "not-an-email", password = "" });
        badLogin.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await AssertErrorCodeAsync(badLogin, ErrorCodes.ValidationFailed);

        // 2. Authenticated NotFound -> 404 + RESOURCE_NOT_FOUND.
        var adminAuth = await LoginAsync(client, "admin@vinaexam.vn", "Admin@123", "default");
        using (var notFoundReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/exams/{Guid.NewGuid()}"))
        {
            notFoundReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
            var notFoundRes = await client.SendAsync(notFoundReq);
            notFoundRes.StatusCode.Should().Be(HttpStatusCode.NotFound);
            await AssertErrorCodeAsync(notFoundRes, ErrorCodes.ResourceNotFound);
        }

        // 3. Tenant context mismatch -> 403 + TENANT_CONTEXT_MISMATCH + application/problem+json + traceId.
        using (var mismatchReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/subjects"))
        {
            mismatchReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);
            mismatchReq.Headers.Add("X-Tenant-Slug", "sunshine");
            var mismatchRes = await client.SendAsync(mismatchReq);
            mismatchRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            mismatchRes.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
            await AssertErrorCodeAsync(mismatchRes, ErrorCodes.TenantContextMismatch);
        }
    }

    private static async Task AssertErrorCodeAsync(HttpResponseMessage response, string expectedCode)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("errorCode").GetString().Should().Be(expectedCode);
        doc.RootElement.GetProperty("traceId").GetString().Should().NotBeNullOrWhiteSpace();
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
        var resp = await client.SendAsync(req);
        resp.StatusCode.Should().Be(HttpStatusCode.OK, await resp.Content.ReadAsStringAsync());
        return (await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
    }
}
