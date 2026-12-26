using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.BackgroundServices;

/// <summary>
/// Periodically dispatches 24-hour and 1-hour pre-exam reminders (in-app notification + outbox email)
/// to assigned students. Strictly idempotent via unique index on <see cref="ExamReminderDispatch"/>.
/// </summary>
internal sealed partial class ExamReminderWorker(
    IServiceScopeFactory scopeFactory,
    IDistributedLockService distributedLock,
    TimeProvider timeProvider,
    WorkerHeartbeatRegistry heartbeats,
    ILogger<ExamReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(10);
    private const string AdvisoryLockName = "worker:exam-reminder-sweep";

    [LoggerMessage(Level = LogLevel.Warning, Message = "ExamReminderWorker encountered an error.")]
    private static partial void LogWorkerError(ILogger logger, Exception ex);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        heartbeats.Register(nameof(ExamReminderWorker), PollInterval, timeProvider.GetUtcNow());
        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepUpcomingExamsAsync(stoppingToken);
                heartbeats.RecordBeat(nameof(ExamReminderWorker), timeProvider.GetUtcNow());
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogWorkerError(logger, ex);
                heartbeats.RecordError(nameof(ExamReminderWorker), timeProvider.GetUtcNow(), ex.Message);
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

    internal async Task<int> SweepUpcomingExamsAsync(CancellationToken cancellationToken)
    {
        await using var lockHandle = await distributedLock.TryAcquireAsync(AdvisoryLockName, cancellationToken);
        if (lockHandle is null)
        {
            return 0;
        }

        var now = timeProvider.GetUtcNow();
        var horizon24h = now.AddHours(24);

        List<(Guid Id, string Slug, string Name)> targetTenants;
        using (var scope = scopeFactory.CreateScope())
        {
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();

            using (tenantContext.BeginBypassScope("ExamReminderWorker find tenants with upcoming exams"))
            {
                var tenantIds = await db.Exams
                    .AsNoTracking()
                    .Where(e => e.IsPublished
                        && !e.IsArchived
                        && e.StartsAt != null
                        && e.StartsAt > now
                        && e.StartsAt <= horizon24h)
                    .Select(e => e.TenantId)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                if (tenantIds.Count == 0)
                {
                    return 0;
                }

                targetTenants = (await db.Tenants
                    .AsNoTracking()
                    .Where(t => tenantIds.Contains(t.Id) && t.Status == TenantStatus.Active)
                    .Select(t => new { t.Id, t.Slug, t.Name })
                    .ToListAsync(cancellationToken))
                    .Select(t => (t.Id, t.Slug, t.Name))
                    .ToList();
            }
        }

        var dispatchedCount = 0;
        foreach (var tenant in targetTenants)
        {
            dispatchedCount += await ProcessTenantAsync(tenant.Id, tenant.Slug, tenant.Name, now, horizon24h, cancellationToken);
        }

        return dispatchedCount;
    }

    private async Task<int> ProcessTenantAsync(
        Guid tenantId,
        string tenantSlug,
        string tenantName,
        DateTimeOffset now,
        DateTimeOffset horizon24h,
        CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        tenantContext.SetTenant(tenantId, tenantSlug);

        var upcomingExams = await db.Exams
            .AsNoTracking()
            .Where(e => e.IsPublished
                && !e.IsArchived
                && e.StartsAt != null
                && e.StartsAt > now
                && e.StartsAt <= horizon24h)
            .OrderBy(e => e.StartsAt)
            .Select(e => new { e.Id, e.Title, StartsAt = e.StartsAt!.Value, e.AssignedClassGroupId })
            .Take(100)
            .ToListAsync(cancellationToken);

        if (upcomingExams.Count == 0)
        {
            return 0;
        }

        var examIds = upcomingExams.Select(e => e.Id).ToList();
        var assignments = await db.ExamAssignments
            .AsNoTracking()
            .Where(a => examIds.Contains(a.ExamId))
            .ToListAsync(cancellationToken);

        var alreadySent = (await db.ExamReminderDispatches
            .AsNoTracking()
            .Where(d => examIds.Contains(d.ExamId))
            .Select(d => new { d.ExamId, d.StudentId, d.ReminderKind })
            .ToListAsync(cancellationToken))
            .Select(d => (d.ExamId, d.StudentId, d.ReminderKind))
            .ToHashSet();

        var allClassIds = assignments
            .Where(a => a.ClassGroupId.HasValue)
            .Select(a => a.ClassGroupId!.Value)
            .Concat(upcomingExams.Where(e => e.AssignedClassGroupId.HasValue).Select(e => e.AssignedClassGroupId!.Value))
            .Distinct()
            .ToList();

        // Do not announce an exam the teacher still keeps hidden on the course page.
        var hiddenIn = (await ClassContentVisibility.BlockedItems(db, now)
            .AsNoTracking()
            .Where(i => i.Type == ContentItemType.Exam && i.ReferenceId != null && allClassIds.Contains(i.ClassGroupId))
            .Select(i => new { i.ClassGroupId, ExamId = i.ReferenceId!.Value })
            .ToListAsync(cancellationToken))
            .Select(i => (i.ClassGroupId, i.ExamId))
            .ToHashSet();

        var enrollmentsByClass = allClassIds.Count == 0
            ? new Dictionary<Guid, List<Guid>>()
            : (await db.Enrollments
                .AsNoTracking()
                .Where(e => allClassIds.Contains(e.ClassGroupId) && e.Status == EnrollmentStatus.Active)
                .Select(e => new { e.ClassGroupId, e.StudentId })
                .ToListAsync(cancellationToken))
                .GroupBy(x => x.ClassGroupId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.StudentId).Distinct().ToList());

        var allActiveStudents = await db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Student && u.IsActive && u.Status == AccountStatus.Active)
            .Select(u => new { u.Id, u.Email, u.FullName })
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        var prefs = await db.NotificationPreferences
            .AsNoTracking()
            .Where(p => p.Type == NotificationType.ExamUpcoming)
            .ToDictionaryAsync(p => p.UserId, cancellationToken);

        var added = 0;
        foreach (var exam in upcomingExams)
        {
            var timeUntilStart = exam.StartsAt - now;
            var dueKinds = new List<ExamReminderKind>(2);
            if (timeUntilStart <= TimeSpan.FromHours(1))
            {
                dueKinds.Add(ExamReminderKind.Hour1);
            }
            else if (timeUntilStart <= TimeSpan.FromHours(24))
            {
                dueKinds.Add(ExamReminderKind.Hours24);
            }

            if (dueKinds.Count == 0)
            {
                continue;
            }

            var examAssignments = assignments.Where(a => a.ExamId == exam.Id).ToList();
            var targetStudentIds = new HashSet<Guid>();
            if (examAssignments.Count == 0 && !exam.AssignedClassGroupId.HasValue)
            {
                foreach (var sid in allActiveStudents.Keys)
                {
                    targetStudentIds.Add(sid);
                }
            }
            else
            {
                if (exam.AssignedClassGroupId.HasValue
                    && !hiddenIn.Contains((exam.AssignedClassGroupId.Value, exam.Id))
                    && enrollmentsByClass.TryGetValue(exam.AssignedClassGroupId.Value, out var legacyMembers))
                {
                    foreach (var sid in legacyMembers)
                    {
                        targetStudentIds.Add(sid);
                    }
                }

                foreach (var a in examAssignments)
                {
                    if (a.StudentId.HasValue)
                    {
                        targetStudentIds.Add(a.StudentId.Value);
                    }
                    else if (a.ClassGroupId.HasValue
                        && !hiddenIn.Contains((a.ClassGroupId.Value, exam.Id))
                        && enrollmentsByClass.TryGetValue(a.ClassGroupId.Value, out var classMembers))
                    {
                        foreach (var sid in classMembers)
                        {
                            targetStudentIds.Add(sid);
                        }
                    }
                }
            }

            foreach (var kind in dueKinds)
            {
                var label = kind == ExamReminderKind.Hour1 ? "1 giờ" : "24 giờ";
                foreach (var studentId in targetStudentIds)
                {
                    if (!allActiveStudents.TryGetValue(studentId, out var student))
                    {
                        continue;
                    }

                    if (!alreadySent.Add((exam.Id, studentId, kind)))
                    {
                        continue;
                    }

                    db.ExamReminderDispatches.Add(ExamReminderDispatch.Create(exam.Id, studentId, kind, now));

                    var inAppEnabled = !prefs.TryGetValue(studentId, out var pref) || pref.InAppEnabled;
                    var emailEnabled = pref is null || pref.EmailEnabled;

                    if (inAppEnabled)
                    {
                        db.Notifications.Add(Notification.Create(
                            studentId,
                            NotificationType.ExamUpcoming,
                            $"Nhắc lịch thi (còn {label}): {exam.Title}",
                            $"Kỳ thi \"{exam.Title}\" sẽ mở lúc {exam.StartsAt:dd/MM/yyyy HH:mm} UTC. Vui lòng chuẩn bị vào thi đúng giờ.",
                            now,
                            $"/t/{tenantSlug}/student/exams"));
                    }

                    if (emailEnabled && !string.IsNullOrWhiteSpace(student.Email))
                    {
                        var payload = JsonSerializer.Serialize(new EmailOutboxPayload(
                            student.Email,
                            $"[{tenantName}] Nhắc lịch thi (còn {label}): {exam.Title}",
                            $"<p>Xin chào <strong>{student.FullName}</strong>,</p>" +
                            $"<p>Kỳ thi <strong>{exam.Title}</strong> sẽ bắt đầu lúc <strong>{exam.StartsAt:dd/MM/yyyy HH:mm} UTC</strong>.</p>" +
                            $"<p>Hãy đăng nhập trước giờ thi để kiểm tra kết nối.</p>"));
                        db.OutboxMessages.Add(OutboxMessage.Create(EmailOutboxPayload.OutboxType, payload, now));
                    }

                    added++;
                }
            }
        }

        if (added > 0)
        {
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                // Concurrent instance already inserted the unique dispatch key - safe to ignore.
                LogWorkerError(logger, ex);
                return 0;
            }
        }

        return added;
    }
}
