using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.UnitTests.Domain.Users;

public sealed class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WhenExpiresBeforeCreated_ThrowsDomainException()
    {
        var act = () => RefreshToken.Create(Guid.NewGuid(), "hash", Guid.NewGuid(), Now, Now, "127.0.0.1");

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void IsActive_ReflectsExpirationAndRevocation()
    {
        var token = RefreshToken.Create(Guid.NewGuid(), "hash", Guid.NewGuid(), Now, Now.AddDays(7), "127.0.0.1");

        token.IsActive(Now.AddDays(6)).Should().BeTrue();
        token.IsActive(Now.AddDays(7)).Should().BeFalse();

        token.Revoke(Now.AddHours(1), "127.0.0.1", "Rotated", "next-hash");

        token.IsRevoked.Should().BeTrue();
        token.IsActive(Now.AddHours(2)).Should().BeFalse();
        token.ReplacedByTokenHash.Should().Be("next-hash");
    }

    [Fact]
    public void Revoke_CalledTwice_PreservesOriginalRevocationReason()
    {
        var token = RefreshToken.Create(Guid.NewGuid(), "hash", Guid.NewGuid(), Now, Now.AddDays(7), "127.0.0.1");

        token.Revoke(Now.AddMinutes(5), "1.1.1.1", "Rotated", "hash-2");
        token.Revoke(Now.AddMinutes(10), "2.2.2.2", "Reuse detected", "hash-3");

        token.RevokedReason.Should().Be("Rotated");
        token.RevokedByIp.Should().Be("1.1.1.1");
        token.ReplacedByTokenHash.Should().Be("hash-2");
    }
}
