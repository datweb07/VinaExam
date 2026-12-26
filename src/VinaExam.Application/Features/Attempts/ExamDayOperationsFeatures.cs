using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Questions;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Attempts;

// --- DTOs ---

public sealed record HeartbeatAttemptResponse(
    DateTimeOffset ServerTimeUtc,
    int RemainingSeconds,
    AttemptStatus Status,
    int SuspiciousEventCount,
    bool FlaggedForReview,
    Guid? LatestTriggeredLogId = null);

public sealed record LiveMonitorStudentRowDto(
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    string MonitorStatus, // NotStarted | InProgress | Submitted | AutoSubmitted
    Guid? AttemptId,
    int AnsweredCount,
    int TotalQuestions,
    int RemainingSeconds,
    int SuspiciousEventCount,
    int SuspicionScore,
    bool FlaggedForReview,
    DateTimeOffset? LastHeartbeatAt,
    DateTimeOffset? SubmittedAt,
    decimal? Score,
    decimal? MaxScore,
    string? IncidentNotes);

public sealed record ExamLiveMonitorDto(
    Guid ExamId,
    string ExamTitle,
    DateTimeOffset ServerTimeUtc,
    DateTimeOffset? ResultsPublishedAt,
    int NotStartedCount,
    int InProgressCount,
    int SubmittedCount,
    int FlaggedCount,
    IReadOnlyList<LiveMonitorStudentRowDto> Students);

public sealed record AttemptInterventionDto(
    Guid Id,
    Guid ExamId,
    Guid? AttemptId,
    Guid? TargetStudentId,
    AttemptInterventionAction Action,
    int? DeltaMinutes,
    decimal? ScoreDelta,
    string Reason,
    Guid PerformedByUserId,
    DateTimeOffset PerformedAt,
    string? IdempotencyKey);

public sealed record AttemptEvidenceTimelineDto(
    Guid AttemptId,
    Guid ExamId,
    Guid StudentId,
    string StudentName,
    int SuspiciousEventCount,
    int SuspicionScore,
    bool FlaggedForReview,
    string? LastClientIp,
    string? LastUserAgent,
    DateTimeOffset? LastHeartbeatAt,
    string? IncidentNotes,
    Guid? ReviewedByTeacherId,
    string? ReviewNotes,
    DateTimeOffset? ReviewedAt,
    IReadOnlyList<SuspiciousActivityDto> SuspiciousEvents,
    IReadOnlyList<AttemptInterventionDto> Interventions);

public sealed record PublishExamResultsResponse(
    Guid ExamId,
    DateTimeOffset PublishedAtUtc,
    bool AlreadyPublished,
    int NotifiedCount);

public sealed record PublicCertificateVerificationDto(
    string VerificationCode,
    string TenantName,
    string StudentName,
    string ExamTitle,
    string SubjectName,
    decimal Score,
    decimal MaxScore,
    decimal ScaledScore10,
    decimal Percentage,
    bool IsPassed,
    DateTimeOffset SubmittedAtUtc,
    bool IsValid);

// --- 1. Student Heartbeat (Server-time sync + Concurrent Session & IP/UA detection) ---

public sealed record HeartbeatAttemptCommand(
    Guid AttemptId,
    string? SessionToken,
    string? ClientIp,
    string? UserAgent) : IRequest<HeartbeatAttemptResponse>;

internal sealed class HeartbeatAttemptCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<ExamAttemptOptions> options) : IRequestHandler<HeartbeatAttemptCommand, HeartbeatAttemptResponse>
{
    public async Task<HeartbeatAttemptResponse> Handle(HeartbeatAttemptCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var attempt = await dbContext.ExamAttempts
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You do not have access to this exam attempt.");
        }

        Guid? latestTriggeredLogId = null;
        if (!attempt.IsFinished)
        {
            latestTriggeredLogId = attempt.RecordHeartbeat(
                now,
                request.SessionToken,
                request.ClientIp,
                request.UserAgent,
                options.Value.SuspiciousFlagThreshold);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new HeartbeatAttemptResponse(
            now,
            attempt.GetRemainingSeconds(now),
            attempt.Status,
            attempt.SuspiciousEventCount,
            attempt.FlaggedForReview,
            latestTriggeredLogId);
    }
}

// --- 2. Live Monitor (Lightweight projection, polling 5-10s with ETag, no SignalR) ---

public sealed record GetExamLiveMonitorQuery(Guid ExamId) : IRequest<ExamLiveMonitorDto>;

internal sealed class GetExamLiveMonitorQueryHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<GetExamLiveMonitorQuery, ExamLiveMonitorDto>
{
    public async Task<ExamLiveMonitorDto> Handle(GetExamLiveMonitorQuery request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var exam = await dbContext.Exams
            .AsNoTracking()
            .Where(e => e.Id == request.ExamId)
            .Select(e => new
            {
                e.Id,
                e.Title,
                e.AssignedClassGroupId,
                e.ResultsPublishedAt,
                TotalQuestions = e.MatrixRules.Sum(r => r.QuestionCount) + e.FixedQuestions.Count,
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        // Fetch latest attempt per student for this exam (lightweight projection).
        var attempts = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id)
            .OrderByDescending(a => a.StartedAt)
            .Select(a => new
            {
                a.Id,
                a.StudentId,
                a.Status,
                a.ExpiresAt,
                a.SubmittedAt,
                a.SuspiciousEventCount,
                a.SuspicionScore,
                a.FlaggedForReview,
                a.LastHeartbeatAt,
                a.Score,
                a.MaxScore,
                a.IncidentNotes,
            })
            .ToListAsync(cancellationToken);

        var latestByStudent = attempts
            .GroupBy(a => a.StudentId)
            .ToDictionary(g => g.Key, g => g.First());

        var activeAttemptIds = latestByStudent.Values.Select(a => a.Id).ToList();
        var answeredCounts = activeAttemptIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await dbContext.AttemptAnswers
                .AsNoTracking()
                .Where(a => activeAttemptIds.Contains(a.AttemptId)
                    && (a.SelectedOptionIdsCsv != "" || (a.TextAnswer != null && a.TextAnswer != "")))
                .GroupBy(a => a.AttemptId)
                .Select(g => new { AttemptId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.AttemptId, x => x.Count, cancellationToken);

        // Determine roster: assigned students/classes + anyone who already started an attempt.
        var assignments = await dbContext.ExamAssignments
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id)
            .Select(a => new { a.ClassGroupId, a.StudentId })
            .ToListAsync(cancellationToken);

        var rosterStudentIds = new HashSet<Guid>(latestByStudent.Keys);
        foreach (var a in assignments.Where(x => x.StudentId.HasValue))
        {
            rosterStudentIds.Add(a.StudentId!.Value);
        }

        var classIds = assignments
            .Where(x => x.ClassGroupId.HasValue)
            .Select(x => x.ClassGroupId!.Value)
            .Concat(exam.AssignedClassGroupId.HasValue ? [exam.AssignedClassGroupId.Value] : [])
            .Distinct()
            .ToList();

        if (classIds.Count > 0)
        {
            var enrolledIds = await dbContext.Enrollments
                .AsNoTracking()
                .Where(en => classIds.Contains(en.ClassGroupId) && en.Status == EnrollmentStatus.Active)
                .Select(en => en.StudentId)
                .ToListAsync(cancellationToken);
            foreach (var sid in enrolledIds)
            {
                rosterStudentIds.Add(sid);
            }
        }

        var studentUsers = rosterStudentIds.Count == 0
            ? []
            : await dbContext.Users
                .AsNoTracking()
                .Where(u => rosterStudentIds.Contains(u.Id))
                .OrderBy(u => u.FullName)
                .Select(u => new { u.Id, u.FullName, u.Email })
                .ToListAsync(cancellationToken);

        var rows = new List<LiveMonitorStudentRowDto>(studentUsers.Count);
        foreach (var u in studentUsers)
        {
            if (latestByStudent.TryGetValue(u.Id, out var att))
            {
                var remaining = att.Status == AttemptStatus.InProgress
                    ? Math.Max(0, (int)Math.Ceiling((att.ExpiresAt - now).TotalSeconds))
                    : 0;
                rows.Add(new LiveMonitorStudentRowDto(
                    u.Id,
                    u.FullName,
                    u.Email,
                    att.Status.ToString(),
                    att.Id,
                    answeredCounts.GetValueOrDefault(att.Id, 0),
                    exam.TotalQuestions,
                    remaining,
                    att.SuspiciousEventCount,
                    att.SuspicionScore,
                    att.FlaggedForReview,
                    att.LastHeartbeatAt,
                    att.SubmittedAt,
                    att.Score,
                    att.MaxScore,
                    att.IncidentNotes));
            }
            else
            {
                rows.Add(new LiveMonitorStudentRowDto(
                    u.Id,
                    u.FullName,
                    u.Email,
                    "NotStarted",
                    AttemptId: null,
                    AnsweredCount: 0,
                    exam.TotalQuestions,
                    RemainingSeconds: 0,
                    SuspiciousEventCount: 0,
                    SuspicionScore: 0,
                    FlaggedForReview: false,
                    LastHeartbeatAt: null,
                    SubmittedAt: null,
                    Score: null,
                    MaxScore: null,
                    IncidentNotes: null));
            }
        }

        return new ExamLiveMonitorDto(
            exam.Id,
            exam.Title,
            now,
            exam.ResultsPublishedAt,
            NotStartedCount: rows.Count(r => r.MonitorStatus == "NotStarted"),
            InProgressCount: rows.Count(r => r.MonitorStatus == "InProgress"),
            SubmittedCount: rows.Count(r => r.MonitorStatus is "Submitted" or "AutoSubmitted"),
            FlaggedCount: rows.Count(r => r.FlaggedForReview),
            Students: rows);
    }
}

// --- 3. Proctor Interventions (Audited + Idempotent via IdempotencyKey + Student Notification) ---

public sealed record ExtendTimeInterventionCommand(
    Guid ExamId,
    Guid? AttemptId,
    int ExtraMinutes,
    string Reason,
    string? IdempotencyKey = null) : IRequest<AttemptInterventionDto>;

internal sealed class ExtendTimeInterventionCommandValidator : AbstractValidator<ExtendTimeInterventionCommand>
{
    public ExtendTimeInterventionCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.ExtraMinutes).InclusiveBetween(1, 240);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.IdempotencyKey).MaximumLength(128);
    }
}

internal sealed class ExtendTimeInterventionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ExtendTimeInterventionCommand, AttemptInterventionDto>
{
    public async Task<AttemptInterventionDto> Handle(ExtendTimeInterventionCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var key = request.IdempotencyKey.Trim();
            var prior = await dbContext.AttemptInterventions.AsNoTracking()
                .SingleOrDefaultAsync(i => i.IdempotencyKey == key, cancellationToken);
            if (prior is not null)
            {
                return MapIntervention(prior);
            }
        }

        var exam = await dbContext.Exams
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);
        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(exam.CreatedByTeacherId, currentUser);

        var now = timeProvider.GetUtcNow();
        List<ExamAttempt> targets;
        AttemptInterventionAction action;
        Guid? targetStudentId = null;

        if (request.AttemptId.HasValue)
        {
            var attempt = await dbContext.ExamAttempts
                .SingleOrDefaultAsync(a => a.Id == request.AttemptId.Value && a.ExamId == exam.Id, cancellationToken)
                ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId.Value);
            targets = [attempt];
            action = AttemptInterventionAction.ExtendTimeAttempt;
            targetStudentId = attempt.StudentId;
        }
        else
        {
            targets = await dbContext.ExamAttempts
                .Where(a => a.ExamId == exam.Id && a.Status == AttemptStatus.InProgress)
                .ToListAsync(cancellationToken);
            action = AttemptInterventionAction.ExtendTimeExam;
        }

        foreach (var att in targets)
        {
            att.ExtendTime(request.ExtraMinutes);
            dbContext.Notifications.Add(Notification.Create(
                att.StudentId,
                NotificationType.System,
                $"Bạn được cộng thêm {request.ExtraMinutes} phút làm bài",
                $"Giám thị đã cộng thêm {request.ExtraMinutes} phút cho kỳ thi \"{exam.Title}\". Lý do: {request.Reason.Trim()}",
                now));
        }

        var intervention = AttemptIntervention.Create(
            exam.Id,
            request.AttemptId,
            targetStudentId,
            action,
            request.Reason,
            actorId,
            now,
            deltaMinutes: request.ExtraMinutes,
            idempotencyKey: request.IdempotencyKey);

        dbContext.AttemptInterventions.Add(intervention);
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapIntervention(intervention);
    }

    internal static AttemptInterventionDto MapIntervention(AttemptIntervention i) => new(
        i.Id,
        i.ExamId,
        i.AttemptId,
        i.TargetStudentId,
        i.Action,
        i.DeltaMinutes,
        i.ScoreDelta,
        i.Reason,
        i.PerformedByUserId,
        i.PerformedAt,
        i.IdempotencyKey);
}

public sealed record ForceSubmitAttemptCommand(
    Guid AttemptId,
    string Reason,
    string? IdempotencyKey = null) : IRequest<AttemptInterventionDto>;

internal sealed class ForceSubmitAttemptCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider,
    IOptions<ExamAttemptOptions> options,
    VinaExamMetrics metrics) : IRequestHandler<ForceSubmitAttemptCommand, AttemptInterventionDto>
{
    public async Task<AttemptInterventionDto> Handle(ForceSubmitAttemptCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new DomainException("Reason is required for force submit.");
        }

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var key = request.IdempotencyKey.Trim();
            var prior = await dbContext.AttemptInterventions.AsNoTracking()
                .SingleOrDefaultAsync(i => i.IdempotencyKey == key, cancellationToken);
            if (prior is not null)
            {
                return ExtendTimeInterventionCommandHandler.MapIntervention(prior);
            }
        }

        var info = await dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .Where(a => a.Id == request.AttemptId)
            .Select(a => new { a.Id, a.ExamId, a.StudentId, a.Exam.CreatedByTeacherId, a.Exam.Title })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(info.CreatedByTeacherId, currentUser);

        var now = timeProvider.GetUtcNow();
        await AttemptSubmissionProcessor.SubmitAsync(
            dbContext,
            tenantContext,
            cache,
            request.AttemptId,
            expectedStudentId: null,
            isSystemAutoSubmit: true,
            now,
            options.Value.GracePeriodSeconds,
            metrics,
            cancellationToken);

        var intervention = AttemptIntervention.Create(
            info.ExamId,
            info.Id,
            info.StudentId,
            AttemptInterventionAction.ForceSubmit,
            request.Reason,
            actorId,
            now,
            idempotencyKey: request.IdempotencyKey);

        dbContext.AttemptInterventions.Add(intervention);
        dbContext.Notifications.Add(Notification.Create(
            info.StudentId,
            NotificationType.System,
            $"Bài thi \"{info.Title}\" đã được giám thị thu bài",
            $"Giám thị đã kết thúc bài thi của bạn. Lý do: {request.Reason.Trim()}",
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return ExtendTimeInterventionCommandHandler.MapIntervention(intervention);
    }
}

public sealed record ReopenAttemptCommand(
    Guid AttemptId,
    int ExtraMinutes,
    string Reason,
    string? IdempotencyKey = null) : IRequest<AttemptInterventionDto>;

internal sealed class ReopenAttemptCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ReopenAttemptCommand, AttemptInterventionDto>
{
    public async Task<AttemptInterventionDto> Handle(ReopenAttemptCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (request.ExtraMinutes <= 0 || request.ExtraMinutes > 240)
        {
            throw new DomainException("ExtraMinutes must be between 1 and 240 when reopening an attempt.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new DomainException("Reason is required when reopening an attempt.");
        }

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var key = request.IdempotencyKey.Trim();
            var prior = await dbContext.AttemptInterventions.AsNoTracking()
                .SingleOrDefaultAsync(i => i.IdempotencyKey == key, cancellationToken);
            if (prior is not null)
            {
                return ExtendTimeInterventionCommandHandler.MapIntervention(prior);
            }
        }

        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(attempt.Exam.CreatedByTeacherId, currentUser);

        var otherActiveExists = await dbContext.ExamAttempts.AnyAsync(
            a => a.ExamId == attempt.ExamId
                && a.StudentId == attempt.StudentId
                && a.Id != attempt.Id
                && a.Status == AttemptStatus.InProgress,
            cancellationToken);
        if (otherActiveExists)
        {
            throw new ConflictException("The student already has another active InProgress attempt for this exam.");
        }

        var now = timeProvider.GetUtcNow();
        attempt.Reopen(now.AddMinutes(request.ExtraMinutes));

        var intervention = AttemptIntervention.Create(
            attempt.ExamId,
            attempt.Id,
            attempt.StudentId,
            AttemptInterventionAction.ReopenAttempt,
            request.Reason,
            actorId,
            now,
            deltaMinutes: request.ExtraMinutes,
            idempotencyKey: request.IdempotencyKey);

        dbContext.AttemptInterventions.Add(intervention);
        dbContext.Notifications.Add(Notification.Create(
            attempt.StudentId,
            NotificationType.System,
            $"Bài thi \"{attempt.Exam.Title}\" đã được mở lại",
            $"Giám thị đã mở lại bài thi và cấp thêm {request.ExtraMinutes} phút. Lý do: {request.Reason.Trim()}",
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateClosedExamStats(tenantContext.CurrentTenantId.Value, attempt.ExamId);
        }

        return ExtendTimeInterventionCommandHandler.MapIntervention(intervention);
    }
}

public sealed record RecordAttemptIncidentCommand(
    Guid AttemptId,
    string Note,
    string? IdempotencyKey = null) : IRequest<AttemptInterventionDto>;

internal sealed class RecordAttemptIncidentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RecordAttemptIncidentCommand, AttemptInterventionDto>
{
    public async Task<AttemptInterventionDto> Handle(RecordAttemptIncidentCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (string.IsNullOrWhiteSpace(request.Note))
        {
            throw new DomainException("Incident note is required.");
        }

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var key = request.IdempotencyKey.Trim();
            var prior = await dbContext.AttemptInterventions.AsNoTracking()
                .SingleOrDefaultAsync(i => i.IdempotencyKey == key, cancellationToken);
            if (prior is not null)
            {
                return ExtendTimeInterventionCommandHandler.MapIntervention(prior);
            }
        }

        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(attempt.Exam.CreatedByTeacherId, currentUser);

        var now = timeProvider.GetUtcNow();
        attempt.AppendIncidentNote(request.Note, now);

        var intervention = AttemptIntervention.Create(
            attempt.ExamId,
            attempt.Id,
            attempt.StudentId,
            AttemptInterventionAction.RecordIncident,
            request.Note,
            actorId,
            now,
            idempotencyKey: request.IdempotencyKey);

        dbContext.AttemptInterventions.Add(intervention);
        await dbContext.SaveChangesAsync(cancellationToken);

        return ExtendTimeInterventionCommandHandler.MapIntervention(intervention);
    }
}

public sealed record AdjustAttemptScoreCommand(
    Guid AttemptId,
    decimal ScoreDelta,
    string Reason,
    string? IdempotencyKey = null) : IRequest<AttemptInterventionDto>;

internal sealed class AdjustAttemptScoreCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<AdjustAttemptScoreCommand, AttemptInterventionDto>
{
    public async Task<AttemptInterventionDto> Handle(AdjustAttemptScoreCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (request.ScoreDelta == 0m)
        {
            throw new DomainException("ScoreDelta cannot be zero.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new DomainException("Reason is required when adjusting score.");
        }

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var key = request.IdempotencyKey.Trim();
            var prior = await dbContext.AttemptInterventions.AsNoTracking()
                .SingleOrDefaultAsync(i => i.IdempotencyKey == key, cancellationToken);
            if (prior is not null)
            {
                return ExtendTimeInterventionCommandHandler.MapIntervention(prior);
            }
        }

        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(attempt.Exam.CreatedByTeacherId, currentUser);

        var oldScore = attempt.Score ?? 0m;
        attempt.ApplyScoreAdjustment(request.ScoreDelta, request.Reason, attempt.Exam.PassScore);
        var now = timeProvider.GetUtcNow();

        var intervention = AttemptIntervention.Create(
            attempt.ExamId,
            attempt.Id,
            attempt.StudentId,
            AttemptInterventionAction.AdjustScore,
            request.Reason,
            actorId,
            now,
            scoreDelta: request.ScoreDelta,
            idempotencyKey: request.IdempotencyKey);

        dbContext.AttemptInterventions.Add(intervention);
        dbContext.Notifications.Add(Notification.Create(
            attempt.StudentId,
            NotificationType.GradePublished,
            $"Điểm bài thi \"{attempt.Exam.Title}\" đã được điều chỉnh",
            $"Điểm của bạn thay đổi từ {oldScore:0.##} thành {attempt.Score:0.##} ({(request.ScoreDelta > 0 ? "+" : "")}{request.ScoreDelta:0.##}). Lý do: {request.Reason.Trim()}",
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateClosedExamStats(tenantContext.CurrentTenantId.Value, attempt.ExamId);
        }

        return ExtendTimeInterventionCommandHandler.MapIntervention(intervention);
    }
}

// --- 4. Anti-cheat Evidence Timeline & Flag Review ---

public sealed record GetAttemptEvidenceTimelineQuery(Guid AttemptId) : IRequest<AttemptEvidenceTimelineDto>;

internal sealed class GetAttemptEvidenceTimelineQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetAttemptEvidenceTimelineQuery, AttemptEvidenceTimelineDto>
{
    public async Task<AttemptEvidenceTimelineDto> Handle(GetAttemptEvidenceTimelineQuery request, CancellationToken cancellationToken)
    {
        var attempt = await dbContext.ExamAttempts
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == attempt.StudentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? string.Empty;

        var events = await dbContext.SuspiciousActivityLogs
            .AsNoTracking()
            .Where(s => s.AttemptId == attempt.Id)
            .OrderBy(s => s.OccurredAt)
            .Select(s => new SuspiciousActivityDto(s.Id, s.EventType, s.Details, s.OccurredAt, s.SnapshotDataUrl, s.CaptureMode))
            .ToListAsync(cancellationToken);

        var interventions = (await dbContext.AttemptInterventions
            .AsNoTracking()
            .Where(i => i.AttemptId == attempt.Id)
            .OrderBy(i => i.PerformedAt)
            .ToListAsync(cancellationToken))
            .Select(ExtendTimeInterventionCommandHandler.MapIntervention)
            .ToList();

        return new AttemptEvidenceTimelineDto(
            attempt.Id,
            attempt.ExamId,
            attempt.StudentId,
            studentName,
            attempt.SuspiciousEventCount,
            attempt.SuspicionScore,
            attempt.FlaggedForReview,
            attempt.LastClientIp,
            attempt.LastUserAgent,
            attempt.LastHeartbeatAt,
            attempt.IncidentNotes,
            attempt.ReviewedByTeacherId,
            attempt.ReviewNotes,
            attempt.ReviewedAt,
            events,
            interventions);
    }
}

public sealed record ReviewAttemptFlagCommand(Guid AttemptId, string? Notes) : IRequest;

internal sealed class ReviewAttemptFlagCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ReviewAttemptFlagCommand>
{
    public async Task Handle(ReviewAttemptFlagCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(attempt.Exam.CreatedByTeacherId, currentUser);
        attempt.MarkReviewed(actorId, request.Notes, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 5. Controlled Result Publishing (Idempotent + Student & Parent Notifications) ---

public sealed record PublishExamResultsCommand(Guid ExamId) : IRequest<PublishExamResultsResponse>;

internal sealed class PublishExamResultsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<PublishExamResultsCommand, PublishExamResultsResponse>
{
    public async Task<PublishExamResultsResponse> Handle(PublishExamResultsCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var exam = await dbContext.Exams
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(exam.CreatedByTeacherId, currentUser);

        var now = timeProvider.GetUtcNow();
        if (!exam.PublishResults(actorId, now))
        {
            return new PublishExamResultsResponse(exam.Id, exam.ResultsPublishedAt!.Value, AlreadyPublished: true, NotifiedCount: 0);
        }

        var submittedStudentIds = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id && a.Status != AttemptStatus.InProgress)
            .Select(a => a.StudentId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var parentIds = submittedStudentIds.Count == 0
            ? []
            : await dbContext.ParentStudentLinks
                .AsNoTracking()
                .Where(l => submittedStudentIds.Contains(l.StudentId))
                .Select(l => l.ParentId)
                .Distinct()
                .ToListAsync(cancellationToken);

        var slug = tenantContext.CurrentTenantSlug ?? "default";
        var notified = 0;

        foreach (var sid in submittedStudentIds)
        {
            dbContext.Notifications.Add(Notification.Create(
                sid,
                NotificationType.GradePublished,
                $"Đã công bố kết quả: {exam.Title}",
                $"Kết quả kỳ thi \"{exam.Title}\" đã được công bố. Bạn có thể xem điểm chi tiết và tải phiếu điểm PDF.",
                now,
                $"/t/{slug}/student/exams"));
            notified++;
        }

        foreach (var pid in parentIds)
        {
            dbContext.Notifications.Add(Notification.Create(
                pid,
                NotificationType.GradePublished,
                $"Kết quả kỳ thi mới: {exam.Title}",
                $"Kết quả kỳ thi \"{exam.Title}\" của học sinh đã được công bố.",
                now,
                $"/t/{slug}/parent"));
            notified++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateClosedExamStats(tenantContext.CurrentTenantId.Value, exam.Id);
        }

        return new PublishExamResultsResponse(exam.Id, now, AlreadyPublished: false, NotifiedCount: notified);
    }
}

// --- 6. PDF Score Certificate & Public Verification (/verify/{code}) ---

public sealed record GenerateAttemptCertificatePdfQuery(Guid AttemptId, string PublicBaseUrl)
    : IRequest<(string FileName, byte[] Content)>;

internal sealed class GenerateAttemptCertificatePdfQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IPdfDocumentGenerator pdfGenerator,
    TimeProvider timeProvider) : IRequestHandler<GenerateAttemptCertificatePdfQuery, (string FileName, byte[] Content)>
{
    public async Task<(string FileName, byte[] Content)> Handle(GenerateAttemptCertificatePdfQuery request, CancellationToken cancellationToken)
    {
        var isPrivileged = currentUser.Role is UserRole.Admin or UserRole.Teacher;
        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Exam)
            .ThenInclude(e => e.Subject)
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        if (!isPrivileged && (!currentUser.UserId.HasValue || currentUser.UserId.Value != attempt.StudentId))
        {
            throw new ForbiddenException("You do not have access to this certificate.");
        }

        if (!attempt.IsFinished)
        {
            throw new DomainException("Certificates are only available after the attempt is submitted.");
        }

        if (!isPrivileged && !attempt.Exam.AreResultsVisibleToStudent(timeProvider.GetUtcNow()))
        {
            throw new ForbiddenException("Exam results are not yet published.", ErrorCodes.ExamResultHidden);
        }

        var hadCode = !string.IsNullOrWhiteSpace(attempt.VerificationCode);
        var code = attempt.EnsureVerificationCode();
        if (!hadCode)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == attempt.StudentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? "Student";

        var tenantName = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == (tenantContext.CurrentTenantId ?? attempt.TenantId))
            .Select(t => t.Name)
            .SingleOrDefaultAsync(cancellationToken) ?? "VinaExam";

        var verifyUrl = $"{request.PublicBaseUrl.TrimEnd('/')}/verify/{code}";
        var pdfBytes = pdfGenerator.GenerateScoreCertificatePdf(new ScoreCertificateDocumentModel(
            tenantName,
            studentName,
            attempt.Exam.Title,
            attempt.Exam.Subject.Name,
            attempt.Score ?? 0m,
            attempt.MaxScore,
            attempt.Exam.PassScore,
            attempt.IsPassed ?? false,
            attempt.SubmittedAt ?? attempt.CreatedAt,
            code,
            verifyUrl));

        return ($"score-report-{code}.pdf", pdfBytes);
    }
}

public sealed record VerifyCertificatePublicQuery(string Code) : IRequest<PublicCertificateVerificationDto>;

internal sealed class VerifyCertificatePublicQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<VerifyCertificatePublicQuery, PublicCertificateVerificationDto>
{
    public async Task<PublicCertificateVerificationDto> Handle(VerifyCertificatePublicQuery request, CancellationToken cancellationToken)
    {
        var normalized = request.Code?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new NotFoundException("Verification code is required.");
        }

        using var _ = tenantContext.BeginBypassScope("Public certificate verification by code");
        var data = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.VerificationCode == normalized && a.Status != AttemptStatus.InProgress)
            .Select(a => new
            {
                a.TenantId,
                a.StudentId,
                a.Score,
                a.MaxScore,
                a.IsPassed,
                a.SubmittedAt,
                a.CreatedAt,
                ExamTitle = a.Exam.Title,
                SubjectName = a.Exam.Subject.Name,
                VerificationCode = a.VerificationCode!,
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"No certificate found for verification code '{normalized}'.");

        var tenantName = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == data.TenantId)
            .Select(t => t.Name)
            .SingleOrDefaultAsync(cancellationToken) ?? "VinaExam";

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == data.StudentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? "Student";

        var score = data.Score ?? 0m;
        var scaled10 = data.MaxScore > 0m ? Math.Round((score / data.MaxScore) * 10m, 2, MidpointRounding.AwayFromZero) : 0m;
        var pct = data.MaxScore > 0m ? Math.Round((score / data.MaxScore) * 100m, 1, MidpointRounding.AwayFromZero) : 0m;

        return new PublicCertificateVerificationDto(
            data.VerificationCode,
            tenantName,
            studentName,
            data.ExamTitle,
            data.SubjectName,
            score,
            data.MaxScore,
            scaled10,
            pct,
            data.IsPassed ?? false,
            data.SubmittedAt ?? data.CreatedAt,
            IsValid: true);
    }
}
