using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.TeacherPortal;

public sealed record TeacherNavBadgesDto(
    int PendingGradingCount,
    int PendingAppealsCount,
    int FlaggedAttemptsCount,
    int PendingLeaveRequestsCount,
    int OpenQuestionIssuesCount);

public sealed record GetTeacherNavBadgesQuery : IRequest<TeacherNavBadgesDto>;

internal sealed class GetTeacherNavBadgesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetTeacherNavBadgesQuery, TeacherNavBadgesDto>
{
    public async Task<TeacherNavBadgesDto> Handle(
        GetTeacherNavBadgesQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated teacher identity is required.");

        var isTeacherOnly = currentUser.Role == UserRole.Teacher;
        List<Guid> accessibleClassIds = [];
        List<Guid> accessibleExamIds = [];

        if (isTeacherOnly)
        {
            accessibleClassIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(
                dbContext,
                userId,
                cancellationToken);
            accessibleExamIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(
                dbContext,
                userId,
                accessibleClassIds,
                cancellationToken);
        }

        var pendingGradingCount = isTeacherOnly && accessibleExamIds.Count == 0
            ? 0
            : await (
                from ans in dbContext.AttemptAnswers.AsNoTracking()
                join att in dbContext.ExamAttempts.AsNoTracking() on ans.AttemptId equals att.Id
                where att.Status != AttemptStatus.InProgress
                    && ans.RequiresManualGrading
                    && (!isTeacherOnly || accessibleExamIds.Contains(att.ExamId))
                select ans.Id)
                .CountAsync(cancellationToken);

        var pendingAppealsCount = isTeacherOnly && accessibleExamIds.Count == 0
            ? 0
            : await (
                from ap in dbContext.GradeAppeals.AsNoTracking()
                join att in dbContext.ExamAttempts.AsNoTracking() on ap.AttemptId equals att.Id
                where ap.Status == AppealStatus.Pending
                    && (!isTeacherOnly || accessibleExamIds.Contains(att.ExamId))
                select ap.Id)
                .CountAsync(cancellationToken);

        var flaggedAttemptsCount = isTeacherOnly && accessibleExamIds.Count == 0
            ? 0
            : await dbContext.ExamAttempts
                .AsNoTracking()
                .Where(att =>
                    (att.FlaggedForReview || att.SuspiciousEventCount > 0)
                    && att.ReviewedAt == null
                    && (!isTeacherOnly || accessibleExamIds.Contains(att.ExamId)))
                .CountAsync(cancellationToken);

        var pendingLeaveRequestsCount = isTeacherOnly && accessibleClassIds.Count == 0
            ? 0
            : await dbContext.StudentLeaveRequests
                .AsNoTracking()
                .Where(r =>
                    r.Status == StudentRequestStatus.Pending
                    && (!isTeacherOnly || accessibleClassIds.Contains(r.ClassGroupId)))
                .CountAsync(cancellationToken);

        var openQuestionIssuesCount = await dbContext.QuestionIssueReports
            .AsNoTracking()
            .Where(r =>
                r.Status == QuestionIssueStatus.Open
                && (!isTeacherOnly
                    || accessibleExamIds.Contains(r.ExamId)
                    || dbContext.Questions.Any(q => q.Id == r.QuestionId && q.CreatedBy == userId)))
            .CountAsync(cancellationToken);

        return new TeacherNavBadgesDto(
            pendingGradingCount,
            pendingAppealsCount,
            flaggedAttemptsCount,
            pendingLeaveRequestsCount,
            openQuestionIssuesCount);
    }
}
