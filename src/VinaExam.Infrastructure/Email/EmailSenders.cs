using System.Net.Http.Headers;
using System.Net.Http.Json;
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

        using var client = new SmtpClient
        {
            Timeout = Math.Clamp(_options.TimeoutSeconds, 5, 60) * 1000,
        };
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

/// <summary>
/// Dispatches transactional emails over HTTPS (port 443) via the Resend REST API.
/// Ideal for Render/cloud environments where outbound SMTP ports (25/465/587) are blocked.
/// </summary>
internal sealed class ResendEmailSender(
    IHttpClientFactory httpClientFactory,
    IOptions<EmailOptions> options) : IEmailSender
{
    internal const string HttpClientName = "ResendEmail";
    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string? fromNameOverride,
        CancellationToken cancellationToken = default)
    {
        var apiKey = !string.IsNullOrWhiteSpace(_options.ApiKey) ? _options.ApiKey.Trim() : _options.Password?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Resend API key is not configured (set Email__ApiKey or Email__Password).");
        }

        var effectiveFromName = string.IsNullOrWhiteSpace(fromNameOverride) ? _options.FromName : fromNameOverride.Trim();
        var fromHeader = $"{effectiveFromName} <{_options.FromEmail}>";

        using var client = httpClientFactory.CreateClient(HttpClientName);
        client.Timeout = TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 5, 60));

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new
        {
            from = fromHeader,
            to = new[] { toEmail },
            subject,
            html = htmlBody,
        });

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var snippet = body.Length > 300 ? body[..300] : body;
            throw new InvalidOperationException($"Resend API returned {(int)response.StatusCode}: {snippet}");
        }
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
