using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Operations;

public sealed record StaffPermissionSetDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    IReadOnlyList<string> Permissions,
    bool IsSystemPreset,
    int AssignedUserCount);

public sealed record UserPermissionGrantDto(
    Guid Id,
    Guid UserId,
    string UserName,
    string UserEmail,
    UserRole UserRole,
    Guid PermissionSetId,
    string PermissionSetName,
    Guid? BranchId,
    string? BranchName,
    DateTimeOffset CreatedAt);

public sealed record StaffPermissionsOverviewDto(
    IReadOnlyList<string> AvailablePermissions,
    IReadOnlyList<StaffPermissionSetDto> PermissionSets,
    IReadOnlyList<UserPermissionGrantDto> Grants);

public sealed record GetStaffPermissionsOverviewQuery : IRequest<StaffPermissionsOverviewDto>;

internal sealed class GetStaffPermissionsOverviewQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetStaffPermissionsOverviewQuery, StaffPermissionsOverviewDto>
{
    public async Task<StaffPermissionsOverviewDto> Handle(
        GetStaffPermissionsOverviewQuery request,
        CancellationToken cancellationToken)
    {
        var sets = await dbContext.StaffPermissionSets
            .OrderBy(s => s.Name)
            .ToListAsync(cancellationToken);

        // Lazy-seed standard center presets once per tenant so Admins have ready-to-use sets.
        if (sets.Count == 0)
        {
            var presets = new[]
            {
                StaffPermissionSet.Create(
                    "accountant",
                    "Kế toán / Accountant",
                    [
                        StaffPermissions.FinanceInvoicesRead,
                        StaffPermissions.FinancePaymentsWrite,
                        StaffPermissions.FinanceRefundsApprove,
                        StaffPermissions.FinancePayrollManage,
                        StaffPermissions.FinanceLedgerRead,
                        StaffPermissions.ReportsRead,
                    ],
                    "Quản lý hóa đơn, thu tiền, duyệt hoàn tiền, sổ cái và bảng lương.",
                    isSystemPreset: true),
                StaffPermissionSet.Create(
                    "academic_staff",
                    "Giáo vụ / Academic Coordinator",
                    [
                        StaffPermissions.UsersRead,
                        StaffPermissions.AcademicClassesManage,
                        StaffPermissions.AcademicScheduleManage,
                        StaffPermissions.AcademicCatalogManage,
                        StaffPermissions.AnnouncementsSend,
                    ],
                    "Quản lý lớp học, lịch học, ghi danh, khóa học và phòng học.",
                    isSystemPreset: true),
                StaffPermissionSet.Create(
                    "branch_manager",
                    "Quản lý cơ sở / Branch Manager",
                    [
                        StaffPermissions.UsersRead,
                        StaffPermissions.AcademicClassesManage,
                        StaffPermissions.AcademicScheduleManage,
                        StaffPermissions.FinanceInvoicesRead,
                        StaffPermissions.LeadsManage,
                        StaffPermissions.BranchManage,
                        StaffPermissions.ReportsRead,
                        StaffPermissions.AnnouncementsSend,
                    ],
                    "Điều hành toàn bộ vận hành trong phạm vi cơ sở được giao.",
                    isSystemPreset: true),
                StaffPermissionSet.Create(
                    "admissions",
                    "Tư vấn tuyển sinh / Admissions",
                    [
                        StaffPermissions.LeadsManage,
                        StaffPermissions.UsersRead,
                        StaffPermissions.AcademicClassesManage,
                    ],
                    "Quản lý pipeline tư vấn, học thử và chuyển đổi học viên.",
                    isSystemPreset: true),
            };

            dbContext.StaffPermissionSets.AddRange(presets);
            await dbContext.SaveChangesAsync(cancellationToken);
            sets = presets.OrderBy(p => p.Name).ToList();
        }

        var grants = await dbContext.UserPermissionGrants
            .AsNoTracking()
            .OrderByDescending(g => g.CreatedAt)
            .ToListAsync(cancellationToken);

        var userIds = grants.Select(g => g.UserId).Distinct().ToList();
        var branchIds = grants.Where(g => g.BranchId.HasValue).Select(g => g.BranchId!.Value).Distinct().ToList();

        var users = userIds.Count == 0
            ? new Dictionary<Guid, (string FullName, string Email, UserRole Role)>()
            : (await dbContext.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.Email, u.Role }).ToListAsync(cancellationToken))
                .ToDictionary(u => u.Id, u => (u.FullName, u.Email, u.Role));

        var branches = branchIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Branches.AsNoTracking().Where(b => branchIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, b => b.Name, cancellationToken);

        var setMap = sets.ToDictionary(s => s.Id);
        var countsBySet = grants.GroupBy(g => g.PermissionSetId).ToDictionary(g => g.Key, g => g.Count());

        var setDtos = sets.Select(s => new StaffPermissionSetDto(
            s.Id,
            s.Code,
            s.Name,
            s.Description,
            s.GetPermissions(),
            s.IsSystemPreset,
            countsBySet.GetValueOrDefault(s.Id))).ToList();

        var grantDtos = grants.Select(g =>
        {
            var (fullName, email, role) = users.GetValueOrDefault(g.UserId, ("Unknown", string.Empty, UserRole.Teacher));
            return new UserPermissionGrantDto(
                g.Id,
                g.UserId,
                fullName,
                email,
                role,
                g.PermissionSetId,
                setMap.TryGetValue(g.PermissionSetId, out var set) ? set.Name : string.Empty,
                g.BranchId,
                g.BranchId.HasValue ? branches.GetValueOrDefault(g.BranchId.Value) : null,
                g.CreatedAt);
        }).ToList();

        return new StaffPermissionsOverviewDto(StaffPermissions.All, setDtos, grantDtos);
    }
}

public sealed record CreateStaffPermissionSetCommand(
    string Code,
    string Name,
    IReadOnlyList<string> Permissions,
    string? Description = null) : IRequest<Guid>;

internal sealed class CreateStaffPermissionSetCommandValidator : AbstractValidator<CreateStaffPermissionSetCommand>
{
    public CreateStaffPermissionSetCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Permissions).NotEmpty();
    }
}

internal sealed class CreateStaffPermissionSetCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<CreateStaffPermissionSetCommand, Guid>
{
    public async Task<Guid> Handle(CreateStaffPermissionSetCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToLowerInvariant();
        if (await dbContext.StaffPermissionSets.AnyAsync(s => s.Code == code, cancellationToken))
        {
            throw new ConflictException($"Permission set '{code}' already exists.");
        }

        var set = StaffPermissionSet.Create(code, request.Name, request.Permissions, request.Description);
        dbContext.StaffPermissionSets.Add(set);
        await dbContext.SaveChangesAsync(cancellationToken);
        return set.Id;
    }
}

public sealed record UpdateStaffPermissionSetCommand(
    Guid Id,
    string Name,
    IReadOnlyList<string> Permissions,
    string? Description = null) : IRequest;

internal sealed class UpdateStaffPermissionSetCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpdateStaffPermissionSetCommand>
{
    public async Task Handle(UpdateStaffPermissionSetCommand request, CancellationToken cancellationToken)
    {
        var set = await dbContext.StaffPermissionSets
            .SingleOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<StaffPermissionSet>(request.Id);

        set.Update(request.Name, request.Permissions, request.Description);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteStaffPermissionSetCommand(Guid Id) : IRequest;

internal sealed class DeleteStaffPermissionSetCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteStaffPermissionSetCommand>
{
    public async Task Handle(DeleteStaffPermissionSetCommand request, CancellationToken cancellationToken)
    {
        var set = await dbContext.StaffPermissionSets
            .SingleOrDefaultAsync(s => s.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<StaffPermissionSet>(request.Id);

        if (set.IsSystemPreset)
        {
            throw new DomainException("System preset permission sets cannot be deleted (you may edit their permissions).");
        }

        dbContext.StaffPermissionSets.Remove(set);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record AssignUserPermissionGrantCommand(
    Guid UserId,
    Guid PermissionSetId,
    Guid? BranchId = null) : IRequest<Guid>;

internal sealed class AssignUserPermissionGrantCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<AssignUserPermissionGrantCommand, Guid>
{
    public async Task<Guid> Handle(AssignUserPermissionGrantCommand request, CancellationToken cancellationToken)
    {
        var userExists = await dbContext.Users.AsNoTracking().AnyAsync(u => u.Id == request.UserId, cancellationToken);
        if (!userExists)
        {
            throw NotFoundException.For<User>(request.UserId);
        }

        var setExists = await dbContext.StaffPermissionSets.AsNoTracking().AnyAsync(s => s.Id == request.PermissionSetId, cancellationToken);
        if (!setExists)
        {
            throw NotFoundException.For<StaffPermissionSet>(request.PermissionSetId);
        }

        var duplicate = await dbContext.UserPermissionGrants.AnyAsync(
            g => g.UserId == request.UserId && g.PermissionSetId == request.PermissionSetId && g.BranchId == request.BranchId,
            cancellationToken);
        if (duplicate)
        {
            throw new ConflictException("This permission set is already assigned to the user for this scope.");
        }

        var grant = UserPermissionGrant.Create(request.UserId, request.PermissionSetId, request.BranchId);
        dbContext.UserPermissionGrants.Add(grant);
        await dbContext.SaveChangesAsync(cancellationToken);
        return grant.Id;
    }
}

public sealed record RevokeUserPermissionGrantCommand(Guid GrantId) : IRequest;

internal sealed class RevokeUserPermissionGrantCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<RevokeUserPermissionGrantCommand>
{
    public async Task Handle(RevokeUserPermissionGrantCommand request, CancellationToken cancellationToken)
    {
        var grant = await dbContext.UserPermissionGrants
            .SingleOrDefaultAsync(g => g.Id == request.GrantId, cancellationToken)
            ?? throw NotFoundException.For<UserPermissionGrant>(request.GrantId);

        dbContext.UserPermissionGrants.Remove(grant);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
