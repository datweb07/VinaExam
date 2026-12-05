using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using VinaExam.Domain.Users;
using VinaExam.Infrastructure.Auth;

namespace VinaExam.UnitTests.Infrastructure.Auth;

public sealed class JwtTokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);

    private static JwtTokenService CreateService() =>
        new(
            Options.Create(new JwtOptions
            {
                Issuer = "VinaExam.Test",
                Audience = "VinaExam.Client",
                SecretKey = "Unit-Test-Only-Signing-Key-With-Enough-Entropy-2026!",
                AccessTokenMinutes = 15,
                RefreshTokenDays = 7,
            }),
            new FakeTimeProvider(Now));

    [Fact]
    public void GenerateAccessToken_ContainsExpectedClaimsAndExpiry()
    {
        var service = CreateService();
        var user = User.Create("teacher@vinaexam.vn", "Teacher One", UserRole.Teacher);

        var result = service.GenerateAccessToken(user);

        result.ExpiresAt.Should().Be(Now.AddMinutes(15));
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);
        jwt.Issuer.Should().Be("VinaExam.Test");
        jwt.Audiences.Should().Contain("VinaExam.Client");
        jwt.Claims.Should().Contain(c => c.Type == JwtRegisteredClaimNames.Email && c.Value == "teacher@vinaexam.vn");
        jwt.Claims.Should().Contain(c => c.Type == ClaimTypes.Role && c.Value == nameof(UserRole.Teacher));
    }

    [Fact]
    public void GenerateRefreshToken_ProducesUniqueTokensWithDeterministicHash()
    {
        var service = CreateService();

        var first = service.GenerateRefreshToken();
        var second = service.GenerateRefreshToken();

        first.RawToken.Should().NotBe(second.RawToken);
        first.TokenHash.Should().Be(service.HashToken(first.RawToken));
        first.TokenHash.Should().NotBe(first.RawToken);
        first.ExpiresAt.Should().Be(Now.AddDays(7));
    }
}
