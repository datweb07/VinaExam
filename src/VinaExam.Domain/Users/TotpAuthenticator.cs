using System.Security.Cryptography;
using System.Text;

namespace VinaExam.Domain.Users;

/// <summary>
/// Zero-dependency RFC 6238 TOTP authenticator (HMAC-SHA1, 6 digits, 30-second window, ±1 step clock skew tolerance)
/// compatible with Google Authenticator, Microsoft Authenticator, and Authy.
/// </summary>
public static class TotpAuthenticator
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;
    private const int CodeDigits = 6;

    public static string GenerateBase32Secret(int byteLength = 20)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteLength);
        return ToBase32(bytes);
    }

    public static string BuildOtpAuthUri(string issuer, string accountEmail, string base32Secret)
    {
        var encodedIssuer = Uri.EscapeDataString(issuer);
        var encodedAccount = Uri.EscapeDataString(accountEmail);
        return $"otpauth://totp/{encodedIssuer}:{encodedAccount}?secret={base32Secret}&issuer={encodedIssuer}&digits={CodeDigits}&period={StepSeconds}";
    }

    public static string ComputeCode(string base32Secret, DateTimeOffset utcNow)
    {
        var key = FromBase32(base32Secret);
        var counter = utcNow.ToUnixTimeSeconds() / StepSeconds;
        return ComputeHotp(key, counter);
    }

    public static bool VerifyCode(string base32Secret, string? code, DateTimeOffset utcNow, int allowedDriftSteps = 1)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var cleaned = code.Trim().Replace(" ", "", StringComparison.Ordinal);
        if (cleaned.Length != CodeDigits || !cleaned.All(char.IsAsciiDigit))
        {
            return false;
        }

        var key = FromBase32(base32Secret);
        var currentCounter = utcNow.ToUnixTimeSeconds() / StepSeconds;

        for (var offset = -allowedDriftSteps; offset <= allowedDriftSteps; offset++)
        {
            var expected = ComputeHotp(key, currentCounter + offset);
            if (CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expected),
                Encoding.ASCII.GetBytes(cleaned)))
            {
                return true;
            }
        }

        return false;
    }

    public static IReadOnlyList<string> GenerateRecoveryCodes(int count = 8)
    {
        var codes = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            var bytes = RandomNumberGenerator.GetBytes(5);
            var hex = Convert.ToHexString(bytes);
            codes.Add($"{hex[..5]}-{hex[5..]}");
        }

        return codes;
    }

    public static string HashRecoveryCode(string code)
    {
        var normalized = code.Trim().ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash);
    }

    private static string ComputeHotp(byte[] key, long counter)
    {
        Span<byte> counterBytes = stackalloc byte[8];
        for (var i = 7; i >= 0; i--)
        {
            counterBytes[i] = (byte)(counter & 0xFF);
            counter >>= 8;
        }

        Span<byte> hmac = stackalloc byte[20];
#pragma warning disable CA5350 // RFC 6238 TOTP default algorithm required by Google/Microsoft Authenticator.
        HMACSHA1.HashData(key, counterBytes, hmac);
#pragma warning restore CA5350

        var offset = hmac[^1] & 0x0F;
        var binary =
            ((hmac[offset] & 0x7F) << 24)
            | ((hmac[offset + 1] & 0xFF) << 16)
            | ((hmac[offset + 2] & 0xFF) << 8)
            | (hmac[offset + 3] & 0xFF);

        var otp = binary % 1_000_000;
        return otp.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static string ToBase32(ReadOnlySpan<byte> data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        var buffer = 0;
        var bitsLeft = 0;

        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                sb.Append(Base32Alphabet[(buffer >> (bitsLeft - 5)) & 31]);
                bitsLeft -= 5;
            }
        }

        if (bitsLeft > 0)
        {
            sb.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 31]);
        }

        return sb.ToString();
    }

    internal static byte[] FromBase32(string base32)
    {
        var cleaned = base32.Trim().TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>((cleaned.Length * 5) / 8);
        var buffer = 0;
        var bitsLeft = 0;

        foreach (var ch in cleaned)
        {
            var val = Base32Alphabet.IndexOf(ch, StringComparison.Ordinal);
            if (val < 0)
            {
                continue;
            }

            buffer = (buffer << 5) | val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                output.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }

        return output.ToArray();
    }
}
