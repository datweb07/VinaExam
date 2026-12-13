using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Users;

public sealed record GetUserByIdQuery(Guid Id) : IRequest<UserDto>;

internal sealed class GetUserByIdQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetUserByIdQuery, UserDto>
{
    public async Task<UserDto> Handle(GetUserByIdQuery request, CancellationToken cancellationToken) =>
        await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == request.Id)
            .Select(u => new UserDto(
                u.Id,
                u.Email,
                u.FullName,
                u.Role,
                u.IsActive,
                u.LastLoginAt,
                u.CreatedAt,
                u.TwoFactorEnabled))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw NotFoundException.For<User>(request.Id);
}
