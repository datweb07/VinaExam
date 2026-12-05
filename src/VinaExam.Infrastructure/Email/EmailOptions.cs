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
}
