using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence.Interceptors;

/// <summary>Revokes Google links whenever a user's persisted role is promoted to an administrator.</summary>
internal sealed class GoogleRolePromotionInterceptor(ICurrentUser currentUser, TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        RevokeLinks(eventData.Context).GetAwaiter().GetResult();
        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await RevokeLinks(eventData.Context, cancellationToken);
        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private async Task RevokeLinks(DbContext? context, CancellationToken cancellationToken = default)
    {
        if (context is null) return;
        var escalations = context.ChangeTracker.Entries<User>()
            .Where(e => e.State == EntityState.Modified
                && e.Property(u => u.Role).IsModified
                && e.Property(u => u.Role).CurrentValue is UserRole.Admin or UserRole.SuperAdmin
                && e.Property(u => u.Role).OriginalValue is not (UserRole.Admin or UserRole.SuperAdmin))
            .Select(e => e.Entity).ToArray();

        foreach (var user in escalations)
        {
            var links = await context.Set<UserExternalLogin>()
                .IgnoreQueryFilters()
                .Where(x => x.UserId == user.Id && x.TenantId == user.TenantId)
                .ToListAsync(cancellationToken);
            if (links.Count == 0) continue;
            context.RemoveRange(links);
            context.Set<AuditLog>().Add(AuditLog.Create(user.Id, user.Email, "Auth.GoogleLinksRevoked",
                nameof(UserExternalLogin), user.Id.ToString(), null,
                JsonSerializer.Serialize(new { count = links.Count, reason = "RolePromotedToAdministrator" }),
                currentUser.IpAddress, currentUser.UserAgent, currentUser.TraceId, clock.GetUtcNow()));
        }
    }
}
