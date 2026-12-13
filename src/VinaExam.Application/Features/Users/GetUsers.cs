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

    public Guid? ClassGroupId { get; init; }

    public bool? TwoFactorEnabled { get; init; }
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

        if (request.TwoFactorEnabled.HasValue)
        {
            query = query.Where(u => u.TwoFactorEnabled == request.TwoFactorEnabled.Value);
        }

        if (request.ClassGroupId.HasValue)
        {
            var classId = request.ClassGroupId.Value;
            query = query.Where(u =>
                dbContext.Enrollments.Any(e => e.ClassGroupId == classId && e.StudentId == u.Id));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates ToLower() to SQL LOWER(); ToLowerInvariant/StringComparison are not translated by Npgsql.
            query = query.Where(u => u.NormalizedEmail.Contains(term) || u.FullName.ToLower().Contains(term));
#pragma warning restore CA1304, CA1311, CA1862
        }

        query = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
        {
            ("EMAIL", false) => query.OrderBy(u => u.Email).ThenBy(u => u.Id),
            ("EMAIL", true) => query.OrderByDescending(u => u.Email).ThenByDescending(u => u.Id),
            ("FULLNAME", false) => query.OrderBy(u => u.FullName).ThenBy(u => u.Id),
            ("FULLNAME", true) => query.OrderByDescending(u => u.FullName).ThenByDescending(u => u.Id),
            ("ROLE", false) => query.OrderBy(u => u.Role).ThenBy(u => u.FullName).ThenBy(u => u.Id),
            ("ROLE", true) => query.OrderByDescending(u => u.Role).ThenBy(u => u.FullName).ThenByDescending(u => u.Id),
            (_, true) => query.OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id),
            _ => query.OrderBy(u => u.CreatedAt).ThenBy(u => u.Id),
        };

        return await query
            .Select(u => new UserDto(
                u.Id,
                u.Email,
                u.FullName,
                u.Role,
                u.IsActive,
                u.LastLoginAt,
                u.CreatedAt,
                u.TwoFactorEnabled))
            .ToPagedResultAsync(request.NormalizedPage, request.NormalizedPageSize, cancellationToken);
    }
}
