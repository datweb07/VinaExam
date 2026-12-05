using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaExam.Api.Auth;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Billing;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Tuition invoices, append-only ledger, VietQR generation, discounts, payments, and refunds.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/invoices")]
[Produces("application/json")]
[Authorize]
public sealed class InvoicesController(ISender sender) : ControllerBase
{
    public sealed record DiscountRequest(decimal Amount, string Reason);

    public sealed record ManualPaymentRequest(decimal Amount, string? ReferenceCode, string? Note);

    public sealed record RefundRequest(decimal Amount, string Reason, string? ReferenceCode);

    /// <summary>Lists invoices (Admin sees all; Students see own; Parents see linked children).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<InvoiceSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<InvoiceSummaryDto>>> GetInvoices(
        [FromQuery] GetInvoicesQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Gets full invoice detail including VietQR payload (if unpaid) and immutable ledger history.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<InvoiceDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvoiceDetailDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetInvoiceByIdQuery(id), cancellationToken));

    /// <summary>Creates a new tuition invoice (Admin only).</summary>
    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<InvoiceDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<InvoiceDetailDto>> Create(
        [FromBody] CreateInvoiceCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id, version = "1" }, created);
    }

    /// <summary>Applies a discount / scholarship to an invoice (appends a Discount ledger entry).</summary>
    [HttpPost("{id:guid}/discount")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<InvoiceDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<InvoiceDetailDto>> ApplyDiscount(
        Guid id,
        [FromBody] DiscountRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ApplyInvoiceDiscountCommand(id, request.Amount, request.Reason), cancellationToken));

    /// <summary>Records a manual cash/bank payment (supports partial payments).</summary>
    [HttpPost("{id:guid}/payments")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<InvoiceDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvoiceDetailDto>> RecordPayment(
        Guid id,
        [FromBody] ManualPaymentRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new RecordManualPaymentCommand(id, request.Amount, request.ReferenceCode, request.Note),
            cancellationToken));

    /// <summary>Records a partial or full refund (appends a Refund ledger entry).</summary>
    [HttpPost("{id:guid}/refunds")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType<InvoiceDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<InvoiceDetailDto>> RecordRefund(
        Guid id,
        [FromBody] RefundRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new RecordRefundCommand(id, request.Amount, request.Reason, request.ReferenceCode),
            cancellationToken));
}
