using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Platform;

public sealed record PlatformDashboardDto(
    int RangeDays,
    DateTimeOffset GeneratedAtUtc,
    PlatformRevenueMetricsDto Revenue,
    PlatformCustomerMetricsDto Customers,
    PlatformSignupFunnelDto SignupFunnel,
    PlatformUsageMetricsDto Usage,
    PlatformActionQueueDto ActionQueue,
    IReadOnlyList<PlatformMonthlyTrendPointDto> MonthlyTrends,
    IReadOnlyList<PlatformAtRiskTenantDto> AtRiskTenants);

public sealed record PlatformRevenueMetricsDto(
    decimal MrrVnd,
    decimal ArrVnd,
    decimal RevenueThisMonthVnd,
    decimal RevenueLastMonthVnd,
    decimal ArpaVnd,
    int PendingInvoicesCount,
    decimal PendingInvoicesAmountVnd,
    int ExpiredInvoicesCount);

public sealed record PlatformCustomerMetricsDto(
    int TotalTenants,
    int ActivePaidTenants,
    int ActiveTrialTenants,
    int LockedTenants,
    int SuspendedTenants,
    int NewTenantsInRange,
    int ExpiringTrialsIn7Days,
    int ExpiringPaidPlansIn7Days,
    int PurgeQueueCount,
    double TrialToPaidConversionRatePct,
    double ChurnRatePct);

public sealed record PlatformSignupFunnelDto(
    int Submitted,
    int EmailVerified,
    int Approved,
    int FirstLogin,
    int FirstExamOrClass);

public sealed record PlatformUsageMetricsDto(
    int ActiveTenants30Days,
    int TotalUsers,
    int ExamsInRange,
    int AttemptsInRange,
    long TotalStorageUsedBytes);

public sealed record PlatformActionQueueDto(
    int PendingSignupsCount,
    int PendingInvoicesCount,
    int ExpiringSoonTenantsCount,
    int PurgeQueueCount,
    int StaleWorkersCount,
    int FailedEmailsCount);

public sealed record PlatformMonthlyTrendPointDto(
    string Month,
    int NewTenants,
    decimal PaidRevenueVnd);

public sealed record PlatformAtRiskTenantDto(
    Guid TenantId,
    string Name,
    string Slug,
    TenantStatus Status,
    string PlanName,
    int HealthScore,
    string HealthTier,
    string PrimaryRiskReason);

public sealed record TenantHealthFactorDto(
    string Key,
    int Score,
    int MaxScore,
    string Detail);

public sealed record TenantHealthScoreDto(
    int Score,
    string Tier,
    IReadOnlyList<TenantHealthFactorDto> Factors);

public sealed record GetPlatformDashboardQuery(int RangeDays = 30) : IRequest<PlatformDashboardDto>;

internal sealed class GetPlatformDashboardQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache,
    WorkerHeartbeatRegistry workerHeartbeats,
    TimeProvider timeProvider,
    IOptions<ObservabilityOptions> observabilityOptions) : IRequestHandler<GetPlatformDashboardQuery, PlatformDashboardDto>
{
    private const int DeadLetterAttemptThreshold = 5;

    public Task<PlatformDashboardDto> Handle(
        GetPlatformDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var rangeDays = request.RangeDays is 7 or 30 or 90 ? request.RangeDays : 30;
        return cache.GetOrCreateAsync(
            CacheKeys.PlatformDashboard(rangeDays),
            ct => ComputeDashboardAsync(rangeDays, ct),
            TimeSpan.FromSeconds(60),
            cancellationToken);
    }

    private async Task<PlatformDashboardDto> ComputeDashboardAsync(int rangeDays, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var rangeStart = now.AddDays(-rangeDays);
        var thirtyDaysAgo = now.AddDays(-30);
        var sevenDaysAhead = now.AddDays(7);
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var prevMonthStart = monthStart.AddMonths(-1);
        var sixMonthsStart = monthStart.AddMonths(-5);

        var obsOpts = observabilityOptions.Value;
        var workers = workerHeartbeats.GetSnapshots(
            now,
            obsOpts.WorkerHeartbeatStaleMultiplier,
            obsOpts.WorkerStartupGraceSeconds);
        var staleWorkersCount = workers.Count(w => w.IsStale || !string.IsNullOrEmpty(w.LastError));

        using (tenantContext.BeginBypassScope("SuperAdmin platform dashboard aggregate metadata metrics"))
        {
            var tenants = await dbContext.Tenants
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var plansById = await dbContext.Plans
                .AsNoTracking()
                .ToDictionaryAsync(p => p.Id, cancellationToken);

            var invoices = await dbContext.PlatformSubscriptionInvoices
                .AsNoTracking()
                .Select(i => new
                {
                    i.TenantId,
                    i.PlanId,
                    i.BillingCycle,
                    i.AmountVnd,
                    i.PaidAmountVnd,
                    i.Status,
                    i.PaidAt,
                    i.ExpiresAt,
                    i.CreatedAt,
                })
                .ToListAsync(cancellationToken);

            var latestPaidCycleByTenant = invoices
                .Where(i => i.Status == PlatformInvoiceStatus.Paid)
                .GroupBy(i => i.TenantId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(x => x.PaidAt ?? x.CreatedAt).First().BillingCycle);

            // Revenue calculations (real data only).
            decimal mrrVnd = 0m;
            var activePaidCount = 0;
            foreach (var t in tenants.Where(t => t.Status == TenantStatus.Active && t.PlanType != TenantPlanType.Trial))
            {
                activePaidCount++;
                Plan? plan = null;
                if (t.PlanId.HasValue)
                {
                    plansById.TryGetValue(t.PlanId.Value, out plan);
                }

                plan ??= plansById.Values
                    .Where(p => p.PlanType == t.PlanType && p.IsActive)
                    .OrderBy(p => p.DisplayOrder)
                    .FirstOrDefault();

                if (plan is not null)
                {
                    var isYearly = latestPaidCycleByTenant.TryGetValue(t.Id, out var cycle)
                        && cycle == PlatformBillingCycle.Yearly;
                    mrrVnd += PlatformMetricsCalculator.ComputeMonthlyRecurringVnd(
                        plan.MonthlyPriceVnd,
                        plan.YearlyPriceVnd,
                        isYearly);
                }
            }

            mrrVnd = Math.Round(mrrVnd, 0, MidpointRounding.AwayFromZero);
            var arrVnd = mrrVnd * 12m;
            var arpaVnd = PlatformMetricsCalculator.ComputeArpaVnd(mrrVnd, activePaidCount);

            var revenueThisMonth = invoices
                .Where(i => i.Status == PlatformInvoiceStatus.Paid && (i.PaidAt ?? i.CreatedAt) >= monthStart)
                .Sum(i => i.PaidAmountVnd);

            var revenueLastMonth = invoices
                .Where(i =>
                    i.Status == PlatformInvoiceStatus.Paid
                    && (i.PaidAt ?? i.CreatedAt) >= prevMonthStart
                    && (i.PaidAt ?? i.CreatedAt) < monthStart)
                .Sum(i => i.PaidAmountVnd);

            var pendingInvoices = invoices
                .Where(i => i.Status is PlatformInvoiceStatus.Pending or PlatformInvoiceStatus.PartiallyPaid)
                .ToList();
            var expiredInvoicesCount = invoices.Count(i =>
                i.Status == PlatformInvoiceStatus.Expired
                || (i.Status == PlatformInvoiceStatus.Pending && i.ExpiresAt < now));

            // Customer breakdown.
            var activeTrialCount = tenants.Count(t => t.Status == TenantStatus.Active && t.PlanType == TenantPlanType.Trial);
            var lockedCount = tenants.Count(t => t.Status == TenantStatus.Locked);
            var suspendedCount = tenants.Count(t => t.Status == TenantStatus.Suspended);
            var newTenantsInRange = tenants.Count(t => t.CreatedAt >= rangeStart);
            var expiringTrials7d = tenants.Count(t =>
                t.Status == TenantStatus.Active
                && t.PlanType == TenantPlanType.Trial
                && t.TrialEndsAt.HasValue
                && t.TrialEndsAt.Value <= sevenDaysAhead);
            var expiringPaid7d = tenants.Count(t =>
                t.Status == TenantStatus.Active
                && t.PlanType != TenantPlanType.Trial
                && t.PlanExpiresAt.HasValue
                && t.PlanExpiresAt.Value <= sevenDaysAhead);
            var purgeQueueCount = tenants.Count(t => t.Status == TenantStatus.Locked && !t.PreventAutoPurge);

            var paidTenantIds = invoices
                .Where(i => i.Status == PlatformInvoiceStatus.Paid)
                .Select(i => i.TenantId)
                .ToHashSet();
            foreach (var t in tenants.Where(t => t.PlanType != TenantPlanType.Trial && t.Status == TenantStatus.Active))
            {
                paidTenantIds.Add(t.Id);
            }

            var conversionPct = PlatformMetricsCalculator.ComputePercentage(paidTenantIds.Count, tenants.Count);
            var churnPct = PlatformMetricsCalculator.ComputePercentage(lockedCount + suspendedCount, tenants.Count);

            // Usage aggregates (single GROUP BY queries - no N+1).
            var userStatsByTenant = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.TenantId != null)
                .GroupBy(u => u.TenantId!.Value)
                .Select(g => new
                {
                    TenantId = g.Key,
                    TotalUsers = g.Count(),
                    ActiveUsers30d = g.Count(u => u.LastLoginAt != null && u.LastLoginAt >= thirtyDaysAgo),
                    AnyLoginEver = g.Any(u => u.LastLoginAt != null),
                })
                .ToDictionaryAsync(x => x.TenantId, cancellationToken);

            var exams30dByTenant = await dbContext.Exams
                .AsNoTracking()
                .Where(e => e.CreatedAt >= thirtyDaysAgo)
                .GroupBy(e => e.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count, cancellationToken);

            var attempts30dByTenant = await dbContext.ExamAttempts
                .AsNoTracking()
                .Where(a => a.StartedAt >= thirtyDaysAgo)
                .GroupBy(a => a.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count, cancellationToken);

            var totalUsers = userStatsByTenant.Values.Sum(x => x.TotalUsers);
            var activeTenants30d = userStatsByTenant.Values.Count(x => x.ActiveUsers30d > 0);
            var examsInRange = await dbContext.Exams
                .AsNoTracking()
                .CountAsync(e => e.CreatedAt >= rangeStart, cancellationToken);
            var attemptsInRange = await dbContext.ExamAttempts
                .AsNoTracking()
                .CountAsync(a => a.StartedAt >= rangeStart, cancellationToken);
            var totalStorageBytes = tenants.Sum(t => t.StorageUsedBytes);

            // Signup funnel (real data in selected range).
            var signupsInRange = await dbContext.TenantSignupRequests
                .AsNoTracking()
                .Where(r => r.CreatedAt >= rangeStart)
                .Select(r => new { r.Status, r.ApprovedTenantId })
                .ToListAsync(cancellationToken);

            var approvedTenantIds = signupsInRange
                .Where(r => r.Status == TenantSignupStatus.Approved && r.ApprovedTenantId.HasValue)
                .Select(r => r.ApprovedTenantId!.Value)
                .Distinct()
                .ToList();

            var firstLoginCount = approvedTenantIds.Count(tid =>
                userStatsByTenant.TryGetValue(tid, out var st) && st.AnyLoginEver);

            var tenantsWithExams = approvedTenantIds.Count == 0
                ? new HashSet<Guid>()
                : (await dbContext.Exams
                    .AsNoTracking()
                    .Where(e => approvedTenantIds.Contains(e.TenantId))
                    .Select(e => e.TenantId)
                    .Distinct()
                    .ToListAsync(cancellationToken)).ToHashSet();

            var tenantsWithClasses = approvedTenantIds.Count == 0
                ? new HashSet<Guid>()
                : (await dbContext.ClassGroups
                    .AsNoTracking()
                    .Where(c => approvedTenantIds.Contains(c.TenantId))
                    .Select(c => c.TenantId)
                    .Distinct()
                    .ToListAsync(cancellationToken)).ToHashSet();

            var firstExamOrClassCount = approvedTenantIds.Count(tid =>
                tenantsWithExams.Contains(tid) || tenantsWithClasses.Contains(tid));

            var funnel = new PlatformSignupFunnelDto(
                Submitted: signupsInRange.Count,
                EmailVerified: signupsInRange.Count(r => r.Status != TenantSignupStatus.PendingEmailVerification),
                Approved: signupsInRange.Count(r => r.Status == TenantSignupStatus.Approved),
                FirstLogin: firstLoginCount,
                FirstExamOrClass: firstExamOrClassCount);

            // Action queue counts.
            var pendingSignupsCount = await dbContext.TenantSignupRequests
                .AsNoTracking()
                .CountAsync(r => r.Status == TenantSignupStatus.PendingApproval, cancellationToken);

            var failedEmailsCount = await dbContext.OutboxMessages
                .AsNoTracking()
                .CountAsync(m => m.ProcessedAt == null && m.Attempts >= DeadLetterAttemptThreshold, cancellationToken);

            var actionQueue = new PlatformActionQueueDto(
                PendingSignupsCount: pendingSignupsCount,
                PendingInvoicesCount: pendingInvoices.Count,
                ExpiringSoonTenantsCount: expiringTrials7d + expiringPaid7d,
                PurgeQueueCount: purgeQueueCount,
                StaleWorkersCount: staleWorkersCount,
                FailedEmailsCount: failedEmailsCount);

            // 6-month trends.
            var monthlyTrends = new List<PlatformMonthlyTrendPointDto>(6);
            for (var i = 0; i < 6; i++)
            {
                var mStart = sixMonthsStart.AddMonths(i);
                var mEnd = mStart.AddMonths(1);
                var label = mStart.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                var newCount = tenants.Count(t => t.CreatedAt >= mStart && t.CreatedAt < mEnd);
                var rev = invoices
                    .Where(inv =>
                        inv.Status == PlatformInvoiceStatus.Paid
                        && (inv.PaidAt ?? inv.CreatedAt) >= mStart
                        && (inv.PaidAt ?? inv.CreatedAt) < mEnd)
                    .Sum(inv => inv.PaidAmountVnd);
                monthlyTrends.Add(new PlatformMonthlyTrendPointDto(label, newCount, rev));
            }

            // At-risk tenants list (transparent health score < 60).
            var pendingInvoiceTenants = pendingInvoices.Select(i => i.TenantId).ToHashSet();
            var atRiskTenants = tenants
                .Select(t =>
                {
                    userStatsByTenant.TryGetValue(t.Id, out var uStat);
                    var exams30 = exams30dByTenant.GetValueOrDefault(t.Id);
                    var attempts30 = attempts30dByTenant.GetValueOrDefault(t.Id);
                    var health = PlatformMetricsCalculator.ComputeTenantHealthScore(
                        t.Status,
                        uStat?.TotalUsers ?? 0,
                        uStat?.ActiveUsers30d ?? 0,
                        exams30,
                        attempts30,
                        hasPendingOverdueInvoice: pendingInvoiceTenants.Contains(t.Id));

                    Plan? matchedPlan = null;
                    if (t.PlanId.HasValue)
                    {
                        plansById.TryGetValue(t.PlanId.Value, out matchedPlan);
                    }

                    var weakest = health.Factors.OrderBy(f => (double)f.Score / Math.Max(1, f.MaxScore)).First();
                    return new PlatformAtRiskTenantDto(
                        t.Id,
                        t.Name,
                        t.Slug,
                        t.Status,
                        matchedPlan?.Name ?? t.PlanType.ToString(),
                        health.Score,
                        health.Tier,
                        weakest.Detail);
                })
                .Where(x => x.HealthScore < 60)
                .OrderBy(x => x.HealthScore)
                .Take(8)
                .ToList();

            return new PlatformDashboardDto(
                rangeDays,
                now,
                new PlatformRevenueMetricsDto(
                    mrrVnd,
                    arrVnd,
                    revenueThisMonth,
                    revenueLastMonth,
                    arpaVnd,
                    pendingInvoices.Count,
                    pendingInvoices.Sum(i => i.AmountVnd - i.PaidAmountVnd),
                    expiredInvoicesCount),
                new PlatformCustomerMetricsDto(
                    tenants.Count,
                    activePaidCount,
                    activeTrialCount,
                    lockedCount,
                    suspendedCount,
                    newTenantsInRange,
                    expiringTrials7d,
                    expiringPaid7d,
                    purgeQueueCount,
                    conversionPct,
                    churnPct),
                funnel,
                new PlatformUsageMetricsDto(
                    activeTenants30d,
                    totalUsers,
                    examsInRange,
                    attemptsInRange,
                    totalStorageBytes),
                actionQueue,
                monthlyTrends,
                atRiskTenants);
        }
    }
}

/// <summary>
/// Pure, deterministic SaaS KPI and Tenant Health Score calculators shared across Dashboard and Tenant 360.
/// </summary>
public static class PlatformMetricsCalculator
{
    public static decimal ComputeMonthlyRecurringVnd(decimal monthlyPriceVnd, decimal yearlyPriceVnd, bool isYearlyCycle) =>
        isYearlyCycle && yearlyPriceVnd > 0m
            ? Math.Round(yearlyPriceVnd / 12m, 0, MidpointRounding.AwayFromZero)
            : monthlyPriceVnd;

    public static decimal ComputeArpaVnd(decimal mrrVnd, int activePaidTenants) =>
        activePaidTenants <= 0
            ? 0m
            : Math.Round(mrrVnd / activePaidTenants, 0, MidpointRounding.AwayFromZero);

    public static double ComputePercentage(int numerator, int denominator) =>
        denominator <= 0 ? 0d : Math.Round((double)numerator * 100d / denominator, 1);

    /// <summary>
    /// Transparent 0-100 health score composed of 4 explainable factors:
    /// 1) Recent logins in 30d (30 pts),
    /// 2) Exam/attempt activity in 30d (30 pts),
    /// 3) Active user adoption ratio (20 pts),
    /// 4) Account and billing standing (20 pts).
    /// </summary>
    public static TenantHealthScoreDto ComputeTenantHealthScore(
        TenantStatus status,
        int totalUsers,
        int activeUsers30d,
        int exams30d,
        int attempts30d,
        bool hasPendingOverdueInvoice)
    {
        var loginScore = activeUsers30d switch
        {
            >= 10 => 30,
            >= 3 => 22,
            >= 1 => 14,
            _ => 0,
        };

        var examActivity = exams30d + attempts30d;
        var activityScore = examActivity switch
        {
            >= 20 => 30,
            >= 5 => 20,
            >= 1 => 12,
            _ => 0,
        };

        var adoptionRatio = totalUsers <= 0 ? 0d : (double)activeUsers30d / totalUsers;
        var adoptionScore = adoptionRatio switch
        {
            >= 0.5d => 20,
            >= 0.25d => 14,
            > 0d => 8,
            _ => 0,
        };

        var standingScore = status switch
        {
            TenantStatus.Suspended => 0,
            TenantStatus.Locked => 5,
            _ => hasPendingOverdueInvoice ? 12 : 20,
        };

        var total = Math.Clamp(loginScore + activityScore + adoptionScore + standingScore, 0, 100);
        var tier = total >= 70 ? "Healthy" : total >= 45 ? "Watch" : "AtRisk";

        var factors = new List<TenantHealthFactorDto>
        {
            new("recent_logins", loginScore, 30, $"{activeUsers30d} active user(s) logged in during last 30d"),
            new("exam_activity", activityScore, 30, $"{exams30d} exam(s) & {attempts30d} attempt(s) in last 30d"),
            new("user_adoption", adoptionScore, 20, $"{Math.Round(adoptionRatio * 100, 0)}% of {totalUsers} total users active in 30d"),
            new("billing_standing", standingScore, 20, status == TenantStatus.Active
                ? (hasPendingOverdueInvoice ? "Active with pending SaaS invoice" : "Active & in good billing standing")
                : $"Tenant is {status}"),
        };

        return new TenantHealthScoreDto(total, tier, factors);
    }
}
