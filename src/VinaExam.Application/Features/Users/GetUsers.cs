using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Users;

public sealed record GetUsersQuery : PagedRequest, IRequest<PagedResult<UserDto>>
{
    public UserRole? Role { get; init; }

    public bool? IsActive { get; init; }
}

internal sealed class GetUsersQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetUsersQuery, PagedResult<UserDto>>
{
    public async Task<PagedResult<UserDto>> Handle(GetUsersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Users.AsNoTracking();

        if (request.Role.HasValue)
        {
            query = query.Where(u => u.Role == request.Role.Value);
        }

        if (request.IsActive.HasValue)
        {
            query = query.Where(u => u.IsActive == request.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(u => u.Email.Contains(term) || u.FullName.Contains(term));
        }

        query = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
        {
            ("EMAIL", false) => query.OrderBy(u => u.Email),
            ("EMAIL", true) => query.OrderByDescending(u => u.Email),
            ("FULLNAME", false) => query.OrderBy(u => u.FullName),
            ("FULLNAME", true) => query.OrderByDescending(u => u.FullName),
            ("ROLE", false) => query.OrderBy(u => u.Role).ThenBy(u => u.FullName),
            ("ROLE", true) => query.OrderByDescending(u => u.Role).ThenBy(u => u.FullName),
            (_, true) => query.OrderByDescending(u => u.CreatedAt),
            _ => query.OrderBy(u => u.CreatedAt),
        };

        return await query
            .Select(u => new UserDto(
                u.Id,
                u.Email,
                u.FullName,
                u.Role,
                u.IsActive,
                u.LastLoginAt,
                u.CreatedAt))
            .ToPagedResultAsync(request.NormalizedPage, request.NormalizedPageSize, cancellationToken);
    }
}
