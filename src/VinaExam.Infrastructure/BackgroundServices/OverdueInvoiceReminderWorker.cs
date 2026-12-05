using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Notifications;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodically marks past-due invoices and installments as Overdue and emits
/// in-app + transactional outbox email reminders (idempotent via ReminderSentAt).
/// </summary>
internal sealed partial class OverdueInvoiceReminderWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<OverdueInvoiceReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(15);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OverdueInvoiceReminderWorker encountered an error.")]
    private static partial void LogWorkerError(ILogger logger, Exception ex);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepOverdueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogWorkerError(logger, ex);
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

    internal async Task SweepOverdueAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var overdueInvoices = await dbContext.Invoices
            .Where(i => i.DueDate < today && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid))
            .Take(50)
            .ToListAsync(cancellationToken);

        foreach (var inv in overdueInvoices)
        {
            inv.MarkOverdue();
            dbContext.Notifications.Add(Notification.Create(
                inv.StudentId,
                NotificationType.InvoiceOverdue,
                $"Invoice {inv.InvoiceCode} is overdue",
                $"Remaining balance {inv.BalanceDue:N0} VND was due on {inv.DueDate:yyyy-MM-dd}.",
                now,
                "/vi/student/invoices"));
        }

        var overdueInstallments = await dbContext.InvoiceInstallments
            .Where(x => x.DueDate < today && x.Status == InstallmentStatus.Pending && x.ReminderSentAt == null)
            .Take(50)
            .ToListAsync(cancellationToken);

        if (overdueInstallments.Count > 0)
        {
            var invIds = overdueInstallments.Select(x => x.InvoiceId).Distinct().ToList();
            var studentInfo = await (
                from inv in dbContext.Invoices.AsNoTracking()
                join u in dbContext.Users.AsNoTracking().IgnoreQueryFilters() on inv.StudentId equals u.Id
                where invIds.Contains(inv.Id)
                select new { inv.Id, inv.InvoiceCode, inv.StudentId, u.Email, u.FullName })
                .ToDictionaryAsync(x => x.Id, cancellationToken);

            foreach (var inst in overdueInstallments)
            {
                inst.MarkOverdue();
                inst.MarkReminderSent(now);

                if (studentInfo.TryGetValue(inst.InvoiceId, out var info))
                {
                    var emailPayload = new EmailOutboxPayload(
                        info.Email,
                        $"VinaExam — Overdue Installment #{inst.InstallmentNumber} ({info.InvoiceCode})",
                        $"<p>Hello {System.Net.WebUtility.HtmlEncode(info.FullName)},</p>" +
                        $"<p>Installment #{inst.InstallmentNumber} ({inst.Amount:N0} VND) for invoice <strong>{info.InvoiceCode}</strong> was due on {inst.DueDate:yyyy-MM-dd}.</p>");

                    dbContext.OutboxMessages.Add(OutboxMessage.Create(
                        EmailOutboxPayload.OutboxType,
                        JsonSerializer.Serialize(emailPayload),
                        now));
                }
            }
        }

        if (overdueInvoices.Count > 0 || overdueInstallments.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
