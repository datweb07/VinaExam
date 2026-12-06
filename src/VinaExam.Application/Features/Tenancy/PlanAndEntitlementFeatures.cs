using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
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

internal sealed class GetPublicPlansQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPublicPlansQuery, IReadOnlyList<PublicPlanDto>>
{
    public async Task<IReadOnlyList<PublicPlanDto>> Handle(
        GetPublicPlansQuery request,
        CancellationToken cancellationToken)
    {
        var plans = await dbContext.Plans
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(cancellationToken);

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
    }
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

public sealed record ExtendTenantTrialCommand(Guid TenantId, int AdditionalDays) : IRequest;

internal sealed class ExtendTenantTrialCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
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
            newValues: JsonSerializer.Serialize(new { tenant.TrialEndsAt, tenant.Status, request.AdditionalDays }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record UnlockTenantCommand(Guid TenantId, string? Reason = null) : IRequest;

internal sealed class UnlockTenantCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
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
    }
}

public sealed record SetTenantPreventAutoPurgeCommand(Guid TenantId, bool PreventAutoPurge) : IRequest;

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

        tenant.SetPreventAutoPurge(request.PreventAutoPurge);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantPurgeHoldUpdated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { tenant.PreventAutoPurge }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
