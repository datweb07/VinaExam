using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Tenancy;
using VinaExam.Infrastructure.Email;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodically processes pending <see cref="Domain.Notifications.OutboxMessage"/> entries
/// and delivers emails via <see cref="IEmailSender"/> (Mailpit SMTP in local Docker, or Fake),
/// throttled by an outbound token bucket so bursts never exceed SMTP provider limits.
/// </summary>
internal sealed partial class OutboxEmailWorker : BackgroundService
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEmailSender _emailSender;
    private readonly TimeProvider _timeProvider;
    private readonly VinaExamMetrics _metrics;
    private readonly ILogger<OutboxEmailWorker> _logger;
    private readonly WorkerHeartbeatRegistry? _heartbeats;
    private readonly TokenBucketRateLimiter? _outboundLimiter;

    public OutboxEmailWorker(
        IServiceScopeFactory scopeFactory,
        IEmailSender emailSender,
        TimeProvider timeProvider,
        IOptions<EmailOptions> emailOptions,
        VinaExamMetrics metrics,
        ILogger<OutboxEmailWorker> logger,
        WorkerHeartbeatRegistry? heartbeats = null)
    {
        _scopeFactory = scopeFactory;
        _emailSender = emailSender;
        _timeProvider = timeProvider;
        _metrics = metrics;
        _logger = logger;
        _heartbeats = heartbeats;

        var opts = emailOptions.Value;
        if (opts.EnableOutboundRateLimit)
        {
            _outboundLimiter = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
            {
                TokenLimit = Math.Max(1, opts.OutboundBurstLimit),
                TokensPerPeriod = Math.Max(1, opts.MaxEmailsPerMinute),
                ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            });
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "OutboxEmailWorker encountered an error while polling.")]
    private static partial void LogPollingError(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to dispatch outbox email {OutboxId} (attempt {Attempt}).")]
    private static partial void LogDispatchError(ILogger logger, Exception ex, Guid outboxId, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OutboxEmailWorker outbound SMTP rate limit reached; deferring {DeferredCount} pending email(s) to next tick.")]
    private static partial void LogOutboundRateLimited(ILogger logger, int deferredCount);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _heartbeats?.Register(nameof(OutboxEmailWorker), PollInterval, _timeProvider.GetUtcNow());
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
                _heartbeats?.RecordBeat(nameof(OutboxEmailWorker), _timeProvider.GetUtcNow());
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogPollingError(_logger, ex);
                _heartbeats?.RecordError(nameof(OutboxEmailWorker), _timeProvider.GetUtcNow(), ex.Message);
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
        using var scope = _scopeFactory.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        // Explicit bypass: OutboxEmailWorker dispatches platform + active tenant emails across all tenants.
        using (tenantContext.BeginBypassScope("OutboxEmailWorker cross-tenant email dispatch"))
        {
            var now = _timeProvider.GetUtcNow();

            // Query pending outbox messages FIRST so idle ticks never scan the Tenants table.
            var pending = await dbContext.OutboxMessages
                .Where(m => m.ProcessedAt == null
                    && m.Attempts < MaxAttempts
                    && (m.NextRetryAt == null || m.NextRetryAt <= now)
                    && m.Type == EmailOutboxPayload.OutboxType)
                .OrderBy(m => m.OccurredAt)
                .ThenBy(m => m.Id)
                .Take(20)
                .ToListAsync(cancellationToken);

            if (pending.Count == 0)
            {
                return;
            }

            var tenantIds = pending
                .Where(m => m.TenantId.HasValue)
                .Select(m => m.TenantId!.Value)
                .Distinct()
                .ToList();

            var tenantMeta = tenantIds.Count == 0
                ? []
                : await dbContext.Tenants
                    .AsNoTracking()
                    .Where(t => tenantIds.Contains(t.Id))
                    .Select(t => new { t.Id, t.Status, t.FromName, t.Name })
                    .ToDictionaryAsync(t => t.Id, cancellationToken);

            for (var i = 0; i < pending.Count; i++)
            {
                var message = pending[i];
                string? fromNameOverride = null;
                if (message.TenantId.HasValue && tenantMeta.TryGetValue(message.TenantId.Value, out var tInfo))
                {
                    if (tInfo.Status == TenantStatus.Suspended)
                    {
                        continue;
                    }

                    fromNameOverride = !string.IsNullOrWhiteSpace(tInfo.FromName) ? tInfo.FromName : tInfo.Name;
                }

                if (_outboundLimiter is not null)
                {
                    using var lease = _outboundLimiter.AttemptAcquire(1);
                    if (!lease.IsAcquired)
                    {
                        var deferred = pending.Count - i;
                        _metrics.RecordOutboundEmailRateLimited(deferred);
                        LogOutboundRateLimited(_logger, deferred);
                        break;
                    }
                }

                try
                {
                    var payload = JsonSerializer.Deserialize<EmailOutboxPayload>(message.PayloadJson);
                    if (payload is null || string.IsNullOrWhiteSpace(payload.ToEmail))
                    {
                        message.RecordFailure("Invalid email outbox payload.", now);
                        continue;
                    }

                    await _emailSender.SendAsync(payload.ToEmail, payload.Subject, payload.HtmlBody, fromNameOverride, cancellationToken);
                    message.MarkProcessed(_timeProvider.GetUtcNow());
                    _metrics.RecordEmailDispatched(succeeded: true);
                }
                catch (Exception ex)
                {
                    LogDispatchError(_logger, ex, message.Id, message.Attempts + 1);
                    message.RecordFailure(ex.Message, now);
                    _metrics.RecordEmailDispatched(succeeded: false);
                }

                _heartbeats?.RecordBeat(nameof(OutboxEmailWorker), _timeProvider.GetUtcNow());
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public override void Dispose()
    {
        _outboundLimiter?.Dispose();
        base.Dispose();
    }
}
