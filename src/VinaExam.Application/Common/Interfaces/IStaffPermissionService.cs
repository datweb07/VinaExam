namespace VinaExam.Application.Common.Interfaces;

/// <summary>What a permission set lets one staff member do. No branch list means every branch.</summary>
public sealed record StaffPermissionGrant(string Permission, IReadOnlyList<Guid>? BranchIds);

/// <summary>Reads grants from the database on every request, so revoking one works at once.</summary>
public interface IStaffPermissionService
{
    Task<IReadOnlyList<StaffPermissionGrant>> GetGrantsAsync(Guid userId, CancellationToken cancellationToken = default);
}
