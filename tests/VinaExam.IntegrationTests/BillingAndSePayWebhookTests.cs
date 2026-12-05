using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Billing;
using VinaExam.Domain.Billing;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class BillingAndSePayWebhookTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private async Task<HttpClient> LoginAsAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new LoginCommand(email, password));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    [Fact]
    public async Task Invoice_VietQr_SePayWebhookIdempotency_AndRefund_WorkEndToEnd()
    {
        using var admin = await LoginAsAsync("admin@vinaexam.vn", "Admin@123");
        using var student = await LoginAsAsync("student@vinaexam.vn", "Student@123");

        var studentMe = await student.GetFromJsonAsync<AuthUserDto>(new Uri("/api/v1/auth/me", UriKind.Relative), JsonOptions);

        // 1. Admin creates invoice of 2,000,000 VND with 200,000 discount -> NetAmount = 1,800,000
        var createResp = await admin.PostAsJsonAsync(
            new Uri("/api/v1/invoices", UriKind.Relative),
            new CreateInvoiceCommand(
                studentMe!.Id,
                null,
                "Học phí khóa Test SePay",
                2_000_000m,
                200_000m,
                new DateOnly(2027, 1, 31)));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var invoice = (await createResp.Content.ReadFromJsonAsync<InvoiceDetailDto>(JsonOptions))!;

        invoice.NetAmount.Should().Be(1_800_000m);
        invoice.VietQr.Should().NotBeNull();
        invoice.VietQr!.QrImageUrl.Should().Contain(invoice.InvoiceCode);
        invoice.LedgerEntries.Should().HaveCount(2); // Charge + Initial Discount

        // 2. SePay webhook with wrong API key -> 401 Unauthorized
        using var webhookClient = factory.CreateClient();
        webhookClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Apikey wrong-key");
        var badWebhook = await webhookClient.PostAsJsonAsync(
            new Uri("/api/v1/webhooks/sepay", UriKind.Relative),
            new
            {
                Id = "90001",
                Gateway = "MBBank",
                Content = $"CK {invoice.InvoiceCode}",
                TransferType = "in",
                TransferAmount = 800_000m,
                ReferenceCode = "FT20260001",
            });
        badWebhook.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 3. Valid SePay webhook (partial payment 800,000) sent TWICE -> idempotent!
        webhookClient.DefaultRequestHeaders.Remove("Authorization");
        webhookClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Apikey Integration-Test-SePay-Key");

        var payload1 = new
        {
            Id = "90001",
            Gateway = "MBBank",
            Content = $"TRAN THI HOC VIEN {invoice.InvoiceCode} dot 1",
            TransferType = "in",
            TransferAmount = 800_000m,
            ReferenceCode = "FT20260001",
        };

        var firstCall = await (await webhookClient.PostAsJsonAsync(
            new Uri("/api/v1/webhooks/sepay", UriKind.Relative),
            payload1)).Content.ReadFromJsonAsync<SePayWebhookResult>(JsonOptions);
        var duplicateCall = await (await webhookClient.PostAsJsonAsync(
            new Uri("/api/v1/webhooks/sepay", UriKind.Relative),
            payload1)).Content.ReadFromJsonAsync<SePayWebhookResult>(JsonOptions);

        firstCall!.Processed.Should().BeTrue();
        firstCall.AlreadyProcessed.Should().BeFalse();
        duplicateCall!.Processed.Should().BeFalse();
        duplicateCall.AlreadyProcessed.Should().BeTrue();

        // 4. Verify student sees PartiallyPaid (800,000 paid, NOT 1,600,000!)
        var afterPartial = await student.GetFromJsonAsync<InvoiceDetailDto>(
            new Uri($"/api/v1/invoices/{invoice.Id}", UriKind.Relative),
            JsonOptions);
        afterPartial!.Status.Should().Be(InvoiceStatus.PartiallyPaid);
        afterPartial.PaidAmount.Should().Be(800_000m);
        afterPartial.BalanceDue.Should().Be(1_000_000m);

        // 5. Second SePay transfer of 1,000,000 -> Paid
        var secondCall = await (await webhookClient.PostAsJsonAsync(
            new Uri("/api/v1/webhooks/sepay", UriKind.Relative),
            new
            {
                Id = "90002",
                Gateway = "MBBank",
                Content = $"CK {invoice.InvoiceCode} dot 2",
                TransferType = "in",
                TransferAmount = 1_000_000m,
                ReferenceCode = "FT20260002",
            })).Content.ReadFromJsonAsync<SePayWebhookResult>(JsonOptions);
        secondCall!.Processed.Should().BeTrue();

        var afterFull = await admin.GetFromJsonAsync<InvoiceDetailDto>(
            new Uri($"/api/v1/invoices/{invoice.Id}", UriKind.Relative),
            JsonOptions);
        afterFull!.Status.Should().Be(InvoiceStatus.Paid);
        afterFull.BalanceDue.Should().Be(0m);
        afterFull.VietQr.Should().BeNull();

        // 6. Partial refund of 300,000 -> appends Refund ledger entry
        var afterRefund = await (await admin.PostAsJsonAsync(
            new Uri($"/api/v1/invoices/{invoice.Id}/refunds", UriKind.Relative),
            new { Amount = 300_000m, Reason = "Refund overpayment", ReferenceCode = "REF-01" }))
            .Content.ReadFromJsonAsync<InvoiceDetailDto>(JsonOptions);
        afterRefund!.RefundedAmount.Should().Be(300_000m);
        afterRefund.LedgerEntries.Should().HaveCount(5); // Charge, Discount, Pay1, Pay2, Refund
    }
}
