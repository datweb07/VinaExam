using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Features.Ai;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Tenancy;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// Verifies Max-plan entitlement enforcement and quota reporting on <c>/api/v1/ai/*</c> endpoints.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class AiEntitlementAndQuotaTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task FreePlanTenant_IsBlockedFromAiEndpoints_WhileMaxPlanGrantsQuotaAccess()
    {
        Guid sunshineId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenant = await db.Tenants.SingleAsync(t => t.Slug == "sunshine");
            sunshineId = tenant.Id;
            tenant.ApplyPlan(TenantPlanType.Trial, DateTimeOffset.UtcNow.AddDays(7), 50, 536_870_912L);
            await db.SaveChangesAsync();
        }

        try
        {
            using var adminClient = factory.CreateClient();
            var loginRes = await adminClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "admin@sunshine.edu.vn",
                password = "Admin@123",
                tenantSlug = "sunshine",
            });
            loginRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var auth = (await loginRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

            // 1. On Trial/Free plan: quota reports HasAiAccess = false and generate-questions returns 403 Forbidden.
            var freeQuota = await adminClient.GetFromJsonAsync<AiQuotaStatusDto>("/api/v1/ai/quota", JsonOptions);
            freeQuota!.HasAiAccess.Should().BeFalse();
            freeQuota.MonthlyLimit.Should().Be(0);

            var blockedRes = await adminClient.PostAsJsonAsync("/api/v1/ai/generate-questions", new
            {
                subjectName = "English",
                topicName = "Grammar",
                difficulty = "Medium",
                count = 3,
                language = "en",
            });
            blockedRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // 2. Upgrade tenant to Max plan -> quota reports HasAiAccess = true and 500 monthly requests.
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var tenant = await db.Tenants.SingleAsync(t => t.Id == sunshineId);
                tenant.AssignPaidPlan(
                    Plan.MaxPlanId,
                    TenantPlanType.Enterprise,
                    DateTimeOffset.UtcNow.AddDays(30),
                    5000,
                    107_374_182_400L);
                await db.SaveChangesAsync();
            }

            var maxQuota = await adminClient.GetFromJsonAsync<AiQuotaStatusDto>("/api/v1/ai/quota", JsonOptions);
            maxQuota!.HasAiAccess.Should().BeTrue();
            maxQuota.PlanCode.Should().Be("max");
            maxQuota.MonthlyLimit.Should().Be(500);
            maxQuota.RemainingThisMonth.Should().Be(500);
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
