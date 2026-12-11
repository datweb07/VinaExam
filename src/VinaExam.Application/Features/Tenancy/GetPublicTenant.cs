using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Tenancy;

public sealed record PublicTenantInfoDto(
    Guid Id,
    string Slug,
    string Name,
    TenantStatus Status,
    string? LogoUrl,
    string? AccentColor,
    string Timezone,
    string DefaultLocale,
    bool AllowSelfRegistration,
    bool GoogleLoginEnabled);

public sealed record GetPublicTenantBySlugQuery(string Slug) : IRequest<PublicTenantInfoDto>;

internal sealed class GetPublicTenantBySlugQueryHandler(
    IAppDbContext dbContext,
    ICacheService cache,
    IOptions<CacheOptions> cacheOptions,
    IOptions<GoogleOptions> googleOptions)
    : IRequestHandler<GetPublicTenantBySlugQuery, PublicTenantInfoDto>
{
    public async Task<PublicTenantInfoDto> Handle(
        GetPublicTenantBySlugQuery request,
        CancellationToken cancellationToken)
    {
        var normalized = string.IsNullOrWhiteSpace(request.Slug)
            ? Tenant.DefaultTenantSlug
            : request.Slug.Trim().ToLowerInvariant();

        return await cache.GetOrCreateAsync(
            CacheKeys.TenantPublicBranding(normalized),
            async ct => await dbContext.Tenants
                .AsNoTracking()
                .Where(t => t.Slug == normalized)
                .Select(t => new PublicTenantInfoDto(
                    t.Id,
                    t.Slug,
                    t.Name,
                    t.Status,
                    t.LogoUrl,
                    t.AccentColor,
                    t.Timezone,
                    t.DefaultLocale,
                    t.AllowSelfRegistration,
                    t.AllowGoogleLogin && t.Status == TenantStatus.Active
                        && t.Slug != "platform" && googleOptions.Value.IsConfigured))
                .SingleOrDefaultAsync(ct)
                ?? throw new NotFoundException($"Organization '{normalized}' was not found."),
            TimeSpan.FromSeconds(cacheOptions.Value.PublicTenantTtlSeconds),
            cancellationToken);
    }
}
