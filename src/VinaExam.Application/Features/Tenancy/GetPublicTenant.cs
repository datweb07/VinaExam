using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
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
    bool AllowSelfRegistration);

public sealed record GetPublicTenantBySlugQuery(string Slug) : IRequest<PublicTenantInfoDto>;

internal sealed class GetPublicTenantBySlugQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPublicTenantBySlugQuery, PublicTenantInfoDto>
{
    public async Task<PublicTenantInfoDto> Handle(
        GetPublicTenantBySlugQuery request,
        CancellationToken cancellationToken)
    {
        var normalized = string.IsNullOrWhiteSpace(request.Slug)
            ? Tenant.DefaultTenantSlug
            : request.Slug.Trim().ToLowerInvariant();

        return await dbContext.Tenants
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
                t.AllowSelfRegistration))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Organization '{normalized}' was not found.");
    }
}
