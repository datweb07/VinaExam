using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Api.Controllers.V1;

/// <summary>
/// Platform SaaS subscription checkout (VietQR), invoice history, printable receipts,
/// and SuperAdmin manual reconciliation. Accessible to Center Admins even when a tenant is <c>Locked</c>.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/platform-billing")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class PlatformBillingController(ISender sender) : ControllerBase
{
    public sealed record ManualConfirmBody(
        string? Note,
        string? BankTransactionRef = null,
        string? IdempotencyKey = null);

    [HttpPost("checkout")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<PlatformSubscriptionInvoiceDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformSubscriptionInvoiceDto>> CreateCheckout(
        [FromBody] CreateSubscriptionCheckoutCommand command,
        CancellationToken cancellationToken)
    {
        var invoice = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, invoice);
    }

    [HttpGet("invoices")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<IReadOnlyList<PlatformSubscriptionInvoiceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformSubscriptionInvoiceDto>>> GetTenantInvoices(
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTenantSubscriptionInvoicesQuery(), cancellationToken));

    [HttpGet("invoices/{id:guid}/receipt")]
    [Authorize]
    [Produces("text/html")]
    [ProducesResponseType<string>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReceipt(Guid id, CancellationToken cancellationToken)
    {
        var html = await sender.Send(new GetSubscriptionReceiptQuery(id), cancellationToken);
        return Content(html, "text/html; charset=utf-8");
    }

    [HttpGet("admin/invoices")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<IReadOnlyList<PlatformSubscriptionInvoiceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformSubscriptionInvoiceDto>>> GetAllPlatformInvoices(
        [FromQuery] PlatformInvoiceStatus? status = null,
        [FromQuery] Guid? tenantId = null,
        [FromQuery] string? search = null,
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(
            new GetPlatformSubscriptionInvoicesQuery(status, tenantId, search, fromUtc, toUtc),
            cancellationToken));

    [HttpPost("admin/invoices/{id:guid}/confirm")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<PlatformSubscriptionInvoiceDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformSubscriptionInvoiceDto>> ManualConfirm(
        Guid id,
        [FromBody] ManualConfirmBody? body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new ManualConfirmPlatformInvoiceCommand(
                id,
                body?.Note,
                body?.BankTransactionRef,
                Request.ResolveIdempotencyKey(body?.IdempotencyKey)),
            cancellationToken));
}
