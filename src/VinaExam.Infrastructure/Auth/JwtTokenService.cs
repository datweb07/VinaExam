using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Auth;

internal sealed class JwtTokenService(
    IOptions<JwtOptions> options,
    TimeProvider timeProvider) : ITokenService
{
    private readonly JwtOptions _options = options.Value;

    public const string TenantIdClaimType = "tenant_id";
    public const string TenantSlugClaimType = "tenant_slug";
    public const string ImpersonatorIdClaimType = "impersonator_id";
    public const string ImpersonatorEmailClaimType = "impersonator_email";
    public const string SupportSessionIdClaimType = "support_session_id";
    public const string ImpersonationReadOnlyClaimType = "impersonation_readonly";

    public AccessTokenResult GenerateSupportAccessToken(
        User targetAdmin,
        string tenantSlug,
        Guid sessionId,
        Guid impersonatorUserId,
        string impersonatorEmail,
        DateTimeOffset expiresAt,
        bool isReadOnly = true)
    {
        var now = timeProvider.GetUtcNow();
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, targetAdmin.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, targetAdmin.Email),
            new(JwtRegisteredClaimNames.Name, targetAdmin.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
            new(ClaimTypes.Role, targetAdmin.Role.ToString()),
            new(ImpersonatorIdClaimType, impersonatorUserId.ToString()),
            new(ImpersonatorEmailClaimType, impersonatorEmail),
            new(SupportSessionIdClaimType, sessionId.ToString()),
            new(ImpersonationReadOnlyClaimType, isReadOnly ? "true" : "false"),
        };

        if (targetAdmin.TenantId.HasValue)
        {
            claims.Add(new Claim(TenantIdClaimType, targetAdmin.TenantId.Value.ToString()));
        }

        if (!string.IsNullOrWhiteSpace(tenantSlug))
        {
            claims.Add(new Claim(TenantSlugClaimType, tenantSlug.Trim().ToLowerInvariant()));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        var serialized = new JwtSecurityTokenHandler().WriteToken(token);
        return new AccessTokenResult(serialized, expiresAt);
    }

    public AccessTokenResult GenerateAccessToken(User user, string? tenantSlug = null)
    {
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Name, user.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
            new(ClaimTypes.Role, user.Role.ToString()),
        };

        if (user.TenantId.HasValue)
        {
            claims.Add(new Claim(TenantIdClaimType, user.TenantId.Value.ToString()));
        }

        if (!string.IsNullOrWhiteSpace(tenantSlug))
        {
            claims.Add(new Claim(TenantSlugClaimType, tenantSlug.Trim().ToLowerInvariant()));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        var serialized = new JwtSecurityTokenHandler().WriteToken(token);
        return new AccessTokenResult(serialized, expiresAt);
    }

    public GeneratedRefreshToken GenerateRefreshToken()
    {
        var rawBytes = RandomNumberGenerator.GetBytes(64);
        var rawToken = Convert.ToBase64String(rawBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var expiresAt = timeProvider.GetUtcNow().AddDays(_options.RefreshTokenDays);
        return new GeneratedRefreshToken(rawToken, HashToken(rawToken), expiresAt);
    }

    public string HashToken(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }
}
