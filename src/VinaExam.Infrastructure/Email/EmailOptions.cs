using System.ComponentModel.DataAnnotations;

namespace VinaExam.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary><c>Resend</c> (HTTPS API - recommended on Render/cloud), <c>Smtp</c> (MailKit), or <c>Fake</c> (log-only).</summary>
    public string Provider { get; init; } = "Fake";

    /// <summary>API key for HTTP email providers such as Resend. Falls back to <see cref="Password"/> if omitted.</summary>
    public string? ApiKey { get; init; }

    /// <summary>Per-email network timeout in seconds (prevents slow/blocked SMTP from stalling OutboxEmailWorker).</summary>
    [Range(5, 60)]
    public int TimeoutSeconds { get; init; } = 15;

    public string Host { get; init; } = "localhost";

    public int Port { get; init; } = 1025;

    public bool UseSsl { get; init; }

    public string? Username { get; init; }

    public string? Password { get; init; }

    public string FromEmail { get; init; } = "no-reply@vinaexam.vn";

    public string FromName { get; init; } = "VinaExam";

    /// <summary>Enables outbound token-bucket throttling in <c>OutboxEmailWorker</c> to protect SMTP provider quotas.</summary>
    public bool EnableOutboundRateLimit { get; init; } = true;

    /// <summary>Sustained outbound email budget replenished per minute.</summary>
    [Range(1, 10000)]
    public int MaxEmailsPerMinute { get; init; } = 60;

    /// <summary>Maximum burst of emails sent before waiting for token replenishment.</summary>
    [Range(1, 1000)]
    public int OutboundBurstLimit { get; init; } = 20;
}
