using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Common.Interfaces;

public static class StaffScopeExtensions
{
    /// <summary>Stops branch-limited staff from creating or moving a record outside their branches.</summary>
    public static void EnsureBranch(this ICurrentUser currentUser, Guid? branchId)
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        if (currentUser.BranchScope is { } scope && (branchId is null || !scope.Contains(branchId.Value)))
        {
            throw new ForbiddenException("You can only work with records in your own branch.");
        }
    }

    /// <summary>Delegated staff look after student and parent accounts only, so nobody can raise their own access.</summary>
    public static void EnsureCanManageAccount(this ICurrentUser currentUser, UserRole targetRole)
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        if (currentUser.IsDelegatedStaff && targetRole is not (UserRole.Student or UserRole.Parent))
        {
            throw new ForbiddenException("Only a center administrator can manage staff accounts.");
        }
    }
}
