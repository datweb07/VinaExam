using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Questions;

public sealed record GetQuestionVersionsQuery(Guid QuestionId) : IRequest<IReadOnlyList<QuestionVersionDto>>;

internal sealed class GetQuestionVersionsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetQuestionVersionsQuery, IReadOnlyList<QuestionVersionDto>>
{
    public async Task<IReadOnlyList<QuestionVersionDto>> Handle(GetQuestionVersionsQuery request, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Questions.AnyAsync(q => q.Id == request.QuestionId, cancellationToken);
        if (!exists)
        {
            throw NotFoundException.For<Question>(request.QuestionId);
        }

        var versions = await dbContext.QuestionVersions
            .AsNoTracking()
            .Where(v => v.QuestionId == request.QuestionId)
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync(cancellationToken);

        return versions.Select(v => new QuestionVersionDto(
            v.Id,
            v.QuestionId,
            v.VersionNumber,
            v.Difficulty,
            v.Type,
            v.Content,
            v.ImageUrl,
            v.Explanation,
            v.MetadataJson,
            v.GetOptions(),
            v.CreatedAt,
            v.CreatedByUserId)).ToList();
    }
}

public sealed record ApproveQuestionCommand(Guid QuestionId, string? Notes = null) : IRequest;

internal sealed class ApproveQuestionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ApproveQuestionCommand>
{
    public async Task Handle(ApproveQuestionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.Role != UserRole.Admin)
        {
            throw new ForbiddenException("Only tenant administrators can approve questions.");
        }

        var reviewerId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var question = await dbContext.Questions
            .SingleOrDefaultAsync(q => q.Id == request.QuestionId, cancellationToken)
            ?? throw NotFoundException.For<Question>(request.QuestionId);

        var now = timeProvider.GetUtcNow();
        question.Approve(reviewerId, now, request.Notes);

        if (question.CreatedByTeacherId != reviewerId)
        {
            dbContext.Notifications.Add(Notification.Create(
                question.CreatedByTeacherId,
                NotificationType.System,
                "Câu hỏi của bạn đã được duyệt",
                $"Câu hỏi \"{Truncate(question.Content, 80)}\" đã chuyển sang trạng thái Approved và sẵn sàng sinh đề.",
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    internal static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : $"{value[..maxLength]}...";
}

public sealed record RejectQuestionCommand(Guid QuestionId, string Reason) : IRequest;

internal sealed class RejectQuestionCommandValidator : AbstractValidator<RejectQuestionCommand>
{
    public RejectQuestionCommandValidator()
    {
        RuleFor(x => x.QuestionId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

internal sealed class RejectQuestionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RejectQuestionCommand>
{
    public async Task Handle(RejectQuestionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.Role != UserRole.Admin)
        {
            throw new ForbiddenException("Only tenant administrators can reject questions.");
        }

        var reviewerId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var question = await dbContext.Questions
            .SingleOrDefaultAsync(q => q.Id == request.QuestionId, cancellationToken)
            ?? throw NotFoundException.For<Question>(request.QuestionId);

        var now = timeProvider.GetUtcNow();
        question.Reject(reviewerId, now, request.Reason);

        if (question.CreatedByTeacherId != reviewerId)
        {
            dbContext.Notifications.Add(Notification.Create(
                question.CreatedByTeacherId,
                NotificationType.System,
                "Câu hỏi cần chỉnh sửa trước khi duyệt",
                $"Câu hỏi \"{ApproveQuestionCommandHandler.Truncate(question.Content, 80)}\" bị từ chối: {request.Reason.Trim()}",
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record BulkQuestionActionCommand(
    IReadOnlyList<Guid> QuestionIds,
    Guid? TopicId = null,
    Difficulty? Difficulty = null,
    IReadOnlyList<string>? Tags = null,
    QuestionApprovalStatus? ApprovalStatus = null,
    bool Archive = false) : IRequest<int>;

internal sealed class BulkQuestionActionCommandValidator : AbstractValidator<BulkQuestionActionCommand>
{
    public BulkQuestionActionCommandValidator()
    {
        RuleFor(x => x.QuestionIds).NotEmpty().Must(ids => ids.Count <= 200)
            .WithMessage("At most 200 questions can be updated in a single bulk operation.");
    }
}

internal sealed class BulkQuestionActionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<BulkQuestionActionCommand, int>
{
    public async Task<int> Handle(BulkQuestionActionCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        if (request.ApprovalStatus.HasValue && !isAdmin)
        {
            throw new ForbiddenException("Only tenant administrators can bulk change question approval status.");
        }

        var ids = request.QuestionIds.Distinct().ToList();
        var query = dbContext.Questions.Where(q => ids.Contains(q.Id));
        if (!isAdmin)
        {
            query = query.Where(q => q.CreatedByTeacherId == actorId);
        }

        var now = timeProvider.GetUtcNow();

        if (request.Archive)
        {
            return await query.ExecuteUpdateAsync(
                s => s.SetProperty(q => q.IsDeleted, true)
                    .SetProperty(q => q.DeletedAt, now)
                    .SetProperty(q => q.UpdatedAt, now)
                    .SetProperty(q => q.UpdatedBy, actorId),
                cancellationToken);
        }

        var normalizedTags = request.Tags is not null ? Question.NormalizeTags(request.Tags) : null;
        var hasTagsUpdate = request.Tags is not null;

        return await query.ExecuteUpdateAsync(
            s => s.SetProperty(q => q.TopicId, q => request.TopicId ?? q.TopicId)
                .SetProperty(q => q.Difficulty, q => request.Difficulty ?? q.Difficulty)
                .SetProperty(q => q.TagsCsv, q => hasTagsUpdate ? normalizedTags : q.TagsCsv)
                .SetProperty(q => q.ApprovalStatus, q => request.ApprovalStatus ?? q.ApprovalStatus)
                .SetProperty(q => q.UpdatedAt, now)
                .SetProperty(q => q.UpdatedBy, actorId),
            cancellationToken);
    }
}

public sealed record ReportQuestionIssueCommand(
    Guid AttemptId,
    Guid QuestionId,
    string Reason) : IRequest<QuestionIssueReportDto>;

internal sealed class ReportQuestionIssueCommandValidator : AbstractValidator<ReportQuestionIssueCommand>
{
    public ReportQuestionIssueCommandValidator()
    {
        RuleFor(x => x.AttemptId).NotEmpty();
        RuleFor(x => x.QuestionId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

internal sealed class ReportQuestionIssueCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<ReportQuestionIssueCommand, QuestionIssueReportDto>
{
    public async Task<QuestionIssueReportDto> Handle(ReportQuestionIssueCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var attempt = await dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You can only report issues on your own exam attempts.");
        }

        if (!attempt.IsFinished)
        {
            throw new DomainException("You can only report question issues after submitting your attempt.");
        }

        var inAttempt = await dbContext.AttemptQuestions
            .AnyAsync(aq => aq.AttemptId == attempt.Id && aq.QuestionId == request.QuestionId, cancellationToken);
        if (!inAttempt)
        {
            throw new NotFoundException("This question does not belong to the specified attempt.");
        }

        var duplicateOpen = await dbContext.QuestionIssueReports
            .AnyAsync(r => r.AttemptId == attempt.Id
                && r.QuestionId == request.QuestionId
                && r.Status == QuestionIssueStatus.Open, cancellationToken);
        if (duplicateOpen)
        {
            throw new ConflictException("You already have an open issue report for this question in this attempt.");
        }

        var report = QuestionIssueReport.Create(request.QuestionId, attempt.ExamId, attempt.Id, studentId, request.Reason);
        dbContext.QuestionIssueReports.Add(report);
        await dbContext.SaveChangesAsync(cancellationToken);

        var questionContent = await dbContext.Questions
            .AsNoTracking()
            .Where(q => q.Id == request.QuestionId)
            .Select(q => q.Content)
            .SingleOrDefaultAsync(cancellationToken) ?? string.Empty;
        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? string.Empty;

        return new QuestionIssueReportDto(
            report.Id,
            report.QuestionId,
            ApproveQuestionCommandHandler.Truncate(questionContent, 120),
            report.ExamId,
            attempt.Exam.Title,
            report.AttemptId,
            report.ReportedByStudentId,
            studentName,
            report.Reason,
            report.Status,
            report.ResolutionNotes,
            report.CreatedAt,
            report.ResolvedAt);
    }
}

public sealed record GetQuestionIssueReportsQuery(
    QuestionIssueStatus? Status = null,
    Guid? ExamId = null,
    Guid? QuestionId = null) : IRequest<IReadOnlyList<QuestionIssueReportDto>>;

internal sealed class GetQuestionIssueReportsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetQuestionIssueReportsQuery, IReadOnlyList<QuestionIssueReportDto>>
{
    public async Task<IReadOnlyList<QuestionIssueReportDto>> Handle(GetQuestionIssueReportsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.QuestionIssueReports.AsNoTracking();
        if (request.Status.HasValue)
        {
            query = query.Where(r => r.Status == request.Status.Value);
        }

        if (request.ExamId.HasValue)
        {
            query = query.Where(r => r.ExamId == request.ExamId.Value);
        }

        if (request.QuestionId.HasValue)
        {
            query = query.Where(r => r.QuestionId == request.QuestionId.Value);
        }

        var reports = await query
            .OrderByDescending(r => r.CreatedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        var qIds = reports.Select(r => r.QuestionId).Distinct().ToList();
        var examIds = reports.Select(r => r.ExamId).Distinct().ToList();
        var userIds = reports.Select(r => r.ReportedByStudentId).Distinct().ToList();

        var questions = qIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Questions.AsNoTracking().Where(q => qIds.Contains(q.Id))
                .ToDictionaryAsync(q => q.Id, q => q.Content, cancellationToken);
        var exams = examIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Exams.AsNoTracking().Where(e => examIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, e => e.Title, cancellationToken);
        var users = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return reports.Select(r => new QuestionIssueReportDto(
            r.Id,
            r.QuestionId,
            ApproveQuestionCommandHandler.Truncate(questions.GetValueOrDefault(r.QuestionId, string.Empty), 120),
            r.ExamId,
            exams.GetValueOrDefault(r.ExamId, string.Empty),
            r.AttemptId,
            r.ReportedByStudentId,
            users.GetValueOrDefault(r.ReportedByStudentId, string.Empty),
            r.Reason,
            r.Status,
            r.ResolutionNotes,
            r.CreatedAt,
            r.ResolvedAt)).ToList();
    }
}

public sealed record UpdateQuestionIssueReportCommand(
    Guid ReportId,
    QuestionIssueStatus Status,
    string? ResolutionNotes) : IRequest;

internal sealed class UpdateQuestionIssueReportCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UpdateQuestionIssueReportCommand>
{
    public async Task Handle(UpdateQuestionIssueReportCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var report = await dbContext.QuestionIssueReports
            .SingleOrDefaultAsync(r => r.Id == request.ReportId, cancellationToken)
            ?? throw NotFoundException.For<QuestionIssueReport>(request.ReportId);

        var now = timeProvider.GetUtcNow();
        report.UpdateStatus(request.Status, request.ResolutionNotes, actorId, now);

        if (request.Status is QuestionIssueStatus.Resolved or QuestionIssueStatus.Dismissed)
        {
            dbContext.Notifications.Add(Notification.Create(
                report.ReportedByStudentId,
                NotificationType.System,
                "Phản hồi báo lỗi câu hỏi",
                string.IsNullOrWhiteSpace(request.ResolutionNotes)
                    ? $"Báo lỗi câu hỏi của bạn đã chuyển sang trạng thái {request.Status}."
                    : $"Báo lỗi câu hỏi của bạn ({request.Status}): {request.ResolutionNotes.Trim()}",
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- Question Passages (Reading / Listening stimulus groups) ---

public sealed record GetPassagesQuery(Guid? SubjectId = null, Guid? TopicId = null) : IRequest<IReadOnlyList<QuestionPassageDto>>;

internal sealed class GetPassagesQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPassagesQuery, IReadOnlyList<QuestionPassageDto>>
{
    public async Task<IReadOnlyList<QuestionPassageDto>> Handle(GetPassagesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.QuestionPassages.AsNoTracking();
        if (request.SubjectId.HasValue)
        {
            query = query.Where(p => p.SubjectId == request.SubjectId.Value);
        }

        if (request.TopicId.HasValue)
        {
            query = query.Where(p => p.TopicId == request.TopicId.Value);
        }

        return await query
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new QuestionPassageDto(
                p.Id,
                p.SubjectId,
                p.TopicId,
                p.Title,
                p.Content,
                p.AudioUrl,
                p.ImageUrl,
                dbContext.Questions.Count(q => q.PassageId == p.Id),
                p.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreatePassageCommand(
    Guid SubjectId,
    Guid TopicId,
    string Title,
    string Content,
    string? AudioUrl = null,
    string? ImageUrl = null) : IRequest<QuestionPassageDto>;

internal sealed class CreatePassageCommandValidator : AbstractValidator<CreatePassageCommand>
{
    public CreatePassageCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.TopicId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(16000);
        RuleFor(x => x.AudioUrl).MaximumLength(1000);
        RuleFor(x => x.ImageUrl).MaximumLength(1000);
    }
}

internal sealed class CreatePassageCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<CreatePassageCommand, QuestionPassageDto>
{
    public async Task<QuestionPassageDto> Handle(CreatePassageCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var topicExists = await dbContext.Topics
            .AnyAsync(t => t.Id == request.TopicId && t.SubjectId == request.SubjectId, cancellationToken);
        if (!topicExists)
        {
            throw new NotFoundException($"Topic '{request.TopicId}' was not found in subject '{request.SubjectId}'.");
        }

        var passage = QuestionPassage.Create(
            request.SubjectId,
            request.TopicId,
            request.Title,
            request.Content,
            teacherId,
            request.AudioUrl,
            request.ImageUrl);

        dbContext.QuestionPassages.Add(passage);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new QuestionPassageDto(
            passage.Id,
            passage.SubjectId,
            passage.TopicId,
            passage.Title,
            passage.Content,
            passage.AudioUrl,
            passage.ImageUrl,
            QuestionCount: 0,
            passage.CreatedAt);
    }
}

public sealed record UpdatePassageCommand(
    Guid Id,
    Guid TopicId,
    string Title,
    string Content,
    string? AudioUrl = null,
    string? ImageUrl = null) : IRequest<QuestionPassageDto>;

internal sealed class UpdatePassageCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UpdatePassageCommand, QuestionPassageDto>
{
    public async Task<QuestionPassageDto> Handle(UpdatePassageCommand request, CancellationToken cancellationToken)
    {
        var passage = await dbContext.QuestionPassages
            .SingleOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<QuestionPassage>(request.Id);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(passage.CreatedByTeacherId, currentUser);
        passage.Update(request.TopicId, request.Title, request.Content, request.AudioUrl, request.ImageUrl);
        await dbContext.SaveChangesAsync(cancellationToken);

        var count = await dbContext.Questions.CountAsync(q => q.PassageId == passage.Id, cancellationToken);
        return new QuestionPassageDto(
            passage.Id,
            passage.SubjectId,
            passage.TopicId,
            passage.Title,
            passage.Content,
            passage.AudioUrl,
            passage.ImageUrl,
            count,
            passage.CreatedAt);
    }
}

public sealed record DeletePassageCommand(Guid Id) : IRequest;

internal sealed class DeletePassageCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<DeletePassageCommand>
{
    public async Task Handle(DeletePassageCommand request, CancellationToken cancellationToken)
    {
        var passage = await dbContext.QuestionPassages
            .SingleOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<QuestionPassage>(request.Id);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(passage.CreatedByTeacherId, currentUser);
        dbContext.QuestionPassages.Remove(passage); // Soft-deleted by AuditableEntityInterceptor.
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
