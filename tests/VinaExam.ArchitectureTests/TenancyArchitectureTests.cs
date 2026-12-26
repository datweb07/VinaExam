using VinaExam.Domain.Operations;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;
using VinaExam.Infrastructure.Persistence;

namespace VinaExam.ArchitectureTests;

/// <summary>
/// Automated multi-tenancy guardrails: fails CI immediately if a new entity is added to
/// <see cref="AppDbContext"/> without <see cref="ITenantEntity"/>/<see cref="IOptionalTenantEntity"/>
/// and a matching global query filter, or if raw <c>.IgnoreQueryFilters()</c> leaks into Application handlers.
/// </summary>
public sealed class TenancyArchitectureTests
{
    private static readonly HashSet<Type> ApprovedGlobalEntities =
    [
        typeof(Tenant),
        typeof(TenantInternalNote), // Platform-internal CRM notes authored by SuperAdmin (never exposed to tenant users)
        typeof(Plan),
        typeof(TenantEntitlementOverride), // Per-tenant platform feature/quota overrides managed by SuperAdmin
        typeof(PlatformCoupon),
        typeof(PlatformCouponRedemption),
        typeof(PlatformSubscriptionInvoice),
        typeof(PlatformInvoiceAdjustment), // Immutable append-only refund / credit note entries
        typeof(PlatformWebhookEvent), // Inbound platform SePay webhook audit & reconciliation log
        typeof(PlatformSetting), // Global non-secret runtime settings managed by SuperAdmin (ADR-039)
        typeof(PlatformAnnouncement), // Platform-wide broadcast notices to Center Admins
        typeof(PlatformMaintenanceWindow), // Platform or tenant-scoped maintenance windows (ADR-038)
        typeof(SupportAccessSession), // Audited time-boxed impersonation sessions (ADR-040)
        typeof(PlatformSecurityResolution), // Platform security center alert resolutions
        typeof(LegalDocumentVersion), // Versioned platform legal documents (Terms/Privacy/DPA)
        typeof(TenantLegalConsent), // Tenant legal acceptance records
        typeof(PlatformAuditChainEntry), // Tamper-evident append-only SHA-256 audit chain (ADR-042)
        typeof(PlatformPartner), // Platform referral/partner registry (ADR-043)
        typeof(PartnerReferralCommission), // Partner referral commission ledger (ADR-043)
        typeof(PlatformSupportTicket), // Platform-level support ticket inbox (ADR-044)
        typeof(PlatformSupportTicketMessage), // Platform support ticket thread messages (ADR-044)
        typeof(TenantCustomDomain), // Verified tenant custom domain routing & DNS verification (ADR-045)
        typeof(PlatformBackupRecord), // Infrastructure backup run telemetry (ADR-047)
        typeof(PlatformRestoreDrillLog), // Periodic restore drill verification logs (ADR-047)
        typeof(PlatformStatusIncident), // Public status page incidents (ADR-048)
        typeof(ReleaseNote), // Platform release notes written by SuperAdmin and read by every tenant (ADR-073)
        typeof(TenantSignupRequest),
        typeof(TenantSignupStatusHistory),
        typeof(DataProtectionKey), // Platform-wide ASP.NET Core Data Protection key ring persisted across restarts
    ];

    [Fact]
    public void EveryNonGlobalEntity_ShouldImplementTenancyInterface_AndHaveTenantQueryFilter()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=vinaexam_arch_test;Username=postgres;Password=postgres")
            .Options;

        using var dbContext = new AppDbContext(options);
        var entityTypes = dbContext.Model.GetEntityTypes().ToList();

        entityTypes.Should().NotBeEmpty();

        var missingInterface = new List<string>();
        var missingFilter = new List<string>();

        foreach (var entityType in entityTypes)
        {
            var clrType = entityType.ClrType;
            if (ApprovedGlobalEntities.Contains(clrType))
            {
                continue;
            }

            var hasTenancyInterface = typeof(ITenantEntity).IsAssignableFrom(clrType)
                || typeof(IOptionalTenantEntity).IsAssignableFrom(clrType);
            if (!hasTenancyInterface)
            {
                missingInterface.Add(clrType.Name);
            }

            var filter = entityType.GetQueryFilter();
            if (filter is null || !filter.ToString().Contains("TenantId", StringComparison.Ordinal))
            {
                missingFilter.Add(clrType.Name);
            }
        }

        missingInterface.Should().BeEmpty(
            "every DbSet entity (except approved global entities) must implement ITenantEntity or IOptionalTenantEntity");
        missingFilter.Should().BeEmpty(
            "every tenant-scoped entity must have an EF Core global query filter referencing TenantId");
    }

    [Fact]
    public void ApplicationHandlers_ShouldNotCallRawIgnoreQueryFilters_OutsideSafeHelper()
    {
        var repoRoot = FindRepoRoot();
        var applicationDir = Path.Combine(repoRoot, "src", "VinaExam.Application");
        Directory.Exists(applicationDir).Should().BeTrue($"expected Application folder at '{applicationDir}'");

        var approvedFileName = "TenantQueryExtensions.cs";
        var violations = new List<string>();

        foreach (var file in Directory.EnumerateFiles(applicationDir, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(file).Equals(approvedFileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var content = File.ReadAllText(file);
            if (content.Contains(".IgnoreQueryFilters(", StringComparison.Ordinal))
            {
                violations.Add(Path.GetRelativePath(repoRoot, file));
            }
        }

        violations.Should().BeEmpty(
            "Application handlers must use IncludeSoftDeletedForTenant(tenantContext) instead of raw IgnoreQueryFilters() to prevent cross-tenant leaks");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VinaExam.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate VinaExam.sln upwards from test output directory.");
    }
}
