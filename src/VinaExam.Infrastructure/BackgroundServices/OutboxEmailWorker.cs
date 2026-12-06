using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodically processes pending <see cref="Domain.Notifications.OutboxMessage"/> entries
/// and delivers emails via <see cref="IEmailSender"/> (Mailpit SMTP in local Docker, or Fake).
/// </summary>
internal sealed partial class OutboxEmailWorker(
    IServiceScopeFactory scopeFactory,
    IEmailSender emailSender,
    TimeProvider timeProvider,
    ILogger<OutboxEmailWorker> logger) : BackgroundService
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OutboxEmailWorker encountered an error while polling.")]
    private static partial void LogPollingError(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to dispatch outbox email {OutboxId} (attempt {Attempt}).")]
    private static partial void LogDispatchError(ILogger logger, Exception ex, Guid outboxId, int attempt);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogPollingError(logger, ex);
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    internal async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        // Explicit bypass: OutboxEmailWorker dispatches platform + active tenant emails across all tenants.
        using (tenantContext.BeginBypassScope("OutboxEmailWorker cross-tenant email dispatch"))
        {
            var now = timeProvider.GetUtcNow();
            var tenantMeta = await dbContext.Tenants
                .AsNoTracking()
                .Select(t => new { t.Id, t.Status, t.FromName, t.Name })
                .ToDictionaryAsync(t => t.Id, cancellationToken);

            var pending = await dbContext.OutboxMessages
                .Where(m => m.ProcessedAt == null
                    && m.Attempts < MaxAttempts
                    && (m.NextRetryAt == null || m.NextRetryAt <= now)
                    && m.Type == EmailOutboxPayload.OutboxType)
                .OrderBy(m => m.OccurredAt)
                .Take(20)
                .ToListAsync(cancellationToken);

            if (pending.Count == 0)
            {
                return;
            }

            foreach (var message in pending)
            {
                string? fromNameOverride = null;
                if (message.TenantId.HasValue && tenantMeta.TryGetValue(message.TenantId.Value, out var tInfo))
                {
                    if (tInfo.Status == TenantStatus.Suspended)
                    {
                        continue;
                    }

                    fromNameOverride = !string.IsNullOrWhiteSpace(tInfo.FromName) ? tInfo.FromName : tInfo.Name;
                }

                try
                {
                    var payload = JsonSerializer.Deserialize<EmailOutboxPayload>(message.PayloadJson);
                    if (payload is null || string.IsNullOrWhiteSpace(payload.ToEmail))
                    {
                        message.RecordFailure("Invalid email outbox payload.", now);
                        continue;
                    }

                    await emailSender.SendAsync(payload.ToEmail, payload.Subject, payload.HtmlBody, fromNameOverride, cancellationToken);
                    message.MarkProcessed(timeProvider.GetUtcNow());
                }
                catch (Exception ex)
                {
                    LogDispatchError(logger, ex, message.Id, message.Attempts + 1);
                    message.RecordFailure(ex.Message, now);
                }
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
