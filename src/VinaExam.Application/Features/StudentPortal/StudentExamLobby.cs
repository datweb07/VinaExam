using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.StudentPortal;

public sealed record StudentExamLobbyDto(
    Guid ExamId,
    string ExamTitle,
    string SubjectName,
    int DurationMinutes,
    int ExtraMinutes,
    int EffectiveDurationMinutes,
    int TotalQuestions,
    decimal TotalPoints,
    decimal PassScore,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int? LateEntryMinutes,
    bool IsLateEntryWarning,
    bool HasAccessCode,
    int MaxAttempts,
    int ExtraAttempts,
    int CompletedAttempts,
    int? RemainingAttempts,
    int CooldownMinutes,
    DateTimeOffset? NextRetakeAvailableAt,
    ResultVisibilityPolicy ResultPolicy,
    string? AccommodationReason,
    Guid? ActiveAttemptId,
    DateTimeOffset ServerTimeUtc,
    bool RequireScreenProctoring = false);

public sealed record GetStudentExamLobbyQuery(Guid ExamId) : IRequest<StudentExamLobbyDto>;

internal sealed class GetStudentExamLobbyQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetStudentExamLobbyQuery, StudentExamLobbyDto>
{
    public async Task<StudentExamLobbyDto> Handle(
        GetStudentExamLobbyQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();

        var classIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.ClassGroupId)
            .ToListAsync(cancellationToken);
        var exam = await dbContext.Exams
            .AsNoTracking()
            .Include(e => e.Subject)
            .Include(e => e.MatrixRules)
            .Include(e => e.FixedQuestions)
            .AsSplitQuery()
            .VisibleToStudent(dbContext, studentId, classIds, now)
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);
        await LearnerContentLocks.EnsureUnlockedAsync(
            dbContext, studentId, classIds, ContentItemType.Exam, exam.Id, now, cancellationToken);

        var accommodation = await dbContext.ExamAccommodations
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.ExamId == exam.Id && a.StudentId == studentId, cancellationToken);

        var attempts = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id && a.StudentId == studentId)
            .OrderByDescending(a => a.SubmittedAt ?? a.StartedAt)
            .Select(a => new { a.Id, a.Status, a.SubmittedAt })
            .ToListAsync(cancellationToken);

        var activeAttemptId = attempts.FirstOrDefault(a => a.Status == AttemptStatus.InProgress)?.Id;
        var finishedAttempts = attempts.Where(a => a.Status != AttemptStatus.InProgress).ToList();

        var extraMinutes = accommodation?.ExtraMinutes ?? 0;
        var extraAttempts = accommodation?.ExtraAttempts ?? 0;
        var effectiveMax = exam.MaxAttempts > 0 ? exam.MaxAttempts + extraAttempts : 0;
        int? remainingAttempts = effectiveMax > 0 ? Math.Max(0, effectiveMax - finishedAttempts.Count) : null;

        DateTimeOffset? nextRetakeAt = null;
        if (exam.CooldownMinutes > 0 && finishedAttempts.Count > 0)
        {
            var lastSubmitted = finishedAttempts[0].SubmittedAt;
            if (lastSubmitted.HasValue)
            {
                var candidate = lastSubmitted.Value.AddMinutes(exam.CooldownMinutes);
                if (candidate > now)
                {
                    nextRetakeAt = candidate;
                }
            }
        }

        var isLateEntryWarning = exam.StartsAt.HasValue
            && exam.LateEntryMinutes.HasValue
            && now > exam.StartsAt.Value
            && now <= exam.StartsAt.Value.AddMinutes(exam.LateEntryMinutes.Value);

        var totalQuestions = exam.TotalQuestions;
        var totalPoints = exam.TotalPoints;

        return new StudentExamLobbyDto(
            exam.Id,
            exam.Title,
            exam.Subject.Name,
            exam.DurationMinutes,
            extraMinutes,
            exam.DurationMinutes + extraMinutes,
            totalQuestions,
            totalPoints,
            exam.PassScore,
            exam.StartsAt,
            exam.EndsAt,
            exam.LateEntryMinutes,
            isLateEntryWarning,
            !string.IsNullOrWhiteSpace(exam.AccessCode),
            exam.MaxAttempts,
            extraAttempts,
            finishedAttempts.Count,
            remainingAttempts,
            exam.CooldownMinutes,
            nextRetakeAt,
            exam.ResultPolicy,
            accommodation?.Reason,
            activeAttemptId,
            now,
            exam.RequireScreenProctoring);
    }
}
