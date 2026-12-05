using Microsoft.AspNetCore.Identity;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Auth;

/// <summary>
/// Wraps ASP.NET Core Identity's PBKDF2-HMAC-SHA512 <see cref="PasswordHasher{TUser}"/>
/// so Domain and Application stay independent of ASP.NET Core Identity.
/// </summary>
internal sealed class AspNetPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(User user, string password) =>
        _hasher.HashPassword(user, password);

    public PasswordVerifyResult Verify(User user, string hashedPassword, string providedPassword) =>
        _hasher.VerifyHashedPassword(user, hashedPassword, providedPassword) switch
        {
            PasswordVerificationResult.Success => PasswordVerifyResult.Success,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordVerifyResult.SuccessRehashNeeded,
            _ => PasswordVerifyResult.Failed,
        };
}
