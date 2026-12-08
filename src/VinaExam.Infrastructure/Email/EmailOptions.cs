using System.ComponentModel.DataAnnotations;

namespace VinaExam.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary><c>Smtp</c> (MailKit -> Mailpit in Docker or real SMTP in prod) or <c>Fake</c> (log-only).</summary>
    public string Provider { get; init; } = "Fake";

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
