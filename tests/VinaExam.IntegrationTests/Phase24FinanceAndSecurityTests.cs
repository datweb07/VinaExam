using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end integration tests for Phase 24 (A5 Finance &amp; Payroll + B5 2FA TOTP &amp; Active Sessions).
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class Phase24FinanceAndSecurityTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task Coupons_ClassBatchInvoicing_CashPayment_AgingReport_AndTeacherPayroll_WorkEndToEnd()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");
        var users = await adminClient.GetFromJsonAsync<PagedResult<UserDto>>("/api/v1/users?page=1&pageSize=50", JsonOptions);
        var teacherId = users!.Items.First(u => u.Email == "teacher@sunshine.edu.vn").Id;
        var studentId = users.Items.First(u => u.Email == "student@vinaexam.vn").Id;

        var suffix = Random.Shared.Next(1000, 9999);

        // 1. Create course, room, class, enroll student, and schedule 1 regular + 1 makeup session in Oct 2026.
        var course = (await (await adminClient.PostAsJsonAsync("/api/v1/courses", new
        {
            code = $"FIN-{suffix}",
            name = $"Finance Course {suffix}",
            tuitionFee = 4_000_000m,
            totalSessions = 12,
        })).Content.ReadFromJsonAsync<CourseDto>(JsonOptions))!;

        var room = (await (await adminClient.PostAsJsonAsync("/api/v1/classrooms", new
        {
            code = $"RF-{suffix}",
            name = $"Room F {suffix}",
            capacity = 25,
        })).Content.ReadFromJsonAsync<ClassroomDto>(JsonOptions))!;

        var cls = (await (await adminClient.PostAsJsonAsync("/api/v1/classes", new
        {
            courseId = course.Id,
            code = $"CLF-{suffix}",
            name = $"Class F {suffix}",
            teacherId,
            maxStudents = 20,
            startDate = "2026-10-01",
        })).Content.ReadFromJsonAsync<ClassGroupDto>(JsonOptions))!;

        (await adminClient.PostAsJsonAsync($"/api/v1/classes/{cls.Id}/enrollments", new { studentId })).EnsureSuccessStatusCode();

        // Schedule 1 regular + 1 makeup session in Oct 2026.
        (await adminClient.PostAsJsonAsync($"/api/v1/classes/{cls.Id}/sessions", new
        {
            classroomId = room.Id,
            startsAt = new DateTimeOffset(2026, 10, 5, 9, 0, 0, TimeSpan.Zero),
            endsAt = new DateTimeOffset(2026, 10, 5, 11, 0, 0, TimeSpan.Zero),
            topicTitle = "Oct Session 1",
        })).EnsureSuccessStatusCode();

        (await adminClient.PostAsJsonAsync($"/api/v1/classes/{cls.Id}/sessions/makeup", new
        {
            classroomId = room.Id,
            startsAt = new DateTimeOffset(2026, 10, 8, 9, 0, 0, TimeSpan.Zero),
            endsAt = new DateTimeOffset(2026, 10, 8, 11, 0, 0, TimeSpan.Zero),
            topicTitle = "Oct Makeup 1",
        })).EnsureSuccessStatusCode();

        // 2. Batch generate tuition invoices for the class (2nd call is idempotent -> 0 created, 1 skipped).
        var gen1 = (await (await adminClient.PostAsJsonAsync("/api/v1/invoices/generate-for-class", new
        {
            classGroupId = cls.Id,
            dueDate = "2026-10-15",
        })).Content.ReadFromJsonAsync<GenerateClassInvoicesResultDto>(JsonOptions))!;
        gen1.CreatedCount.Should().Be(1);
        var invoiceId = gen1.CreatedInvoiceIds[0];

        var gen2 = (await (await adminClient.PostAsJsonAsync("/api/v1/invoices/generate-for-class", new
        {
            classGroupId = cls.Id,
            dueDate = "2026-10-15",
        })).Content.ReadFromJsonAsync<GenerateClassInvoicesResultDto>(JsonOptions))!;
        gen2.CreatedCount.Should().Be(0);
        gen2.SkippedExistingCount.Should().Be(1);

        // 3. Create 10% coupon (cap 500k) and apply to invoice -> discount = 400,000 VND.
        var couponCode = $"SAVE10-{suffix}";
        (await adminClient.PostAsJsonAsync("/api/v1/invoices/coupons", new
        {
            code = couponCode,
            name = "10% Tuition Scholarship",
            discountType = DiscountType.Percent,
            value = 10m,
            maxDiscountAmount = 500_000m,
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        var applyRes = await adminClient.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/apply-coupon", new { couponCode });
        applyRes.EnsureSuccessStatusCode();

        // 4. Record idempotent counter cash payment -> receipt PT-..., remaining balance = 2,600,000 VND.
        var cashKey = $"cash-{Guid.NewGuid():N}";
        var pay1 = (await (await adminClient.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/cash-payment", new
        {
            amount = 1_000_000m,
            paymentMethod = CashPaymentMethod.Cash,
            note = "Paid at front desk",
            idempotencyKey = cashKey,
        })).Content.ReadFromJsonAsync<CashPaymentReceiptDto>(JsonOptions))!;
        pay1.ReceiptNumber.Should().StartWith("PT-");
        pay1.RemainingBalance.Should().Be(2_600_000m);

        var pay2 = (await (await adminClient.PostAsJsonAsync($"/api/v1/invoices/{invoiceId}/cash-payment", new
        {
            amount = 1_000_000m,
            paymentMethod = CashPaymentMethod.Cash,
            idempotencyKey = cashKey,
        })).Content.ReadFromJsonAsync<CashPaymentReceiptDto>(JsonOptions))!;
        pay2.ReceiptNumber.Should().Be(pay1.ReceiptNumber);
        pay2.RemainingBalance.Should().Be(2_600_000m);

        // 5. Aging Receivables Report returns 4 buckets with positive receivable.
        var aging = await adminClient.GetFromJsonAsync<AgingReceivablesReportDto>("/api/v1/invoices/aging-report", JsonOptions);
        aging!.Buckets.Should().HaveCount(4);
        aging.TotalReceivable.Should().BeGreaterThanOrEqualTo(2_600_000m);

        // 6. Teacher pay rate + Monthly Payroll Summary for Oct 2026: 2 sessions * 300k + 1 makeup * 50k = 650k.
        (await adminClient.PutAsJsonAsync("/api/v1/payroll/rates", new
        {
            teacherId,
            ratePerSession = 300_000m,
            makeupBonusPerSession = 50_000m,
            effectiveFrom = "2026-01-01",
        })).EnsureSuccessStatusCode();

        var payroll = await adminClient.GetFromJsonAsync<MonthlyPayrollSummaryDto>("/api/v1/payroll/summary?year=2026&month=10", JsonOptions);
        var row = payroll!.Teachers.Single(t => t.TeacherId == teacherId);
        row.TotalTaughtSessions.Should().BeGreaterThanOrEqualTo(2);
        row.MakeupSessionsCount.Should().BeGreaterThanOrEqualTo(1);
        row.TotalPayVnd.Should().BeGreaterThanOrEqualTo(650_000m);
    }

    [Fact]
    public async Task TwoFactorTotp_Setup_Enable_LoginChallenge_RecoveryCode_Disable_AndSessions_WorkEndToEnd()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");

        // Create a dedicated test user so enabling 2FA never affects other tests using seeded accounts.
        var email = $"totp-{Guid.NewGuid():N}@sunshine.edu.vn";
        var createRes = await adminClient.PostAsJsonAsync("/api/v1/users", new
        {
            email,
            fullName = "TOTP Test User",
            password = "User@1234",
            role = UserRole.Teacher,
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);

        using var userClient = await CreateAuthenticatedClientAsync(email, "User@1234", "sunshine");

        // 1. Active sessions lists at least 1 session.
        var sessions = await userClient.GetFromJsonAsync<List<ActiveSessionDto>>("/api/v1/auth/sessions", JsonOptions);
        sessions!.Should().NotBeEmpty();

        // 2. Setup 2FA -> Enable with live RFC 6238 code -> Receive 8 recovery codes.
        var setup = (await (await userClient.PostAsync("/api/v1/auth/2fa/setup", null))
            .Content.ReadFromJsonAsync<SetupTwoFactorResponse>(JsonOptions))!;
        setup.OtpAuthUri.Should().StartWith("otpauth://totp/");

        var validCode = TotpAuthenticator.ComputeCode(setup.SecretBase32, DateTimeOffset.UtcNow);
        var enable = (await (await userClient.PostAsJsonAsync("/api/v1/auth/2fa/enable", new { code = validCode }))
            .Content.ReadFromJsonAsync<EnableTwoFactorResponse>(JsonOptions))!;
        enable.TwoFactorEnabled.Should().BeTrue();
        enable.RecoveryCodes.Should().HaveCount(8);

        // 3. Login WITHOUT 2FA code -> 401 TWO_FACTOR_REQUIRED.
        using var anon = factory.CreateClient();
        var missingCodeRes = await anon.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "User@1234",
            tenantSlug = "sunshine",
        });
        missingCodeRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await missingCodeRes.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.TwoFactorRequired);

        // 4. Login WITH one-time recovery code -> 200 OK; reusing the SAME recovery code -> 401!
        var recoveryCode = enable.RecoveryCodes[0];
        var recoveryLoginRes = await anon.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "User@1234",
            tenantSlug = "sunshine",
            twoFactorCode = recoveryCode,
        });
        recoveryLoginRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var reuseRecoveryRes = await anon.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "User@1234",
            tenantSlug = "sunshine",
            twoFactorCode = recoveryCode,
        });
        reuseRecoveryRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 5. Disable 2FA with valid TOTP code + revoke all active sessions.
        var freshCode = TotpAuthenticator.ComputeCode(setup.SecretBase32, DateTimeOffset.UtcNow);
        (await userClient.PostAsJsonAsync("/api/v1/auth/2fa/disable", new
        {
            password = "User@1234",
            code = freshCode,
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await userClient.PostAsync("/api/v1/auth/sessions/revoke-all", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var remainingSessions = await userClient.GetFromJsonAsync<List<ActiveSessionDto>>("/api/v1/auth/sessions", JsonOptions);
        remainingSessions!.Should().BeEmpty();
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password, string tenantSlug)
    {
        var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password, tenantSlug }),
        };
        req.Headers.Add("X-Tenant-Slug", tenantSlug);

        var res = await client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.OK, await res.Content.ReadAsStringAsync());
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }
}
