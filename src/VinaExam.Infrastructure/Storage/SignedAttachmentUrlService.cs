using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Infrastructure.Auth;

namespace VinaExam.Infrastructure.Storage;

internal sealed class SignedAttachmentUrlService(
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider) : ISignedAttachmentUrlService
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(15);

    public string CreateDownloadUrl(Guid attachmentId, Guid tenantId, Guid userId, TimeSpan? ttl = null)
    {
        var lifetime = ttl ?? DefaultTtl;
        var exp = timeProvider.GetUtcNow().Add(lifetime).ToUnixTimeSeconds();
        var sig = ComputeSignature(attachmentId, tenantId, userId, exp);
        return $"/api/v1/assignments/attachments/{attachmentId}/download?exp={exp}&sig={sig}";
    }

    public bool Validate(Guid attachmentId, Guid tenantId, Guid userId, long expiresUnixSeconds, string signature)
    {
        if (string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var nowUnix = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        if (expiresUnixSeconds < nowUnix)
        {
            return false;
        }

        var expected = ComputeSignature(attachmentId, tenantId, userId, expiresUnixSeconds);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var actualBytes = Encoding.UTF8.GetBytes(signature.Trim());
        return expectedBytes.Length == actualBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }

    private string ComputeSignature(Guid attachmentId, Guid tenantId, Guid userId, long exp)
    {
        var keyMaterial = $"vinaexam:attachment:v1:{jwtOptions.Value.SecretKey}";
        var keyBytes = Encoding.UTF8.GetBytes(keyMaterial);
        var payload = $"{attachmentId:N}:{tenantId:N}:{userId:N}:{exp}";
        var hash = HMACSHA256.HashData(keyBytes, Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
