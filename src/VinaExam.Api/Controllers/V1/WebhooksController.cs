using System.Security.Cryptography;
using System.Text;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Tenancy;
using VinaExam.Infrastructure.Billing;

namespace VinaExam.Api.Controllers.V1;

/// <summary>External payment gateway webhooks (SePay bank transfer auto-reconciliation).</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/webhooks")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.WebhookPolicyName)]
public sealed class WebhooksController(
    ISender sender,
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ITenantSecretProtector secretProtector,
    IOptions<BillingOptions> billingOptions,
    IOptions<PlatformBillingOptions> platformBillingOptions,
    VinaExamMetrics metrics) : ControllerBase
{
    /// <summary>Payload shape sent by SePay when an incoming bank transfer occurs.</summary>
    public sealed record SePayWebhookPayload(
        string Id,
        string? Gateway,
        DateTimeOffset? TransactionDate,
        string? AccountNumber,
        string Content,
        string? TransferType,
        decimal TransferAmount,
        string? ReferenceCode);

    /// <summary>
    /// Legacy default-tenant SePay webhook endpoint (kept for backwards compatibility; routes to <c>default</c> tenant).
    /// </summary>
    [HttpPost("sepay")]
    [AllowAnonymous]
    [ProducesResponseType<SePayWebhookResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<ActionResult<SePayWebhookResult>> ReceiveSePay(
        [FromBody] SePayWebhookPayload payload,
        CancellationToken cancellationToken) =>
        ReceiveSePayForTenant(Tenant.DefaultTenantSlug, payload, cancellationToken);

    /// <summary>
    /// Platform-level SePay webhook endpoint for SaaS subscription payments (<c>SUB...</c> reference codes).
    /// Authenticates against <c>PlatformBilling:SePayApiKey</c> (falling back to <c>Billing:SePayApiKey</c>),
    /// reconciles the matching <see cref="PlatformSubscriptionInvoice"/>, and auto-activates/unlocks the tenant plan.
    /// </summary>
    [HttpPost("sepay/platform")]
    [AllowAnonymous]
    [ProducesResponseType<PlatformSePayWebhookResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PlatformSePayWebhookResult>> ReceivePlatformSePay(
        [FromBody] SePayWebhookPayload payload,
        CancellationToken cancellationToken)
    {
        var expectedKey = string.IsNullOrWhiteSpace(platformBillingOptions.Value.SePayApiKey)
            ? billingOptions.Value.SePayApiKey
            : platformBillingOptions.Value.SePayApiKey;

        if (!IsValidSePayApiKey(Request.Headers.Authorization.ToString(), expectedKey))
        {
            metrics.RecordWebhookResult("platform", succeeded: false);
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Invalid platform webhook API key.",
            });
        }

        if (!string.IsNullOrWhiteSpace(payload.TransferType)
            && !string.Equals(payload.TransferType, "in", StringComparison.OrdinalIgnoreCase))
        {
            return Ok(new PlatformSePayWebhookResult(false, false, null, false, "Ignored outgoing transfer."));
        }

        tenantContext.ClearTenant();
        var externalId = !string.IsNullOrWhiteSpace(payload.ReferenceCode) ? payload.ReferenceCode : payload.Id;
        var result = await sender.Send(
            new ProcessPlatformSePayWebhookCommand(
                externalId,
                payload.TransferAmount,
                payload.Content,
                payload.Gateway,
                payload.TransactionDate,
                payload.AccountNumber),
            cancellationToken);

        metrics.RecordWebhookResult("platform", succeeded: true);
        return Ok(result);
    }

    /// <summary>
    /// Tenant-scoped SePay webhook endpoint. Resolves the tenant by <paramref name="tenantSlug"/>,
    /// authenticates against that tenant's encrypted SePay API key (constant-time), and reconciles
    /// only invoices belonging to that tenant.
    /// </summary>
    [HttpPost("sepay/{tenantSlug}")]
    [AllowAnonymous]
    [ProducesResponseType<SePayWebhookResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SePayWebhookResult>> ReceiveSePayForTenant(
        string tenantSlug,
        [FromBody] SePayWebhookPayload payload,
        CancellationToken cancellationToken)
    {
        var normalizedSlug = string.IsNullOrWhiteSpace(tenantSlug)
            ? Tenant.DefaultTenantSlug
            : tenantSlug.Trim().ToLowerInvariant();

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Slug == normalizedSlug, cancellationToken);

        if (tenant is null || !tenant.IsActive)
        {
            metrics.RecordWebhookResult("tenant", succeeded: false);
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Invalid organization or webhook API key.",
            });
        }

        var expectedKey = secretProtector.Unprotect(tenant.SePayApiKeyEncrypted);
        if (string.IsNullOrWhiteSpace(expectedKey)
            && string.Equals(tenant.Slug, Tenant.DefaultTenantSlug, StringComparison.OrdinalIgnoreCase))
        {
            expectedKey = billingOptions.Value.SePayApiKey;
        }

        if (!IsValidSePayApiKey(Request.Headers.Authorization.ToString(), expectedKey ?? string.Empty))
        {
            metrics.RecordWebhookResult("tenant", succeeded: false);
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Invalid webhook API key.",
            });
        }

        tenantContext.SetTenant(tenant.Id, tenant.Slug);

        // Only reconcile incoming ("in") transfers; ignore outgoing transfers if present.
        if (!string.IsNullOrWhiteSpace(payload.TransferType)
            && !string.Equals(payload.TransferType, "in", StringComparison.OrdinalIgnoreCase))
        {
            return Ok(new SePayWebhookResult(false, false, null, "Ignored outgoing transfer."));
        }

        var externalId = !string.IsNullOrWhiteSpace(payload.ReferenceCode) ? payload.ReferenceCode : payload.Id;
        var result = await sender.Send(
            new SePayWebhookCommand(
                externalId,
                payload.TransferAmount,
                payload.Content,
                payload.Gateway,
                payload.AccountNumber,
                payload.TransactionDate),
            cancellationToken);

        metrics.RecordWebhookResult("tenant", succeeded: true);
        return Ok(result);
    }

    private static bool IsValidSePayApiKey(string authorizationHeader, string expectedKey)
    {
        if (string.IsNullOrWhiteSpace(expectedKey) || string.IsNullOrWhiteSpace(authorizationHeader))
        {
            return false;
        }

        const string prefix = "Apikey ";
        if (!authorizationHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var provided = authorizationHeader[prefix.Length..].Trim();
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
        return providedBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}
