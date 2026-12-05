using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Users;
using VinaExam.Infrastructure.Auth;

namespace VinaExam.UnitTests.Infrastructure.Auth;

public sealed class AspNetPasswordHasherTests
{
    [Fact]
    public void HashAndVerify_UsesUniqueSaltAndValidatesCorrectly()
    {
        var hasher = new AspNetPasswordHasher();
        var user = User.Create("student@vinaexam.vn", "Student One", UserRole.Student);

        var hash1 = hasher.Hash(user, "Secret@123");
        var hash2 = hasher.Hash(user, "Secret@123");

        hash1.Should().NotBe(hash2);
        hash1.Should().NotContain("Secret@123");
        hasher.Verify(user, hash1, "Secret@123").Should().Be(PasswordVerifyResult.Success);
        hasher.Verify(user, hash1, "Wrong@123").Should().Be(PasswordVerifyResult.Failed);
    }
}
