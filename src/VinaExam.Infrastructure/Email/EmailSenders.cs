using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Infrastructure.Email;

internal sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string? fromNameOverride,
        CancellationToken cancellationToken = default)
    {
        using var message = new MimeMessage();
        var effectiveFromName = string.IsNullOrWhiteSpace(fromNameOverride) ? _options.FromName : fromNameOverride.Trim();
        message.From.Add(new MailboxAddress(effectiveFromName, _options.FromEmail));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        using var client = new SmtpClient();
        var secureSocket = _options.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
        await client.ConnectAsync(_options.Host, _options.Port, secureSocket, cancellationToken);

        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            await client.AuthenticateAsync(_options.Username, _options.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }
}

internal sealed partial class FakeEmailSender(ILogger<FakeEmailSender> logger) : IEmailSender
{
    public Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string? fromNameOverride,
        CancellationToken cancellationToken = default)
    {
        LogFakeEmailSent(logger, toEmail, subject);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "[FakeEmail] To={ToEmail} Subject={Subject}")]
    private static partial void LogFakeEmailSent(ILogger logger, string toEmail, string subject);
}
