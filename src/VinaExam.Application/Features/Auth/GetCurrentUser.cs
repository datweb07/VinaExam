using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

public sealed record GetCurrentUserQuery : IRequest<AuthUserDto>;

internal sealed class GetCurrentUserQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetCurrentUserQuery, AuthUserDto>
{
    public async Task<AuthUserDto> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        if (currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue)
        {
            using (tenantContext.BeginBypassScope("SuperAdmin self profile lookup"))
            {
                return await dbContext.Users
                    .AsNoTracking()
                    .Where(u => u.Id == userId && u.TenantId == null)
                    .Select(u => new AuthUserDto(u.Id, u.Email, u.FullName, u.Role, u.AvatarUrl, u.TenantId, null, u.PasswordHash != null))
                    .SingleOrDefaultAsync(cancellationToken)
                    ?? throw new UnauthorizedException("User not found.");
            }
        }

        return await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new AuthUserDto(u.Id, u.Email, u.FullName, u.Role, u.AvatarUrl, u.TenantId, currentUser.TenantSlug, u.PasswordHash != null))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new UnauthorizedException("User not found.");
    }
}
