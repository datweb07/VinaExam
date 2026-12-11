using VinaExam.Domain.Common;

namespace VinaExam.Domain.Users;

public enum ExternalLoginProvider
{
    Google = 1,
}

/// <summary>A tenant-scoped identity provider account linked to one local user.</summary>
public sealed class UserExternalLogin : Entity, ITenantEntity
{
    private UserExternalLogin()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public ExternalLoginProvider Provider { get; private set; }

    public string ProviderSubject { get; private set; } = string.Empty;

    public string EmailAtLink { get; private set; } = string.Empty;

    public DateTimeOffset LinkedAt { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    public static UserExternalLogin Create(Guid tenantId, Guid userId, ExternalLoginProvider provider,
        string providerSubject, string emailAtLink, DateTimeOffset linkedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerSubject);
        ArgumentException.ThrowIfNullOrWhiteSpace(emailAtLink);
        return new UserExternalLogin
        {
            TenantId = tenantId,
            UserId = userId,
            Provider = provider,
            ProviderSubject = providerSubject.Trim(),
            EmailAtLink = emailAtLink.Trim(),
            LinkedAt = linkedAt,
        };
    }

    public void RecordLogin(DateTimeOffset at) => LastLoginAt = at;
}
