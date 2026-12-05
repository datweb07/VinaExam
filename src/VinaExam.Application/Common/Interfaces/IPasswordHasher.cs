using VinaExam.Domain.Users;

namespace VinaExam.Application.Common.Interfaces;

public enum PasswordVerifyResult
{
    Failed = 0,
    Success = 1,
    SuccessRehashNeeded = 2,
}

public interface IPasswordHasher
{
    string Hash(User user, string password);

    PasswordVerifyResult Verify(User user, string hashedPassword, string providedPassword);
}
