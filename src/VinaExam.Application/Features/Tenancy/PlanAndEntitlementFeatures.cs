using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Tenancy;

public sealed record PublicPlanDto(
    Guid Id,
    string Code,
    string Name,
    TenantPlanType PlanType,
    decimal MonthlyPriceVnd,
    decimal YearlyPriceVnd,
    decimal MonthlyPriceUsd,
    decimal YearlyPriceUsd,
    int TrialDays,
    int MaxUsers,
    long MaxStorageBytes,
    int AiMonthlyRequests,
    IReadOnlyList<string> Features,
    bool IsPopular);

public sealed record GetPublicPlansQuery : IRequest<IReadOnlyList<PublicPlanDto>>;

internal sealed class GetPublicPlansQueryHandler(
    IAppDbContext dbContext,
    ICacheService cache,
    IOptions<CacheOptions> cacheOptions)
    : IRequestHandler<GetPublicPlansQuery, IReadOnlyList<PublicPlanDto>>
{
    public Task<IReadOnlyList<PublicPlanDto>> Handle(
        GetPublicPlansQuery request,
        CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync<IReadOnlyList<PublicPlanDto>>(
            CacheKeys.PublicPlans,
            async ct =>
            {
                var plans = await dbContext.Plans
                    .AsNoTracking()
                    .Where(p => p.IsActive)
                    .OrderBy(p => p.DisplayOrder)
                    .ToListAsync(ct);

                return plans.Select(p => new PublicPlanDto(
                    p.Id,
                    p.Code,
                    p.Name,
                    p.PlanType,
                    p.MonthlyPriceVnd,
                    p.YearlyPriceVnd,
                    p.MonthlyPriceUsd,
                    p.YearlyPriceUsd,
                    p.TrialDays,
                    p.MaxUsers,
                    p.MaxStorageBytes,
                    p.AiMonthlyRequests,
                    p.GetFeatureSet().ToList(),
                    p.IsPopular)).ToList();
            },
            TimeSpan.FromSeconds(cacheOptions.Value.PublicPlansTtlSeconds),
            cancellationToken);
}

public sealed record GetCurrentEntitlementsQuery : IRequest<TenantEntitlementSnapshot>;

internal sealed class GetCurrentEntitlementsQueryHandler(IEntitlementService entitlementService)
    : IRequestHandler<GetCurrentEntitlementsQuery, TenantEntitlementSnapshot>
{
    public Task<TenantEntitlementSnapshot> Handle(
        GetCurrentEntitlementsQuery request,
        CancellationToken cancellationToken) =>
        entitlementService.GetCurrentEntitlementsAsync(cancellationToken);
}

public sealed record ExtendTenantTrialCommand(
    Guid TenantId,
    int AdditionalDays,
    string? Reason = null) : IRequest;

internal sealed class ExtendTenantTrialCommandValidator : AbstractValidator<ExtendTenantTrialCommand>
{
    public ExtendTenantTrialCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.AdditionalDays).InclusiveBetween(1, 90);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class ExtendTenantTrialCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ExtendTenantTrialCommand>
{
    public async Task Handle(ExtendTenantTrialCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        var oldTrialEnd = tenant.TrialEndsAt;
        tenant.ExtendTrial(request.AdditionalDays, now);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantTrialExtended",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { TrialEndsAt = oldTrialEnd }),
            newValues: JsonSerializer.Serialize(new
            {
                tenant.TrialEndsAt,
                tenant.Status,
                request.AdditionalDays,
                Reason = request.Reason?.Trim(),
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
    }
}

public sealed record UnlockTenantCommand(Guid TenantId, string? Reason = null) : IRequest;

internal sealed class UnlockTenantCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<UnlockTenantCommand>
{
    public async Task Handle(UnlockTenantCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        tenant.Unlock();

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantUnlocked",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: "{\"Status\":\"Locked\"}",
            newValues: JsonSerializer.Serialize(new { Status = "Active", request.Reason }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
    }
}

public sealed record SetTenantPreventAutoPurgeCommand(
    Guid TenantId,
    bool PreventAutoPurge,
    string? Reason = null,
    DateTimeOffset? ReviewDate = null) : IRequest;

internal sealed class SetTenantPreventAutoPurgeCommandValidator : AbstractValidator<SetTenantPreventAutoPurgeCommand>
{
    public SetTenantPreventAutoPurgeCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class SetTenantPreventAutoPurgeCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SetTenantPreventAutoPurgeCommand>
{
    public async Task Handle(SetTenantPreventAutoPurgeCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var previousPreventAutoPurge = tenant.PreventAutoPurge;
        tenant.SetPreventAutoPurge(request.PreventAutoPurge);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantPurgeHoldUpdated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { PreventAutoPurge = previousPreventAutoPurge }),
            newValues: JsonSerializer.Serialize(new
            {
                tenant.PreventAutoPurge,
                Reason = request.Reason?.Trim(),
                request.ReviewDate,
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record SwitchTenantPlanResultDto(
    Guid TenantId,
    string OldPlanCode,
    string NewPlanCode,
    string NewPlanName,
    bool IsDowngrade,
    IReadOnlyList<string> Warnings,
    DateTimeOffset? PlanExpiresAt,
    DateTimeOffset? TrialEndsAt);

public sealed record SwitchTenantPlanCommand(
    Guid TenantId,
    string PlanCode,
    int? DurationDays = null,
    int? OverrideMaxUsers = null,
    long? OverrideMaxStorageBytes = null,
    string? Reason = null) : IRequest<SwitchTenantPlanResultDto>;

internal sealed class SwitchTenantPlanCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<SwitchTenantPlanCommand, SwitchTenantPlanResultDto>
{
    public async Task<SwitchTenantPlanResultDto> Handle(
        SwitchTenantPlanCommand request,
        CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var normalizedCode = request.PlanCode.Trim().ToLowerInvariant();
        var targetPlan = await dbContext.Plans
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.Code == normalizedCode && p.IsActive, cancellationToken)
            ?? throw new NotFoundException($"Plan '{request.PlanCode}' was not found.");

        Plan? oldPlan = null;
        if (tenant.PlanId.HasValue)
        {
            oldPlan = await dbContext.Plans
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == tenant.PlanId.Value, cancellationToken);
        }

        oldPlan ??= await dbContext.Plans
            .AsNoTracking()
            .Where(p => p.PlanType == tenant.PlanType && p.IsActive)
            .OrderBy(p => p.DisplayOrder)
            .FirstOrDefaultAsync(cancellationToken);

        var oldCode = oldPlan?.Code ?? (tenant.PlanType switch
        {
            TenantPlanType.Trial => "free",
            TenantPlanType.Enterprise => "max",
            _ => "pro",
        });

        var isDowngrade = (oldPlan?.DisplayOrder ?? 2) > targetPlan.DisplayOrder;
        var effectiveMaxUsers = request.OverrideMaxUsers ?? targetPlan.MaxUsers;
        var effectiveMaxStorage = request.OverrideMaxStorageBytes ?? targetPlan.MaxStorageBytes;

        int currentUserCount;
        using (tenantContext.BeginBypassScope("Count tenant users before safe plan switch"))
        {
            currentUserCount = await dbContext.Users
                .AsNoTracking()
                .CountAsync(u => u.TenantId == tenant.Id, cancellationToken);
        }

        var warnings = new List<string>();
        if (currentUserCount > effectiveMaxUsers)
        {
            warnings.Add(
                $"Soft-cap active: tenant currently has {currentUserCount} users (limit {effectiveMaxUsers}). Existing users remain intact; new user creation is paused until upgraded.");
        }

        if (tenant.StorageUsedBytes > effectiveMaxStorage)
        {
            warnings.Add(
                $"Soft-cap active: tenant currently uses {tenant.StorageUsedBytes / (1024 * 1024)} MB (limit {effectiveMaxStorage / (1024 * 1024)} MB). Existing files remain accessible; new uploads are paused until upgraded.");
        }

        if (isDowngrade && (oldPlan?.AiMonthlyRequests ?? 0) > 0 && targetPlan.AiMonthlyRequests == 0)
        {
            warnings.Add("AI features are paused on the new plan. Historical AI usage logs are preserved and restored automatically upon re-upgrading to Max.");
        }

        var now = timeProvider.GetUtcNow();
        var oldSnapshot = new
        {
            PlanCode = oldCode,
            tenant.PlanType,
            tenant.MaxUsers,
            tenant.MaxStorageBytes,
            Status = tenant.Status.ToString(),
        };

        tenant.SwitchToPlan(
            targetPlan,
            request.DurationDays,
            now,
            request.OverrideMaxUsers,
            request.OverrideMaxStorageBytes);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email ?? "superadmin",
            "TenantPlanSwitched",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: JsonSerializer.Serialize(oldSnapshot),
            newValues: JsonSerializer.Serialize(new
            {
                PlanCode = targetPlan.Code,
                PlanName = targetPlan.Name,
                tenant.PlanType,
                tenant.MaxUsers,
                tenant.MaxStorageBytes,
                tenant.PlanExpiresAt,
                tenant.TrialEndsAt,
                IsDowngrade = isDowngrade,
                WarningsCount = warnings.Count,
                request.Reason,
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);

        return new SwitchTenantPlanResultDto(
            tenant.Id,
            oldCode,
            targetPlan.Code,
            targetPlan.Name,
            isDowngrade,
            warnings,
            tenant.PlanExpiresAt,
            tenant.TrialEndsAt);
    }
}
