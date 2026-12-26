using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VinaExam.Domain.Tenancy;

/// <summary>How far one catalog feature is opened beyond the plans that include it, or whether it is switched off everywhere.</summary>
public sealed record FeatureRollout(int Percent, bool IsOff)
{
    public static Dictionary<string, FeatureRollout> Parse(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? []
            : JsonSerializer.Deserialize<Dictionary<string, FeatureRollout>>(json) ?? [];

    /// <summary>The same center always gets the same answer, and raising the percentage never takes the feature away from anyone.</summary>
    public bool Includes(string featureKey, Guid tenantId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{featureKey.ToLowerInvariant()}:{tenantId:N}"));
        return BitConverter.ToUInt32(hash, 0) % 100 < Percent;
    }
}
