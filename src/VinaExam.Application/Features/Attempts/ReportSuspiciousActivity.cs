using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;

namespace VinaExam.Application.Features.Attempts;

public sealed record ReportSuspiciousActivityCommand(
    Guid AttemptId,
    SuspiciousEventType EventType,
    string? Details) : IRequest<ReportSuspiciousActivityResponse>;

public sealed record ReportSuspiciousActivityResponse(
    int SuspiciousEventCount,
    bool FlaggedForReview,
    DateTimeOffset RecordedAtUtc);

internal sealed class ReportSuspiciousActivityCommandValidator : AbstractValidator<ReportSuspiciousActivityCommand>
{
    public ReportSuspiciousActivityCommandValidator()
    {
        RuleFor(x => x.AttemptId).NotEmpty();
        RuleFor(x => x.EventType).IsInEnum();
        RuleFor(x => x.Details).MaximumLength(500);
    }
}

internal sealed class ReportSuspiciousActivityCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<ExamAttemptOptions> options)
    : IRequestHandler<ReportSuspiciousActivityCommand, ReportSuspiciousActivityResponse>
{
    public async Task<ReportSuspiciousActivityResponse> Handle(
        ReportSuspiciousActivityCommand request,
        CancellationToken cancellationToken)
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

        if (attempt.IsFinished)
        {
            return new ReportSuspiciousActivityResponse(attempt.SuspiciousEventCount, attempt.FlaggedForReview, now);
        }

        attempt.RecordSuspiciousActivity(
            request.EventType,
            request.Details,
            now,
            options.Value.SuspiciousFlagThreshold);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new ReportSuspiciousActivityResponse(
            attempt.SuspiciousEventCount,
            attempt.FlaggedForReview,
            now);
    }
}
