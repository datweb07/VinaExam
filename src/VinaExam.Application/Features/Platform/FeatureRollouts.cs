using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Platform;

public sealed record FeatureRolloutDto(string FeatureKey, int Percent, bool IsOff);

public sealed record GetFeatureRolloutsQuery : IRequest<IReadOnlyList<FeatureRolloutDto>>;

internal sealed class GetFeatureRolloutsQueryHandler(IAppDbContext dbContext) : IRequestHandler<GetFeatureRolloutsQuery, IReadOnlyList<FeatureRolloutDto>>
{
    public async Task<IReadOnlyList<FeatureRolloutDto>> Handle(GetFeatureRolloutsQuery request, CancellationToken cancellationToken)
    {
        var json = await dbContext.PlatformSettings.AsNoTracking()
            .Where(s => s.Key == PlatformSettingKeys.FeatureRollouts).Select(s => s.Value).SingleOrDefaultAsync(cancellationToken);
        return FeatureRollout.Parse(json).Select(p => new FeatureRolloutDto(p.Key, p.Value.Percent, p.Value.IsOff)).ToList();
    }
}

/// <summary>Opens a feature to a share of centers, or switches it off for everybody at once.</summary>
public sealed record SetFeatureRolloutCommand(string FeatureKey, int Percent, bool IsOff, string Reason) : IRequest<FeatureRolloutDto>;

internal sealed class SetFeatureRolloutCommandValidator : AbstractValidator<SetFeatureRolloutCommand>
{
    public SetFeatureRolloutCommandValidator()
    {
        RuleFor(x => x.FeatureKey).NotEmpty().Must(k => k is null || FeatureCatalog.IsValidKey(k)).WithMessage("Unknown feature key.")
            .Must(k => k is null || !k.EndsWith(".core", StringComparison.OrdinalIgnoreCase)).WithMessage("Core features cannot be switched off or rolled out.");
        RuleFor(x => x.Percent).InclusiveBetween(0, 100);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class SetFeatureRolloutCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<SetFeatureRolloutCommand, FeatureRolloutDto>
{
    public async Task<FeatureRolloutDto> Handle(SetFeatureRolloutCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var actor = currentUser.Email ?? "superadmin";
        var key = request.FeatureKey.Trim().ToLowerInvariant();
        var setting = await dbContext.PlatformSettings.SingleOrDefaultAsync(s => s.Key == PlatformSettingKeys.FeatureRollouts, cancellationToken);
        var before = setting?.Value;
        var rollouts = FeatureRollout.Parse(before);
        if (request is { Percent: 0, IsOff: false })
        {
            rollouts.Remove(key);
        }
        else
        {
            rollouts[key] = new FeatureRollout(request.Percent, request.IsOff);
        }

        var after = JsonSerializer.Serialize(rollouts);
        if (setting is null)
        {
            dbContext.PlatformSettings.Add(PlatformSetting.Create(PlatformSettingKeys.FeatureRollouts, after, "json", actor, now));
        }
        else
        {
            setting.UpdateValue(after, actor, now);
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId, currentUser.Email, "FeatureRolloutChanged", nameof(PlatformSetting), key,
            oldValues: before, newValues: JsonSerializer.Serialize(new { request.Percent, request.IsOff, Reason = request.Reason.Trim() }),
            currentUser.IpAddress, currentUser.UserAgent, currentUser.TraceId, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        foreach (var tenantId in await dbContext.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken))
        {
            cache.Remove(CacheKeys.TenantEntitlements(tenantId));
        }

        return new FeatureRolloutDto(key, request.Percent, request.IsOff);
    }
}
