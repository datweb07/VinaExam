using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Operations;

namespace VinaExam.Application.Features.Operations;

public sealed record BranchDto(
    Guid Id,
    string Code,
    string Name,
    string? Address,
    string? Phone,
    Guid? ManagerUserId,
    string? ManagerName,
    bool IsActive,
    int ClassroomCount,
    int ActiveClassCount);

public sealed record GetBranchesQuery : IRequest<IReadOnlyList<BranchDto>>;

internal sealed class GetBranchesQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetBranchesQuery, IReadOnlyList<BranchDto>>
{
    public async Task<IReadOnlyList<BranchDto>> Handle(GetBranchesQuery request, CancellationToken cancellationToken)
    {
        var scope = currentUser.BranchScope;
        var branches = await dbContext.Branches
            .AsNoTracking()
            .Where(b => scope == null || scope.Contains(b.Id))
            .OrderBy(b => b.Code)
            .ToListAsync(cancellationToken);

        var managerIds = branches.Where(b => b.ManagerUserId.HasValue).Select(b => b.ManagerUserId!.Value).Distinct().ToList();
        var managers = managerIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking().Where(u => managerIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var roomCounts = await dbContext.Classrooms
            .AsNoTracking()
            .Where(r => r.BranchId != null)
            .GroupBy(r => r.BranchId!.Value)
            .Select(g => new { BranchId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BranchId, x => x.Count, cancellationToken);

        var classCounts = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.BranchId != null && c.IsActive && c.Status == ClassGroupStatus.Active)
            .GroupBy(c => c.BranchId!.Value)
            .Select(g => new { BranchId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BranchId, x => x.Count, cancellationToken);

        return branches.Select(b => new BranchDto(
            b.Id,
            b.Code,
            b.Name,
            b.Address,
            b.Phone,
            b.ManagerUserId,
            b.ManagerUserId.HasValue ? managers.GetValueOrDefault(b.ManagerUserId.Value) : null,
            b.IsActive,
            roomCounts.GetValueOrDefault(b.Id),
            classCounts.GetValueOrDefault(b.Id))).ToList();
    }
}

public sealed record CreateBranchCommand(
    string Code,
    string Name,
    string? Address = null,
    string? Phone = null,
    Guid? ManagerUserId = null) : IRequest<Guid>;

internal sealed class CreateBranchCommandValidator : AbstractValidator<CreateBranchCommand>
{
    public CreateBranchCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.Phone).MaximumLength(32);
    }
}

internal sealed class CreateBranchCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<CreateBranchCommand, Guid>
{
    public async Task<Guid> Handle(CreateBranchCommand request, CancellationToken cancellationToken)
    {
        var code = Branch.NormalizeCode(request.Code);
        if (await dbContext.Branches.AnyAsync(b => b.Code == code, cancellationToken))
        {
            throw new ConflictException($"Branch with code '{code}' already exists.");
        }

        var branch = Branch.Create(code, request.Name, request.Address, request.Phone, request.ManagerUserId);
        dbContext.Branches.Add(branch);
        await dbContext.SaveChangesAsync(cancellationToken);
        return branch.Id;
    }
}

public sealed record UpdateBranchCommand(
    Guid BranchId,
    string Name,
    string? Address,
    string? Phone,
    Guid? ManagerUserId,
    bool IsActive) : IRequest;

internal sealed class UpdateBranchCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpdateBranchCommand>
{
    public async Task Handle(UpdateBranchCommand request, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches
            .SingleOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken)
            ?? throw NotFoundException.For<Branch>(request.BranchId);

        branch.Update(request.Name, request.Address, request.Phone, request.ManagerUserId, request.IsActive);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteBranchCommand(Guid BranchId) : IRequest;

internal sealed class DeleteBranchCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteBranchCommand>
{
    public async Task Handle(DeleteBranchCommand request, CancellationToken cancellationToken)
    {
        var branch = await dbContext.Branches
            .SingleOrDefaultAsync(b => b.Id == request.BranchId, cancellationToken)
            ?? throw NotFoundException.For<Branch>(request.BranchId);

        var hasActiveClasses = await dbContext.ClassGroups
            .AsNoTracking()
            .AnyAsync(c => c.BranchId == branch.Id && c.IsActive && c.Status == ClassGroupStatus.Active, cancellationToken);
        if (hasActiveClasses)
        {
            throw new DomainException("Cannot delete a branch that still has active classes.");
        }

        dbContext.Branches.Remove(branch);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record AssignClassToBranchCommand(Guid ClassGroupId, Guid? BranchId) : IRequest;

internal sealed class AssignClassToBranchCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<AssignClassToBranchCommand>
{
    public async Task Handle(AssignClassToBranchCommand request, CancellationToken cancellationToken)
    {
        var cls = await dbContext.ClassGroups
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        cls.SetBranch(request.BranchId);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record BranchComparisonRowDto(
    Guid? BranchId,
    string BranchCode,
    string BranchName,
    int ClassroomCount,
    int ActiveClassCount,
    int ActiveStudentCount,
    int TotalCapacity,
    decimal FillRatePercent,
    decimal CollectedRevenueVnd,
    decimal OutstandingBalanceVnd);

public sealed record GetBranchComparisonReportQuery : IRequest<IReadOnlyList<BranchComparisonRowDto>>;

internal sealed class GetBranchComparisonReportQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetBranchComparisonReportQuery, IReadOnlyList<BranchComparisonRowDto>>
{
    public async Task<IReadOnlyList<BranchComparisonRowDto>> Handle(
        GetBranchComparisonReportQuery request,
        CancellationToken cancellationToken)
    {
        var branches = await dbContext.Branches
            .AsNoTracking()
            .OrderBy(b => b.Code)
            .Select(b => new { b.Id, b.Code, b.Name })
            .ToListAsync(cancellationToken);

        var rooms = await dbContext.Classrooms
            .AsNoTracking()
            .Select(r => new { r.BranchId })
            .ToListAsync(cancellationToken);

        var classes = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.IsActive && c.Status == ClassGroupStatus.Active)
            .Select(c => new
            {
                c.Id,
                c.BranchId,
                c.MaxStudents,
                ActiveStudents = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
            })
            .ToListAsync(cancellationToken);

        var classBranchMap = classes.ToDictionary(c => c.Id, c => c.BranchId);

        var invoices = await dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.Status != InvoiceStatus.Cancelled)
            .Select(i => new
            {
                i.ClassGroupId,
                Collected = i.PaidAmount - i.RefundedAmount,
                Outstanding = i.OriginalAmount - i.DiscountAmount - i.PaidAmount + i.RefundedAmount,
            })
            .ToListAsync(cancellationToken);

        BranchComparisonRowDto BuildRow(Guid? id, string code, string name)
        {
            var bRooms = rooms.Count(r => r.BranchId == id);
            var bClasses = classes.Where(c => c.BranchId == id).ToList();
            var activeStudents = bClasses.Sum(c => c.ActiveStudents);
            var capacity = bClasses.Sum(c => c.MaxStudents);
            var fill = capacity == 0 ? 0m : Math.Round(activeStudents / (decimal)capacity * 100m, 1, MidpointRounding.AwayFromZero);

            var bInvoices = invoices.Where(i =>
            {
                var invBranch = i.ClassGroupId.HasValue && classBranchMap.TryGetValue(i.ClassGroupId.Value, out var b) ? b : null;
                return invBranch == id;
            }).ToList();

            return new BranchComparisonRowDto(
                id,
                code,
                name,
                bRooms,
                bClasses.Count,
                activeStudents,
                capacity,
                fill,
                bInvoices.Sum(i => Math.Max(0m, i.Collected)),
                bInvoices.Sum(i => Math.Max(0m, i.Outstanding)));
        }

        var rows = branches.Select(b => BuildRow(b.Id, b.Code, b.Name)).ToList();
        var unassigned = BuildRow(null, "DEFAULT", "Chưa gán cơ sở / Default");
        if (unassigned.ClassroomCount > 0 || unassigned.ActiveClassCount > 0 || unassigned.CollectedRevenueVnd > 0 || unassigned.OutstandingBalanceVnd > 0)
        {
            rows.Add(unassigned);
        }

        return rows;
    }
}
