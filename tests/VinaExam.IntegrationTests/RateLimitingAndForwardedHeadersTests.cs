using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Subjects;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Questions;
using VinaExam.Infrastructure.BackgroundServices;
using VinaExam.Infrastructure.Email;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end integration tests for Phase 19.3:
/// <list type="bullet">
///   <item><c>UseForwardedHeaders</c> trusted-proxy real-IP extraction vs untrusted <c>X-Forwarded-For</c> spoofing.</item>
///   <item>All 11 rate-limiting policies returning 429 ProblemDetails + <c>Retry-After</c> + metrics.</item>
///   <item>User A / Tenant A isolation (blocking one actor never blocks another).</item>
///   <item><c>RateLimiting:Enabled=false</c> override for load testing.</item>
///   <item>Outbound SMTP token bucket in <see cref="OutboxEmailWorker"/>.</item>
/// </list>
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class RateLimitingAndForwardedHeadersTests(ApiFactory factory)
{
    private const string TestPeerIpHeader = "X-Test-Peer-Ip";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task ForwardedHeaders_UntrustedPeerSpoofingXForwardedFor_CannotBypassAuthRateLimit()
    {
        using var customFactory = CreateFactory(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:Enabled"] = "true",
            ["ForwardedHeaders:KnownNetworks:0"] = "10.0.0.0/8",
            ["ForwardedHeaders:TrustAllProxies"] = "false",
            ["RateLimiting:AuthPermitLimit"] = "2",
            ["RateLimiting:AuthWindowSeconds"] = "60",
        }, enablePeerIpSimulation: true);

        using var client = customFactory.CreateClient();
        var metrics = customFactory.Services.GetRequiredService<VinaExamMetrics>();
        var beforeRejected = metrics.TotalRateLimitRejected;

        // Untrusted peer 203.0.113.9 spoofs a different X-Forwarded-For IP on every attempt.
        for (var i = 1; i <= 2; i++)
        {
            using var req = CreateLoginRequest("ratelimit-spoof-probe@vinaexam.vn", "WrongPass@123", "default");
            req.Headers.Add(TestPeerIpHeader, "203.0.113.9");
            req.Headers.Add("X-Forwarded-For", $"198.51.100.{i}");
            var res = await client.SendAsync(req);
            res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // 3rd request from the same untrusted peer with yet another spoofed X-Forwarded-For MUST be rate limited!
        using var thirdReq = CreateLoginRequest("ratelimit-spoof-probe@vinaexam.vn", "WrongPass@123", "default");
        thirdReq.Headers.Add(TestPeerIpHeader, "203.0.113.9");
        thirdReq.Headers.Add("X-Forwarded-For", "198.51.100.99");
        var thirdRes = await client.SendAsync(thirdReq);

        await AssertRateLimitedAsync(thirdRes, RateLimitSettings.AuthPolicyName);
        metrics.TotalRateLimitRejected.Should().BeGreaterThan(beforeRejected);
    }

    [Fact]
    public async Task ForwardedHeaders_TrustedProxy_ExtractsRealClientIp_AndIsolatesClients()
    {
        using var customFactory = CreateFactory(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:Enabled"] = "true",
            ["ForwardedHeaders:KnownNetworks:0"] = "10.0.0.0/8",
            ["ForwardedHeaders:TrustAllProxies"] = "false",
            ["RateLimiting:AuthPermitLimit"] = "2",
            ["RateLimiting:AuthWindowSeconds"] = "60",
        }, enablePeerIpSimulation: true);

        using var client = customFactory.CreateClient();

        // Client A (198.51.100.10) behind trusted proxy 10.0.0.5 uses up its 2 permits.
        for (var i = 0; i < 2; i++)
        {
            using var req = CreateLoginRequest("ratelimit-proxy-probe@vinaexam.vn", "WrongPass@123", "default");
            req.Headers.Add(TestPeerIpHeader, "10.0.0.5");
            req.Headers.Add("X-Forwarded-For", "198.51.100.10");
            (await client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // Client A's 3rd attempt is rejected with 429.
        using var blockedReq = CreateLoginRequest("ratelimit-proxy-probe@vinaexam.vn", "WrongPass@123", "default");
        blockedReq.Headers.Add(TestPeerIpHeader, "10.0.0.5");
        blockedReq.Headers.Add("X-Forwarded-For", "198.51.100.10");
        await AssertRateLimitedAsync(await client.SendAsync(blockedReq), RateLimitSettings.AuthPolicyName);

        // Client B (198.51.100.20) arriving through the EXACT SAME trusted proxy 10.0.0.5 is NOT blocked.
        using var clientBReq = CreateLoginRequest("teacher@vinaexam.vn", "Teacher@123", "default");
        clientBReq.Headers.Add(TestPeerIpHeader, "10.0.0.5");
        clientBReq.Headers.Add("X-Forwarded-For", "198.51.100.20");
        var clientBRes = await client.SendAsync(clientBReq);
        clientBRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ApiDefaultPolicy_UserABlocked_DoesNotAffectUserB()
    {
        using var customFactory = CreateFactory(new Dictionary<string, string?>
        {
            ["RateLimiting:ApiDefaultTokenLimit"] = "2",
            ["RateLimiting:ApiDefaultTokensPerPeriod"] = "1",
            ["RateLimiting:ApiDefaultReplenishmentSeconds"] = "60",
        });

        using var userA = await CreateAuthenticatedClientAsync(customFactory, "student@vinaexam.vn", "Student@123", "default");
        using var userB = await CreateAuthenticatedClientAsync(customFactory, "teacher@vinaexam.vn", "Teacher@123", "default");

        (await userA.GetAsync("/api/v1/subjects")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await userA.GetAsync("/api/v1/subjects")).StatusCode.Should().Be(HttpStatusCode.OK);

        var blocked = await userA.GetAsync("/api/v1/subjects");
        await AssertRateLimitedAsync(blocked, RateLimitSettings.ApiDefaultPolicyName);

        // User B in the same tenant and from the same IP is unaffected.
        var userBRes = await userB.GetAsync("/api/v1/subjects");
        userBRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AiPolicy_TenantABlocked_DoesNotAffectTenantB()
    {
        using var customFactory = CreateFactory(new Dictionary<string, string?>
        {
            ["RateLimiting:AiPermitLimit"] = "1",
            ["RateLimiting:AiWindowSeconds"] = "60",
            ["RateLimiting:AiSegmentsPerWindow"] = "2",
        });

        using var tenantAAdmin = await CreateAuthenticatedClientAsync(customFactory, "admin@vinaexam.vn", "Admin@123", "default");
        using var tenantBAdmin = await CreateAuthenticatedClientAsync(customFactory, "admin@sunshine.edu.vn", "Admin@123", "sunshine");

        var payload = new { subjectName = "English", topicName = "Grammar", difficulty = "Easy", count = 1, language = "vi" };

        // 1st call for Tenant A consumes the single permit (handler returns 403/422 due to plan/config, NOT 429).
        var firstA = await tenantAAdmin.PostAsJsonAsync("/api/v1/ai/generate-questions", payload);
        firstA.StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);

        // 2nd call for Tenant A hits 429 on policy "ai".
        var secondA = await tenantAAdmin.PostAsJsonAsync("/api/v1/ai/generate-questions", payload);
        await AssertRateLimitedAsync(secondA, RateLimitSettings.AiPolicyName);

        // Tenant B is partitioned independently and is NOT rate limited.
        var firstB = await tenantBAdmin.PostAsJsonAsync("/api/v1/ai/generate-questions", payload);
        firstB.StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task RegistrationAndPublicFormPolicies_EnforceLimitsAndIsolateByTenantSlug()
    {
        using var customFactory = CreateFactory(new Dictionary<string, string?>
        {
            ["RateLimiting:RegistrationPermitLimit"] = "1",
            ["RateLimiting:RegistrationWindowSeconds"] = "60",
            ["RateLimiting:PublicFormPermitLimit"] = "2",
            ["RateLimiting:PublicFormWindowSeconds"] = "60",
            ["RateLimiting:PublicFormSegmentsPerWindow"] = "2",
        });

        using var client = customFactory.CreateClient();

        // 1. registration policy partitions by slug:ip.
        using (var reg1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/registration/register")
        {
            Content = JsonContent.Create(new { email = "r1@example.com", fullName = "Test", password = "Password@123", role = "Student" }),
        })
        {
            reg1.Headers.Add("X-Tenant-Slug", "default");
            (await client.SendAsync(reg1)).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        }

        using (var reg2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/registration/register")
        {
            Content = JsonContent.Create(new { email = "r2@example.com", fullName = "Test", password = "Password@123", role = "Student" }),
        })
        {
            reg2.Headers.Add("X-Tenant-Slug", "default");
            await AssertRateLimitedAsync(await client.SendAsync(reg2), RateLimitSettings.RegistrationPolicyName);
        }

        using (var regOtherSlug = new HttpRequestMessage(HttpMethod.Post, "/api/v1/registration/register")
        {
            Content = JsonContent.Create(new { email = "r3@example.com", fullName = "Test", password = "Password@123", role = "Student" }),
        })
        {
            regOtherSlug.Headers.Add("X-Tenant-Slug", "sunshine");
            (await client.SendAsync(regOtherSlug)).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        }

        // 2. public-form policy (sliding window) on GET /api/v1/plans.
        (await client.GetAsync("/api/v1/plans")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/v1/plans")).StatusCode.Should().Be(HttpStatusCode.OK);
        await AssertRateLimitedAsync(await client.GetAsync("/api/v1/plans"), RateLimitSettings.PublicFormPolicyName);
    }

    [Fact]
    public async Task ExamStartSubmit_ExamAutosave_Upload_AndWebhookPolicies_EnforceLimitsWithRetryAfter()
    {
        using var customFactory = CreateFactory(new Dictionary<string, string?>
        {
            ["RateLimiting:ExamStartSubmitPermitLimit"] = "2",
            ["RateLimiting:ExamStartSubmitWindowSeconds"] = "60",
            ["RateLimiting:ExamAutosaveTokenLimit"] = "2",
            ["RateLimiting:ExamAutosaveTokensPerPeriod"] = "1",
            ["RateLimiting:ExamAutosaveReplenishmentSeconds"] = "60",
            ["RateLimiting:UploadPermitLimit"] = "1",
            ["RateLimiting:UploadWindowSeconds"] = "60",
            ["RateLimiting:WebhookPermitLimit"] = "2",
            ["RateLimiting:WebhookWindowSeconds"] = "60",
        });

        using var teacher = await CreateAuthenticatedClientAsync(customFactory, "teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var student = await CreateAuthenticatedClientAsync(customFactory, "student@vinaexam.vn", "Student@123", "sunshine");

        var subjects = await teacher.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        var subject = subjects![0];
        var topic = subject.Topics[0];
        var createExamRes = await teacher.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId = subject.Id,
            title = "Rate Limit Probe Exam",
            description = "Dedicated exam for rate-limit integration tests",
            durationMinutes = 15,
            passScore = 1m,
            shuffleQuestions = false,
            shuffleOptions = false,
            matrixRules = new[]
            {
                new { topicId = topic.Id, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m },
            },
            maxAttempts = 5,
        }, JsonOptions);
        createExamRes.StatusCode.Should().Be(HttpStatusCode.Created, await createExamRes.Content.ReadAsStringAsync());
        var examId = (await createExamRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!.Id;
        (await teacher.PostAsync($"/api/v1/exams/{examId}/publish", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 1. exam-start-submit: 2 calls allowed (idempotent start), 3rd returns 429.
        var start1 = await student.PostAsync($"/api/v1/exams/{examId}/attempts/start", null);
        start1.StatusCode.Should().Be(HttpStatusCode.OK);
        var paper = (await start1.Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions))!;

        (await student.PostAsync($"/api/v1/exams/{examId}/attempts/start", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        await AssertRateLimitedAsync(
            await student.PostAsync($"/api/v1/exams/{examId}/attempts/start", null),
            RateLimitSettings.ExamStartSubmitPolicyName);

        // 2. exam-autosave: 2 calls allowed, 3rd returns 429 (partitioned by attemptId:userId).
        var answersBody = new { answers = Array.Empty<object>() };
        (await student.PutAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/answers", answersBody)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await student.PutAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/answers", answersBody)).StatusCode.Should().Be(HttpStatusCode.OK);
        await AssertRateLimitedAsync(
            await student.PutAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/answers", answersBody),
            RateLimitSettings.ExamAutosavePolicyName);

        // 3. upload: 1 call allowed, 2nd returns 429.
        using (var form1 = CreateTinyMultipartFile("a.png"))
        {
            (await student.PostAsync("/api/v1/auth/me/avatar", form1)).StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
        }

        using (var form2 = CreateTinyMultipartFile("b.png"))
        {
            await AssertRateLimitedAsync(await student.PostAsync("/api/v1/auth/me/avatar", form2), RateLimitSettings.UploadPolicyName);
        }

        // 4. webhook: partitioned by tenantSlug:ip -> 3rd to default returns 429, while sunshine is isolated.
        using var anon = customFactory.CreateClient();
        var webhookPayload = new { id = "RL-1", content = "test", transferType = "in", transferAmount = 1000m };
        (await anon.PostAsJsonAsync("/api/v1/webhooks/sepay/default", webhookPayload)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anon.PostAsJsonAsync("/api/v1/webhooks/sepay/default", webhookPayload)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await AssertRateLimitedAsync(
            await anon.PostAsJsonAsync("/api/v1/webhooks/sepay/default", webhookPayload),
            RateLimitSettings.WebhookPolicyName);

        // Separate tenant slug partition is not blocked.
        (await anon.PostAsJsonAsync("/api/v1/webhooks/sepay/sunshine", webhookPayload)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task HeavyExportPolicy_ConcurrencyLimiter_RejectsSameTenantConcurrentExport_AndIsolatesOtherTenant()
    {
        var enteredGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using var customFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:HeavyExportConcurrencyLimit", "1");
            builder.UseSetting("RateLimiting:HeavyExportRetryAfterSeconds", "5");
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IPipelineBehavior<GetFinancialSummaryQuery, FinancialSummaryDto>>(sp =>
                    new HeldExportPipelineBehavior(
                        sp.GetRequiredService<IHttpContextAccessor>(),
                        enteredGate,
                        releaseGate));
            });
        });

        using var defaultAdmin = await CreateAuthenticatedClientAsync(customFactory, "admin@vinaexam.vn", "Admin@123", "default");
        using var sunshineAdmin = await CreateAuthenticatedClientAsync(customFactory, "admin@sunshine.edu.vn", "Admin@123", "sunshine");

        // Start 1st export for default tenant; gate holds it inside the concurrency permit.
        using var firstReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/invoices/financial-summary");
        firstReq.Headers.Add("X-Test-Hold-Export", "1");
        var firstTask = defaultAdmin.SendAsync(firstReq);

        await enteredGate.Task.WaitAsync(TimeSpan.FromSeconds(5));

        try
        {
            // 2nd concurrent export for the SAME tenant MUST receive 429 + Retry-After: 5.
            var secondRes = await defaultAdmin.GetAsync("/api/v1/invoices/financial-summary");
            await AssertRateLimitedAsync(secondRes, RateLimitSettings.HeavyExportPolicyName);

            // Concurrent export for Tenant B (sunshine) MUST succeed (separate concurrency bucket).
            var tenantBRes = await sunshineAdmin.GetAsync("/api/v1/invoices/financial-summary");
            tenantBRes.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            releaseGate.TrySetResult();
        }

        var firstRes = await firstTask;
        firstRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task LiveMonitorPolicy_AndGlobalDisableFlag_BehaveAsConfigured()
    {
        // 1. Verify live-monitor policy rejects excess polling with 429 + Retry-After.
        using var monitorFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:LiveMonitorTokenLimit", "2");
            builder.UseSetting("RateLimiting:LiveMonitorTokensPerPeriod", "1");
            builder.UseSetting("RateLimiting:LiveMonitorReplenishmentSeconds", "60");
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IStartupFilter, LiveMonitorProbeStartupFilter>();
            });
        });

        using var monitorClient = await CreateAuthenticatedClientAsync(monitorFactory, "teacher@vinaexam.vn", "Teacher@123", "default");
        (await monitorClient.GetAsync("/__test/live-monitor-probe")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await monitorClient.GetAsync("/__test/live-monitor-probe")).StatusCode.Should().Be(HttpStatusCode.OK);
        await AssertRateLimitedAsync(
            await monitorClient.GetAsync("/__test/live-monitor-probe"),
            RateLimitSettings.LiveMonitorPolicyName);

        // 2. Verify RateLimiting:Enabled = false disables throttling for load testing even with AuthPermitLimit = 1.
        using var disabledFactory = CreateFactory(new Dictionary<string, string?>
        {
            ["RateLimiting:Enabled"] = "false",
            ["RateLimiting:AuthPermitLimit"] = "1",
        });

        using var loadClient = disabledFactory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            using var req = CreateLoginRequest("ratelimit-disabled-probe@vinaexam.vn", "WrongPass@123", "default");
            (await loadClient.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task OutboxEmailWorker_OutboundTokenBucket_DefersExcessEmailsWithoutMarkingFailed()
    {
        var hostedOutboxWorker = factory.Services.GetServices<IHostedService>()
            .OfType<OutboxEmailWorker>()
            .FirstOrDefault();
        if (hostedOutboxWorker is not null)
        {
            await hostedOutboxWorker.StopAsync(CancellationToken.None);
        }

        Guid defaultTenantId;
        var createdIds = new List<Guid>();

        using (var setupScope = factory.Services.CreateScope())
        {
            var db = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantContext = setupScope.ServiceProvider.GetRequiredService<ITenantContext>();
            defaultTenantId = await db.Tenants.Where(t => t.Slug == "default").Select(t => t.Id).SingleAsync();
            tenantContext.SetTenant(defaultTenantId, "default");

            var now = DateTimeOffset.UtcNow;
            for (var i = 1; i <= 5; i++)
            {
                var payload = JsonSerializer.Serialize(new EmailOutboxPayload(
                    $"ratelimit-test-{i}@example.com",
                    $"Subject {i}",
                    "<p>Body</p>"));
                var msg = OutboxMessage.Create(EmailOutboxPayload.OutboxType, payload, now.AddSeconds(i));
                db.OutboxMessages.Add(msg);
                createdIds.Add(msg.Id);
            }

            await db.SaveChangesAsync();
        }

        try
        {
            var recordingSender = new RecordingEmailSender();
            using var metrics = new VinaExamMetrics();
            var emailOptions = Options.Create(new EmailOptions
            {
                Provider = "Fake",
                EnableOutboundRateLimit = true,
                MaxEmailsPerMinute = 2,
                OutboundBurstLimit = 2,
            });

            using var worker = new OutboxEmailWorker(
                factory.Services.GetRequiredService<IServiceScopeFactory>(),
                recordingSender,
                TimeProvider.System,
                emailOptions,
                metrics,
                NullLogger<OutboxEmailWorker>.Instance);

            await worker.ProcessBatchAsync(CancellationToken.None);

            recordingSender.SentRecipients.Should().HaveCount(2, "token bucket burst limit is 2");
            metrics.TotalOutboundEmailsRateLimited.Should().BeGreaterThanOrEqualTo(1);

            using var verifyScope = factory.Services.CreateScope();
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantContext = verifyScope.ServiceProvider.GetRequiredService<ITenantContext>();
            tenantContext.SetTenant(defaultTenantId, "default");

            var messages = await db.OutboxMessages
                .AsNoTracking()
                .Where(m => createdIds.Contains(m.Id))
                .ToListAsync();

            messages.Count(m => m.ProcessedAt != null).Should().Be(2);
            messages.Where(m => m.ProcessedAt == null).Should().HaveCount(3)
                .And.OnlyContain(m => m.Attempts == 0 && m.LastError == null,
                    "deferred emails must remain queued without being marked failed");
        }
        finally
        {
            using var cleanupScope = factory.Services.CreateScope();
            var db = cleanupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantContext = cleanupScope.ServiceProvider.GetRequiredService<ITenantContext>();
            tenantContext.SetTenant(defaultTenantId, "default");
            var rows = await db.OutboxMessages.Where(m => createdIds.Contains(m.Id)).ToListAsync();
            db.OutboxMessages.RemoveRange(rows);
            await db.SaveChangesAsync();
        }
    }

    private WebApplicationFactory<Program> CreateFactory(
        IReadOnlyDictionary<string, string?> settings,
        bool enablePeerIpSimulation = false) =>
        factory.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            if (enablePeerIpSimulation)
            {
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton<IStartupFilter, PeerIpSimulationStartupFilter>();
                });
            }
        });

    private static HttpRequestMessage CreateLoginRequest(string email, string password, string tenantSlug)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password, tenantSlug }),
        };
        req.Headers.Add("X-Tenant-Slug", tenantSlug);
        return req;
    }

    private static async Task<HttpClient> CreateAuthenticatedClientAsync(
        WebApplicationFactory<Program> webFactory,
        string email,
        string password,
        string tenantSlug)
    {
        var client = webFactory.CreateClient();
        using var req = CreateLoginRequest(email, password, tenantSlug);
        var resp = await client.SendAsync(req);
        resp.StatusCode.Should().Be(HttpStatusCode.OK, await resp.Content.ReadAsStringAsync());
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    private static MultipartFormDataContent CreateTinyMultipartFile(string fileName)
    {
        var content = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(Encoding.UTF8.GetBytes("fake-image-payload"));
        bytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(bytes, "file", fileName);
        return content;
    }

    private static async Task AssertRateLimitedAsync(HttpResponseMessage response, string expectedPolicy)
    {
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Headers.TryGetValues("Retry-After", out var retryValues).Should().BeTrue("429 responses must include Retry-After");
        int.TryParse(retryValues!.First(), out var retrySeconds).Should().BeTrue();
        retrySeconds.Should().BeGreaterThanOrEqualTo(1);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("status").GetInt32().Should().Be(429);
        doc.RootElement.GetProperty("errorCode").GetString().Should().Be("RATE_LIMIT_EXCEEDED");
        doc.RootElement.GetProperty("policy").GetString().Should().Be(expectedPolicy);
        doc.RootElement.GetProperty("retryAfterSeconds").GetInt32().Should().BeGreaterThanOrEqualTo(1);
    }

    private sealed class PeerIpSimulationStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            // Runs BEFORE UseForwardedHeaders() to simulate the TCP peer IP of a direct client or reverse proxy.
            app.Use(async (context, nextMiddleware) =>
            {
                if (context.Request.Headers.TryGetValue(TestPeerIpHeader, out var peerRaw)
                    && IPAddress.TryParse(peerRaw.FirstOrDefault(), out var peerIp))
                {
                    context.Connection.RemoteIpAddress = peerIp;
                }

                await nextMiddleware();
            });
            next(app);
        };
    }

    private sealed class HeldExportPipelineBehavior(
        IHttpContextAccessor httpContextAccessor,
        TaskCompletionSource enteredGate,
        TaskCompletionSource releaseGate) : IPipelineBehavior<GetFinancialSummaryQuery, FinancialSummaryDto>
    {
        public async Task<FinancialSummaryDto> Handle(
            GetFinancialSummaryQuery request,
            RequestHandlerDelegate<FinancialSummaryDto> next,
            CancellationToken cancellationToken)
        {
            if (httpContextAccessor.HttpContext?.Request.Headers.ContainsKey("X-Test-Hold-Export") == true)
            {
                enteredGate.TrySetResult();
                await releaseGate.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            }

            return await next();
        }
    }

    private sealed class LiveMonitorProbeStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapGet("/__test/live-monitor-probe", () => Results.Ok(new { status = "ok" }))
                    .RequireAuthorization()
                    .RequireRateLimiting(RateLimitSettings.LiveMonitorPolicyName);
            });
        };
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<string> SentRecipients { get; } = [];

        public Task SendAsync(
            string toEmail,
            string subject,
            string htmlBody,
            string? fromNameOverride = null,
            CancellationToken cancellationToken = default)
        {
            SentRecipients.Add(toEmail);
            return Task.CompletedTask;
        }
    }
}
