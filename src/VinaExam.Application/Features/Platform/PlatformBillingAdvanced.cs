using System.Globalization;
using System.Text;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Platform;

/* ========================================================================== */
/* 1. Cancel Pending Invoice, Create Manual Invoice & Credit Notes / Refunds  */
/* ========================================================================== */

public sealed record CancelPlatformInvoiceCommand(
    Guid InvoiceId,
    string Reason,
    bool NotifyTenant = true) : IRequest<PlatformSubscriptionInvoiceDto>;

internal sealed class CancelPlatformInvoiceCommandValidator : AbstractValidator<CancelPlatformInvoiceCommand>
{
    public CancelPlatformInvoiceCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class CancelPlatformInvoiceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CancelPlatformInvoiceCommand, PlatformSubscriptionInvoiceDto>
{
    public async Task<PlatformSubscriptionInvoiceDto> Handle(
        CancelPlatformInvoiceCommand request,
        CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PlatformSubscriptionInvoices
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<PlatformSubscriptionInvoice>(request.InvoiceId);

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == invoice.TenantId, cancellationToken);

        var oldStatus = invoice.Status.ToString();
        invoice.Cancel(request.Reason);
        var now = timeProvider.GetUtcNow();

        if (request.NotifyTenant && tenant is not null && !string.IsNullOrWhiteSpace(tenant.ContactEmail))
        {
            var payload = new EmailOutboxPayload(
                tenant.ContactEmail,
                $"[{tenant.Name}] Hóa đơn {invoice.InvoiceCode} đã bị hủy / Invoice Cancelled",
                $"<p>Hóa đơn gói dịch vụ <strong>{System.Net.WebUtility.HtmlEncode(invoice.InvoiceCode)}</strong> " +
                $"({invoice.PlanName} - {invoice.AmountVnd:N0} VND) đã được hủy bởi Quản trị nền tảng.</p>" +
                $"<p><strong>Lý do:</strong> {System.Net.WebUtility.HtmlEncode(request.Reason.Trim())}</p>");
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(payload),
                now));
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformInvoiceCancelled",
            nameof(PlatformSubscriptionInvoice),
            invoice.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues: JsonSerializer.Serialize(new { Status = invoice.Status.ToString(), Reason = request.Reason.Trim() }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return PlatformBillingMapping.ToDto(invoice, tenant?.Name, tenant?.Slug);
    }
}

public sealed record CreateManualPlatformInvoiceCommand(
    Guid TenantId,
    string PlanCode,
    PlatformBillingCycle BillingCycle,
    decimal? CustomAmountVnd = null,
    int ExpiresInHours = 72,
    string? Note = null) : IRequest<PlatformSubscriptionInvoiceDto>;

internal sealed class CreateManualPlatformInvoiceCommandValidator : AbstractValidator<CreateManualPlatformInvoiceCommand>
{
    public CreateManualPlatformInvoiceCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.PlanCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.BillingCycle).IsInEnum();
        RuleFor(x => x.ExpiresInHours).InclusiveBetween(1, 720);
        When(x => x.CustomAmountVnd.HasValue, () => RuleFor(x => x.CustomAmountVnd!.Value).GreaterThan(0));
    }
}

internal sealed class CreateManualPlatformInvoiceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IVietQrService vietQrService,
    TimeProvider timeProvider) : IRequestHandler<CreateManualPlatformInvoiceCommand, PlatformSubscriptionInvoiceDto>
{
    public async Task<PlatformSubscriptionInvoiceDto> Handle(
        CreateManualPlatformInvoiceCommand request,
        CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var normalizedCode = request.PlanCode.Trim().ToLowerInvariant();
        var plan = await dbContext.Plans
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.Code == normalizedCode, cancellationToken)
            ?? throw new NotFoundException($"Plan '{request.PlanCode}' was not found.");

        var amount = request.CustomAmountVnd ?? (request.BillingCycle == PlatformBillingCycle.Yearly
            ? plan.YearlyPriceVnd
            : plan.MonthlyPriceVnd);

        if (amount <= 0m)
        {
            throw new DomainException("Invoice amount must be greater than zero.");
        }

        var now = timeProvider.GetUtcNow();
        var code = PlatformSubscriptionCodeParser.GenerateCode(now);
        var qr = vietQrService.GeneratePlatformQr(code, amount);

        var invoice = PlatformSubscriptionInvoice.Create(
            tenant.Id,
            code,
            plan,
            request.BillingCycle,
            amount,
            qr.QrImageUrl,
            qr.BankCode,
            qr.AccountNumber,
            qr.AccountName,
            expiresAt: now.AddHours(request.ExpiresInHours),
            requestedByUserId: currentUser.UserId);

        dbContext.PlatformSubscriptionInvoices.Add(invoice);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformInvoiceCreatedManually",
            nameof(PlatformSubscriptionInvoice),
            invoice.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new
            {
                invoice.InvoiceCode,
                tenant.Slug,
                plan.Code,
                invoice.BillingCycle,
                invoice.AmountVnd,
                Note = request.Note?.Trim(),
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return PlatformBillingMapping.ToDto(invoice, tenant.Name, tenant.Slug);
    }
}

public sealed record PlatformInvoiceAdjustmentDto(
    Guid Id,
    Guid InvoiceId,
    Guid TenantId,
    PlatformInvoiceAdjustmentType AdjustmentType,
    decimal AmountVnd,
    string Reason,
    string? ReferenceCode,
    string CreatedByEmail,
    DateTimeOffset CreatedAt);

public sealed record GetPlatformInvoiceAdjustmentsQuery(Guid InvoiceId)
    : IRequest<IReadOnlyList<PlatformInvoiceAdjustmentDto>>;

internal sealed class GetPlatformInvoiceAdjustmentsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformInvoiceAdjustmentsQuery, IReadOnlyList<PlatformInvoiceAdjustmentDto>>
{
    public async Task<IReadOnlyList<PlatformInvoiceAdjustmentDto>> Handle(
        GetPlatformInvoiceAdjustmentsQuery request,
        CancellationToken cancellationToken)
    {
        return await dbContext.PlatformInvoiceAdjustments
            .AsNoTracking()
            .Where(a => a.InvoiceId == request.InvoiceId)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new PlatformInvoiceAdjustmentDto(
                a.Id,
                a.InvoiceId,
                a.TenantId,
                a.AdjustmentType,
                a.AmountVnd,
                a.Reason,
                a.ReferenceCode,
                a.CreatedByEmail,
                a.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record RecordPlatformInvoiceAdjustmentCommand(
    Guid InvoiceId,
    PlatformInvoiceAdjustmentType AdjustmentType,
    decimal AmountVnd,
    string Reason,
    string? ReferenceCode = null) : IRequest<PlatformInvoiceAdjustmentDto>;

internal sealed class RecordPlatformInvoiceAdjustmentCommandValidator : AbstractValidator<RecordPlatformInvoiceAdjustmentCommand>
{
    public RecordPlatformInvoiceAdjustmentCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.AdjustmentType).IsInEnum();
        RuleFor(x => x.AmountVnd).GreaterThan(0);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.ReferenceCode).MaximumLength(100);
    }
}

internal sealed class RecordPlatformInvoiceAdjustmentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RecordPlatformInvoiceAdjustmentCommand, PlatformInvoiceAdjustmentDto>
{
    public async Task<PlatformInvoiceAdjustmentDto> Handle(
        RecordPlatformInvoiceAdjustmentCommand request,
        CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PlatformSubscriptionInvoices
            .AsNoTracking()
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<PlatformSubscriptionInvoice>(request.InvoiceId);

        if (invoice.Status != PlatformInvoiceStatus.Paid)
        {
            throw new DomainException("Refunds and credit notes can only be recorded against paid invoices.");
        }

        var existingAdjusted = await dbContext.PlatformInvoiceAdjustments
            .AsNoTracking()
            .Where(a => a.InvoiceId == invoice.Id)
            .SumAsync(a => a.AmountVnd, cancellationToken);

        if (existingAdjusted + request.AmountVnd > invoice.PaidAmountVnd)
        {
            throw new DomainException(
                $"Total adjustments ({existingAdjusted + request.AmountVnd:N0} VND) cannot exceed paid amount ({invoice.PaidAmountVnd:N0} VND).");
        }

        var now = timeProvider.GetUtcNow();
        var adj = PlatformInvoiceAdjustment.Create(
            invoice.Id,
            invoice.TenantId,
            request.AdjustmentType,
            request.AmountVnd,
            request.Reason,
            request.ReferenceCode,
            currentUser.UserId,
            currentUser.Email ?? "superadmin",
            now);

        dbContext.PlatformInvoiceAdjustments.Add(adj);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformInvoiceAdjustmentRecorded",
            nameof(PlatformSubscriptionInvoice),
            invoice.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new
            {
                adj.Id,
                invoice.InvoiceCode,
                adj.AdjustmentType,
                adj.AmountVnd,
                adj.ReferenceCode,
                adj.Reason,
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PlatformInvoiceAdjustmentDto(
            adj.Id,
            adj.InvoiceId,
            adj.TenantId,
            adj.AdjustmentType,
            adj.AmountVnd,
            adj.Reason,
            adj.ReferenceCode,
            adj.CreatedByEmail,
            adj.CreatedAt);
    }
}

/* ========================================================================== */
/* 2. Platform Promo Coupons CRUD                                             */
/* ========================================================================== */

public sealed record PlatformCouponDto(
    Guid Id,
    string Code,
    string Name,
    PlatformDiscountType DiscountType,
    decimal DiscountValue,
    decimal? MaxDiscountVnd,
    string? ApplicablePlanCodesCsv,
    PlatformBillingCycle? ApplicableBillingCycle,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidUntil,
    int? MaxRedemptions,
    int MaxRedemptionsPerTenant,
    int RedemptionCount,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record GetPlatformCouponsQuery : IRequest<IReadOnlyList<PlatformCouponDto>>;

internal sealed class GetPlatformCouponsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformCouponsQuery, IReadOnlyList<PlatformCouponDto>>
{
    public async Task<IReadOnlyList<PlatformCouponDto>> Handle(
        GetPlatformCouponsQuery request,
        CancellationToken cancellationToken)
    {
        return await dbContext.PlatformCoupons
            .AsNoTracking()
            .OrderByDescending(c => c.IsActive)
            .ThenByDescending(c => c.CreatedAt)
            .Select(c => new PlatformCouponDto(
                c.Id,
                c.Code,
                c.Name,
                c.DiscountType,
                c.DiscountValue,
                c.MaxDiscountVnd,
                c.ApplicablePlanCodesCsv,
                c.ApplicableBillingCycle,
                c.ValidFrom,
                c.ValidUntil,
                c.MaxRedemptions,
                c.MaxRedemptionsPerTenant,
                c.RedemptionCount,
                c.IsActive,
                c.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreatePlatformCouponCommand(
    string Code,
    string Name,
    PlatformDiscountType DiscountType,
    decimal DiscountValue,
    decimal? MaxDiscountVnd = null,
    string? ApplicablePlanCodesCsv = null,
    PlatformBillingCycle? ApplicableBillingCycle = null,
    DateTimeOffset? ValidFrom = null,
    DateTimeOffset? ValidUntil = null,
    int? MaxRedemptions = null,
    int MaxRedemptionsPerTenant = 1) : IRequest<PlatformCouponDto>;

internal sealed class CreatePlatformCouponCommandValidator : AbstractValidator<CreatePlatformCouponCommand>
{
    public CreatePlatformCouponCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40).Matches("^[A-Za-z0-9_-]+$");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DiscountType).IsInEnum();
        RuleFor(x => x.DiscountValue).GreaterThan(0);
        RuleFor(x => x.MaxRedemptionsPerTenant).GreaterThan(0);
    }
}

internal sealed class CreatePlatformCouponCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreatePlatformCouponCommand, PlatformCouponDto>
{
    public async Task<PlatformCouponDto> Handle(CreatePlatformCouponCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.PlatformCoupons.AnyAsync(c => c.Code == code, cancellationToken))
        {
            throw new ConflictException($"Promo code '{code}' already exists.");
        }

        var coupon = PlatformCoupon.Create(
            code,
            request.Name,
            request.DiscountType,
            request.DiscountValue,
            request.MaxDiscountVnd,
            request.ApplicablePlanCodesCsv,
            request.ApplicableBillingCycle,
            request.ValidFrom,
            request.ValidUntil,
            request.MaxRedemptions,
            request.MaxRedemptionsPerTenant);

        dbContext.PlatformCoupons.Add(coupon);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformCouponCreated",
            nameof(PlatformCoupon),
            coupon.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { coupon.Code, coupon.Name, coupon.DiscountType, coupon.DiscountValue }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PlatformCouponDto(
            coupon.Id,
            coupon.Code,
            coupon.Name,
            coupon.DiscountType,
            coupon.DiscountValue,
            coupon.MaxDiscountVnd,
            coupon.ApplicablePlanCodesCsv,
            coupon.ApplicableBillingCycle,
            coupon.ValidFrom,
            coupon.ValidUntil,
            coupon.MaxRedemptions,
            coupon.MaxRedemptionsPerTenant,
            coupon.RedemptionCount,
            coupon.IsActive,
            coupon.CreatedAt);
    }
}

public sealed record SetPlatformCouponActiveCommand(Guid CouponId, bool IsActive) : IRequest;

internal sealed class SetPlatformCouponActiveCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SetPlatformCouponActiveCommand>
{
    public async Task Handle(SetPlatformCouponActiveCommand request, CancellationToken cancellationToken)
    {
        var coupon = await dbContext.PlatformCoupons
            .SingleOrDefaultAsync(c => c.Id == request.CouponId, cancellationToken)
            ?? throw NotFoundException.For<PlatformCoupon>(request.CouponId);

        coupon.SetActive(request.IsActive);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            request.IsActive ? "PlatformCouponActivated" : "PlatformCouponDeactivated",
            nameof(PlatformCoupon),
            coupon.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { coupon.Code, coupon.IsActive }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/* ========================================================================== */
/* 3. Platform SePay Webhook Logs & Manual Reconciliation                     */
/* ========================================================================== */

public sealed record PlatformWebhookEventDto(
    Guid Id,
    string Provider,
    string ExternalTransactionId,
    decimal TransferAmount,
    string? MaskedAccountNumber,
    string Content,
    string? Gateway,
    DateTimeOffset? TransactionDate,
    PlatformWebhookOutcome Outcome,
    Guid? MatchedInvoiceId,
    string? MatchedInvoiceCode,
    string Message,
    DateTimeOffset ReceivedAt,
    string? ReconciledByEmail,
    DateTimeOffset? ReconciledAt);

public sealed record GetPlatformWebhookEventsQuery(
    PlatformWebhookOutcome? Outcome = null,
    string? Search = null) : IRequest<IReadOnlyList<PlatformWebhookEventDto>>;

internal sealed class GetPlatformWebhookEventsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformWebhookEventsQuery, IReadOnlyList<PlatformWebhookEventDto>>
{
    public async Task<IReadOnlyList<PlatformWebhookEventDto>> Handle(
        GetPlatformWebhookEventsQuery request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.PlatformWebhookEvents.AsNoTracking();
        if (request.Outcome.HasValue)
        {
            query = query.Where(w => w.Outcome == request.Outcome.Value);
        }

        var rows = await query
            .OrderByDescending(w => w.ReceivedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        IEnumerable<PlatformWebhookEvent> filtered = rows;
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var needle = request.Search.Trim();
            filtered = filtered.Where(w =>
                w.ExternalTransactionId.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || w.Content.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || (w.MatchedInvoiceCode?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return filtered.Select(w => new PlatformWebhookEventDto(
            w.Id,
            w.Provider,
            w.ExternalTransactionId,
            w.TransferAmount,
            w.MaskedAccountNumber,
            w.Content,
            w.Gateway,
            w.TransactionDate,
            w.Outcome,
            w.MatchedInvoiceId,
            w.MatchedInvoiceCode,
            w.Message,
            w.ReceivedAt,
            w.ReconciledByEmail,
            w.ReconciledAt)).ToList();
    }
}

public sealed record ReconcilePlatformWebhookEventCommand(
    Guid WebhookEventId,
    Guid InvoiceId,
    string? Reason = null) : IRequest<PlatformSubscriptionInvoiceDto>;

internal sealed class ReconcilePlatformWebhookEventCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ReconcilePlatformWebhookEventCommand, PlatformSubscriptionInvoiceDto>
{
    public async Task<PlatformSubscriptionInvoiceDto> Handle(
        ReconcilePlatformWebhookEventCommand request,
        CancellationToken cancellationToken)
    {
        var webhookEvent = await dbContext.PlatformWebhookEvents
            .SingleOrDefaultAsync(w => w.Id == request.WebhookEventId, cancellationToken)
            ?? throw NotFoundException.For<PlatformWebhookEvent>(request.WebhookEventId);

        var invoice = await dbContext.PlatformSubscriptionInvoices
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<PlatformSubscriptionInvoice>(request.InvoiceId);

        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == invoice.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(invoice.TenantId);

        // Idempotent if already reconciled to the same invoice.
        if (webhookEvent.Outcome == PlatformWebhookOutcome.ManuallyReconciled
            && webhookEvent.MatchedInvoiceId == invoice.Id)
        {
            return PlatformBillingMapping.ToDto(invoice, tenant.Name, tenant.Slug);
        }

        if (webhookEvent.Outcome is PlatformWebhookOutcome.Matched or PlatformWebhookOutcome.ManuallyReconciled)
        {
            throw new ConflictException("Webhook event has already been reconciled.");
        }

        var now = timeProvider.GetUtcNow();
        var idempotencyKey = $"PLAT-WH-RECON-{webhookEvent.Id:N}";
        var becamePaid = invoice.RecordPayment(
            webhookEvent.TransferAmount,
            webhookEvent.ExternalTransactionId,
            webhookEvent.Gateway ?? "ManualWebhookReconciliation",
            idempotencyKey,
            now,
            note: $"Manually matched webhook {webhookEvent.ExternalTransactionId}. {request.Reason?.Trim()}");

        webhookEvent.MarkManuallyReconciled(
            invoice.Id,
            invoice.InvoiceCode,
            currentUser.Email ?? "superadmin",
            now);

        if (becamePaid)
        {
            await PlatformBillingActivationHelper.ActivateSubscriptionAsync(
                dbContext,
                invoice,
                currentUser.UserId,
                currentUser.Email ?? "superadmin",
                now,
                cancellationToken);
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "PlatformWebhookManuallyReconciled",
            nameof(PlatformWebhookEvent),
            webhookEvent.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new
            {
                webhookEvent.ExternalTransactionId,
                webhookEvent.TransferAmount,
                InvoiceCode = invoice.InvoiceCode,
                Reason = request.Reason?.Trim(),
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        if (becamePaid)
        {
            cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
        }

        return PlatformBillingMapping.ToDto(invoice, tenant.Name, tenant.Slug);
    }
}

/* ========================================================================== */
/* 4. Dunning & Renewal Reminder Queue                                        */
/* ========================================================================== */

public sealed record PlatformDunningQueueItemDto(
    Guid TenantId,
    string TenantName,
    string TenantSlug,
    TenantStatus Status,
    TenantPlanType PlanType,
    DateTimeOffset? ExpiryAt,
    int DaysToExpiry,
    string Stage,
    int RemindersSentMask,
    DateTimeOffset? LastReminderSentAt);

public sealed record GetPlatformDunningQueueQuery : IRequest<IReadOnlyList<PlatformDunningQueueItemDto>>;

internal sealed class GetPlatformDunningQueueQueryHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<GetPlatformDunningQueueQuery, IReadOnlyList<PlatformDunningQueueItemDto>>
{
    public async Task<IReadOnlyList<PlatformDunningQueueItemDto>> Handle(
        GetPlatformDunningQueueQuery request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var horizon = now.AddDays(10);

        var candidates = await dbContext.Tenants
            .AsNoTracking()
            .Where(t =>
                t.Status == TenantStatus.Locked
                || (t.Status == TenantStatus.Active
                    && ((t.PlanType == TenantPlanType.Trial && t.TrialEndsAt != null && t.TrialEndsAt <= horizon)
                        || (t.PlanType != TenantPlanType.Trial && t.PlanExpiresAt != null && t.PlanExpiresAt <= horizon))))
            .OrderBy(t => t.PlanType == TenantPlanType.Trial ? t.TrialEndsAt : t.PlanExpiresAt)
            .ToListAsync(cancellationToken);

        return candidates.Select(t =>
        {
            var expiry = t.PlanType == TenantPlanType.Trial ? t.TrialEndsAt : t.PlanExpiresAt;
            var days = expiry.HasValue ? (int)Math.Ceiling((expiry.Value - now).TotalDays) : 0;
            var stage = t.Status == TenantStatus.Locked
                ? "Locked / Overdue"
                : days <= 0
                    ? "Grace Period (T+)"
                    : days <= 1
                        ? "T-1 Final Reminder"
                        : days <= 3
                            ? "T-3 Reminder"
                            : "T-7 Upcoming Renewal";

            return new PlatformDunningQueueItemDto(
                t.Id,
                t.Name,
                t.Slug,
                t.Status,
                t.PlanType,
                expiry,
                days,
                stage,
                t.TrialRemindersSentMask,
                t.TrialReminderSentAt);
        }).ToList();
    }
}

/* ========================================================================== */
/* 5. Revenue Accounting Report (Monthly / Plan / Cycle + CSV Export)         */
/* ========================================================================== */

public sealed record PlatformRevenueReportRowDto(
    string Month,
    string PlanCode,
    string PlanName,
    string BillingCycle,
    int PaidInvoiceCount,
    decimal GrossCollectedVnd,
    decimal RefundsAndCreditsVnd,
    decimal NetRevenueVnd);

public sealed record PlatformRevenueReportDto(
    decimal TotalGrossVnd,
    decimal TotalAdjustmentsVnd,
    decimal TotalNetVnd,
    int TotalPaidInvoices,
    IReadOnlyList<PlatformRevenueReportRowDto> Rows);

public sealed record GetPlatformRevenueReportQuery(
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null) : IRequest<PlatformRevenueReportDto>;

internal sealed class GetPlatformRevenueReportQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformRevenueReportQuery, PlatformRevenueReportDto>
{
    public async Task<PlatformRevenueReportDto> Handle(
        GetPlatformRevenueReportQuery request,
        CancellationToken cancellationToken)
    {
        var invoiceQuery = dbContext.PlatformSubscriptionInvoices
            .AsNoTracking()
            .Where(i => i.Status == PlatformInvoiceStatus.Paid);

        if (request.FromUtc.HasValue)
        {
            invoiceQuery = invoiceQuery.Where(i => (i.PaidAt ?? i.CreatedAt) >= request.FromUtc.Value);
        }

        if (request.ToUtc.HasValue)
        {
            invoiceQuery = invoiceQuery.Where(i => (i.PaidAt ?? i.CreatedAt) <= request.ToUtc.Value);
        }

        var paidInvoices = await invoiceQuery
            .Select(i => new
            {
                i.Id,
                i.PlanCode,
                i.PlanName,
                i.BillingCycle,
                i.PaidAmountVnd,
                PaidDate = i.PaidAt ?? i.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        var invoiceIds = paidInvoices.Select(i => i.Id).ToList();
        var adjustmentsByInvoice = invoiceIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : await dbContext.PlatformInvoiceAdjustments
                .AsNoTracking()
                .Where(a => invoiceIds.Contains(a.InvoiceId))
                .GroupBy(a => a.InvoiceId)
                .Select(g => new { InvoiceId = g.Key, Total = g.Sum(x => x.AmountVnd) })
                .ToDictionaryAsync(x => x.InvoiceId, x => x.Total, cancellationToken);

        var rows = paidInvoices
            .GroupBy(i => new
            {
                Month = i.PaidDate.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                i.PlanCode,
                i.PlanName,
                BillingCycle = i.BillingCycle.ToString(),
            })
            .Select(g =>
            {
                var gross = g.Sum(x => x.PaidAmountVnd);
                var adj = g.Sum(x => adjustmentsByInvoice.GetValueOrDefault(x.Id));
                return new PlatformRevenueReportRowDto(
                    g.Key.Month,
                    g.Key.PlanCode,
                    g.Key.PlanName,
                    g.Key.BillingCycle,
                    g.Count(),
                    gross,
                    adj,
                    gross - adj);
            })
            .OrderByDescending(r => r.Month)
            .ThenBy(r => r.PlanCode)
            .ToList();

        return new PlatformRevenueReportDto(
            rows.Sum(r => r.GrossCollectedVnd),
            rows.Sum(r => r.RefundsAndCreditsVnd),
            rows.Sum(r => r.NetRevenueVnd),
            rows.Sum(r => r.PaidInvoiceCount),
            rows);
    }
}

public sealed record ExportPlatformRevenueReportCsvQuery(
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null) : IRequest<byte[]>;

internal sealed class ExportPlatformRevenueReportCsvQueryHandler(ISender sender)
    : IRequestHandler<ExportPlatformRevenueReportCsvQuery, byte[]>
{
    public async Task<byte[]> Handle(ExportPlatformRevenueReportCsvQuery request, CancellationToken cancellationToken)
    {
        var report = await sender.Send(new GetPlatformRevenueReportQuery(request.FromUtc, request.ToUtc), cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine("Month,PlanCode,PlanName,BillingCycle,PaidInvoiceCount,GrossCollectedVnd,RefundsAndCreditsVnd,NetRevenueVnd");

        foreach (var r in report.Rows)
        {
            sb.Append(PlatformCsvHelper.Escape(r.Month)).Append(',')
                .Append(PlatformCsvHelper.Escape(r.PlanCode)).Append(',')
                .Append(PlatformCsvHelper.Escape(r.PlanName)).Append(',')
                .Append(PlatformCsvHelper.Escape(r.BillingCycle)).Append(',')
                .Append(r.PaidInvoiceCount.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(r.GrossCollectedVnd.ToString("0", CultureInfo.InvariantCulture)).Append(',')
                .Append(r.RefundsAndCreditsVnd.ToString("0", CultureInfo.InvariantCulture)).Append(',')
                .AppendLine(r.NetRevenueVnd.ToString("0", CultureInfo.InvariantCulture));
        }

        return PlatformCsvHelper.ToUtf8BomBytes(sb.ToString());
    }
}
