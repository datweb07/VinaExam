using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Grading;

// --- Manual Grading Queue ---

public sealed record ManualGradingItemDto(
    Guid AnswerId,
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    Guid StudentId,
    string StudentName,
    Guid QuestionId,
    string QuestionContent,
    string? StudentTextAnswer,
    decimal MaxPoints,
    decimal? EarnedPoints,
    string? TeacherComment,
    bool RequiresManualGrading,
    DateTimeOffset? SubmittedAt);

public sealed record ManualGradingQueueResponse(
    int PendingCount,
    int GradedCount,
    IReadOnlyList<ManualGradingItemDto> Items);

public sealed record GetManualGradingQueueQuery(Guid? ExamId = null, bool IncludeGraded = false)
    : IRequest<ManualGradingQueueResponse>;

internal sealed class GetManualGradingQueueQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext)
    : IRequestHandler<GetManualGradingQueueQuery, ManualGradingQueueResponse>
{
    public async Task<ManualGradingQueueResponse> Handle(
        GetManualGradingQueueQuery request,
        CancellationToken cancellationToken)
    {
        List<Guid>? teacherExamIds = null;
        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            var classIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
            teacherExamIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, teacherId, classIds, cancellationToken);
        }

        var baseQuery =
            from ans in dbContext.AttemptAnswers.AsNoTracking()
            join att in dbContext.ExamAttempts.AsNoTracking() on ans.AttemptId equals att.Id
            join aq in dbContext.AttemptQuestions.AsNoTracking()
                on new { ans.AttemptId, ans.QuestionId } equals new { aq.AttemptId, aq.QuestionId }
            join q in dbContext.Questions.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on ans.QuestionId equals q.Id
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on att.StudentId equals u.Id
            where att.Status != AttemptStatus.InProgress
                && (ans.RequiresManualGrading || ans.ManuallyGradedAt != null)
            select new
            {
                ans.Id,
                ans.AttemptId,
                att.ExamId,
                ExamTitle = att.Exam.Title,
                att.StudentId,
                StudentName = u.FullName,
                ans.QuestionId,
                QuestionContent = q.Content,
                ans.TextAnswer,
                aq.Points,
                ans.EarnedPoints,
                ans.TeacherComment,
                ans.RequiresManualGrading,
                att.SubmittedAt,
            };

        if (teacherExamIds is not null)
        {
            baseQuery = baseQuery.Where(x => teacherExamIds.Contains(x.ExamId));
        }

        if (request.ExamId.HasValue)
        {
            baseQuery = baseQuery.Where(x => x.ExamId == request.ExamId.Value);
        }

        // Single lightweight SQL GroupBy for pending/graded counts (avoids running the 5-table JOIN twice).
        var countBase =
            from ans in dbContext.AttemptAnswers.AsNoTracking()
            join att in dbContext.ExamAttempts.AsNoTracking() on ans.AttemptId equals att.Id
            where att.Status != AttemptStatus.InProgress
                && (ans.RequiresManualGrading || ans.ManuallyGradedAt != null)
            select new { att.ExamId, ans.RequiresManualGrading };

        if (teacherExamIds is not null)
        {
            countBase = countBase.Where(x => teacherExamIds.Contains(x.ExamId));
        }

        if (request.ExamId.HasValue)
        {
            countBase = countBase.Where(x => x.ExamId == request.ExamId.Value);
        }

        var countGroups = await countBase
            .GroupBy(x => x.RequiresManualGrading)
            .Select(g => new { RequiresManualGrading = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var pendingCount = countGroups.FirstOrDefault(g => g.RequiresManualGrading)?.Count ?? 0;
        var gradedCount = countGroups.FirstOrDefault(g => !g.RequiresManualGrading)?.Count ?? 0;

        var filtered = request.IncludeGraded ? baseQuery : baseQuery.Where(x => x.RequiresManualGrading);

        var items = await filtered
            .OrderBy(x => x.SubmittedAt)
            .ThenBy(x => x.Id)
            .Take(100)
            .Select(x => new ManualGradingItemDto(
                x.Id,
                x.AttemptId,
                x.ExamId,
                x.ExamTitle,
                x.StudentId,
                x.StudentName,
                x.QuestionId,
                x.QuestionContent,
                x.TextAnswer,
                x.Points,
                x.EarnedPoints,
                x.TeacherComment,
                x.RequiresManualGrading,
                x.SubmittedAt))
            .ToListAsync(cancellationToken);

        return new ManualGradingQueueResponse(pendingCount, gradedCount, items);
    }
}

public sealed record GradeManualAnswerCommand(Guid AnswerId, decimal Score, string? Comment) : IRequest;

internal sealed class GradeManualAnswerCommandValidator : AbstractValidator<GradeManualAnswerCommand>
{
    public GradeManualAnswerCommandValidator()
    {
        RuleFor(x => x.AnswerId).NotEmpty();
        RuleFor(x => x.Score).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.Comment).MaximumLength(2000);
    }
}

internal sealed class GradeManualAnswerCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<GradeManualAnswerCommand>
{
    public async Task Handle(GradeManualAnswerCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var answer = await dbContext.AttemptAnswers
            .SingleOrDefaultAsync(a => a.Id == request.AnswerId, cancellationToken)
            ?? throw NotFoundException.For<AttemptAnswer>(request.AnswerId);

        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == answer.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(answer.AttemptId);

        var maxQuestionPoints = await dbContext.AttemptQuestions
            .AsNoTracking()
            .Where(q => q.AttemptId == attempt.Id && q.QuestionId == answer.QuestionId)
            .Select(q => (decimal?)q.Points)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Question '{answer.QuestionId}' was not found on attempt '{attempt.Id}'.");

        var oldAnswerScore = answer.EarnedPoints;
        var oldScore = attempt.Score ?? 0m;

        answer.ApplyManualGrade(request.Score, maxQuestionPoints, request.Comment, teacherId, now);

        var otherEarnedPoints = await dbContext.AttemptAnswers
            .AsNoTracking()
            .Where(a => a.AttemptId == attempt.Id && a.Id != answer.Id)
            .SumAsync(a => a.EarnedPoints ?? 0m, cancellationToken);

        var newTotal = Math.Max(0m, otherEarnedPoints + (answer.EarnedPoints ?? 0m));
        attempt.RecalculateScore(newTotal, attempt.Exam.PassScore);

        dbContext.GradeChangeLogs.Add(GradeChangeLog.Record(
            "AttemptAnswer",
            answer.Id,
            attempt.StudentId,
            oldAnswerScore,
            answer.EarnedPoints ?? 0m,
            maxQuestionPoints,
            teacherId,
            now,
            attempt.Exam.AreResultsVisibleToStudent(now),
            request.Comment,
            examId: attempt.ExamId));

        dbContext.AuditLogs.Add(AuditLog.Create(
            teacherId,
            currentUser.Email,
            "ManualGrade",
            nameof(ExamAttempt),
            attempt.Id.ToString(),
            $"{{\"Score\":{oldScore}}}",
            $"{{\"Score\":{newTotal},\"AnswerId\":\"{answer.Id}\"}}",
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        dbContext.Notifications.Add(Notification.Create(
            attempt.StudentId,
            NotificationType.GradePublished,
            $"Updated grade for {attempt.Exam.Title}",
            $"Your essay response was graded. Current total score: {newTotal}/{attempt.MaxScore}.",
            now,
            $"/vi/student/attempts/{attempt.Id}/result"));

        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateClosedExamStats(tenantContext.CurrentTenantId.Value, attempt.ExamId);
        }
    }
}

// --- Grade Appeals ---

public sealed record GradeAppealDto(
    Guid Id,
    Guid AttemptId,
    string ExamTitle,
    Guid? QuestionId,
    Guid StudentId,
    string StudentName,
    string Reason,
    AppealStatus Status,
    decimal OriginalScore,
    decimal? AdjustedScore,
    string? TeacherResponse,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

public sealed record SubmitGradeAppealCommand(Guid AttemptId, Guid? QuestionId, string Reason)
    : IRequest<GradeAppealDto>;

internal sealed class SubmitGradeAppealCommandValidator : AbstractValidator<SubmitGradeAppealCommand>
{
    public SubmitGradeAppealCommandValidator()
    {
        RuleFor(x => x.AttemptId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}

internal sealed class SubmitGradeAppealCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<SubmitGradeAppealCommand, GradeAppealDto>
{
    public async Task<GradeAppealDto> Handle(SubmitGradeAppealCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var attempt = await dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You can only appeal your own exam attempts.");
        }

        if (!attempt.IsFinished)
        {
            throw new DomainException("Cannot appeal an attempt that has not been submitted.");
        }

        var appeal = GradeAppeal.Create(
            attempt.Id,
            studentId,
            attempt.Score ?? 0m,
            request.Reason,
            request.QuestionId);

        dbContext.GradeAppeals.Add(appeal);
        await dbContext.SaveChangesAsync(cancellationToken);

        var studentName = await dbContext.Users.AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        return new GradeAppealDto(
            appeal.Id,
            appeal.AttemptId,
            attempt.Exam.Title,
            appeal.QuestionId,
            appeal.StudentId,
            studentName,
            appeal.Reason,
            appeal.Status,
            appeal.OriginalScore,
            appeal.AdjustedScore,
            appeal.TeacherResponse,
            appeal.CreatedAt,
            appeal.ResolvedAt);
    }
}

public sealed record GetGradeAppealsQuery(AppealStatus? Status = null) : IRequest<IReadOnlyList<GradeAppealDto>>;

internal sealed class GetGradeAppealsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetGradeAppealsQuery, IReadOnlyList<GradeAppealDto>>
{
    public async Task<IReadOnlyList<GradeAppealDto>> Handle(
        GetGradeAppealsQuery request,
        CancellationToken cancellationToken)
    {
        var query =
            from ap in dbContext.GradeAppeals.AsNoTracking()
            join att in dbContext.ExamAttempts.AsNoTracking() on ap.AttemptId equals att.Id
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on ap.StudentId equals u.Id
            select new { Appeal = ap, att.ExamId, ExamTitle = att.Exam.Title, StudentName = u.FullName };

        if (currentUser.Role == UserRole.Student && currentUser.UserId.HasValue)
        {
            query = query.Where(x => x.Appeal.StudentId == currentUser.UserId.Value);
        }
        else if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            var classIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
            var examIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, teacherId, classIds, cancellationToken);
            query = query.Where(x => examIds.Contains(x.ExamId));
        }

        if (request.Status.HasValue)
        {
            query = query.Where(x => x.Appeal.Status == request.Status.Value);
        }

        return await query
            .OrderByDescending(x => x.Appeal.CreatedAt)
            .Take(100)
            .Select(x => new GradeAppealDto(
                x.Appeal.Id,
                x.Appeal.AttemptId,
                x.ExamTitle,
                x.Appeal.QuestionId,
                x.Appeal.StudentId,
                x.StudentName,
                x.Appeal.Reason,
                x.Appeal.Status,
                x.Appeal.OriginalScore,
                x.Appeal.AdjustedScore,
                x.Appeal.TeacherResponse,
                x.Appeal.CreatedAt,
                x.Appeal.ResolvedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record ResolveGradeAppealCommand(
    Guid AppealId,
    bool Approve,
    decimal? AdjustedScore,
    string? TeacherResponse) : IRequest;

internal sealed class ResolveGradeAppealCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ResolveGradeAppealCommand>
{
    public async Task Handle(ResolveGradeAppealCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var appeal = await dbContext.GradeAppeals
            .SingleOrDefaultAsync(a => a.Id == request.AppealId, cancellationToken)
            ?? throw NotFoundException.For<GradeAppeal>(request.AppealId);

        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == appeal.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(appeal.AttemptId);

        appeal.Resolve(request.Approve, request.AdjustedScore, request.TeacherResponse, teacherId, now);

        if (request.Approve && request.AdjustedScore.HasValue)
        {
            attempt.RecalculateScore(request.AdjustedScore.Value, attempt.Exam.PassScore);
        }

        dbContext.Notifications.Add(Notification.Create(
            appeal.StudentId,
            NotificationType.AppealResolved,
            $"Grade appeal {(request.Approve ? "approved" : "reviewed")} - {attempt.Exam.Title}",
            request.TeacherResponse ?? (request.Approve ? "Your score has been updated." : "Your original score was maintained."),
            now,
            $"/vi/student/attempts/{attempt.Id}/result"));

        await dbContext.SaveChangesAsync(cancellationToken);
        if (request.Approve && request.AdjustedScore.HasValue && tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateClosedExamStats(tenantContext.CurrentTenantId.Value, attempt.ExamId);
        }
    }
}

// --- Anti-Cheat Flagged Review & Timeline ---

public sealed record FlaggedAttemptDto(
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    decimal Score,
    decimal MaxScore,
    int SuspiciousEventCount,
    int SuspicionScore,
    bool FlaggedForReview,
    string? ReviewNotes,
    DateTimeOffset? ReviewedAt,
    DateTimeOffset? SubmittedAt);

public sealed record GetFlaggedAttemptsQuery(Guid? ExamId = null, bool OnlyUnreviewed = false)
    : IRequest<IReadOnlyList<FlaggedAttemptDto>>;

internal sealed class GetFlaggedAttemptsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext)
    : IRequestHandler<GetFlaggedAttemptsQuery, IReadOnlyList<FlaggedAttemptDto>>
{
    public async Task<IReadOnlyList<FlaggedAttemptDto>> Handle(
        GetFlaggedAttemptsQuery request,
        CancellationToken cancellationToken)
    {
        var query =
            from att in dbContext.ExamAttempts.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on att.StudentId equals u.Id
            where att.FlaggedForReview || att.SuspiciousEventCount > 0
            select new { Attempt = att, ExamTitle = att.Exam.Title, StudentName = u.FullName, StudentEmail = u.Email };

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            var classIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
            var examIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, teacherId, classIds, cancellationToken);
            query = query.Where(x => examIds.Contains(x.Attempt.ExamId));
        }

        if (request.ExamId.HasValue)
        {
            query = query.Where(x => x.Attempt.ExamId == request.ExamId.Value);
        }

        if (request.OnlyUnreviewed)
        {
            query = query.Where(x => x.Attempt.ReviewedAt == null);
        }

        return await query
            .OrderByDescending(x => x.Attempt.SuspicionScore)
            .ThenByDescending(x => x.Attempt.SuspiciousEventCount)
            .Take(100)
            .Select(x => new FlaggedAttemptDto(
                x.Attempt.Id,
                x.Attempt.ExamId,
                x.ExamTitle,
                x.Attempt.StudentId,
                x.StudentName,
                x.StudentEmail,
                x.Attempt.Score ?? 0m,
                x.Attempt.MaxScore,
                x.Attempt.SuspiciousEventCount,
                x.Attempt.SuspicionScore,
                x.Attempt.FlaggedForReview,
                x.Attempt.ReviewNotes,
                x.Attempt.ReviewedAt,
                x.Attempt.SubmittedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record ReviewFlaggedAttemptCommand(Guid AttemptId, string? Notes) : IRequest;

internal sealed class ReviewFlaggedAttemptCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ReviewFlaggedAttemptCommand>
{
    public async Task Handle(ReviewFlaggedAttemptCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var attempt = await dbContext.ExamAttempts
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        attempt.MarkReviewed(teacherId, request.Notes, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
