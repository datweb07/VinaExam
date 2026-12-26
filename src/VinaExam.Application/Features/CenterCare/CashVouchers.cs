using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Operations;

namespace VinaExam.Application.Features.CenterCare;

public sealed record CashVoucherDto(
    Guid Id, string Code, CashVoucherDirection Direction, string Category, decimal Amount, Guid? BranchId, string? BranchName,
    DateOnly OccurredOn, string? Counterparty, string? Description, DateTimeOffset? VoidedAt, string? VoidReason);

public sealed record CashCategoryTotalDto(CashVoucherDirection Direction, string Category, decimal Amount);

public sealed record CashBranchBalanceDto(Guid? BranchId, string? BranchName, decimal Balance);

/// <summary>Tuition comes from its own ledger and is shown apart; it is never copied into cash vouchers.</summary>
public sealed record CashBookDto(
    IReadOnlyList<CashVoucherDto> Vouchers,
    decimal TotalReceipts,
    decimal TotalPayments,
    decimal TuitionCollected,
    IReadOnlyList<CashCategoryTotalDto> ByCategory,
    IReadOnlyList<CashBranchBalanceDto> Balances);

public sealed record GetCashBookQuery(DateOnly From, DateOnly To, Guid? BranchId) : IRequest<CashBookDto>;

public sealed class GetCashBookQueryValidator : AbstractValidator<GetCashBookQuery>
{
    public GetCashBookQueryValidator() =>
        RuleFor(x => x).Must(x => x.To >= x.From && x.To.DayNumber - x.From.DayNumber <= 366).WithMessage("Choose a period of at most one year.");
}

internal sealed class GetCashBookQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetCashBookQuery, CashBookDto>
{
    public async Task<CashBookDto> Handle(GetCashBookQuery request, CancellationToken cancellationToken)
    {
        var vouchers = dbContext.CashVouchers.AsNoTracking();
        var tuition = from l in dbContext.LedgerEntries.AsNoTracking()
                      join i in dbContext.Invoices.AsNoTracking() on l.InvoiceId equals i.Id
                      join c in dbContext.ClassGroups.AsNoTracking() on i.ClassGroupId equals c.Id into cs
                      from c in cs.DefaultIfEmpty()
                      where l.Type == LedgerEntryType.Payment || l.Type == LedgerEntryType.Refund
                      select new { l.Type, l.Amount, l.OccurredAt, BranchId = c == null ? null : c.BranchId };
        if (currentUser.BranchScope is { } scope)
        {
            vouchers = vouchers.Where(v => scope.Contains(v.BranchId!.Value));
            tuition = tuition.Where(t => scope.Contains(t.BranchId!.Value));
        }

        if (request.BranchId is { } branchId)
        {
            vouchers = vouchers.Where(v => v.BranchId == branchId);
            tuition = tuition.Where(t => t.BranchId == branchId);
        }

        var zone = await TenantClock.GetZoneAsync(dbContext, tenantContext, cancellationToken);
        var start = TenantClock.StartOfDay(request.From, zone);
        var end = TenantClock.StartOfDay(request.To.AddDays(1), zone);
        var branches = await dbContext.Branches.AsNoTracking().ToDictionaryAsync(b => b.Id, b => b.Name, cancellationToken);
        var period = vouchers.Where(v => v.OccurredOn >= request.From && v.OccurredOn <= request.To);

        var categories = await period.Where(v => v.VoidedAt == null)
            .GroupBy(v => new { v.Direction, v.Category })
            .Select(g => new CashCategoryTotalDto(g.Key.Direction, g.Key.Category, g.Sum(v => v.Amount)))
            .ToListAsync(cancellationToken);
        var balances = await vouchers.Where(v => v.VoidedAt == null && v.OccurredOn <= request.To)
            .GroupBy(v => v.BranchId)
            .Select(g => new { g.Key, Balance = g.Sum(v => v.Direction == CashVoucherDirection.Receipt ? v.Amount : -v.Amount) })
            .ToListAsync(cancellationToken);
        var collected = await tuition.Where(t => t.OccurredAt >= start && t.OccurredAt < end)
            .SumAsync(t => t.Type == LedgerEntryType.Payment ? t.Amount : -t.Amount, cancellationToken);
        var rows = await period.OrderByDescending(v => v.OccurredOn).ThenByDescending(v => v.CreatedAt).Take(500).ToListAsync(cancellationToken);

        return new CashBookDto(
            rows.Select(v => new CashVoucherDto(
                v.Id, v.Code, v.Direction, v.Category, v.Amount, v.BranchId, Name(v.BranchId), v.OccurredOn, v.Counterparty, v.Description,
                v.VoidedAt, v.VoidReason)).ToList(),
            categories.Where(c => c.Direction == CashVoucherDirection.Receipt).Sum(c => c.Amount),
            categories.Where(c => c.Direction == CashVoucherDirection.Payment).Sum(c => c.Amount),
            collected,
            categories.OrderByDescending(c => c.Amount).ToList(),
            balances.Select(b => new CashBranchBalanceDto(b.Key, Name(b.Key), b.Balance)).ToList());

        string? Name(Guid? id) => id is { } value ? branches.GetValueOrDefault(value) : null;
    }
}

public sealed record CreateCashVoucherCommand(
    CashVoucherDirection Direction, string Category, decimal Amount, Guid? BranchId, DateOnly OccurredOn, string? Counterparty, string? Description)
    : IRequest<Guid>;

public sealed class CreateCashVoucherCommandValidator : AbstractValidator<CreateCashVoucherCommand>
{
    public CreateCashVoucherCommandValidator()
    {
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.Category).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(100_000_000_000m).Must(a => a == decimal.Truncate(a)).WithMessage("Use whole VND.");
        RuleFor(x => x.Counterparty).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

internal sealed class CreateCashVoucherCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreateCashVoucherCommand, Guid>
{
    public async Task<Guid> Handle(CreateCashVoucherCommand request, CancellationToken cancellationToken)
    {
        currentUser.EnsureBranch(request.BranchId);
        if (request.BranchId is { } branchId && !await dbContext.Branches.AnyAsync(b => b.Id == branchId, cancellationToken))
        {
            throw NotFoundException.For<Branch>(branchId);
        }

        var prefix = request.Direction == CashVoucherDirection.Receipt ? "PT" : "PC";
        var suffix = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4));
        var voucher = CashVoucher.Create(
            $"{prefix}-{timeProvider.GetUtcNow():yyMMdd}-{suffix}",
            request.Direction, request.Category, request.Amount, request.BranchId, request.OccurredOn, request.Counterparty, request.Description);
        dbContext.CashVouchers.Add(voucher);
        await dbContext.SaveChangesAsync(cancellationToken);
        return voucher.Id;
    }
}

public sealed record VoidCashVoucherCommand(Guid Id, string Reason) : IRequest;

public sealed class VoidCashVoucherCommandValidator : AbstractValidator<VoidCashVoucherCommand>
{
    public VoidCashVoucherCommandValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
}

internal sealed class VoidCashVoucherCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<VoidCashVoucherCommand>
{
    public async Task Handle(VoidCashVoucherCommand request, CancellationToken cancellationToken)
    {
        var voucher = await dbContext.CashVouchers.SingleOrDefaultAsync(v => v.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<CashVoucher>(request.Id);
        currentUser.EnsureBranch(voucher.BranchId);
        voucher.Void(request.Reason, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
