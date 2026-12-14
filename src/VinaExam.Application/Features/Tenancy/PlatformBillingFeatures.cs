using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Email;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Tenancy;

public sealed record PlatformSubscriptionInvoiceDto(
    Guid Id,
    Guid TenantId,
    string? TenantName,
    string? TenantSlug,
    string InvoiceCode,
    Guid PlanId,
    string PlanCode,
    string PlanName,
    PlatformBillingCycle BillingCycle,
    decimal AmountVnd,
    decimal PaidAmountVnd,
    decimal RemainingAmountVnd,
    PlatformInvoiceStatus Status,
    string QrImageUrl,
    string BankCode,
    string AccountNumber,
    string AccountName,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? PaidAt,
    string? ExternalTransactionId,
    string? PaymentGateway,
    string? Notes,
    DateTimeOffset CreatedAt);

public sealed record CreateSubscriptionCheckoutCommand(
    string PlanCode,
    PlatformBillingCycle BillingCycle,
    string? CouponCode = null) : IRequest<PlatformSubscriptionInvoiceDto>;

public sealed record GetTenantSubscriptionInvoicesQuery : IRequest<IReadOnlyList<PlatformSubscriptionInvoiceDto>>;

public sealed record GetSubscriptionReceiptQuery(Guid InvoiceId) : IRequest<string>;

public sealed record GetSubscriptionReceiptPdfQuery(Guid InvoiceId) : IRequest<byte[]>;

public sealed record ProcessPlatformSePayWebhookCommand(
    string ExternalTransactionId,
    decimal TransferAmount,
    string Content,
    string? Gateway,
    DateTimeOffset? TransactionDate,
    string? AccountNumber = null) : IRequest<PlatformSePayWebhookResult>;

public sealed record PlatformSePayWebhookResult(
    bool Processed,
    bool AlreadyProcessed,
    string? InvoiceCode,
    bool PlanActivated,
    string Message);

public sealed record GetPlatformSubscriptionInvoicesQuery(
    PlatformInvoiceStatus? Status = null,
    Guid? TenantId = null,
    string? Search = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null) : IRequest<IReadOnlyList<PlatformSubscriptionInvoiceDto>>;

public sealed record ManualConfirmPlatformInvoiceCommand(
    Guid InvoiceId,
    string? Note = null,
    string? BankTransactionRef = null,
    string? IdempotencyKey = null) : IRequest<PlatformSubscriptionInvoiceDto>;

internal sealed class CreateSubscriptionCheckoutCommandValidator : AbstractValidator<CreateSubscriptionCheckoutCommand>
{
    public CreateSubscriptionCheckoutCommandValidator()
    {
        RuleFor(x => x.PlanCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.BillingCycle).IsInEnum();
    }
}

internal sealed class CreateSubscriptionCheckoutCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    IVietQrService vietQrService,
    TimeProvider timeProvider) : IRequestHandler<CreateSubscriptionCheckoutCommand, PlatformSubscriptionInvoiceDto>
{
    public async Task<PlatformSubscriptionInvoiceDto> Handle(
        CreateSubscriptionCheckoutCommand request,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.CurrentTenantId
            ?? throw new UnauthorizedException("Tenant context is required.");

        var normalizedCode = request.PlanCode.Trim().ToLowerInvariant();
        var plan = await dbContext.Plans
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.Code == normalizedCode && p.IsActive, cancellationToken)
            ?? throw new NotFoundException($"Plan '{request.PlanCode}' was not found.");

        var amountVnd = request.BillingCycle == PlatformBillingCycle.Yearly
            ? plan.YearlyPriceVnd
            : plan.MonthlyPriceVnd;

        if (amountVnd <= 0m)
        {
            throw new DomainException("Selected plan does not require payment.");
        }

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new NotFoundException("Tenant not found.");

        var now = timeProvider.GetUtcNow();
        PlatformCoupon? appliedCoupon = null;
        decimal discountVnd = 0m;
        if (!string.IsNullOrWhiteSpace(request.CouponCode))
        {
            var normalizedCoupon = request.CouponCode.Trim().ToUpperInvariant();
            appliedCoupon = await dbContext.PlatformCoupons
                .SingleOrDefaultAsync(c => c.Code == normalizedCoupon, cancellationToken)
                ?? throw new NotFoundException($"Promo code '{request.CouponCode}' was not found.");

            var tenantRedemptions = await dbContext.PlatformCouponRedemptions
                .AsNoTracking()
                .CountAsync(r => r.CouponId == appliedCoupon.Id && r.TenantId == tenant.Id, cancellationToken);

            discountVnd = appliedCoupon.CalculateDiscountVnd(
                amountVnd,
                plan.Code,
                request.BillingCycle,
                tenantRedemptions,
                now);
            amountVnd -= discountVnd;
        }

        var invoiceCode = PlatformSubscriptionCodeParser.GenerateCode(now);
        var qr = vietQrService.GeneratePlatformQr(invoiceCode, amountVnd);

        var invoice = PlatformSubscriptionInvoice.Create(
            tenant.Id,
            invoiceCode,
            plan,
            request.BillingCycle,
            amountVnd,
            qr.QrImageUrl,
            qr.BankCode,
            qr.AccountNumber,
            qr.AccountName,
            expiresAt: now.AddHours(48),
            requestedByUserId: currentUser.UserId);

        dbContext.PlatformSubscriptionInvoices.Add(invoice);
        if (appliedCoupon is not null)
        {
            appliedCoupon.IncrementRedemption();
            dbContext.PlatformCouponRedemptions.Add(PlatformCouponRedemption.Create(
                appliedCoupon.Id,
                tenant.Id,
                invoice.Id,
                discountVnd,
                now));
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email ?? "admin",
            "SubscriptionCheckoutCreated",
            nameof(PlatformSubscriptionInvoice),
            invoice.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new
            {
                invoice.InvoiceCode,
                invoice.PlanCode,
                invoice.BillingCycle,
                invoice.AmountVnd,
                CouponCode = appliedCoupon?.Code,
                DiscountVnd = discountVnd,
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return PlatformBillingMapping.ToDto(invoice, tenant.Name, tenant.Slug);
    }
}

internal sealed class GetTenantSubscriptionInvoicesQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<GetTenantSubscriptionInvoicesQuery, IReadOnlyList<PlatformSubscriptionInvoiceDto>>
{
    public async Task<IReadOnlyList<PlatformSubscriptionInvoiceDto>> Handle(
        GetTenantSubscriptionInvoicesQuery request,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.CurrentTenantId
            ?? throw new UnauthorizedException("Tenant context is required.");

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new { t.Name, t.Slug })
            .SingleOrDefaultAsync(cancellationToken);

        var invoices = await dbContext.PlatformSubscriptionInvoices
            .AsNoTracking()
            .Where(i => i.TenantId == tenantId)
            .OrderByDescending(i => i.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        return invoices
            .Select(i => PlatformBillingMapping.ToDto(i, tenant?.Name, tenant?.Slug))
            .ToList();
    }
}

internal sealed class GetSubscriptionReceiptQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser) : IRequestHandler<GetSubscriptionReceiptQuery, string>
{
    public async Task<string> Handle(GetSubscriptionReceiptQuery request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PlatformSubscriptionInvoices
            .AsNoTracking()
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw new NotFoundException("Subscription invoice not found.");

        var isSuperAdmin = currentUser.Role == UserRole.SuperAdmin && !currentUser.TenantId.HasValue;
        if (!isSuperAdmin)
        {
            if (currentUser.Role != UserRole.Admin || !tenantContext.CurrentTenantId.HasValue || invoice.TenantId != tenantContext.CurrentTenantId.Value)
            {
                throw new ForbiddenException("You do not have permission to view this subscription receipt.");
            }
        }

        if (invoice.Status != PlatformInvoiceStatus.Paid)
        {
            throw new DomainException("Receipt is available only after the subscription invoice is paid.");
        }

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == invoice.TenantId, cancellationToken)
            ?? throw new NotFoundException("Tenant not found.");

        return TenantEmailTemplates.RenderPrintableSubscriptionReceiptHtml(tenant, invoice);
    }
}

internal sealed class GetSubscriptionReceiptPdfQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    IPdfDocumentGenerator pdfGenerator) : IRequestHandler<GetSubscriptionReceiptPdfQuery, byte[]>
{
    public async Task<byte[]> Handle(GetSubscriptionReceiptPdfQuery request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PlatformSubscriptionInvoices
            .AsNoTracking()
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw new NotFoundException("Subscription invoice not found.");

        var isSuperAdmin = currentUser.Role == UserRole.SuperAdmin && !currentUser.TenantId.HasValue;
        if (!isSuperAdmin)
        {
            if (currentUser.Role != UserRole.Admin || !tenantContext.CurrentTenantId.HasValue || invoice.TenantId != tenantContext.CurrentTenantId.Value)
            {
                throw new ForbiddenException("You do not have permission to download this subscription receipt.");
            }
        }

        if (invoice.Status != PlatformInvoiceStatus.Paid)
        {
            throw new DomainException("PDF receipt is available only after the subscription invoice is paid.");
        }

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == invoice.TenantId, cancellationToken)
            ?? throw new NotFoundException("Tenant not found.");

        var model = new SubscriptionReceiptDocumentModel(
            LegalEntityName: "VinaExam Education Technology JSC",
            LegalEntityTaxCode: "0109999999",
            LegalEntityAddress: "Ho Chi Minh City, Vietnam",
            SupportEmail: "billing@vinaexam.vn",
            InvoiceCode: invoice.InvoiceCode,
            TenantName: tenant.Name,
            TenantSlug: tenant.Slug,
            PlanName: invoice.PlanName,
            BillingCycle: invoice.BillingCycle.ToString(),
            AmountVnd: invoice.AmountVnd,
            PaidAmountVnd: invoice.PaidAmountVnd,
            PaidAtUtc: invoice.PaidAt ?? invoice.CreatedAt,
            ExternalTransactionId: invoice.ExternalTransactionId,
            PaymentGateway: invoice.PaymentGateway);

        return pdfGenerator.GenerateSubscriptionReceiptPdf(model);
    }
}

internal sealed class ProcessPlatformSePayWebhookCommandHandler(
    IAppDbContext dbContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ProcessPlatformSePayWebhookCommand, PlatformSePayWebhookResult>
{
    public async Task<PlatformSePayWebhookResult> Handle(
        ProcessPlatformSePayWebhookCommand request,
        CancellationToken cancellationToken)
    {
        var receivedAt = timeProvider.GetUtcNow();
        if (string.IsNullOrWhiteSpace(request.ExternalTransactionId) || request.TransferAmount <= 0m)
        {
            dbContext.PlatformWebhookEvents.Add(PlatformWebhookEvent.Record(
                request.ExternalTransactionId ?? string.Empty,
                request.TransferAmount,
                request.AccountNumber,
                request.Content ?? string.Empty,
                request.Gateway,
                request.TransactionDate,
                PlatformWebhookOutcome.Invalid,
                matchedInvoiceId: null,
                matchedInvoiceCode: null,
                message: "Ignored: invalid transaction ID or amount.",
                receivedAt));
            await dbContext.SaveChangesAsync(cancellationToken);
            return new PlatformSePayWebhookResult(false, false, null, false, "Ignored: invalid transaction ID or amount.");
        }

        var idempotencyKey = $"PLAT-SEPAY-{request.ExternalTransactionId.Trim()}";
        if (await dbContext.PlatformSubscriptionInvoices.AnyAsync(i => i.IdempotencyKey == idempotencyKey, cancellationToken))
        {
            dbContext.PlatformWebhookEvents.Add(PlatformWebhookEvent.Record(
                request.ExternalTransactionId,
                request.TransferAmount,
                request.AccountNumber,
                request.Content ?? string.Empty,
                request.Gateway,
                request.TransactionDate,
                PlatformWebhookOutcome.Duplicate,
                matchedInvoiceId: null,
                matchedInvoiceCode: PlatformSubscriptionCodeParser.Extract(request.Content),
                message: "Transaction already processed (idempotent).",
                receivedAt));
            await dbContext.SaveChangesAsync(cancellationToken);
            return new PlatformSePayWebhookResult(false, true, null, false, "Transaction already processed (idempotent).");
        }

        var invoiceCode = PlatformSubscriptionCodeParser.Extract(request.Content);
        if (invoiceCode is null)
        {
            dbContext.PlatformWebhookEvents.Add(PlatformWebhookEvent.Record(
                request.ExternalTransactionId,
                request.TransferAmount,
                request.AccountNumber,
                request.Content ?? string.Empty,
                request.Gateway,
                request.TransactionDate,
                PlatformWebhookOutcome.Unmatched,
                matchedInvoiceId: null,
                matchedInvoiceCode: null,
                message: "No platform subscription code (SUB...) found in transfer content.",
                receivedAt));
            await dbContext.SaveChangesAsync(cancellationToken);
            return new PlatformSePayWebhookResult(false, false, null, false, "No platform subscription code (SUB...) found in transfer content.");
        }

        var invoice = await dbContext.PlatformSubscriptionInvoices
            .SingleOrDefaultAsync(i => i.InvoiceCode == invoiceCode, cancellationToken);

        if (invoice is null)
        {
            dbContext.PlatformWebhookEvents.Add(PlatformWebhookEvent.Record(
                request.ExternalTransactionId,
                request.TransferAmount,
                request.AccountNumber,
                request.Content ?? string.Empty,
                request.Gateway,
                request.TransactionDate,
                PlatformWebhookOutcome.Unmatched,
                matchedInvoiceId: null,
                matchedInvoiceCode: invoiceCode,
                message: $"Subscription invoice '{invoiceCode}' not found.",
                receivedAt));
            await dbContext.SaveChangesAsync(cancellationToken);
            return new PlatformSePayWebhookResult(false, false, invoiceCode, false, $"Subscription invoice '{invoiceCode}' not found.");
        }

        var now = request.TransactionDate ?? receivedAt;
        var becamePaid = invoice.RecordPayment(
            request.TransferAmount,
            request.ExternalTransactionId,
            request.Gateway,
            idempotencyKey,
            now,
            note: $"SePay webhook ({request.Gateway ?? "Bank"}): {request.Content}");

        var outcome = becamePaid ? PlatformWebhookOutcome.Matched : PlatformWebhookOutcome.AmountMismatch;
        var msg = becamePaid
            ? $"Payment of {request.TransferAmount:N0} VND confirmed; plan {invoice.PlanName} activated."
            : $"Partial payment of {request.TransferAmount:N0} VND recorded; remaining {invoice.RemainingAmountVnd:N0} VND.";

        dbContext.PlatformWebhookEvents.Add(PlatformWebhookEvent.Record(
            request.ExternalTransactionId,
            request.TransferAmount,
            request.AccountNumber,
            request.Content ?? string.Empty,
            request.Gateway,
            request.TransactionDate,
            outcome,
            invoice.Id,
            invoice.InvoiceCode,
            msg,
            receivedAt));

        string? activatedTenantSlug = null;
        if (becamePaid)
        {
            activatedTenantSlug = await PlatformBillingActivationHelper.ActivateSubscriptionAsync(
                dbContext,
                invoice,
                actorUserId: null,
                actorEmail: "sepay-webhook",
                now,
                cancellationToken);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            if (becamePaid)
            {
                cache.InvalidateTenantMetadata(invoice.TenantId, activatedTenantSlug);
            }
        }
        catch (DbUpdateException)
        {
            dbContext.ClearChangeTracker();
            if (await dbContext.PlatformSubscriptionInvoices.AnyAsync(i => i.IdempotencyKey == idempotencyKey, cancellationToken))
            {
                return new PlatformSePayWebhookResult(false, true, invoiceCode, false, "Transaction already processed (concurrent idempotent).");
            }

            throw;
        }

        return new PlatformSePayWebhookResult(
            true,
            false,
            invoiceCode,
            becamePaid,
            becamePaid
                ? $"Payment of {request.TransferAmount:N0} VND confirmed; plan {invoice.PlanName} activated."
                : $"Partial payment of {request.TransferAmount:N0} VND recorded; remaining {invoice.RemainingAmountVnd:N0} VND.");
    }
}

internal sealed class GetPlatformSubscriptionInvoicesQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformSubscriptionInvoicesQuery, IReadOnlyList<PlatformSubscriptionInvoiceDto>>
{
    public async Task<IReadOnlyList<PlatformSubscriptionInvoiceDto>> Handle(
        GetPlatformSubscriptionInvoicesQuery request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.PlatformSubscriptionInvoices.AsNoTracking();
        if (request.Status.HasValue)
        {
            query = query.Where(i => i.Status == request.Status.Value);
        }

        if (request.TenantId.HasValue)
        {
            query = query.Where(i => i.TenantId == request.TenantId.Value);
        }

        if (request.FromUtc.HasValue)
        {
            query = query.Where(i => i.CreatedAt >= request.FromUtc.Value);
        }

        if (request.ToUtc.HasValue)
        {
            query = query.Where(i => i.CreatedAt <= request.ToUtc.Value);
        }

        var invoices = await query
            .OrderByDescending(i => i.CreatedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        var tenantIds = invoices.Select(i => i.TenantId).Distinct().ToList();
        var tenants = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => tenantIds.Contains(t.Id))
            .Select(t => new { t.Id, t.Name, t.Slug })
            .ToDictionaryAsync(t => t.Id, cancellationToken);

        var mapped = invoices.Select(i =>
        {
            tenants.TryGetValue(i.TenantId, out var t);
            return PlatformBillingMapping.ToDto(i, t?.Name, t?.Slug);
        });

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var needle = request.Search.Trim();
            mapped = mapped.Where(i =>
                i.InvoiceCode.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || (i.TenantName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (i.TenantSlug?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (i.ExternalTransactionId?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return mapped.ToList();
    }
}

internal sealed class ManualConfirmPlatformInvoiceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ManualConfirmPlatformInvoiceCommand, PlatformSubscriptionInvoiceDto>
{
    public async Task<PlatformSubscriptionInvoiceDto> Handle(
        ManualConfirmPlatformInvoiceCommand request,
        CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PlatformSubscriptionInvoices
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw new NotFoundException("Subscription invoice not found.");

        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == invoice.TenantId, cancellationToken)
            ?? throw new NotFoundException("Tenant not found.");

        var normalizedKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null
            : $"PLAT-MANUAL-{request.IdempotencyKey.Trim()}";

        if (invoice.Status == PlatformInvoiceStatus.Paid
            && (normalizedKey is null || string.Equals(invoice.IdempotencyKey, normalizedKey, StringComparison.Ordinal)))
        {
            return PlatformBillingMapping.ToDto(invoice, tenant.Name, tenant.Slug);
        }

        var now = timeProvider.GetUtcNow();
        var superAdminId = currentUser.UserId ?? Guid.Empty;
        var previousStatus = invoice.Status.ToString();
        var becamePaid = invoice.MarkManualPaid(
            superAdminId,
            request.Note,
            now,
            request.BankTransactionRef,
            normalizedKey);

        if (becamePaid)
        {
            await PlatformBillingActivationHelper.ActivateSubscriptionAsync(
                dbContext,
                invoice,
                currentUser.UserId,
                currentUser.Email ?? "superadmin",
                now,
                cancellationToken);

            dbContext.AuditLogs.Add(AuditLog.Create(
                currentUser.UserId,
                currentUser.Email ?? "superadmin",
                "PlatformInvoiceManualConfirmed",
                nameof(PlatformSubscriptionInvoice),
                invoice.Id.ToString(),
                oldValues: JsonSerializer.Serialize(new { Status = previousStatus }),
                newValues: JsonSerializer.Serialize(new
                {
                    Status = invoice.Status.ToString(),
                    invoice.InvoiceCode,
                    invoice.ExternalTransactionId,
                    Note = invoice.Notes,
                }),
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        if (becamePaid)
        {
            cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
        }

        return PlatformBillingMapping.ToDto(invoice, tenant.Name, tenant.Slug);
    }
}

internal static class PlatformBillingActivationHelper
{
    public static async Task<string?> ActivateSubscriptionAsync(
        IAppDbContext dbContext,
        PlatformSubscriptionInvoice invoice,
        Guid? actorUserId,
        string actorEmail,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == invoice.TenantId, cancellationToken);
        var plan = await dbContext.Plans
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == invoice.PlanId, cancellationToken);

        if (tenant is null || plan is null)
        {
            return null;
        }

        var oldStatus = tenant.Status.ToString();
        var oldPlan = tenant.PlanType.ToString();
        var baseExpiry = tenant.PlanExpiresAt.HasValue && tenant.PlanExpiresAt.Value > now
            ? tenant.PlanExpiresAt.Value
            : now;
        var newExpiresAt = baseExpiry.AddDays(invoice.DurationDays);

        tenant.AssignPaidPlan(
            plan.Id,
            plan.PlanType,
            newExpiresAt,
            plan.MaxUsers,
            plan.MaxStorageBytes);

        if (!string.IsNullOrWhiteSpace(tenant.ContactEmail))
        {
            var (subject, html) = TenantEmailTemplates.SubscriptionPaymentConfirmed(tenant, invoice, newExpiresAt);
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(tenant.ContactEmail, subject, html)),
                now));
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            actorUserId,
            actorEmail,
            "SubscriptionActivated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = oldStatus, PlanType = oldPlan }),
            newValues: JsonSerializer.Serialize(new
            {
                Status = tenant.Status.ToString(),
                PlanCode = plan.Code,
                PlanType = plan.PlanType.ToString(),
                ExpiresAt = newExpiresAt,
                InvoiceCode = invoice.InvoiceCode,
            }),
            ipAddress: null,
            userAgent: null,
            traceId: null,
            now));

        return tenant.Slug;
    }
}

internal static class PlatformBillingMapping
{
    public static PlatformSubscriptionInvoiceDto ToDto(
        PlatformSubscriptionInvoice invoice,
        string? tenantName,
        string? tenantSlug) =>
        new(
            invoice.Id,
            invoice.TenantId,
            tenantName,
            tenantSlug,
            invoice.InvoiceCode,
            invoice.PlanId,
            invoice.PlanCode,
            invoice.PlanName,
            invoice.BillingCycle,
            invoice.AmountVnd,
            invoice.PaidAmountVnd,
            invoice.RemainingAmountVnd,
            invoice.Status,
            invoice.QrImageUrl,
            invoice.BankCode,
            invoice.AccountNumber,
            invoice.AccountName,
            invoice.ExpiresAt,
            invoice.PaidAt,
            invoice.ExternalTransactionId,
            invoice.PaymentGateway,
            invoice.Notes,
            invoice.CreatedAt);
}
