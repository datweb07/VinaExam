using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Billing;
using VinaExam.Domain.Operations;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Tuition invoices, append-only ledger, VietQR generation, discounts, payments, and refunds.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/invoices")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class InvoicesController(ISender sender) : ControllerBase
{
    public sealed record DiscountRequest(decimal Amount, string Reason);

    public sealed record ManualPaymentRequest(decimal Amount, string? ReferenceCode, string? Note);

    public sealed record RefundRequest(decimal Amount, string Reason, string? ReferenceCode);

    /// <summary>Lists invoices (Admin sees all; Students see own; Parents see linked children).</summary>
    [HttpGet]
    [CenterScope(StaffPermissions.FinanceInvoicesRead)]
    [ConditionalETag]
    [ProducesResponseType<PagedResult<InvoiceSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<PagedResult<InvoiceSummaryDto>>> GetInvoices(
        [FromQuery] GetInvoicesQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Gets full invoice detail including VietQR payload (if unpaid) and immutable ledger history.</summary>
    [HttpGet("{id:guid}")]
    [CenterScope(StaffPermissions.FinanceInvoicesRead)]
    [ProducesResponseType<InvoiceDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvoiceDetailDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetInvoiceByIdQuery(id), cancellationToken));

    /// <summary>PDF receipt for one recorded payment, for the payer or finance staff.</summary>
    [HttpGet("{id:guid}/payments/{entryId:guid}/receipt.pdf")]
    [CenterScope(StaffPermissions.FinanceInvoicesRead)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    public async Task<IActionResult> GetReceipt(Guid id, Guid entryId, CancellationToken cancellationToken)
    {
        var file = await sender.Send(new GetTuitionReceiptQuery(id, entryId), cancellationToken);
        return File(file.Content, "application/pdf", file.FileName);
    }

    /// <summary>Creates a new tuition invoice (Admin only).</summary>
    [HttpPost]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite)]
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
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite)]
    [ProducesResponseType<InvoiceDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<InvoiceDetailDto>> ApplyDiscount(
        Guid id,
        [FromBody] DiscountRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ApplyInvoiceDiscountCommand(id, request.Amount, request.Reason), cancellationToken));

    /// <summary>Records a manual cash/bank payment (supports partial payments).</summary>
    [HttpPost("{id:guid}/payments")]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite)]
    [ProducesResponseType<InvoiceDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvoiceDetailDto>> RecordPayment(
        Guid id,
        [FromBody] ManualPaymentRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new RecordManualPaymentCommand(id, request.Amount, request.ReferenceCode, request.Note),
            cancellationToken));

    public sealed record CreateInstallmentPlanRequest(int InstallmentCount, DateOnly FirstDueDate, int IntervalDays = 30);

    public sealed record SubmitRefundApprovalRequest(decimal Amount, string Reason);

    public sealed record ResolveRefundApprovalRequest(bool Approve, string? ReviewNote);

    /// <summary>Records a partial or full refund (appends a Refund ledger entry).</summary>
    [HttpPost("{id:guid}/refunds")]
    [RequireStaffPermission(StaffPermissions.FinanceRefundsApprove)]
    [ProducesResponseType<InvoiceDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<InvoiceDetailDto>> RecordRefund(
        Guid id,
        [FromBody] RefundRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new RecordRefundCommand(id, request.Amount, request.Reason, request.ReferenceCode),
            cancellationToken));

    /// <summary>Gets the financial dashboard summary (billed, collected, net revenue, outstanding, monthly &amp; by-class breakdown).</summary>
    [HttpGet("financial-summary")]
    [RequireStaffPermission(StaffPermissions.FinanceInvoicesRead)]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    [ConditionalETag]
    [ProducesResponseType<FinancialSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<FinancialSummaryDto>> GetFinancialSummary(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetFinancialSummaryQuery(), cancellationToken));

    /// <summary>Keyset-paginated append-only financial ledger entries (Admin only).</summary>
    [HttpGet("ledger")]
    [RequireStaffPermission(StaffPermissions.FinanceLedgerRead)]
    [ConditionalETag]
    [ProducesResponseType<KeysetPageResult<LedgerStreamItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<KeysetPageResult<LedgerStreamItemDto>>> GetLedger(
        [FromQuery] GetLedgerEntriesQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Gets installment schedule items for an invoice.</summary>
    [HttpGet("{id:guid}/installments")]
    [CenterScope(StaffPermissions.FinanceInvoicesRead)]
    [ProducesResponseType<IReadOnlyList<InvoiceInstallmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<InvoiceInstallmentDto>>> GetInstallments(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetInvoiceInstallmentsQuery(id), cancellationToken));

    /// <summary>Generates an N-installment payment plan for an unpaid invoice (Admin only).</summary>
    [HttpPost("{id:guid}/installments")]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite)]
    [ProducesResponseType<IReadOnlyList<InvoiceInstallmentDto>>(StatusCodes.Status201Created)]
    public async Task<ActionResult<IReadOnlyList<InvoiceInstallmentDto>>> CreateInstallmentPlan(
        Guid id,
        [FromBody] CreateInstallmentPlanRequest request,
        CancellationToken cancellationToken)
    {
        var items = await sender.Send(
            new CreateInstallmentPlanCommand(id, request.InstallmentCount, request.FirstDueDate, request.IntervalDays),
            cancellationToken);
        return Created($"/api/v1/invoices/{id}/installments", items);
    }

    /// <summary>Lists refund approval requests (Admin only).</summary>
    [HttpGet("refund-requests")]
    [RequireStaffPermission(StaffPermissions.FinanceRefundsApprove)]
    [ProducesResponseType<IReadOnlyList<RefundApprovalRequestDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RefundApprovalRequestDto>>> GetRefundRequests(
        [FromQuery] Domain.Billing.RefundRequestStatus? status,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetRefundApprovalRequestsQuery(status), cancellationToken));

    /// <summary>Submits a refund approval request for an invoice.</summary>
    [HttpPost("{id:guid}/refund-requests")]
    [ProducesResponseType<RefundApprovalRequestDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<RefundApprovalRequestDto>> SubmitRefundRequest(
        Guid id,
        [FromBody] SubmitRefundApprovalRequest request,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(
            new SubmitRefundApprovalRequestCommand(id, request.Amount, request.Reason),
            cancellationToken);
        return Created($"/api/v1/invoices/refund-requests/{created.Id}", created);
    }

    /// <summary>Approves or rejects a refund request. Approval appends an immutable Refund ledger entry.</summary>
    [HttpPost("refund-requests/{requestId:guid}/resolve")]
    [RequireStaffPermission(StaffPermissions.FinanceRefundsApprove)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResolveRefundRequest(
        Guid requestId,
        [FromBody] ResolveRefundApprovalRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(new ResolveRefundApprovalRequestCommand(requestId, request.Approve, request.ReviewNote), cancellationToken);
        return NoContent();
    }

    // --- Phase 24 (A5): Coupons, Class Batch Invoicing, Counter Cash Payments & Aging Receivables ---

    public sealed record ApplyCouponRequest(string CouponCode);

    public sealed record CashPaymentRequest(
        decimal Amount,
        Domain.Billing.CashPaymentMethod PaymentMethod,
        string? Note = null,
        string? IdempotencyKey = null);

    /// <summary>Lists all discount coupons and scholarship codes (Admin only).</summary>
    [HttpGet("coupons")]
    [RequireStaffPermission(StaffPermissions.FinanceInvoicesRead)]
    [ProducesResponseType<IReadOnlyList<DiscountCouponDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DiscountCouponDto>>> GetCoupons(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetDiscountCouponsQuery(), cancellationToken));

    /// <summary>Creates a new discount coupon or scholarship code (Admin only).</summary>
    [HttpPost("coupons")]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite)]
    [ProducesResponseType<DiscountCouponDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DiscountCouponDto>> CreateCoupon(
        [FromBody] CreateDiscountCouponCommand command,
        CancellationToken cancellationToken)
    {
        var created = await sender.Send(command, cancellationToken);
        return Created($"/api/v1/invoices/coupons/{created.Id}", created);
    }

    /// <summary>Deactivates a discount coupon (Admin only).</summary>
    [HttpDelete("coupons/{couponId:guid}")]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCoupon(Guid couponId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteDiscountCouponCommand(couponId), cancellationToken);
        return NoContent();
    }

    /// <summary>Applies a discount coupon to an invoice, posting an immutable Discount ledger entry (Admin only).</summary>
    [HttpPost("{id:guid}/apply-coupon")]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite)]
    [ProducesResponseType<object>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ApplyCoupon(
        Guid id,
        [FromBody] ApplyCouponRequest request,
        CancellationToken cancellationToken)
    {
        var discount = await sender.Send(new ApplyCouponToInvoiceCommand(id, request.CouponCode), cancellationToken);
        return Ok(new { invoiceId = id, discountAmount = discount });
    }

    /// <summary>Batch-generates tuition invoices for all active students in a class (idempotent, Admin only).</summary>
    [HttpPost("generate-for-class")]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite)]
    [ProducesResponseType<GenerateClassInvoicesResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<GenerateClassInvoicesResultDto>> GenerateForClass(
        [FromBody] GenerateClassInvoicesCommand command,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    /// <summary>Records a counter cash/bank/card payment with an auto-generated receipt number (idempotent, Admin only).</summary>
    [HttpPost("{id:guid}/cash-payment")]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite)]
    [ProducesResponseType<CashPaymentReceiptDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CashPaymentReceiptDto>> RecordCashPayment(
        Guid id,
        [FromBody] CashPaymentRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new RecordCashPaymentCommand(
                id,
                request.Amount,
                request.PaymentMethod,
                request.Note,
                Request.ResolveIdempotencyKey(request.IdempotencyKey)),
            cancellationToken));

    /// <summary>Returns receivable aging report grouped into 4 overdue buckets (Admin only).</summary>
    [HttpGet("aging-report")]
    [RequireStaffPermission(StaffPermissions.FinanceInvoicesRead)]
    [ConditionalETag]
    [ProducesResponseType<AgingReceivablesReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<ActionResult<AgingReceivablesReportDto>> GetAgingReport(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAgingReceivablesReportQuery(), cancellationToken));
}
