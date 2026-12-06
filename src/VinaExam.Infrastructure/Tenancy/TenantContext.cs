using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Infrastructure.Tenancy;

/// <summary>
/// Scoped per-request / per-job tenant context. Fail-closed by default (<see cref="CurrentTenantId"/> is null
/// and <see cref="IsBypassed"/> is false until explicitly resolved by middleware, auth handler, or worker).
/// </summary>
internal sealed partial class TenantContext(ILogger<TenantContext> logger) : ITenantContext
{
    private int _bypassDepth;

    public Guid? CurrentTenantId { get; private set; }

    public string? CurrentTenantSlug { get; private set; }

    public bool IsBypassed => _bypassDepth > 0;

    public Guid GetRequiredTenantId() =>
        CurrentTenantId ?? throw new InvalidOperationException("No tenant context is resolved for the current operation.");

    public void SetTenant(Guid tenantId, string? slug = null)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("TenantId cannot be empty.", nameof(tenantId));
        }

        CurrentTenantId = tenantId;
        CurrentTenantSlug = string.IsNullOrWhiteSpace(slug) ? null : slug.Trim().ToLowerInvariant();
    }

    public void ClearTenant()
    {
        CurrentTenantId = null;
        CurrentTenantSlug = null;
    }

    public IDisposable BeginBypassScope(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        _bypassDepth++;
        LogTenantFilterBypassed(logger, reason, _bypassDepth);
        return new BypassHandle(this);
    }

    private void EndBypassScope()
    {
        if (_bypassDepth > 0)
        {
            _bypassDepth--;
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Tenant query filter bypassed (depth={Depth}): {Reason}")]
    private static partial void LogTenantFilterBypassed(ILogger logger, string reason, int depth);

    private sealed class BypassHandle(TenantContext owner) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            owner.EndBypassScope();
        }
    }
}

/// <summary>Fallback null tenant context for EF Core design-time tooling.</summary>
internal sealed class DesignTimeTenantContext : ITenantContext
{
    public static readonly DesignTimeTenantContext Instance = new();

    public Guid? CurrentTenantId => null;

    public string? CurrentTenantSlug => null;

    public bool IsBypassed => true;

    public Guid GetRequiredTenantId() => throw new InvalidOperationException("Design-time context has no tenant.");

    public void SetTenant(Guid tenantId, string? slug = null)
    {
    }

    public void ClearTenant()
    {
    }

    public IDisposable BeginBypassScope(string reason) => NoOpDisposable.Instance;

    private sealed class NoOpDisposable : IDisposable
    {
        public static readonly NoOpDisposable Instance = new();

        public void Dispose()
        {
        }
    }
}

/// <summary>Encrypts per-tenant payment secrets using ASP.NET Core Data Protection.</summary>
internal sealed class TenantSecretProtector(IDataProtectionProvider dataProtectionProvider) : ITenantSecretProtector
{
    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector("VinaExam.Tenancy.PaymentSecrets.v1");

    public string Protect(string plaintext)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintext);
        return _protector.Protect(plaintext.Trim());
    }

    public string? Unprotect(string? protectedValue)
    {
        if (string.IsNullOrWhiteSpace(protectedValue))
        {
            return null;
        }

        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}
