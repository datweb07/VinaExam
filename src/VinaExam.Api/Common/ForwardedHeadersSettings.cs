using System.ComponentModel.DataAnnotations;
using System.Net;

namespace VinaExam.Api.Common;

/// <summary>
/// Configuration for <c>UseForwardedHeaders</c> so client IP and HTTPS scheme are resolved accurately
/// behind reverse proxies (Render, Nginx, Cloudflare) without trusting spoofed <c>X-Forwarded-For</c> headers
/// from untrusted peers.
/// </summary>
internal sealed class ForwardedHeadersSettings : IValidatableObject
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>When false, forwarded headers are ignored completely.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Maximum number of reverse proxy hops to trust (default 1).</summary>
    [Range(1, 10)]
    public int ForwardLimit { get; init; } = 1;

    /// <summary>Explicit trusted proxy IP addresses (in addition to loopback 127.0.0.1 / ::1).</summary>
    public string[] KnownProxies { get; init; } = [];

    /// <summary>Explicit trusted proxy CIDRs (e.g. <c>10.0.0.0/8</c>, <c>172.16.0.0/12</c>).</summary>
    public string[] KnownNetworks { get; init; } = [];

    /// <summary>
    /// Explicit opt-in for managed PaaS proxies (such as Render) whose internal proxy IP range is dynamic.
    /// Leave <c>false</c> whenever the API could be directly reachable without the platform proxy.
    /// </summary>
    public bool TrustAllProxies { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var proxy in KnownProxies)
        {
            if (string.IsNullOrWhiteSpace(proxy) || !IPAddress.TryParse(proxy.Trim(), out _))
            {
                yield return new ValidationResult(
                    $"Invalid IP address '{proxy}' in ForwardedHeaders:KnownProxies.",
                    [nameof(KnownProxies)]);
            }
        }

        foreach (var cidr in KnownNetworks)
        {
            if (!TryParseNetwork(cidr, out _, out _))
            {
                yield return new ValidationResult(
                    $"Invalid CIDR '{cidr}' in ForwardedHeaders:KnownNetworks. Expected '<ip>/<prefixLength>'.",
                    [nameof(KnownNetworks)]);
            }
        }
    }

    internal static bool TryParseNetwork(string? cidr, out IPAddress address, out int prefixLength)
    {
        address = IPAddress.None;
        prefixLength = 0;

        if (string.IsNullOrWhiteSpace(cidr))
        {
            return false;
        }

        var parts = cidr.Trim().Split('/', StringSplitOptions.TrimEntries);
        if (parts.Length != 2
            || !IPAddress.TryParse(parts[0], out var parsedIp)
            || !int.TryParse(parts[1], out var parsedPrefix))
        {
            return false;
        }

        var maxPrefix = parsedIp.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128;
        if (parsedPrefix < 0 || parsedPrefix > maxPrefix)
        {
            return false;
        }

        address = parsedIp;
        prefixLength = parsedPrefix;
        return true;
    }
}
