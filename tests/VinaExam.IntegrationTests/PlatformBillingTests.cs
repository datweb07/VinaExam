using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Tenancy;
using VinaExam.Infrastructure.Billing;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end tests for Platform SaaS Subscription Billing (Phase 18c):
/// Locked tenant Admin creates a VietQR Pro checkout -> SePay platform webhook reconciles
/// with constant-time Apikey -&gt; tenant auto-unlocks &amp; upgrades to Pro -&gt; duplicate webhook is idempotent -&gt;
/// Admin can open printable HTML receipt.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class PlatformBillingTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task LockedTenantAdmin_CheckoutAndPlatformSePayWebhook_AutoUnlocksUpgradesAndGeneratesReceipt()
    {
        Guid sunshineId;
        string platformSePayKey;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenant = await db.Tenants.SingleAsync(t => t.Slug == "sunshine");
            sunshineId = tenant.Id;
            tenant.Lock("TrialExpired", DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();

            var billingOpts = scope.ServiceProvider.GetRequiredService<IOptions<BillingOptions>>().Value;
            platformSePayKey = billingOpts.SePayApiKey;
        }

        try
        {
            // 1. Center Admin logs into the narrow zone of the Locked tenant.
            using var adminClient = factory.CreateClient();
            var loginRes = await adminClient.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "admin@sunshine.edu.vn",
                password = "Admin@123",
                tenantSlug = "sunshine",
            });
            loginRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var adminAuth = (await loginRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
            adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

            // 2. Admin creates a Pro Monthly VietQR checkout (allowed in narrow zone).
            var checkoutRes = await adminClient.PostAsJsonAsync("/api/v1/platform-billing/checkout", new
            {
                planCode = "pro",
                billingCycle = "Monthly",
            });
            checkoutRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var invoice = (await checkoutRes.Content.ReadFromJsonAsync<PlatformSubscriptionInvoiceDto>(JsonOptions))!;
            invoice.InvoiceCode.Should().StartWith("SUB");
            invoice.Status.Should().Be(PlatformInvoiceStatus.Pending);
            invoice.AmountVnd.Should().Be(499_000m);
            invoice.QrImageUrl.Should().Contain(invoice.InvoiceCode);

            // 3. Unauthorized platform webhook (wrong Apikey) -> 401.
            using var webhookClient = factory.CreateClient();
            using var badReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sepay/platform")
            {
                Content = JsonContent.Create(new
                {
                    id = "PLAT-BAD-1",
                    gateway = "MBBank",
                    transferType = "in",
                    transferAmount = 499_000m,
                    content = $"Thanh toan {invoice.InvoiceCode}",
                    referenceCode = "FT-PLAT-BAD-1",
                }),
            };
            badReq.Headers.TryAddWithoutValidation("Authorization", "Apikey wrong-key");
            var badRes = await webhookClient.SendAsync(badReq);
            badRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            // 4. Valid platform SePay webhook -> 200 OK, activates Pro & unlocks tenant.
            var txRef = $"FT-PLAT-{Guid.NewGuid():N}"[..20];
            using var goodReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sepay/platform")
            {
                Content = JsonContent.Create(new
                {
                    id = txRef,
                    gateway = "MBBank",
                    transferType = "in",
                    transferAmount = 499_000m,
                    content = $"CHUYEN KHOAN GOI PRO {invoice.InvoiceCode}",
                    referenceCode = txRef,
                }),
            };
            goodReq.Headers.TryAddWithoutValidation("Authorization", $"Apikey {platformSePayKey}");
            var goodRes = await webhookClient.SendAsync(goodReq);
            goodRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var webhookResult = (await goodRes.Content.ReadFromJsonAsync<PlatformSePayWebhookResult>(JsonOptions))!;
            webhookResult.Processed.Should().BeTrue();
            webhookResult.PlanActivated.Should().BeTrue();
            webhookResult.InvoiceCode.Should().Be(invoice.InvoiceCode);

            // 5. Duplicate webhook with same referenceCode -> idempotent (AlreadyProcessed = true).
            using var dupReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sepay/platform")
            {
                Content = JsonContent.Create(new
                {
                    id = txRef,
                    gateway = "MBBank",
                    transferType = "in",
                    transferAmount = 499_000m,
                    content = $"CHUYEN KHOAN GOI PRO {invoice.InvoiceCode}",
                    referenceCode = txRef,
                }),
            };
            dupReq.Headers.TryAddWithoutValidation("Authorization", $"Apikey {platformSePayKey}");
            var dupRes = await webhookClient.SendAsync(dupReq);
            dupRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var dupResult = (await dupRes.Content.ReadFromJsonAsync<PlatformSePayWebhookResult>(JsonOptions))!;
            dupResult.AlreadyProcessed.Should().BeTrue();

            // 6. Verify entitlements: tenant is now Active on Pro plan & operational API (/exams) is unlocked!
            var ent = await adminClient.GetFromJsonAsync<TenantEntitlementSnapshot>("/api/v1/tenants/entitlements", JsonOptions);
            ent!.TenantStatus.Should().Be(TenantStatus.Active);
            ent.PlanCode.Should().Be("pro");

            var examsRes = await adminClient.GetAsync("/api/v1/exams");
            examsRes.StatusCode.Should().Be(HttpStatusCode.OK);

            // 7. Verify printable HTML receipt is accessible to Admin.
            var receiptRes = await adminClient.GetAsync($"/api/v1/platform-billing/invoices/{invoice.Id}/receipt");
            receiptRes.StatusCode.Should().Be(HttpStatusCode.OK);
            var receiptHtml = await receiptRes.Content.ReadAsStringAsync();
            receiptHtml.Should().Contain(invoice.InvoiceCode);
            receiptHtml.Should().Contain("499,000 VND");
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
