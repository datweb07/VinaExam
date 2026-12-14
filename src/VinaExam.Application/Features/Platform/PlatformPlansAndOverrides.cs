using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Platform;

/* ========================================================================== */
/* 3.1 Plans CRUD & FeatureCatalog                                            */
/* ========================================================================== */

public sealed record PlatformPlanAdminDto(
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
    bool IsPopular,
    bool IsActive,
    int DisplayOrder,
    int ActiveTenantCount);

public sealed record PlanAffectedTenantDto(
    Guid TenantId,
    string Name,
    string Slug,
    TenantStatus Status,
    DateTimeOffset? PlanExpiresAt);

public sealed record GetFeatureCatalogQuery : IRequest<IReadOnlyList<FeatureDefinition>>;

internal sealed class GetFeatureCatalogQueryHandler
    : IRequestHandler<GetFeatureCatalogQuery, IReadOnlyList<FeatureDefinition>>
{
    public Task<IReadOnlyList<FeatureDefinition>> Handle(GetFeatureCatalogQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(FeatureCatalog.All);
}

public sealed record GetPlatformPlansQuery : IRequest<IReadOnlyList<PlatformPlanAdminDto>>;

internal sealed class GetPlatformPlansQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformPlansQuery, IReadOnlyList<PlatformPlanAdminDto>>
{
    public async Task<IReadOnlyList<PlatformPlanAdminDto>> Handle(
        GetPlatformPlansQuery request,
        CancellationToken cancellationToken)
    {
        var plans = await dbContext.Plans
            .AsNoTracking()
            .OrderBy(p => p.DisplayOrder)
            .ThenBy(p => p.Code)
            .ToListAsync(cancellationToken);

        var countsByPlan = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.PlanId != null)
            .GroupBy(t => t.PlanId!.Value)
            .Select(g => new { PlanId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PlanId, x => x.Count, cancellationToken);

        return plans.Select(p => new PlatformPlanAdminDto(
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
            p.GetFeatureSet().OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList(),
            p.IsPopular,
            p.IsActive,
            p.DisplayOrder,
            countsByPlan.GetValueOrDefault(p.Id))).ToList();
    }
}

public sealed record GetPlanImpactPreviewQuery(Guid PlanId) : IRequest<IReadOnlyList<PlanAffectedTenantDto>>;

internal sealed class GetPlanImpactPreviewQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlanImpactPreviewQuery, IReadOnlyList<PlanAffectedTenantDto>>
{
    public async Task<IReadOnlyList<PlanAffectedTenantDto>> Handle(
        GetPlanImpactPreviewQuery request,
        CancellationToken cancellationToken)
    {
        return await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.PlanId == request.PlanId)
            .OrderBy(t => t.Name)
            .Select(t => new PlanAffectedTenantDto(t.Id, t.Name, t.Slug, t.Status, t.PlanExpiresAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreatePlatformPlanCommand(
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
    bool IsPopular,
    int DisplayOrder) : IRequest<PlatformPlanAdminDto>;

internal sealed class CreatePlatformPlanCommandValidator : AbstractValidator<CreatePlatformPlanCommand>
{
    public CreatePlatformPlanCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32).Matches("^[a-z0-9][a-z0-9-]*$");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.MonthlyPriceVnd).GreaterThanOrEqualTo(0);
        RuleFor(x => x.YearlyPriceVnd).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MonthlyPriceUsd).GreaterThanOrEqualTo(0);
        RuleFor(x => x.YearlyPriceUsd).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TrialDays).InclusiveBetween(0, 90);
        RuleFor(x => x.MaxUsers).GreaterThan(0);
        RuleFor(x => x.MaxStorageBytes).GreaterThan(0);
        RuleFor(x => x.AiMonthlyRequests).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Features).NotNull().Must(f => FeatureCatalog.FindUnknownKeys(f).Count == 0)
            .WithMessage(x => $"Unknown feature key(s): {string.Join(", ", FeatureCatalog.FindUnknownKeys(x.Features ?? []))}");
    }
}

internal sealed class CreatePlatformPlanCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<CreatePlatformPlanCommand, PlatformPlanAdminDto>
{
    public async Task<PlatformPlanAdminDto> Handle(CreatePlatformPlanCommand request, CancellationToken cancellationToken)
    {
        var normalizedCode = request.Code.Trim().ToLowerInvariant();
        if (await dbContext.Plans.AnyAsync(p => p.Code == normalizedCode, cancellationToken))
        {
            throw new ConflictException($"Plan with code '{normalizedCode}' already exists.");
        }

        var featuresCsv = FeatureCatalog.NormalizeCsv(request.Features);
        var plan = Plan.Create(
            normalizedCode,
            request.Name,
            request.PlanType,
            request.MonthlyPriceVnd,
            request.YearlyPriceVnd,
            request.MonthlyPriceUsd,
            request.YearlyPriceUsd,
            request.TrialDays,
            request.MaxUsers,
            request.MaxStorageBytes,
            request.AiMonthlyRequests,
            featuresCsv,
            request.IsPopular,
            request.DisplayOrder);

        dbContext.Plans.Add(plan);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformPlanCreated",
            nameof(Plan),
            plan.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { plan.Code, plan.Name, plan.MonthlyPriceVnd, plan.YearlyPriceVnd, plan.MaxUsers, plan.AiMonthlyRequests, plan.FeaturesCsv }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove(CacheKeys.PublicPlans);

        return new PlatformPlanAdminDto(
            plan.Id,
            plan.Code,
            plan.Name,
            plan.PlanType,
            plan.MonthlyPriceVnd,
            plan.YearlyPriceVnd,
            plan.MonthlyPriceUsd,
            plan.YearlyPriceUsd,
            plan.TrialDays,
            plan.MaxUsers,
            plan.MaxStorageBytes,
            plan.AiMonthlyRequests,
            plan.GetFeatureSet().OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList(),
            plan.IsPopular,
            plan.IsActive,
            plan.DisplayOrder,
            0);
    }
}

public sealed record UpdatePlatformPlanCommand(
    Guid PlanId,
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
    bool IsPopular,
    bool IsActive,
    int DisplayOrder,
    bool ApplyLimitsToExistingTenants = false,
    string? Reason = null) : IRequest<PlatformPlanAdminDto>;

internal sealed class UpdatePlatformPlanCommandValidator : AbstractValidator<UpdatePlatformPlanCommand>
{
    public UpdatePlatformPlanCommandValidator()
    {
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.MonthlyPriceVnd).GreaterThanOrEqualTo(0);
        RuleFor(x => x.YearlyPriceVnd).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MonthlyPriceUsd).GreaterThanOrEqualTo(0);
        RuleFor(x => x.YearlyPriceUsd).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TrialDays).InclusiveBetween(0, 90);
        RuleFor(x => x.MaxUsers).GreaterThan(0);
        RuleFor(x => x.MaxStorageBytes).GreaterThan(0);
        RuleFor(x => x.AiMonthlyRequests).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Features).NotNull().Must(f => FeatureCatalog.FindUnknownKeys(f).Count == 0)
            .WithMessage(x => $"Unknown feature key(s): {string.Join(", ", FeatureCatalog.FindUnknownKeys(x.Features ?? []))}");
    }
}

internal sealed class UpdatePlatformPlanCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<UpdatePlatformPlanCommand, PlatformPlanAdminDto>
{
    public async Task<PlatformPlanAdminDto> Handle(UpdatePlatformPlanCommand request, CancellationToken cancellationToken)
    {
        var plan = await dbContext.Plans
            .SingleOrDefaultAsync(p => p.Id == request.PlanId, cancellationToken)
            ?? throw NotFoundException.For<Plan>(request.PlanId);

        var oldValues = new
        {
            plan.Name,
            plan.MonthlyPriceVnd,
            plan.YearlyPriceVnd,
            plan.MaxUsers,
            plan.MaxStorageBytes,
            plan.AiMonthlyRequests,
            plan.FeaturesCsv,
            plan.IsActive,
        };

        var featuresCsv = FeatureCatalog.NormalizeCsv(request.Features);
        plan.Update(
            request.Name,
            request.PlanType,
            request.MonthlyPriceVnd,
            request.YearlyPriceVnd,
            request.MonthlyPriceUsd,
            request.YearlyPriceUsd,
            request.TrialDays,
            request.MaxUsers,
            request.MaxStorageBytes,
            request.AiMonthlyRequests,
            featuresCsv,
            request.IsPopular,
            request.IsActive,
            request.DisplayOrder);

        var assignedTenants = await dbContext.Tenants
            .Where(t => t.PlanId == plan.Id)
            .ToListAsync(cancellationToken);

        // Price changes are always grandfathered (never alter already-issued invoices).
        // Limit changes are grandfathered unless explicitly opted in.
        if (request.ApplyLimitsToExistingTenants)
        {
            foreach (var tenant in assignedTenants)
            {
                tenant.UpdateLimits(plan.MaxUsers, plan.MaxStorageBytes);
            }
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformPlanUpdated",
            nameof(Plan),
            plan.Id.ToString(),
            oldValues: JsonSerializer.Serialize(oldValues),
            newValues: JsonSerializer.Serialize(new
            {
                plan.Name,
                plan.MonthlyPriceVnd,
                plan.YearlyPriceVnd,
                plan.MaxUsers,
                plan.MaxStorageBytes,
                plan.AiMonthlyRequests,
                plan.FeaturesCsv,
                plan.IsActive,
                request.ApplyLimitsToExistingTenants,
                AffectedTenants = assignedTenants.Count,
                Reason = request.Reason?.Trim(),
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove(CacheKeys.PublicPlans);
        foreach (var tenant in assignedTenants)
        {
            cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
        }

        return new PlatformPlanAdminDto(
            plan.Id,
            plan.Code,
            plan.Name,
            plan.PlanType,
            plan.MonthlyPriceVnd,
            plan.YearlyPriceVnd,
            plan.MonthlyPriceUsd,
            plan.YearlyPriceUsd,
            plan.TrialDays,
            plan.MaxUsers,
            plan.MaxStorageBytes,
            plan.AiMonthlyRequests,
            plan.GetFeatureSet().OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList(),
            plan.IsPopular,
            plan.IsActive,
            plan.DisplayOrder,
            assignedTenants.Count);
    }
}

public sealed record SetPlatformPlanActiveCommand(Guid PlanId, bool IsActive, string? Reason = null) : IRequest;

internal sealed class SetPlatformPlanActiveCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<SetPlatformPlanActiveCommand>
{
    public async Task Handle(SetPlatformPlanActiveCommand request, CancellationToken cancellationToken)
    {
        var plan = await dbContext.Plans
            .SingleOrDefaultAsync(p => p.Id == request.PlanId, cancellationToken)
            ?? throw NotFoundException.For<Plan>(request.PlanId);

        var oldActive = plan.IsActive;
        plan.SetActive(request.IsActive);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            request.IsActive ? "PlatformPlanActivated" : "PlatformPlanArchived",
            nameof(Plan),
            plan.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { IsActive = oldActive }),
            newValues: JsonSerializer.Serialize(new { plan.IsActive, Reason = request.Reason?.Trim() }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove(CacheKeys.PublicPlans);
    }
}

/* ========================================================================== */
/* 3.2 Per-Tenant Entitlement Overrides                                       */
/* ========================================================================== */

public sealed record TenantEntitlementOverrideDto(
    Guid Id,
    Guid TenantId,
    EntitlementOverrideType OverrideType,
    string? FeatureKey,
    long? NumericValue,
    string Reason,
    DateTimeOffset? ExpiresAt,
    bool IsActive,
    string CreatedByEmail,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RevokedAt);

public sealed record GetTenantEntitlementOverridesQuery(Guid TenantId)
    : IRequest<IReadOnlyList<TenantEntitlementOverrideDto>>;

internal sealed class GetTenantEntitlementOverridesQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetTenantEntitlementOverridesQuery, IReadOnlyList<TenantEntitlementOverrideDto>>
{
    public async Task<IReadOnlyList<TenantEntitlementOverrideDto>> Handle(
        GetTenantEntitlementOverridesQuery request,
        CancellationToken cancellationToken)
    {
        return await dbContext.TenantEntitlementOverrides
            .AsNoTracking()
            .Where(o => o.TenantId == request.TenantId)
            .OrderByDescending(o => o.IsActive)
            .ThenByDescending(o => o.CreatedAt)
            .Select(o => new TenantEntitlementOverrideDto(
                o.Id,
                o.TenantId,
                o.OverrideType,
                o.FeatureKey,
                o.NumericValue,
                o.Reason,
                o.ExpiresAt,
                o.IsActive,
                o.CreatedByEmail,
                o.CreatedAt,
                o.RevokedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateTenantEntitlementOverrideCommand(
    Guid TenantId,
    EntitlementOverrideType OverrideType,
    string? FeatureKey,
    long? NumericValue,
    string Reason,
    DateTimeOffset? ExpiresAt) : IRequest<TenantEntitlementOverrideDto>;

internal sealed class CreateTenantEntitlementOverrideCommandValidator
    : AbstractValidator<CreateTenantEntitlementOverrideCommand>
{
    public CreateTenantEntitlementOverrideCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.OverrideType).IsInEnum();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class CreateTenantEntitlementOverrideCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<CreateTenantEntitlementOverrideCommand, TenantEntitlementOverrideDto>
{
    public async Task<TenantEntitlementOverrideDto> Handle(
        CreateTenantEntitlementOverrideCommand request,
        CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        var ov = TenantEntitlementOverride.Create(
            tenant.Id,
            request.OverrideType,
            request.FeatureKey,
            request.NumericValue,
            request.Reason,
            request.ExpiresAt,
            currentUser.UserId,
            currentUser.Email ?? "superadmin",
            now);

        dbContext.TenantEntitlementOverrides.Add(ov);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantEntitlementOverrideCreated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new
            {
                ov.Id,
                ov.OverrideType,
                ov.FeatureKey,
                ov.NumericValue,
                ov.ExpiresAt,
                ov.Reason,
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);

        return new TenantEntitlementOverrideDto(
            ov.Id,
            ov.TenantId,
            ov.OverrideType,
            ov.FeatureKey,
            ov.NumericValue,
            ov.Reason,
            ov.ExpiresAt,
            ov.IsActive,
            ov.CreatedByEmail,
            ov.CreatedAt,
            ov.RevokedAt);
    }
}

public sealed record RevokeTenantEntitlementOverrideCommand(
    Guid TenantId,
    Guid OverrideId,
    string? Reason = null) : IRequest;

internal sealed class RevokeTenantEntitlementOverrideCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<RevokeTenantEntitlementOverrideCommand>
{
    public async Task Handle(RevokeTenantEntitlementOverrideCommand request, CancellationToken cancellationToken)
    {
        var ov = await dbContext.TenantEntitlementOverrides
            .SingleOrDefaultAsync(o => o.Id == request.OverrideId && o.TenantId == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<TenantEntitlementOverride>(request.OverrideId);

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken);

        var now = timeProvider.GetUtcNow();
        ov.Revoke(now);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantEntitlementOverrideRevoked",
            nameof(Tenant),
            request.TenantId.ToString(),
            oldValues: JsonSerializer.Serialize(new { ov.Id, ov.OverrideType, ov.FeatureKey, ov.NumericValue }),
            newValues: JsonSerializer.Serialize(new { IsActive = false, Reason = request.Reason?.Trim() }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenant is not null)
        {
            cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
        }
    }
}
