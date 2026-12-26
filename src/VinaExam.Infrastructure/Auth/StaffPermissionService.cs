using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Infrastructure.Auth;

/// <summary>Set on the request once a permission set has allowed the endpoint.</summary>
public sealed record StaffDelegation(string Permission, IReadOnlyList<Guid>? BranchIds);

internal sealed class StaffPermissionService(IAppDbContext dbContext) : IStaffPermissionService
{
    public async Task<IReadOnlyList<StaffPermissionGrant>> GetGrantsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var rows = await (
            from g in dbContext.UserPermissionGrants.AsNoTracking()
            join s in dbContext.StaffPermissionSets.AsNoTracking() on g.PermissionSetId equals s.Id
            where g.UserId == userId
            select new { g.BranchId, Set = s })
            .ToListAsync(cancellationToken);

        return rows
            .SelectMany(r => r.Set.GetPermissions().Select(p => (Permission: p, r.BranchId)))
            .GroupBy(x => x.Permission)
            .Select(g => new StaffPermissionGrant(
                g.Key,
                g.Any(x => x.BranchId is null) ? null : g.Select(x => x.BranchId!.Value).Distinct().ToList()))
            .ToList();
    }
}
