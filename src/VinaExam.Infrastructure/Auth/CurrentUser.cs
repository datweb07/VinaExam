using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Auth;

internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            var raw = Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub)
                ?? Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public Guid? TenantId
    {
        get
        {
            var raw = Principal?.FindFirstValue(JwtTokenService.TenantIdClaimType);
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? TenantSlug => Principal?.FindFirstValue(JwtTokenService.TenantSlugClaimType);

    public string? Email =>
        Principal?.FindFirstValue(JwtRegisteredClaimNames.Email)
        ?? Principal?.FindFirstValue(ClaimTypes.Email);

    public UserRole? Role
    {
        get
        {
            if (Delegation is not null)
            {
                return UserRole.Admin;
            }

            var raw = Principal?.FindFirstValue(ClaimTypes.Role);
            return Enum.TryParse<UserRole>(raw, out var role) ? role : null;
        }
    }

    private StaffDelegation? Delegation => httpContextAccessor.HttpContext?.Features.Get<StaffDelegation>();

    public bool IsDelegatedStaff => Delegation is not null;

    public IReadOnlyList<Guid>? BranchScope => Delegation?.BranchIds;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public string? IpAddress => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent => httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString();

    public string? TraceId => httpContextAccessor.HttpContext?.TraceIdentifier;
}
