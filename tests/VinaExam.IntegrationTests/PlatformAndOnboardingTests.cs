using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Onboarding;
using VinaExam.Application.Features.Platform;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end tests for SuperAdmin tenant lifecycle (create, invite admin, suspend revoking refresh tokens,
/// reactivate, limits) and tenant onboarding (invitations, class join codes, parent link codes).
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class PlatformAndOnboardingTests(ApiFactory factory)
{
    private static readonly string[] SampleCrmTags = ["vip", "flagship"];
    private static readonly string[] InvalidFeatureKeys = ["unknown.invalid.key"];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task SuperAdmin_CreatesTenant_InvitesAdmin_SuspendsRevokingSessions_AndReactivates()
    {
        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superAuth.User.Role.Should().Be(UserRole.SuperAdmin);
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        var slug = $"horizon-{Guid.NewGuid().ToString("N")[..6]}";
        var createRes = await superClient.PostAsJsonAsync("/api/v1/platform/tenants", new
        {
            name = "Horizon Academy",
            slug,
            contactEmail = "hi@horizon.edu.vn",
            maxUsers = 10,
            maxStorageBytes = 104_857_600L,
            initialAdminEmail = "founder@horizon.edu.vn",
            initialAdminName = "Founder Horizon",
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created, await createRes.Content.ReadAsStringAsync());
        var created = (await createRes.Content.ReadFromJsonAsync<CreateTenantResultDto>(JsonOptions))!;
        created.InitialAdminInviteLink.Should().Contain("token=");

        var rawToken = created.InitialAdminInviteLink!.Split("token=")[1];

        // Accept invitation -> auto activates & signs in as Admin of the new tenant.
        using var anonClient = factory.CreateClient();
        var acceptRes = await anonClient.PostAsJsonAsync("/api/v1/onboarding/invitations/accept", new
        {
            token = rawToken,
            fullName = "Founder Horizon",
            password = "Password@123",
        });
        acceptRes.StatusCode.Should().Be(HttpStatusCode.OK, await acceptRes.Content.ReadAsStringAsync());
        var adminAuth = (await acceptRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        adminAuth.User.Role.Should().Be(UserRole.Admin);
        adminAuth.User.TenantSlug.Should().Be(slug);

        // Suspend tenant -> refresh token must be revoked and login must fail.
        var suspendRes = await superClient.PostAsJsonAsync($"/api/v1/platform/tenants/{created.Tenant.Id}/suspend", new { reason = "Billing overdue" });
        suspendRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var refreshRes = await anonClient.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = adminAuth.RefreshToken });
        refreshRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var blockedLogin = await anonClient.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "founder@horizon.edu.vn",
            password = "Password@123",
            tenantSlug = slug,
        });
        blockedLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Reactivate tenant -> login works again.
        var activateRes = await superClient.PostAsync($"/api/v1/platform/tenants/{created.Tenant.Id}/activate", null);
        activateRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var restoredLogin = await LoginAsync(anonClient, "founder@horizon.edu.vn", "Password@123", slug);
        restoredLogin.User.TenantSlug.Should().Be(slug);
    }

    [Fact]
    public async Task Onboarding_ClassJoinCode_And_ParentLinkCode_WorkWithinTenant()
    {
        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@vinaexam.vn", "Admin@123", "default");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        // Create a class join code for IELTS-K01.
        var classes = await adminClient.GetFromJsonAsync<List<ClassGroupDto>>("/api/v1/classes", JsonOptions);
        var classGroup = classes!.First(c => c.Code == "IELTS-K01");

        var joinCodeRes = await adminClient.PostAsJsonAsync($"/api/v1/onboarding/classes/{classGroup.Id}/join-codes", new
        {
            expiresInDays = 7,
            maxUses = 5,
        });
        joinCodeRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var joinCode = (await joinCodeRes.Content.ReadFromJsonAsync<ClassJoinCodeDto>(JsonOptions))!;

        // Invite a new student & accept -> redeem class join code.
        var invRes = await adminClient.PostAsJsonAsync("/api/v1/onboarding/invitations", new
        {
            email = $"newstudent-{Guid.NewGuid().ToString("N")[..6]}@vinaexam.vn",
            fullName = "New Invited Student",
            role = "Student",
        });
        invRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var inv = (await invRes.Content.ReadFromJsonAsync<TenantInvitationDto>(JsonOptions))!;
        var rawToken = inv.InviteLink!.Split("token=")[1];

        using var studentClient = factory.CreateClient();
        var acceptRes = await studentClient.PostAsJsonAsync("/api/v1/onboarding/invitations/accept", new
        {
            token = rawToken,
            password = "Password@123",
        });
        acceptRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var studentAuth = (await acceptRes.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        studentClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentAuth.AccessToken);

        var redeemClassRes = await studentClient.PostAsJsonAsync("/api/v1/onboarding/join-class", new { code = joinCode.Code });
        redeemClassRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var joined = (await redeemClassRes.Content.ReadFromJsonAsync<JoinClassResultDto>(JsonOptions))!;
        joined.ClassGroupId.Should().Be(classGroup.Id);

        // Generate a parent link code for this student & redeem as parent@vinaexam.vn.
        var parentCodeRes = await adminClient.PostAsync($"/api/v1/onboarding/students/{studentAuth.User.Id}/parent-link-code", null);
        parentCodeRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var parentCode = (await parentCodeRes.Content.ReadFromJsonAsync<ParentLinkCodeDto>(JsonOptions))!;

        using var parentClient = factory.CreateClient();
        var parentAuth = await LoginAsync(parentClient, "parent@vinaexam.vn", "Parent@123", "default");
        parentClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", parentAuth.AccessToken);

        var linkRes = await parentClient.PostAsJsonAsync("/api/v1/onboarding/parent-link", new { code = parentCode.Code });
        linkRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var linked = (await linkRes.Content.ReadFromJsonAsync<ParentLinkResultDto>(JsonOptions))!;
        linked.StudentId.Should().Be(studentAuth.User.Id);
    }

    [Fact]
    public async Task PlatformNavBadges_EnforcesSuperAdminOnly_AndReturnsCountsForSuperAdmin()
    {
        using var anonClient = factory.CreateClient();
        var anonRes = await anonClient.GetAsync("/api/v1/platform/nav-badges");
        anonRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var nonSuperAccounts = new[]
        {
            ("admin@vinaexam.vn", "Admin@123"),
            ("teacher@vinaexam.vn", "Teacher@123"),
            ("student@vinaexam.vn", "Student@123"),
            ("parent@vinaexam.vn", "Parent@123"),
        };

        foreach (var (email, password) in nonSuperAccounts)
        {
            using var client = factory.CreateClient();
            var auth = await LoginAsync(client, email, password, "default");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

            var forbiddenRes = await client.GetAsync("/api/v1/platform/nav-badges");
            forbiddenRes.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"role {auth.User.Role} must not access platform nav-badges");
        }

        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        var okRes = await superClient.GetAsync("/api/v1/platform/nav-badges");
        okRes.StatusCode.Should().Be(HttpStatusCode.OK, await okRes.Content.ReadAsStringAsync());

        var badges = (await okRes.Content.ReadFromJsonAsync<PlatformNavBadgesDto>(JsonOptions))!;
        badges.PendingSignupsCount.Should().BeGreaterThanOrEqualTo(0);
        badges.PendingInvoicesCount.Should().BeGreaterThanOrEqualTo(0);
        badges.PurgeQueueCount.Should().BeGreaterThanOrEqualTo(0);
        badges.SystemAlertsCount.Should().BeGreaterThanOrEqualTo(0);
        badges.FailedEmailsCount.Should().BeGreaterThanOrEqualTo(0);
        badges.StaleWorkersCount.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task PlatformPhase1_ExportsFiltersLimitsPurgeHoldAndReasonAudits_WorkAndEnforceSuperAdminOnly()
    {
        // Admin trung tam must receive 403 on all platform CSV export endpoints.
        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@vinaexam.vn", "Admin@123", "default");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        (await adminClient.GetAsync("/api/v1/platform/tenants/export.csv")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform/audit-logs/export.csv")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        // Create a dedicated test tenant to exercise limits, direct plan, prevent-purge, extend-trial, and suspend notifyAdmins.
        var slug = $"phase1-{Guid.NewGuid().ToString("N")[..6]}";
        var createRes = await superClient.PostAsJsonAsync("/api/v1/platform/tenants", new
        {
            name = "Phase 1 Ops Center",
            slug,
            contactEmail = "ops@phase1.edu.vn",
            maxUsers = 100,
            maxStorageBytes = 536_870_912L,
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created, await createRes.Content.ReadAsStringAsync());
        var created = (await createRes.Content.ReadFromJsonAsync<CreateTenantResultDto>(JsonOptions))!;

        // Update limits with reason
        var limitsRes = await superClient.PutAsJsonAsync($"/api/v1/platform/tenants/{created.Tenant.Id}/limits", new
        {
            maxUsers = 250,
            maxStorageBytes = 2_147_483_648L,
            reason = "Contract expansion",
        });
        limitsRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Toggle prevent-purge with reason + reviewDate
        var purgeRes = await superClient.PostAsJsonAsync($"/api/v1/platform/tenants/{created.Tenant.Id}/prevent-purge", new
        {
            preventAutoPurge = true,
            reason = "Enterprise legal retention review",
            reviewDate = DateTimeOffset.UtcNow.AddDays(30),
        });
        purgeRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Extend trial with invalid days (95) -> 400; valid days (14) -> 204
        var badTrialRes = await superClient.PostAsJsonAsync($"/api/v1/platform/tenants/{created.Tenant.Id}/extend-trial", new
        {
            extraDays = 95,
            reason = "Too long",
        });
        badTrialRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var okTrialRes = await superClient.PostAsJsonAsync($"/api/v1/platform/tenants/{created.Tenant.Id}/extend-trial", new
        {
            extraDays = 14,
            reason = "Onboarding support",
        });
        okTrialRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Filter tenants by search & verify PreventAutoPurge is exposed
        var filtered = await superClient.GetFromJsonAsync<List<PlatformTenantSummaryDto>>(
            $"/api/v1/platform/tenants?search={slug}",
            JsonOptions);
        filtered.Should().ContainSingle(t => t.Id == created.Tenant.Id && t.PreventAutoPurge && t.MaxUsers == 250);

        // Export CSV endpoints return text/csv with header
        var tenantsCsvRes = await superClient.GetAsync($"/api/v1/platform/tenants/export.csv?search={slug}");
        tenantsCsvRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var tenantsCsv = await tenantsCsvRes.Content.ReadAsStringAsync();
        tenantsCsv.Should().Contain("Id,Name,Slug,Status");
        tenantsCsv.Should().Contain(slug);

        var auditCsvRes = await superClient.GetAsync("/api/v1/platform/audit-logs/export.csv?action=TenantPurgeHoldUpdated");
        auditCsvRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var auditCsv = await auditCsvRes.Content.ReadAsStringAsync();
        auditCsv.Should().Contain("OccurredAtUtc,ActorEmail,Action");
        auditCsv.Should().Contain("TenantPurgeHoldUpdated");
    }

    [Fact]
    public async Task PlatformPhase2_DashboardTenant360BulkOpsAndEmailLookup_EnforcePrivacyAndSuperAdminOnly()
    {
        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@vinaexam.vn", "Admin@123", "default");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        (await adminClient.GetAsync("/api/v1/platform/dashboard?rangeDays=30")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync($"/api/v1/platform/tenants/{VinaExam.Domain.Tenancy.Tenant.DefaultTenantId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform/users/lookup?email=student@vinaexam.vn")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        // 1. Dashboard returns real aggregate metrics.
        var dashRes = await superClient.GetAsync("/api/v1/platform/dashboard?rangeDays=30");
        dashRes.StatusCode.Should().Be(HttpStatusCode.OK, await dashRes.Content.ReadAsStringAsync());
        var dashboard = (await dashRes.Content.ReadFromJsonAsync<PlatformDashboardDto>(JsonOptions))!;
        dashboard.RangeDays.Should().Be(30);
        dashboard.Customers.TotalTenants.Should().BeGreaterThanOrEqualTo(2);
        dashboard.MonthlyTrends.Should().HaveCount(6);

        // 2. Tenant 360 profile returns metadata + health score (no exam/question content).
        var profileRes = await superClient.GetAsync($"/api/v1/platform/tenants/{VinaExam.Domain.Tenancy.Tenant.DefaultTenantId}");
        profileRes.StatusCode.Should().Be(HttpStatusCode.OK, await profileRes.Content.ReadAsStringAsync());
        var profileJson = await profileRes.Content.ReadAsStringAsync();
        profileJson.Should().NotContain("passwordHash", because: "tenant profile must never leak sensitive fields");
        var profile = JsonSerializer.Deserialize<PlatformTenantProfileDto>(profileJson, JsonOptions)!;
        profile.Overview.Slug.Should().Be("default");
        profile.Health.Factors.Should().HaveCount(4);
        profile.Usage.MonthlyActivity.Should().HaveCount(6);

        // 3. CRM tags + internal notes.
        var crmRes = await superClient.PutAsJsonAsync($"/api/v1/platform/tenants/{VinaExam.Domain.Tenancy.Tenant.DefaultTenantId}/crm", new
        {
            tags = SampleCrmTags,
            customerSuccessOwner = "cs-lead@vinaexam.vn",
        });
        crmRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var noteRes = await superClient.PostAsJsonAsync($"/api/v1/platform/tenants/{VinaExam.Domain.Tenancy.Tenant.DefaultTenantId}/notes", new
        {
            content = "Quarterly business review scheduled.",
        });
        noteRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdNote = (await noteRes.Content.ReadFromJsonAsync<TenantInternalNoteDto>(JsonOptions))!;

        var delNoteRes = await superClient.DeleteAsync($"/api/v1/platform/tenants/{VinaExam.Domain.Tenancy.Tenant.DefaultTenantId}/notes/{createdNote.Id}");
        delNoteRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 4. Cross-tenant user email lookup returns ONLY tenant + role (student@vinaexam.vn exists in both default & sunshine).
        var lookupRes = await superClient.GetAsync("/api/v1/platform/users/lookup?email=student@vinaexam.vn");
        lookupRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var lookupBody = await lookupRes.Content.ReadAsStringAsync();
        lookupBody.Should().NotContain("fullName", because: "email lookup must not expose user profile PII");
        var matches = JsonSerializer.Deserialize<List<PlatformUserLookupMatchDto>>(lookupBody, JsonOptions)!;
        matches.Should().HaveCountGreaterThanOrEqualTo(2);
        matches.Select(m => m.TenantSlug).Should().Contain(["default", "sunshine"]);
        matches.Should().OnlyContain(m => m.Role == UserRole.Student);
    }

    [Fact]
    public async Task PlatformPhase3_PlansOverridesCouponsWebhooksAndRevenue_WorkAndEnforceSuperAdminOnly()
    {
        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@vinaexam.vn", "Admin@123", "default");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        (await adminClient.GetAsync("/api/v1/platform/plans")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform-billing/admin/coupons")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform-billing/admin/webhooks")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform-billing/admin/revenue-report/export.csv")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        // 1. Feature catalog & plans list
        var catalogRes = await superClient.GetAsync("/api/v1/platform/plans/feature-catalog");
        catalogRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var catalogText = await catalogRes.Content.ReadAsStringAsync();
        catalogText.Should().Contain("exam.core").And.Contain("ai.question_gen");

        // 2. Reject unknown feature key on plan creation
        var badPlanRes = await superClient.PostAsJsonAsync("/api/v1/platform/plans", new
        {
            code = $"bad-{Guid.NewGuid().ToString("N")[..4]}",
            name = "Invalid Plan",
            planType = "Standard",
            monthlyPriceVnd = 100000,
            yearlyPriceVnd = 1000000,
            monthlyPriceUsd = 5,
            yearlyPriceUsd = 50,
            trialDays = 7,
            maxUsers = 100,
            maxStorageBytes = 1073741824L,
            aiMonthlyRequests = 0,
            features = InvalidFeatureKeys,
            isPopular = false,
            displayOrder = 99,
        });
        badPlanRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3. Create & revoke tenant entitlement override
        var ovRes = await superClient.PostAsJsonAsync(
            $"/api/v1/platform/tenants/{VinaExam.Domain.Tenancy.Tenant.DefaultTenantId}/overrides",
            new
            {
                overrideType = "FeatureEnable",
                featureKey = "ai.question_gen",
                reason = "Phase 3 pilot verification",
                expiresAt = DateTimeOffset.UtcNow.AddDays(7),
            });
        ovRes.StatusCode.Should().Be(HttpStatusCode.Created, await ovRes.Content.ReadAsStringAsync());
        var createdOv = (await ovRes.Content.ReadFromJsonAsync<TenantEntitlementOverrideDto>(JsonOptions))!;

        var delOvRes = await superClient.DeleteAsync(
            $"/api/v1/platform/tenants/{VinaExam.Domain.Tenancy.Tenant.DefaultTenantId}/overrides/{createdOv.Id}?reason=Cleanup");
        delOvRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 4. Create promo coupon & toggle active
        var couponCode = $"PROMO{Guid.NewGuid().ToString("N")[..5].ToUpperInvariant()}";
        var couponRes = await superClient.PostAsJsonAsync("/api/v1/platform-billing/admin/coupons", new
        {
            code = couponCode,
            name = "Launch Promo",
            discountType = "Percent",
            discountValue = 15,
            maxRedemptionsPerTenant = 1,
        });
        couponRes.StatusCode.Should().Be(HttpStatusCode.Created, await couponRes.Content.ReadAsStringAsync());

        // 5. Dunning queue & Revenue report CSV
        (await superClient.GetAsync("/api/v1/platform-billing/admin/dunning")).StatusCode.Should().Be(HttpStatusCode.OK);
        var revCsvRes = await superClient.GetAsync("/api/v1/platform-billing/admin/revenue-report/export.csv");
        revCsvRes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await revCsvRes.Content.ReadAsStringAsync()).Should().Contain("Month,PlanCode,PlanName,BillingCycle");
    }

    [Fact]
    public async Task PlatformPhase4_SystemHealthAiAnnouncementsMaintenanceAndSettings_WorkAndEnforceSuperAdminOnly()
    {
        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@vinaexam.vn", "Admin@123", "default");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        (await adminClient.GetAsync("/api/v1/platform/operations/system-health")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform/operations/ai-monitoring")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform/operations/settings")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        // 1. System health & outbox
        var healthRes = await superClient.GetAsync("/api/v1/platform/operations/system-health");
        healthRes.StatusCode.Should().Be(HttpStatusCode.OK, await healthRes.Content.ReadAsStringAsync());
        var health = (await healthRes.Content.ReadFromJsonAsync<PlatformSystemHealthDto>(JsonOptions))!;
        health.DatabaseHealthy.Should().BeTrue();

        (await superClient.GetAsync("/api/v1/platform/operations/outbox")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. AI monitoring
        var aiRes = await superClient.GetAsync("/api/v1/platform/operations/ai-monitoring");
        aiRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Platform settings (non-secret runtime config)
        var settingsRes = await superClient.GetAsync("/api/v1/platform/operations/settings");
        settingsRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var updateRes = await superClient.PutAsJsonAsync("/api/v1/platform/operations/settings", new
        {
            settings = new Dictionary<string, string> { ["retention.pre_purge_warning_days"] = "7" },
            reason = "Integration test verification",
        });
        updateRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Maintenance window start & end
        var maintRes = await superClient.PostAsJsonAsync("/api/v1/platform/operations/maintenance", new
        {
            scope = "Tenant",
            tenantId = VinaExam.Domain.Tenancy.Tenant.DefaultTenantId,
            message = "Scheduled DB index tuning",
        });
        maintRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var window = (await maintRes.Content.ReadFromJsonAsync<PlatformMaintenanceWindowDto>(JsonOptions))!;
        try
        {
            // Non-SuperAdmin write on default tenant gets 503 PLATFORM_MAINTENANCE_ACTIVE
            var blockedWrite = await adminClient.PostAsJsonAsync("/api/v1/subjects", new { code = "MAINT1", name = "Blocked" });
            blockedWrite.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await blockedWrite.Content.ReadAsStringAsync()).Should().Contain("PLATFORM_MAINTENANCE_ACTIVE");
        }
        finally
        {
            (await superClient.PostAsync($"/api/v1/platform/operations/maintenance/{window.Id}/end", null))
                .StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
    }

    [Fact]
    public async Task PlatformPhase5_ImpersonationAdminsSecurityDataQueueLegalAndAuditChain_Work()
    {
        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@vinaexam.vn", "Admin@123", "default");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        (await adminClient.GetAsync("/api/v1/platform/security/admins")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform/security/data-queue")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform/security/audit-chain/verify")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        // 1. Impersonation blocked when tenant has not opted in (default false)
        var deniedImp = await superClient.PostAsJsonAsync("/api/v1/platform/security/support-sessions", new
        {
            tenantId = VinaExam.Domain.Tenancy.Tenant.DefaultTenantId,
            reason = "Support check",
            ticketCode = "SUP-101",
            durationMinutes = 15,
        });
        deniedImp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await deniedImp.Content.ReadAsStringAsync()).Should().Contain("SUPPORT_ACCESS_NOT_ENABLED");

        // Enable opt-in as Center Admin, start read-only support session, verify write blocked & sensitive endpoint blocked
        (await adminClient.PutAsJsonAsync("/api/v1/tenants/settings/support-access", new { allowPlatformSupportAccess = true }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        try
        {
            var startRes = await superClient.PostAsJsonAsync("/api/v1/platform/security/support-sessions", new
            {
                tenantId = VinaExam.Domain.Tenancy.Tenant.DefaultTenantId,
                reason = "Troubleshooting exam config",
                ticketCode = "SUP-102",
                durationMinutes = 15,
            });
            startRes.StatusCode.Should().Be(HttpStatusCode.Created, await startRes.Content.ReadAsStringAsync());
            var started = (await startRes.Content.ReadFromJsonAsync<StartSupportAccessResultDto>(JsonOptions))!;

            using var impClient = factory.CreateClient();
            impClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", started.AccessToken);

            // Read succeeds
            (await impClient.GetAsync("/api/v1/classes")).StatusCode.Should().Be(HttpStatusCode.OK);
            // Write blocked in read-only mode
            var roWrite = await impClient.PostAsJsonAsync("/api/v1/subjects", new { code = "IMP1", name = "Blocked" });
            roWrite.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await roWrite.Content.ReadAsStringAsync()).Should().Contain("SUPPORT_ACCESS_READONLY_VIOLATION");
            // Sensitive data export permanently forbidden
            var forbiddenExport = await impClient.GetAsync("/api/v1/tenants/export-data");
            forbiddenExport.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await forbiddenExport.Content.ReadAsStringAsync()).Should().Contain("SUPPORT_ACCESS_FORBIDDEN_ACTION");

            // Revoke session
            (await superClient.PostAsJsonAsync($"/api/v1/platform/security/support-sessions/{started.Session.Id}/revoke", new { reason = "Done" }))
                .StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
        finally
        {
            await adminClient.PutAsJsonAsync("/api/v1/tenants/settings/support-access", new { allowPlatformSupportAccess = false });
        }

        // 2. Last SuperAdmin cannot be deactivated
        var admins = await superClient.GetFromJsonAsync<List<PlatformAdminAccountDto>>("/api/v1/platform/security/admins", JsonOptions);
        admins.Should().NotBeNullOrEmpty();
        var adminList = admins!;
        if (adminList.Count(a => a.IsActive) == 1)
        {
            var lastRes = await superClient.PostAsJsonAsync($"/api/v1/platform/security/admins/{adminList[0].Id}/status", new { isActive = false, reason = "Test" });
            lastRes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            (await lastRes.Content.ReadAsStringAsync()).Should().Contain("LAST_SUPERADMIN_CANNOT_BE_MODIFIED");
        }

        // 3. Data queue, Legal versioning + consent, and Audit chain SHA-256 verification
        (await superClient.GetAsync("/api/v1/platform/security/data-queue")).StatusCode.Should().Be(HttpStatusCode.OK);
        var ver = $"v{Guid.NewGuid().ToString("N")[..5]}";
        var legalRes = await superClient.PostAsJsonAsync("/api/v1/platform/security/legal/versions", new
        {
            docType = "Terms",
            version = ver,
            summary = "Updated terms of service",
            effectiveAt = DateTimeOffset.UtcNow,
            requiresReconsent = true,
        });
        legalRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdDoc = (await legalRes.Content.ReadFromJsonAsync<LegalDocumentVersionDto>(JsonOptions))!;
        (await adminClient.PostAsJsonAsync("/api/v1/tenants/legal/accept", new { documentVersionId = createdDoc.Id }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var verifyRes = await superClient.GetAsync("/api/v1/platform/security/audit-chain/verify");
        verifyRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var verification = (await verifyRes.Content.ReadFromJsonAsync<PlatformAuditChainVerificationDto>(JsonOptions))!;
        verification.IsValid.Should().BeTrue();
        verification.TotalEntriesChecked.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task PlatformPhase6_PartnersTicketsDomainsCohortsBackupsAndStatusPage_Work()
    {
        using var anonClient = factory.CreateClient();
        // Public status page works anonymously
        var statusRes = await anonClient.GetAsync("/api/v1/public/status");
        statusRes.StatusCode.Should().Be(HttpStatusCode.OK);

        using var adminClient = factory.CreateClient();
        var adminAuth = await LoginAsync(adminClient, "admin@vinaexam.vn", "Admin@123", "default");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        // Center Admin is blocked from SuperAdmin Phase 6 endpoints
        (await adminClient.GetAsync("/api/v1/platform/growth/partners")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await adminClient.GetAsync("/api/v1/platform/growth/cohorts")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Center Admin can open a support ticket
        var ticketRes = await adminClient.PostAsJsonAsync("/api/v1/tenants/support-tickets", new
        {
            subject = "Need help with exam schedule",
            category = "Technical",
            priority = "Normal",
            initialMessage = "Please check our room conflict."
        });
        ticketRes.StatusCode.Should().Be(HttpStatusCode.Created);

        using var superClient = factory.CreateClient();
        var superAuth = await LoginAsync(superClient, "superadmin@vinaexam.vn", "SuperAdmin@123", "platform");
        superClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superAuth.AccessToken);

        var code = $"P{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var partnerRes = await superClient.PostAsJsonAsync("/api/v1/platform/growth/partners", new
        {
            code,
            name = "Test Partner",
            contactEmail = "partner@test.vn",
            commissionPercent = 10,
            notes = "Integration test"
        });
        partnerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        (await superClient.GetAsync("/api/v1/platform/growth/tickets")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await superClient.GetAsync("/api/v1/platform/growth/domains")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await superClient.GetAsync("/api/v1/platform/growth/cohorts?months=6")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await superClient.GetAsync("/api/v1/platform/growth/backups")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await superClient.GetAsync("/api/v1/platform/growth/status-incidents")).StatusCode.Should().Be(HttpStatusCode.OK);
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
