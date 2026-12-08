using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodically marks past-due invoices and installments as Overdue and emits
/// in-app + transactional outbox email reminders (idempotent via ReminderSentAt).
/// </summary>
internal sealed partial class OverdueInvoiceReminderWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    WorkerHeartbeatRegistry heartbeats,
    ILogger<OverdueInvoiceReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(15);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OverdueInvoiceReminderWorker encountered an error.")]
    private static partial void LogWorkerError(ILogger logger, Exception ex);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        heartbeats.Register(nameof(OverdueInvoiceReminderWorker), PollInterval, timeProvider.GetUtcNow());
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepOverdueAsync(stoppingToken);
                heartbeats.RecordBeat(nameof(OverdueInvoiceReminderWorker), timeProvider.GetUtcNow());
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogWorkerError(logger, ex);
                heartbeats.RecordError(nameof(OverdueInvoiceReminderWorker), timeProvider.GetUtcNow(), ex.Message);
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
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        // Identify only active tenants that actually have overdue invoices or installments to avoid N idle roundtrips.
        List<(Guid Id, string Slug, string Name, string DefaultLocale)> targetTenants;
        using (var tenantScope = scopeFactory.CreateScope())
        {
            var tenantContext = tenantScope.ServiceProvider.GetRequiredService<ITenantContext>();
            var db = tenantScope.ServiceProvider.GetRequiredService<IAppDbContext>();

            using (tenantContext.BeginBypassScope("OverdueInvoiceReminderWorker find tenants with overdue items"))
            {
                var invoiceTenantIds = await db.Invoices
                    .AsNoTracking()
                    .Where(i => i.DueDate < today && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid))
                    .Select(i => i.TenantId)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                var installmentTenantIds = await db.InvoiceInstallments
                    .AsNoTracking()
                    .Where(x => x.DueDate < today && x.Status == InstallmentStatus.Pending && x.ReminderSentAt == null)
                    .Select(x => x.TenantId)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                var candidateIds = invoiceTenantIds.Union(installmentTenantIds).ToList();
                if (candidateIds.Count == 0)
                {
                    return;
                }

                targetTenants = (await db.Tenants
                    .AsNoTracking()
                    .Where(t => t.Status == TenantStatus.Active && candidateIds.Contains(t.Id))
                    .Select(t => new { t.Id, t.Slug, t.Name, t.DefaultLocale })
                    .ToListAsync(cancellationToken))
                    .Select(t => (t.Id, t.Slug, t.Name, t.DefaultLocale))
                    .ToList();
            }
        }

        foreach (var (tenantId, tenantSlug, tenantName, defaultLocale) in targetTenants)
        {
            using var scope = scopeFactory.CreateScope();
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            tenantContext.SetTenant(tenantId, tenantSlug);
            var dbContext = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

            var overdueInvoices = await dbContext.Invoices
                .Where(i => i.DueDate < today && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid))
                .OrderBy(i => i.DueDate)
                .ThenBy(i => i.Id)
                .Take(50)
                .ToListAsync(cancellationToken);

            var invoiceLink = BuildStudentInvoicesPath(defaultLocale);

            foreach (var inv in overdueInvoices)
            {
                inv.MarkOverdue();
                dbContext.Notifications.Add(Notification.Create(
                    inv.StudentId,
                    NotificationType.InvoiceOverdue,
                    $"Invoice {inv.InvoiceCode} is overdue",
                    $"Remaining balance {inv.BalanceDue:N0} VND was due on {inv.DueDate:yyyy-MM-dd}.",
                    now,
                    invoiceLink));
            }

            var overdueInstallments = await dbContext.InvoiceInstallments
                .Where(x => x.DueDate < today && x.Status == InstallmentStatus.Pending && x.ReminderSentAt == null)
                .OrderBy(x => x.DueDate)
                .ThenBy(x => x.Id)
                .Take(50)
                .ToListAsync(cancellationToken);

            if (overdueInstallments.Count > 0)
            {
                var invIds = overdueInstallments.Select(x => x.InvoiceId).Distinct().ToList();
                var studentInfo = await (
                    from inv in dbContext.Invoices.AsNoTracking()
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on inv.StudentId equals u.Id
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
                            $"{tenantName} - Overdue Installment #{inst.InstallmentNumber} ({info.InvoiceCode})",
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

    /// <summary>
    /// Builds the authenticated SPA route for student invoices (matches <c>web/src/App.tsx</c> <c>/:lang/student/invoices</c>;
    /// authenticated tenant context comes from the JWT so tenant prefix <c>/t/{slug}</c> is not used after sign-in).
    /// </summary>
    internal static string BuildStudentInvoicesPath(string? defaultLocale)
    {
        var locale = string.Equals(defaultLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";
        return $"/{locale}/student/invoices";
    }
}
