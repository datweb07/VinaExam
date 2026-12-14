using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Platform;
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

    public sealed record CancelInvoiceBody(string Reason, bool NotifyTenant = true);

    public sealed record RecordAdjustmentBody(
        PlatformInvoiceAdjustmentType AdjustmentType,
        decimal AmountVnd,
        string Reason,
        string? ReferenceCode = null);

    public sealed record SetCouponActiveBody(bool IsActive);

    public sealed record ReconcileWebhookBody(Guid InvoiceId, string? Reason = null);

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

    [HttpGet("invoices/{id:guid}/receipt.pdf")]
    [Authorize]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReceiptPdf(Guid id, CancellationToken cancellationToken)
    {
        var pdf = await sender.Send(new GetSubscriptionReceiptPdfQuery(id), cancellationToken);
        return File(pdf, "application/pdf", $"vinaexam-receipt-{id:N}.pdf");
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

    [HttpPost("admin/invoices")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<PlatformSubscriptionInvoiceDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformSubscriptionInvoiceDto>> CreateManualInvoice(
        [FromBody] CreateManualPlatformInvoiceCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("admin/invoices/{id:guid}/cancel")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<PlatformSubscriptionInvoiceDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformSubscriptionInvoiceDto>> CancelInvoice(
        Guid id,
        [FromBody] CancelInvoiceBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new CancelPlatformInvoiceCommand(id, body.Reason, body.NotifyTenant), cancellationToken));

    [HttpGet("admin/invoices/{id:guid}/adjustments")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<IReadOnlyList<PlatformInvoiceAdjustmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformInvoiceAdjustmentDto>>> GetInvoiceAdjustments(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformInvoiceAdjustmentsQuery(id), cancellationToken));

    [HttpPost("admin/invoices/{id:guid}/adjustments")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<PlatformInvoiceAdjustmentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformInvoiceAdjustmentDto>> RecordInvoiceAdjustment(
        Guid id,
        [FromBody] RecordAdjustmentBody body,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new RecordPlatformInvoiceAdjustmentCommand(id, body.AdjustmentType, body.AmountVnd, body.Reason, body.ReferenceCode),
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("admin/coupons")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<IReadOnlyList<PlatformCouponDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformCouponDto>>> GetCoupons(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformCouponsQuery(), cancellationToken));

    [HttpPost("admin/coupons")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<PlatformCouponDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlatformCouponDto>> CreateCoupon(
        [FromBody] CreatePlatformCouponCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("admin/coupons/{id:guid}/active")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetCouponActive(
        Guid id,
        [FromBody] SetCouponActiveBody body,
        CancellationToken cancellationToken)
    {
        await sender.Send(new SetPlatformCouponActiveCommand(id, body.IsActive), cancellationToken);
        return NoContent();
    }

    [HttpGet("admin/webhooks")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<IReadOnlyList<PlatformWebhookEventDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformWebhookEventDto>>> GetWebhookEvents(
        [FromQuery] PlatformWebhookOutcome? outcome = null,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetPlatformWebhookEventsQuery(outcome, search), cancellationToken));

    [HttpPost("admin/webhooks/{id:guid}/reconcile")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<PlatformSubscriptionInvoiceDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformSubscriptionInvoiceDto>> ReconcileWebhook(
        Guid id,
        [FromBody] ReconcileWebhookBody body,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ReconcilePlatformWebhookEventCommand(id, body.InvoiceId, body.Reason), cancellationToken));

    [HttpGet("admin/dunning")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<IReadOnlyList<PlatformDunningQueueItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlatformDunningQueueItemDto>>> GetDunningQueue(
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatformDunningQueueQuery(), cancellationToken));

    [HttpGet("admin/revenue-report")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [ProducesResponseType<PlatformRevenueReportDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlatformRevenueReportDto>> GetRevenueReport(
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetPlatformRevenueReportQuery(fromUtc, toUtc), cancellationToken));

    [HttpGet("admin/revenue-report/export.csv")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportRevenueReportCsv(
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        CancellationToken cancellationToken = default)
    {
        var bytes = await sender.Send(new ExportPlatformRevenueReportCsvQuery(fromUtc, toUtc), cancellationToken);
        return File(bytes, "text/csv; charset=utf-8", $"vinaexam-revenue-{DateTimeOffset.UtcNow:yyyyMMdd}.csv");
    }
}
