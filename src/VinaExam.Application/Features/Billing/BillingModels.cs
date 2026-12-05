using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Billing;

namespace VinaExam.Application.Features.Billing;

public sealed record LedgerEntryDto(
    Guid Id,
    LedgerEntryType Type,
    decimal Amount,
    decimal SignedAmount,
    string IdempotencyKey,
    string? ExternalTransactionId,
    string? Note,
    DateTimeOffset OccurredAt);

public sealed record InvoiceSummaryDto(
    Guid Id,
    string InvoiceCode,
    Guid StudentId,
    string StudentName,
    Guid? ClassGroupId,
    string Description,
    decimal OriginalAmount,
    decimal DiscountAmount,
    decimal NetAmount,
    decimal PaidAmount,
    decimal RefundedAmount,
    decimal BalanceDue,
    DateOnly DueDate,
    InvoiceStatus Status,
    DateTimeOffset CreatedAt);

public sealed record InvoiceDetailDto(
    Guid Id,
    string InvoiceCode,
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    Guid? ClassGroupId,
    string Description,
    decimal OriginalAmount,
    decimal DiscountAmount,
    decimal NetAmount,
    decimal PaidAmount,
    decimal RefundedAmount,
    decimal BalanceDue,
    DateOnly DueDate,
    InvoiceStatus Status,
    DateTimeOffset CreatedAt,
    VietQrPayload? VietQr,
    IReadOnlyList<LedgerEntryDto> LedgerEntries);
