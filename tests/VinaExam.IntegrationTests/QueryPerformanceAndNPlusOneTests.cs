using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.AuditLogs;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Questions;
using VinaExam.Application.Features.Subjects;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Tenancy;
using VinaExam.Infrastructure.BackgroundServices;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end verification for Phase 20 (B3):
/// SQL query-count N+1 guardrails via <see cref="SqlCommandCounterInterceptor"/>,
/// case-insensitive search and exact tag filtering on PostgreSQL,
/// keyset pagination on AuditLogs and Ledger, SortBy whitelists,
/// bulk ExecuteUpdateAsync on notifications, and worker starvation prevention (>100 trial tenants).
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class QueryPerformanceAndNPlusOneTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly string[] SmartPhysicsTags = ["smart", "physics"];
    private static readonly string[] ArtHistoryTags = ["art", "history"];

    [Fact]
    public async Task NPlusOneGuardrail_HotEndpointsStayWithinStrictSqlQueryBudgets()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@vinaexam.vn", "Admin@123", "default");
        using var anonClient = factory.CreateClient();

        // Warm caches first (1st call populates tenant lock, plans, entitlements, subjects, financial summary).
        (await anonClient.GetAsync("/api/v1/plans")).EnsureSuccessStatusCode();
        (await adminClient.GetAsync("/api/v1/tenants/entitlements")).EnsureSuccessStatusCode();
        (await adminClient.GetAsync("/api/v1/subjects")).EnsureSuccessStatusCode();

        // 1. Cached catalog & entitlement lookups execute 0 SQL queries.
        using (var cap = factory.BeginSqlCapture())
        {
            (await anonClient.GetAsync("/api/v1/plans")).EnsureSuccessStatusCode();
            (await adminClient.GetAsync("/api/v1/tenants/entitlements")).EnsureSuccessStatusCode();
            (await adminClient.GetAsync("/api/v1/subjects")).EnsureSuccessStatusCode();
            cap.CommandCount.Should().Be(0, "cached plans/entitlements/subjects must execute 0 SQL queries");
        }

        // 2. Paginated list endpoints must stay strictly bounded (no N+1 per row; >= 1 proves interceptor is active).
        using (var cap = factory.BeginSqlCapture())
        {
            var res = await adminClient.GetAsync("/api/v1/exams?page=1&pageSize=20");
            res.EnsureSuccessStatusCode();
            cap.CommandCount.Should().BeInRange(1, 3, "GET /exams must execute 1-3 SQL queries (no N+1)");
        }

        using (var cap = factory.BeginSqlCapture())
        {
            var res = await adminClient.GetAsync("/api/v1/questions?page=1&pageSize=20");
            res.EnsureSuccessStatusCode();
            cap.CommandCount.Should().BeInRange(1, 3, "GET /questions must execute 1-3 SQL queries (no N+1)");
        }

        // 3. Financial summary uncached uses SQL GroupBy (1-4 SQL), cached uses 0 SQL.
        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            cache.Remove($"t:{Tenant.DefaultTenantId:N}:financial-summary");
        }

        using (var cap = factory.BeginSqlCapture())
        {
            var summary = await adminClient.GetFromJsonAsync<FinancialSummaryDto>("/api/v1/invoices/financial-summary", JsonOptions);
            summary.Should().NotBeNull();
            cap.CommandCount.Should().BeInRange(1, 4, "GET /invoices/financial-summary should use SQL GroupBy aggregations");
        }

        using (var cap = factory.BeginSqlCapture())
        {
            var cachedSummary = await adminClient.GetFromJsonAsync<FinancialSummaryDto>("/api/v1/invoices/financial-summary", JsonOptions);
            cachedSummary.Should().NotBeNull();
            cap.CommandCount.Should().Be(0, "subsequent GET /invoices/financial-summary within TTL must hit cache");
        }

        // 4. Keyset ledger stream uses 1 SQL query (no COUNT(*)).
        using (var cap = factory.BeginSqlCapture())
        {
            var ledger = await adminClient.GetFromJsonAsync<KeysetPageResult<LedgerStreamItemDto>>("/api/v1/invoices/ledger?pageSize=10", JsonOptions);
            ledger.Should().NotBeNull();
            cap.CommandCount.Should().Be(1, "GET /invoices/ledger keyset query should execute exactly 1 SQL query");
        }

        // 5. Bulk ExecuteUpdateAsync for MarkAllNotificationsRead: seed 6 unread notifications, verify 1 bulk UPDATE SQL.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            tenantContext.SetTenant(Tenant.DefaultTenantId, Tenant.DefaultTenantSlug);
            var adminId = await db.Users.Where(u => u.Email == "admin@vinaexam.vn").Select(u => u.Id).SingleAsync();
            var now = DateTimeOffset.UtcNow;
            for (var i = 0; i < 6; i++)
            {
                db.Notifications.Add(Notification.Create(adminId, NotificationType.System, $"Bulk Test #{i}", "Body", now));
            }

            await db.SaveChangesAsync();
        }

        using (var cap = factory.BeginSqlCapture())
        {
            var res = await adminClient.PostAsync("/api/v1/notifications/read-all", null);
            res.StatusCode.Should().Be(HttpStatusCode.NoContent);
            cap.CommandCount.Should().Be(1, "MarkAllNotificationsRead must execute a single bulk SQL UPDATE, not N updates");
            cap.Commands.Should().Contain(sql => sql.Contains("UPDATE", StringComparison.OrdinalIgnoreCase));
        }

        // 6. Exam autosave (PUT /attempts/{id}/answers) must stay <= 4 SQL without Cartesian Questions include.
        using var studentClient = await CreateAuthenticatedClientAsync("student@vinaexam.vn", "Student@123", "sunshine");
        var sunshineExams = await studentClient.GetFromJsonAsync<PagedResult<ExamSummaryDto>>("/api/v1/exams?page=1&pageSize=10", JsonOptions);
        var examId = sunshineExams!.Items[0].Id;

        // Ensure a fresh exam with multiple attempts so we don't collide with other tests.
        using var teacherClient = await CreateAuthenticatedClientAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        var subjects = await teacherClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        var subject = subjects![0];
        var topic = subject.Topics[0];
        var createExamRes = await teacherClient.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId = subject.Id,
            title = $"Autosave Budget Exam {Guid.NewGuid():N}"[..36],
            durationMinutes = 15,
            passScore = 1m,
            shuffleQuestions = false,
            shuffleOptions = false,
            maxAttempts = 5,
            matrixRules = new[] { new { topicId = topic.Id, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 1m } },
        });
        createExamRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdExam = await createExamRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions);
        (await teacherClient.PostAsync($"/api/v1/exams/{createdExam!.Id}/publish", null)).EnsureSuccessStatusCode();

        var startRes = await studentClient.PostAsync($"/api/v1/exams/{createdExam.Id}/attempts/start", null);
        startRes.EnsureSuccessStatusCode();
        var paper = await startRes.Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions);
        _ = examId; // keep seeded exam reference unused cleanly

        using (var cap = factory.BeginSqlCapture())
        {
            var saveRes = await studentClient.PutAsJsonAsync($"/api/v1/attempts/{paper!.AttemptId}/answers", new
            {
                answers = paper.Questions.Select(q => new
                {
                    questionId = q.QuestionId,
                    selectedOptionIds = q.Options.Take(1).Select(o => o.OptionId).ToList(),
                }).ToList(),
            });
            saveRes.EnsureSuccessStatusCode();
            cap.CommandCount.Should().BeInRange(1, 4, "autosave must not execute Cartesian joins or N+1 queries");
        }
    }

    [Fact]
    public async Task CaseInsensitiveSearch_AndExactTagMatch_WorkCorrectlyOnPostgreSql()
    {
        using var teacherClient = await CreateAuthenticatedClientAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        var subjects = await teacherClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        var subject = subjects![0];
        var topic = subject.Topics[0];

        var uniqueToken = $"Qntm{Random.Shared.Next(10000, 99999)}";
        var qSmartRes = await teacherClient.PostAsJsonAsync("/api/v1/questions", new
        {
            subjectId = subject.Id,
            topicId = topic.Id,
            difficulty = Difficulty.Easy,
            type = QuestionType.SingleChoice,
            content = $"MixedCase {uniqueToken} Physics question",
            options = new[]
            {
                new { content = "Alpha", isCorrect = true },
                new { content = "Beta", isCorrect = false },
            },
            tags = SmartPhysicsTags,
        });
        qSmartRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var qSmart = await qSmartRes.Content.ReadFromJsonAsync<QuestionDto>(JsonOptions);

        var qArtRes = await teacherClient.PostAsJsonAsync("/api/v1/questions", new
        {
            subjectId = subject.Id,
            topicId = topic.Id,
            difficulty = Difficulty.Easy,
            type = QuestionType.SingleChoice,
            content = $"Gallery question for {uniqueToken}",
            options = new[]
            {
                new { content = "Canvas", isCorrect = true },
                new { content = "Stone", isCorrect = false },
            },
            tags = ArtHistoryTags,
        });
        qArtRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var qArt = await qArtRes.Content.ReadFromJsonAsync<QuestionDto>(JsonOptions);

        // 1. Uppercase search term must find MixedCase content on PostgreSQL.
        var searchResult = await teacherClient.GetFromJsonAsync<PagedResult<QuestionDto>>(
            $"/api/v1/questions?search={uniqueToken.ToUpperInvariant()}&pageSize=20",
            JsonOptions);
        searchResult!.Items.Select(q => q.Id).Should().Contain([qSmart!.Id, qArt!.Id]);

        // 2. Exact comma-bounded tag filter (?tag=art) must match "art,history" and NEVER falsely match "smart,physics".
        var artResult = await teacherClient.GetFromJsonAsync<PagedResult<QuestionDto>>(
            $"/api/v1/questions?tag=ART&search={uniqueToken}&pageSize=20",
            JsonOptions);
        artResult!.Items.Select(q => q.Id).Should().Contain(qArt.Id);
        artResult.Items.Select(q => q.Id).Should().NotContain(qSmart.Id, "tag 'art' must not substring-match tag 'smart'");
    }

    [Fact]
    public async Task KeysetPagination_AndSortByWhitelist_WorkOnAuditLogsAndLedger()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@vinaexam.vn", "Admin@123", "default");

        // Trigger a few audited actions so AuditLogs has >= 5 entries.
        for (var i = 0; i < 4; i++)
        {
            _ = await CreateAuthenticatedClientAsync("admin@vinaexam.vn", "Admin@123", "default");
        }

        // Page 1 returns NextCursor.
        var page1 = await adminClient.GetFromJsonAsync<PagedResult<AuditLogDto>>("/api/v1/audit-logs?page=1&pageSize=2", JsonOptions);
        page1.Should().NotBeNull();
        page1!.Items.Should().HaveCount(2);
        page1.NextCursor.Should().NotBeNullOrWhiteSpace();

        // Page 2 via keyset cursor executes ONLY 1 SQL query (no COUNT(*), no OFFSET) and returns strictly older disjoint rows.
        PagedResult<AuditLogDto>? page2;
        using (var cap = factory.BeginSqlCapture())
        {
            page2 = await adminClient.GetFromJsonAsync<PagedResult<AuditLogDto>>(
                $"/api/v1/audit-logs?pageSize=2&cursor={Uri.EscapeDataString(page1.NextCursor!)}",
                JsonOptions);
            cap.CommandCount.Should().Be(1, "keyset cursor query must skip COUNT(*) and execute exactly 1 SQL seek");
        }

        page2.Should().NotBeNull();
        page2!.Items.Should().NotBeEmpty();
        page2.Items.Select(x => x.Id).Should().NotIntersectWith(page1.Items.Select(x => x.Id));
        page2.Items[0].OccurredAt.Should().BeOnOrBefore(page1.Items[^1].OccurredAt);

        // SortBy whitelist: valid column succeeds, malicious/unknown SortBy falls back safely with 200 OK.
        var sortedRes = await adminClient.GetAsync("/api/v1/audit-logs?sortBy=Action&sortDesc=false&pageSize=5");
        sortedRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var injectionRes = await adminClient.GetAsync("/api/v1/audit-logs?sortBy=1;DROP%20TABLE%20Users--&pageSize=5");
        injectionRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TenantSignupLifecycleWorker_WithMoreThan100ActiveTrials_DoesNotStarveExpiredTenant()
    {
        var now = DateTimeOffset.UtcNow;
        var batchPrefix = $"starve-{Guid.NewGuid():N}"[..16];
        var createdIds = new List<Guid>();
        Guid expiredTenantId;

        // Seed 105 active trial tenants expiring in 30 days (outside 3-day action window)
        // PLUS 1 expired trial tenant inserted LAST. With the old unordered .Take(100), it was starved!
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            for (var i = 0; i < 105; i++)
            {
                var t = Tenant.Create($"Future Trial {i}", $"{batchPrefix}-f-{i}", $"f{i}@example.com");
                t.ApplyPlan(TenantPlanType.Trial, now.AddDays(30), 50, 536_870_912L);
                db.Tenants.Add(t);
                createdIds.Add(t.Id);
            }

            var expired = Tenant.Create("Expired Trial Last", $"{batchPrefix}-exp", "expired@example.com");
            expired.ApplyPlan(TenantPlanType.Trial, now.AddDays(-1), 50, 536_870_912L);
            db.Tenants.Add(expired);
            expiredTenantId = expired.Id;
            createdIds.Add(expired.Id);

            await db.SaveChangesAsync();
        }

        try
        {
            var worker = factory.Services.GetServices<IHostedService>()
                .OfType<TenantSignupLifecycleWorker>()
                .Single();

            await worker.RunSweepAsync(CancellationToken.None);

            using var verifyScope = factory.Services.CreateScope();
            var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var reloaded = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == expiredTenantId);
            reloaded.Status.Should().Be(TenantStatus.Locked, "expired trial tenant must be processed even when >100 healthy trial tenants exist");
            reloaded.LockReason.Should().Be("TrialExpired");
        }
        finally
        {
            // Clean up synthetic trial tenants so subsequent tests stay tidy.
            using var cleanScope = factory.Services.CreateScope();
            var db = cleanScope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Tenants.Where(t => createdIds.Contains(t.Id)).ExecuteDeleteAsync();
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
