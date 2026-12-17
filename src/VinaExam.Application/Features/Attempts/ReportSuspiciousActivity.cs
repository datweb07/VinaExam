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
    string? Details,
    string? SnapshotDataUrl = null,
    string? CaptureMode = null) : IRequest<ReportSuspiciousActivityResponse>;

public sealed record ReportSuspiciousActivityResponse(
    int SuspiciousEventCount,
    bool FlaggedForReview,
    DateTimeOffset RecordedAtUtc,
    Guid? LogId = null);

internal sealed class ReportSuspiciousActivityCommandValidator : AbstractValidator<ReportSuspiciousActivityCommand>
{
    public ReportSuspiciousActivityCommandValidator()
    {
        RuleFor(x => x.AttemptId).NotEmpty();
        RuleFor(x => x.EventType).IsInEnum();
        RuleFor(x => x.Details).MaximumLength(500);
        RuleFor(x => x.SnapshotDataUrl)
            .MaximumLength(180000)
            .Must(IsValidImageDataUrl)
            .WithMessage("Snapshot must be a valid JPEG, WebP, or PNG data URL.")
            .When(x => !string.IsNullOrWhiteSpace(x.SnapshotDataUrl));
        RuleFor(x => x.CaptureMode).MaximumLength(32);
    }

    internal static bool IsValidImageDataUrl(string? dataUrl) =>
        string.IsNullOrWhiteSpace(dataUrl)
        || dataUrl.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase)
        || dataUrl.StartsWith("data:image/webp;base64,", StringComparison.OrdinalIgnoreCase)
        || dataUrl.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase);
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

        var log = attempt.RecordSuspiciousActivity(
            request.EventType,
            request.Details,
            now,
            options.Value.SuspiciousFlagThreshold,
            request.SnapshotDataUrl,
            request.CaptureMode);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new ReportSuspiciousActivityResponse(
            attempt.SuspiciousEventCount,
            attempt.FlaggedForReview,
            now,
            log.Id);
    }
}

public sealed record AttachSuspiciousSnapshotCommand(
    Guid AttemptId,
    Guid LogId,
    string SnapshotDataUrl,
    string? CaptureMode = null) : IRequest;

internal sealed class AttachSuspiciousSnapshotCommandValidator : AbstractValidator<AttachSuspiciousSnapshotCommand>
{
    public AttachSuspiciousSnapshotCommandValidator()
    {
        RuleFor(x => x.AttemptId).NotEmpty();
        RuleFor(x => x.LogId).NotEmpty();
        RuleFor(x => x.SnapshotDataUrl)
            .NotEmpty()
            .MaximumLength(180000)
            .Must(ReportSuspiciousActivityCommandValidator.IsValidImageDataUrl)
            .WithMessage("Snapshot must be a valid JPEG, WebP, or PNG data URL.");
        RuleFor(x => x.CaptureMode).MaximumLength(32);
    }
}

internal sealed class AttachSuspiciousSnapshotCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<AttachSuspiciousSnapshotCommand>
{
    public async Task Handle(AttachSuspiciousSnapshotCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var attempt = await dbContext.ExamAttempts
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You do not have access to this exam attempt.");
        }

        var log = await dbContext.SuspiciousActivityLogs
            .SingleOrDefaultAsync(l => l.Id == request.LogId && l.AttemptId == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<SuspiciousActivityLog>(request.LogId);

        log.AttachSnapshot(request.SnapshotDataUrl, request.CaptureMode);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
