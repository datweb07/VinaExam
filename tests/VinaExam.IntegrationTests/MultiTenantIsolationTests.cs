using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Questions;
using VinaExam.Application.Features.Subjects;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// Mandatory end-to-end multi-tenant isolation tests against real PostgreSQL (Testcontainers).
/// Proves that Tenant A (<c>default</c>) and Tenant B (<c>sunshine</c>) cannot read, guess by ID,
/// filter, mutate, aggregate, export, or reconcile webhooks across tenant boundaries, while
/// allowing independent accounts with the same email across tenants.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class MultiTenantIsolationTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task SameEmailAcrossTenants_LogsIntoDistinctIsolatedAccounts()
    {
        using var client = factory.CreateClient();

        // Both 'default' and 'sunshine' have a seeded student with email student@vinaexam.vn.
        var defaultLogin = await LoginAsync(client, "student@vinaexam.vn", "Student@123", "default");
        var sunshineLogin = await LoginAsync(client, "student@vinaexam.vn", "Student@123", "sunshine");

        defaultLogin.User.Id.Should().NotBe(sunshineLogin.User.Id);
        defaultLogin.User.TenantId.Should().NotBeNull();
        sunshineLogin.User.TenantId.Should().NotBeNull();
        defaultLogin.User.TenantId!.Value.Should().NotBe(sunshineLogin.User.TenantId!.Value);
        defaultLogin.User.TenantSlug.Should().Be("default");
        sunshineLogin.User.TenantSlug.Should().Be("sunshine");
    }

    [Fact]
    public async Task CrossTenant_HeaderSpoofing_IsRejectedWith403()
    {
        using var client = factory.CreateClient();
        var defaultAdmin = await LoginAsync(client, "admin@vinaexam.vn", "Admin@123", "default");

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/subjects");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", defaultAdmin.AccessToken);
        req.Headers.Add("X-Tenant-Slug", "sunshine");

        var res = await client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CrossTenant_ListsDirectIdsExportsAndWebhooks_AreCompletelyIsolated()
    {
        using var defaultClient = factory.CreateClient();
        using var sunshineClient = factory.CreateClient();

        var defaultAdmin = await LoginAsync(defaultClient, "admin@vinaexam.vn", "Admin@123", "default");
        var sunshineAdmin = await LoginAsync(sunshineClient, "admin@sunshine.edu.vn", "Admin@123", "sunshine");

        defaultClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", defaultAdmin.AccessToken);
        sunshineClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sunshineAdmin.AccessToken);

        // 1. Subjects & Questions isolation
        var defaultSubjects = await defaultClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        var sunshineSubjects = await sunshineClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        defaultSubjects.Should().Contain(s => s.Code == "IELTS-01");
        defaultSubjects.Should().NotContain(s => s.Code == "TOEIC-01");
        sunshineSubjects.Should().Contain(s => s.Code == "TOEIC-01");
        sunshineSubjects.Should().NotContain(s => s.Code == "IELTS-01");

        var sunshineQuestions = await sunshineClient.GetFromJsonAsync<PagedResult<QuestionDto>>("/api/v1/questions?page=1&pageSize=20", JsonOptions);
        sunshineQuestions!.Items.Should().NotBeEmpty();
        var sunshineQuestionId = sunshineQuestions.Items[0].Id;
        var crossQuestionRes = await defaultClient.GetAsync($"/api/v1/questions/{sunshineQuestionId}");
        crossQuestionRes.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 2. Exams, Statistics, Item Analysis & CSV Export isolation
        var sunshineExams = await sunshineClient.GetFromJsonAsync<PagedResult<ExamSummaryDto>>("/api/v1/exams?page=1&pageSize=20", JsonOptions);
        sunshineExams!.Items.Should().NotBeEmpty();
        var sunshineExamId = sunshineExams.Items[0].Id;

        (await defaultClient.GetAsync($"/api/v1/exams/{sunshineExamId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await defaultClient.GetAsync($"/api/v1/exams/{sunshineExamId}/statistics")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await defaultClient.GetAsync($"/api/v1/exams/{sunshineExamId}/item-analysis")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await defaultClient.GetAsync($"/api/v1/exams/{sunshineExamId}/report.csv")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 3. Users isolation
        var sunshineUsers = await sunshineClient.GetFromJsonAsync<PagedResult<UserDto>>("/api/v1/users?page=1&pageSize=20", JsonOptions);
        var sunshineAdminUserId = sunshineUsers!.Items.First(u => u.Email == "admin@sunshine.edu.vn").Id;
        (await defaultClient.GetAsync($"/api/v1/users/{sunshineAdminUserId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 4. LMS (Courses, Classes, Gradebook, Export CSV/iCal) isolation
        var sunshineClasses = await sunshineClient.GetFromJsonAsync<List<ClassGroupDto>>("/api/v1/classes", JsonOptions);
        sunshineClasses.Should().Contain(c => c.Code == "SUN-K01");
        var sunshineClassId = sunshineClasses!.First(c => c.Code == "SUN-K01").Id;

        var defaultClasses = await defaultClient.GetFromJsonAsync<List<ClassGroupDto>>("/api/v1/classes", JsonOptions);
        defaultClasses.Should().NotContain(c => c.Code == "SUN-K01");
        (await defaultClient.GetAsync($"/api/v1/classes/{sunshineClassId}/gradebook")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await defaultClient.GetAsync($"/api/v1/classes/{sunshineClassId}/gradebook.csv")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 5. Billing & Invoices isolation + SePay Webhook cross-tenant protection
        var sunshineInvoices = await sunshineClient.GetFromJsonAsync<PagedResult<InvoiceSummaryDto>>("/api/v1/invoices?page=1&pageSize=20", JsonOptions);
        sunshineInvoices!.Items.Should().Contain(i => i.InvoiceCode == "VEXSUN202601");
        var sunshineInvoiceId = sunshineInvoices.Items.First(i => i.InvoiceCode == "VEXSUN202601").Id;
        (await defaultClient.GetAsync($"/api/v1/invoices/{sunshineInvoiceId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Default tenant's SePay webhook key MUST NOT reconcile Sunshine's VEXSUN202601 invoice!
        using var webhookReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sepay/default")
        {
            Content = JsonContent.Create(new
            {
                id = "TX-CROSS-TENANT-001",
                gateway = "MB",
                content = "Thanh toan VEXSUN202601",
                transferType = "in",
                transferAmount = 5000000m,
                referenceCode = "REF-CROSS-001",
            }),
        };
        webhookReq.Headers.TryAddWithoutValidation("Authorization", "Apikey Integration-Test-SePay-Key");
        using var anonClient = factory.CreateClient();
        var webhookRes = await anonClient.SendAsync(webhookReq);
        webhookRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var webhookBody = await webhookRes.Content.ReadFromJsonAsync<SePayWebhookResult>(JsonOptions);
        webhookBody!.Processed.Should().BeFalse();

        // 6. Audit logs & Deleted records isolation
        var defaultAudit = await defaultClient.GetAsync("/api/v1/audit-logs?page=1&pageSize=50");
        defaultAudit.StatusCode.Should().Be(HttpStatusCode.OK);
        var auditText = await defaultAudit.Content.ReadAsStringAsync();
        auditText.Should().NotContain("admin@sunshine.edu.vn");
    }

    [Fact]
    public async Task TenantSaveChangesInterceptor_BlocksReassigningOptionalTenantEntity_ToAnotherTenantOrNull()
    {
        Guid defaultTenantId;
        Guid sunshineTenantId;
        Guid outboxId;

        using (var setupScope = factory.Services.CreateScope())
        {
            var db = setupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantContext = setupScope.ServiceProvider.GetRequiredService<ITenantContext>();

            defaultTenantId = await db.Tenants.Where(t => t.Slug == "default").Select(t => t.Id).SingleAsync();
            sunshineTenantId = await db.Tenants.Where(t => t.Slug == "sunshine").Select(t => t.Id).SingleAsync();

            tenantContext.SetTenant(defaultTenantId, "default");
            var msg = OutboxMessage.Create("TestIsolation", "{}", DateTimeOffset.UtcNow);
            db.OutboxMessages.Add(msg);
            await db.SaveChangesAsync();
            outboxId = msg.Id;
        }

        try
        {
            // 1. Mutating an IOptionalTenantEntity's TenantId from Tenant A -> Tenant B must be blocked.
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
                tenantContext.SetTenant(defaultTenantId, "default");

                var entity = await db.OutboxMessages.SingleAsync(o => o.Id == outboxId);
                db.Entry(entity).Property(nameof(IOptionalTenantEntity.TenantId)).CurrentValue = sunshineTenantId;

                var act = () => db.SaveChangesAsync();
                await act.Should().ThrowAsync<ForbiddenException>();
            }

            // 2. Mutating an IOptionalTenantEntity's TenantId from Tenant A -> null (platform-global) must be blocked.
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
                tenantContext.SetTenant(defaultTenantId, "default");

                var entity = await db.OutboxMessages.SingleAsync(o => o.Id == outboxId);
                db.Entry(entity).Property(nameof(IOptionalTenantEntity.TenantId)).CurrentValue = null;

                var act = () => db.SaveChangesAsync();
                await act.Should().ThrowAsync<ForbiddenException>();
            }

            // 3. Mutating Tenant A's IOptionalTenantEntity while scoped to Tenant B must be blocked.
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();

                OutboxMessage entity;
                using (tenantContext.BeginBypassScope("Load cross-tenant entity to test write barrier"))
                {
                    entity = await db.OutboxMessages.SingleAsync(o => o.Id == outboxId);
                }

                tenantContext.SetTenant(sunshineTenantId, "sunshine");
                entity.MarkProcessed(DateTimeOffset.UtcNow);

                var act = () => db.SaveChangesAsync();
                await act.Should().ThrowAsync<ForbiddenException>();
            }

            // 4. Legitimate same-tenant mutation succeeds and DB TenantId remained untouched.
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
                tenantContext.SetTenant(defaultTenantId, "default");

                var entity = await db.OutboxMessages.SingleAsync(o => o.Id == outboxId);
                entity.TenantId.Should().Be(defaultTenantId);
                entity.MarkProcessed(DateTimeOffset.UtcNow);
                await db.SaveChangesAsync();
            }
        }
        finally
        {
            using var cleanupScope = factory.Services.CreateScope();
            var db = cleanupScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantContext = cleanupScope.ServiceProvider.GetRequiredService<ITenantContext>();
            tenantContext.SetTenant(defaultTenantId, "default");
            var entity = await db.OutboxMessages.SingleOrDefaultAsync(o => o.Id == outboxId);
            if (entity is not null)
            {
                db.OutboxMessages.Remove(entity);
                await db.SaveChangesAsync();
            }
        }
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
