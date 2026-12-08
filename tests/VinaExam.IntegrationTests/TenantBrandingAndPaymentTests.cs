using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end tests for per-tenant White-Label branding, encrypted SePay secrets,
/// per-tenant VietQR generation, and per-tenant SePay webhook reconciliation.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class TenantBrandingAndPaymentTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task TenantAdmin_UpdatesBrandingAndPayment_UsesOwnVietQrAndSePaySecret()
    {
        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@sunshine.edu.vn", "Admin@123", "sunshine");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        // 1. Update White-Label branding.
        var brandRes = await adminClient.PutAsJsonAsync("/api/v1/tenants/settings/branding", new
        {
            name = "Sunshine Academy Pro",
            logoUrl = "https://cdn.sunshine.edu.vn/logo.png",
            accentColor = "#0f766e",
            timezone = "Asia/Ho_Chi_Minh",
            defaultLocale = "vi",
            contactEmail = "billing@sunshine.edu.vn",
            contactPhone = "028-3888-9999",
            fromName = "Sunshine Academy Pro",
        });
        brandRes.StatusCode.Should().Be(HttpStatusCode.OK);

        using var anonClient = factory.CreateClient();
        var publicBrand = await anonClient.GetFromJsonAsync<PublicTenantInfoDto>("/api/v1/tenants/public/sunshine", JsonOptions);
        publicBrand!.Name.Should().Be("Sunshine Academy Pro");
        publicBrand.AccentColor.Should().Be("#0f766e");

        // 2. Configure Sunshine's own VietQR bank account & encrypted SePay API key.
        const string sunshineSecret = "Sunshine-Dedicated-SePay-Key-2026";
        var payRes = await adminClient.PutAsJsonAsync("/api/v1/tenants/settings/payment", new
        {
            vietQrBankCode = "VCB",
            vietQrAccountNumber = "999988887777",
            vietQrAccountName = "SUNSHINE ACADEMY",
            vietQrTemplate = "compact2",
            sePayApiKey = sunshineSecret,
        });
        payRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var settings = (await payRes.Content.ReadFromJsonAsync<TenantSettingsDto>(JsonOptions))!;
        settings.HasSePayApiKey.Should().BeTrue();
        (await payRes.Content.ReadAsStringAsync()).Should().NotContain(sunshineSecret);

        // 3. Invoice detail in Sunshine MUST generate VietQR with VCB / 999988887777.
        var invoices = await adminClient.GetFromJsonAsync<PagedResult<InvoiceSummaryDto>>("/api/v1/invoices?page=1&pageSize=10", JsonOptions);
        var sunInv = invoices!.Items.First(i => i.InvoiceCode == "VEXSUN202601");
        var detail = await adminClient.GetFromJsonAsync<InvoiceDetailDto>($"/api/v1/invoices/{sunInv.Id}", JsonOptions);
        detail!.VietQr.Should().NotBeNull();
        detail.VietQr!.BankCode.Should().Be("VCB");
        detail.VietQr.AccountNumber.Should().Be("999988887777");

        // 4. SePay webhook for /sepay/sunshine rejects default tenant's key (401) and accepts Sunshine's key (200).
        using var wrongKeyReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sepay/sunshine")
        {
            Content = JsonContent.Create(new
            {
                id = "TX-SUN-WRONG",
                gateway = "VCB",
                content = "Thanh toan VEXSUN202601",
                transferType = "in",
                transferAmount = 1000000m,
            }),
        };
        wrongKeyReq.Headers.TryAddWithoutValidation("Authorization", "Apikey Integration-Test-SePay-Key");
        (await anonClient.SendAsync(wrongKeyReq)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var validKeyReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sepay/sunshine")
        {
            Content = JsonContent.Create(new
            {
                id = "TX-SUN-VALID-001",
                gateway = "VCB",
                content = "Thanh toan VEXSUN202601",
                transferType = "in",
                transferAmount = 1000000m,
                referenceCode = "REF-SUN-001",
            }),
        };
        validKeyReq.Headers.TryAddWithoutValidation("Authorization", $"Apikey {sunshineSecret}");
        var validRes = await anonClient.SendAsync(validKeyReq);
        validRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var webhookResult = (await validRes.Content.ReadFromJsonAsync<SePayWebhookResult>(JsonOptions))!;
        webhookResult.Processed.Should().BeTrue();
        webhookResult.InvoiceCode.Should().Be("VEXSUN202601");
    }

    [Fact]
    public async Task DataProtectionKeys_PersistedToPostgreSql_DecryptSecretsAcrossSimulatedRestart()
    {
        const string secret = "SePay-Key-Survives-Container-Restart-2026";

        // 1. Encrypt secret using the running host's ITenantSecretProtector.
        var protector = factory.Services.GetRequiredService<ITenantSecretProtector>();
        var protectedValue = protector.Protect(secret);
        protectedValue.Should().NotBeNullOrWhiteSpace();
        protectedValue.Should().NotContain(secret);

        // 2. Verify the Data Protection key ring is persisted in PostgreSQL DataProtectionKeys table.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var keys = await db.DataProtectionKeys.AsNoTracking().ToListAsync();
            keys.Should().NotBeEmpty("Data Protection keys must be stored in PostgreSQL rather than ephemeral disk");
            keys.Should().OnlyContain(k => !string.IsNullOrWhiteSpace(k.Xml));
        }

        // 3. Simulate a fresh container restart with an independent ServiceProvider pointing to the same DB.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(factory.ConnectionString));
        services.AddDataProtection()
            .SetApplicationName("VinaExam")
            .PersistKeysToDbContext<AppDbContext>();

        await using var restartedProvider = services.BuildServiceProvider();
        var restartedProtector = restartedProvider
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("VinaExam.Tenancy.PaymentSecrets.v1");

        var decrypted = restartedProtector.Unprotect(protectedValue);
        decrypted.Should().Be(secret);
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
