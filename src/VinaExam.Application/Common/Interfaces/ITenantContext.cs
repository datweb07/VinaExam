namespace VinaExam.Application.Common.Interfaces;

/// <summary>
/// Holds the resolved tenant for the current request or background job scope.
/// Never populated from untrusted client <c>TenantId</c> fields on authenticated requests.
/// </summary>
public interface ITenantContext
{
    Guid? CurrentTenantId { get; }

    string? CurrentTenantSlug { get; }

    /// <summary>
    /// True ONLY inside an explicit <see cref="BeginBypassScope"/> block (e.g., SuperAdmin platform queries,
    /// background job tenant enumeration, webhook routing, or database seeding).
    /// </summary>
    bool IsBypassed { get; }

    /// <summary>Returns the current tenant ID or throws <see cref="InvalidOperationException"/> if unresolved.</summary>
    Guid GetRequiredTenantId();

    void SetTenant(Guid tenantId, string? slug = null);

    void ClearTenant();

    /// <summary>Temporarily bypasses the global tenant query filter for a documented platform operation.</summary>
    IDisposable BeginBypassScope(string reason);
}

/// <summary>Encrypts and decrypts per-tenant payment secrets (e.g., SePay webhook API keys).</summary>
public interface ITenantSecretProtector
{
    string Protect(string plaintext);

    string? Unprotect(string? protectedValue);
}
