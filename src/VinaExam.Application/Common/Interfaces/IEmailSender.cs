namespace VinaExam.Application.Common.Interfaces;

/// <summary>Abstraction for outbound transactional email (MailKit/Mailpit locally, SMTP in prod, Fake in tests).</summary>
public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default) =>
        SendAsync(toEmail, subject, htmlBody, fromNameOverride: null, cancellationToken);

    Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string? fromNameOverride,
        CancellationToken cancellationToken = default);
}
