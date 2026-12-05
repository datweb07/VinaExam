using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;

namespace VinaExam.Application.Features.Auth;

public sealed record GetCurrentUserQuery : IRequest<AuthUserDto>;

internal sealed class GetCurrentUserQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetCurrentUserQuery, AuthUserDto>
{
    public async Task<AuthUserDto> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        return await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new AuthUserDto(u.Id, u.Email, u.FullName, u.Role, u.AvatarUrl))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new UnauthorizedException("User not found.");
    }
}
