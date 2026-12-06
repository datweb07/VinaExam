using System.Text.RegularExpressions;

namespace VinaExam.Domain.Tenancy;

/// <summary>
/// Extracts platform SaaS subscription payment reference codes (e.g. <c>SUB2026A1B2C3D4</c>)
/// from bank transfer descriptions. Distinct from tenant tuition invoice codes (<c>VEX...</c>).
/// </summary>
public static partial class PlatformSubscriptionCodeParser
{
    [GeneratedRegex(@"\b(SUB[A-Z0-9]{8,16})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SubCodeRegex();

    public static string? Extract(string? transferContent)
    {
        if (string.IsNullOrWhiteSpace(transferContent))
        {
            return null;
        }

        var match = SubCodeRegex().Match(transferContent);
        return match.Success ? match.Groups[1].Value.ToUpperInvariant() : null;
    }

    public static string GenerateCode(DateTimeOffset now)
    {
        var randomPart = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        return $"SUB{now:yyyy}{randomPart}";
    }
}
