using System.Text.RegularExpressions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Tenancy;

public sealed record TenantSettingsDto(
    Guid Id,
    string Name,
    string Slug,
    string? LogoUrl,
    string? AccentColor,
    string Timezone,
    string DefaultLocale,
    string? ContactEmail,
    string? ContactPhone,
    string? FromName,
    string? VietQrBankCode,
    string? VietQrAccountNumber,
    string? VietQrAccountName,
    string? VietQrTemplate,
    bool HasSePayApiKey,
    bool AllowGoogleLogin);

public sealed record GetTenantSettingsQuery : IRequest<TenantSettingsDto>;

internal sealed class GetTenantSettingsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<GetTenantSettingsQuery, TenantSettingsDto>
{
    public async Task<TenantSettingsDto> Handle(GetTenantSettingsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        return MapSettings(tenant);
    }

    internal static TenantSettingsDto MapSettings(Tenant t) =>
        new(
            t.Id,
            t.Name,
            t.Slug,
            t.LogoUrl,
            t.AccentColor,
            t.Timezone,
            t.DefaultLocale,
            t.ContactEmail,
            t.ContactPhone,
            t.FromName,
            t.VietQrBankCode,
            t.VietQrAccountNumber,
            t.VietQrAccountName,
            t.VietQrTemplate,
            HasSePayApiKey: !string.IsNullOrWhiteSpace(t.SePayApiKeyEncrypted),
            AllowGoogleLogin: t.AllowGoogleLogin);
}

public sealed record UpdateTenantGoogleLoginCommand(bool Enabled) : IRequest<TenantSettingsDto>;

internal sealed class UpdateTenantGoogleLoginCommandHandler(
    IAppDbContext dbContext, ITenantContext tenantContext, ICacheService cache)
    : IRequestHandler<UpdateTenantGoogleLoginCommand, TenantSettingsDto>
{
    public async Task<TenantSettingsDto> Handle(UpdateTenantGoogleLoginCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants.SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);
        tenant.SetGoogleLoginEnabled(request.Enabled);
        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
        return GetTenantSettingsQueryHandler.MapSettings(tenant);
    }
}

public sealed record UpdateTenantBrandingCommand(
    string Name,
    string? LogoUrl,
    string? AccentColor,
    string Timezone,
    string DefaultLocale,
    string? ContactEmail,
    string? ContactPhone,
    string? FromName) : IRequest<TenantSettingsDto>;

internal sealed partial class UpdateTenantBrandingCommandValidator : AbstractValidator<UpdateTenantBrandingCommand>
{
    [GeneratedRegex("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled)]
    private static partial Regex HexColorRegex();

    public UpdateTenantBrandingCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.LogoUrl).MaximumLength(500);
        RuleFor(x => x.Timezone).NotEmpty().MaximumLength(64);
        RuleFor(x => x.DefaultLocale).Must(l => l is "vi" or "en");
        RuleFor(x => x.FromName).MaximumLength(120);
        When(x => !string.IsNullOrWhiteSpace(x.AccentColor), () =>
            RuleFor(x => x.AccentColor!).Must(c => HexColorRegex().IsMatch(c.Trim()))
                .WithMessage("AccentColor must be a 6-digit hex color like #134BCE."));
    }
}

internal sealed class UpdateTenantBrandingCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache) : IRequestHandler<UpdateTenantBrandingCommand, TenantSettingsDto>
{
    public async Task<TenantSettingsDto> Handle(UpdateTenantBrandingCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        tenant.UpdateBranding(
            request.Name,
            request.LogoUrl,
            request.AccentColor,
            request.Timezone,
            request.DefaultLocale,
            request.ContactEmail,
            request.ContactPhone,
            request.FromName);

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
        return GetTenantSettingsQueryHandler.MapSettings(tenant);
    }
}

public sealed record UpdateTenantPaymentConfigCommand(
    string? VietQrBankCode,
    string? VietQrAccountNumber,
    string? VietQrAccountName,
    string? VietQrTemplate,
    string? SePayApiKey = null,
    bool ClearSePayApiKey = false) : IRequest<TenantSettingsDto>;

internal sealed class UpdateTenantPaymentConfigCommandValidator : AbstractValidator<UpdateTenantPaymentConfigCommand>
{
    public UpdateTenantPaymentConfigCommandValidator()
    {
        RuleFor(x => x.VietQrBankCode).MaximumLength(32);
        RuleFor(x => x.VietQrAccountNumber).MaximumLength(64);
        RuleFor(x => x.VietQrAccountName).MaximumLength(200);
        RuleFor(x => x.VietQrTemplate).MaximumLength(32);
        RuleFor(x => x.SePayApiKey).MaximumLength(256);
    }
}

internal sealed class UpdateTenantPaymentConfigCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ITenantSecretProtector secretProtector,
    ICacheService cache) : IRequestHandler<UpdateTenantPaymentConfigCommand, TenantSettingsDto>
{
    public async Task<TenantSettingsDto> Handle(
        UpdateTenantPaymentConfigCommand request,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        string? encryptedSecret = null;
        if (request.ClearSePayApiKey)
        {
            encryptedSecret = string.Empty;
        }
        else if (!string.IsNullOrWhiteSpace(request.SePayApiKey))
        {
            encryptedSecret = secretProtector.Protect(request.SePayApiKey);
        }

        tenant.UpdatePaymentConfig(
            request.VietQrBankCode,
            request.VietQrAccountNumber,
            request.VietQrAccountName,
            request.VietQrTemplate,
            encryptedSecret);

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
        return GetTenantSettingsQueryHandler.MapSettings(tenant);
    }
}
