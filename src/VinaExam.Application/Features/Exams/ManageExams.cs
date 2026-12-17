using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Questions;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Exams;

public sealed record GetExamsQuery : PagedRequest, IRequest<PagedResult<ExamSummaryDto>>
{
    public Guid? SubjectId { get; init; }

    public bool? IsPublished { get; init; }

    public bool IncludeArchived { get; init; }

    public bool? IsTemplate { get; init; }
}

internal sealed class GetExamsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetExamsQuery, PagedResult<ExamSummaryDto>>
{
    public async Task<PagedResult<ExamSummaryDto>> Handle(GetExamsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Exams.AsNoTracking();

        // Students and parents only see published, non-archived exams assigned to them (or unassigned/public).
        if (currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            var enrolledClassIds = await dbContext.Enrollments
                .AsNoTracking()
                .Where(en => en.StudentId == studentId && en.Status == EnrollmentStatus.Active)
                .Select(en => en.ClassGroupId)
                .ToListAsync(cancellationToken);

            query = query.Where(e => e.IsPublished && !e.IsArchived && !e.IsTemplate);
            query = query.Where(e =>
                (e.AssignedClassGroupId == null && !dbContext.ExamAssignments.Any(a => a.ExamId == e.Id))
                || (e.AssignedClassGroupId != null && enrolledClassIds.Contains(e.AssignedClassGroupId.Value))
                || dbContext.ExamAssignments.Any(a =>
                    a.ExamId == e.Id
                    && (a.StudentId == studentId
                        || (a.ClassGroupId != null && enrolledClassIds.Contains(a.ClassGroupId.Value)))));
        }
        else if (currentUser.Role == UserRole.Parent)
        {
            query = query.Where(e => e.IsPublished && !e.IsArchived && !e.IsTemplate);
        }
        else
        {
            if (currentUser.Role == UserRole.Teacher)
            {
                var teacherId = currentUser.UserId ?? Guid.Empty;
                var accessibleClassIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
                var accessibleExamIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, teacherId, accessibleClassIds, cancellationToken);
                query = query.Where(e => accessibleExamIds.Contains(e.Id));
            }

            if (request.IsPublished.HasValue)
            {
                query = query.Where(e => e.IsPublished == request.IsPublished.Value);
            }

            if (!request.IncludeArchived)
            {
                query = query.Where(e => !e.IsArchived);
            }

            if (request.IsTemplate.HasValue)
            {
                query = query.Where(e => e.IsTemplate == request.IsTemplate.Value);
            }
        }

        if (request.SubjectId.HasValue)
        {
            query = query.Where(e => e.SubjectId == request.SubjectId.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates ToLower() to SQL LOWER().
            query = query.Where(e => e.Title.ToLower().Contains(term));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var ordered = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
        {
            ("TITLE", false) => query.OrderBy(e => e.Title).ThenBy(e => e.Id),
            ("TITLE", true) => query.OrderByDescending(e => e.Title).ThenByDescending(e => e.Id),
            ("DURATIONMINUTES", false) => query.OrderBy(e => e.DurationMinutes).ThenByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id),
            ("DURATIONMINUTES", true) => query.OrderByDescending(e => e.DurationMinutes).ThenByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id),
            ("STARTSAT", false) => query.OrderBy(e => e.StartsAt).ThenByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id),
            ("STARTSAT", true) => query.OrderByDescending(e => e.StartsAt).ThenByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id),
            ("CREATEDAT", false) => query.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id),
            _ => query.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id),
        };

        return await ordered
            .Select(e => new ExamSummaryDto(
                e.Id,
                e.SubjectId,
                e.Subject.Name,
                e.Title,
                e.DurationMinutes,
                e.StartsAt,
                e.EndsAt,
                e.PassScore,
                e.MatrixRules.Sum(r => r.QuestionCount),
                e.MatrixRules.Sum(r => r.QuestionCount * r.PointsPerQuestion),
                e.IsPublished,
                e.CreatedByTeacherId,
                e.CreatedAt,
                e.MaxAttempts,
                e.WrongAnswerPenaltyRatio,
                e.ResultPolicy,
                e.ShowCorrectAnswers,
                e.AccessCode != null,
                e.AssignedClassGroupId,
                e.IsArchived,
                e.IsTemplate,
                e.LateEntryMinutes,
                e.CooldownMinutes,
                e.ScoringMethod,
                dbContext.ExamAttempts.Count(a => a.ExamId == e.Id),
                e.RequireScreenProctoring))
            .ToPagedResultAsync(request.NormalizedPage, request.NormalizedPageSize, cancellationToken);
    }
}

public sealed record GetExamByIdQuery(Guid Id) : IRequest<ExamDetailDto>;

internal sealed class GetExamByIdQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetExamByIdQuery, ExamDetailDto>
{
    public async Task<ExamDetailDto> Handle(GetExamByIdQuery request, CancellationToken cancellationToken) =>
        await dbContext.Exams
            .AsNoTracking()
            .Where(e => e.Id == request.Id)
            .Select(e => new ExamDetailDto(
                e.Id,
                e.SubjectId,
                e.Subject.Name,
                e.Title,
                e.Description,
                e.DurationMinutes,
                e.StartsAt,
                e.EndsAt,
                e.PassScore,
                e.ShuffleQuestions,
                e.ShuffleOptions,
                e.IsPublished,
                e.CreatedByTeacherId,
                e.CreatedAt,
                e.MatrixRules
                    .OrderBy(r => r.Topic.Name)
                    .ThenBy(r => r.Difficulty)
                    .Select(r => new ExamMatrixRuleDto(
                        r.Id,
                        r.TopicId,
                        r.Topic.Name,
                        r.Difficulty,
                        r.QuestionCount,
                        r.PointsPerQuestion))
                    .ToList(),
                e.MaxAttempts,
                e.WrongAnswerPenaltyRatio,
                e.ResultPolicy,
                e.ShowCorrectAnswers,
                e.AccessCode != null,
                e.AssignedClassGroupId,
                e.IsArchived,
                e.IsTemplate,
                e.LateEntryMinutes,
                e.CooldownMinutes,
                e.ScoringMethod,
                dbContext.ExamAttempts.Count(a => a.ExamId == e.Id),
                dbContext.ExamAssignments
                    .Where(a => a.ExamId == e.Id && a.ClassGroupId != null)
                    .Select(a => a.ClassGroupId!.Value)
                    .ToList(),
                dbContext.ExamAssignments
                    .Where(a => a.ExamId == e.Id && a.StudentId != null)
                    .Select(a => a.StudentId!.Value)
                    .ToList(),
                e.RequireScreenProctoring))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw NotFoundException.For<Exam>(request.Id);
}

public sealed record CreateExamCommand(
    Guid SubjectId,
    string Title,
    string? Description,
    int DurationMinutes,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    decimal PassScore,
    bool ShuffleQuestions,
    bool ShuffleOptions,
    IReadOnlyList<ExamMatrixRuleInput> MatrixRules,
    int MaxAttempts = 1,
    decimal WrongAnswerPenaltyRatio = 0m,
    ResultVisibilityPolicy ResultPolicy = ResultVisibilityPolicy.Immediate,
    bool ShowCorrectAnswers = true,
    string? AccessCode = null,
    Guid? AssignedClassGroupId = null,
    int? LateEntryMinutes = null,
    int CooldownMinutes = 0,
    AttemptScoringMethod ScoringMethod = AttemptScoringMethod.Highest,
    bool IsTemplate = false,
    IReadOnlyList<Guid>? AssignedClassGroupIds = null,
    IReadOnlyList<Guid>? AssignedStudentIds = null,
    bool RequireScreenProctoring = false) : IRequest<ExamDetailDto>;

internal sealed class CreateExamCommandValidator : AbstractValidator<CreateExamCommand>
{
    public CreateExamCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.DurationMinutes).InclusiveBetween(1, 480);
        RuleFor(x => x.PassScore).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MatrixRules).NotEmpty();
        RuleForEach(x => x.MatrixRules).ChildRules(r =>
        {
            r.RuleFor(x => x.TopicId).NotEmpty();
            r.RuleFor(x => x.Difficulty).IsInEnum();
            r.RuleFor(x => x.QuestionCount).InclusiveBetween(1, 200);
            r.RuleFor(x => x.PointsPerQuestion).GreaterThan(0);
        });
    }
}

internal sealed class CreateExamCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreateExamCommand, ExamDetailDto>
{
    public async Task<ExamDetailDto> Handle(CreateExamCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var subject = await dbContext.Subjects
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == request.SubjectId, cancellationToken)
            ?? throw NotFoundException.For<Subject>(request.SubjectId);

        var requestedTopicIds = request.MatrixRules.Select(r => r.TopicId).Distinct().ToList();
        var validTopics = await dbContext.Topics
            .AsNoTracking()
            .Where(t => t.SubjectId == request.SubjectId && requestedTopicIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        var missingTopic = requestedTopicIds.FirstOrDefault(id => !validTopics.ContainsKey(id));
        if (missingTopic != Guid.Empty)
        {
            throw new NotFoundException($"Topic '{missingTopic}' does not belong to subject '{subject.Name}'.");
        }

        var classIds = (request.AssignedClassGroupIds ?? [])
            .Concat(request.AssignedClassGroupId.HasValue ? [request.AssignedClassGroupId.Value] : [])
            .Distinct()
            .ToList();
        var studentIds = (request.AssignedStudentIds ?? []).Distinct().ToList();

        var legacyClassId = classIds.Count == 1 && studentIds.Count == 0
            ? classIds[0]
            : request.AssignedClassGroupId;

        var exam = Exam.Create(
            request.SubjectId,
            request.Title,
            request.DurationMinutes,
            request.PassScore,
            teacherId,
            request.MatrixRules,
            request.Description,
            request.StartsAt,
            request.EndsAt,
            request.ShuffleQuestions,
            request.ShuffleOptions,
            request.MaxAttempts,
            request.WrongAnswerPenaltyRatio,
            request.ResultPolicy,
            request.ShowCorrectAnswers,
            request.AccessCode,
            legacyClassId,
            request.LateEntryMinutes,
            request.CooldownMinutes,
            request.ScoringMethod,
            request.IsTemplate);

        exam.SetRequireScreenProctoring(request.RequireScreenProctoring);
        dbContext.Exams.Add(exam);

        var now = timeProvider.GetUtcNow();
        foreach (var cid in classIds)
        {
            dbContext.ExamAssignments.Add(ExamAssignment.ForClass(exam.Id, cid, teacherId, now));
        }

        foreach (var sid in studentIds)
        {
            dbContext.ExamAssignments.Add(ExamAssignment.ForStudent(exam.Id, sid, teacherId, now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new ExamDetailDto(
            exam.Id,
            exam.SubjectId,
            subject.Name,
            exam.Title,
            exam.Description,
            exam.DurationMinutes,
            exam.StartsAt,
            exam.EndsAt,
            exam.PassScore,
            exam.ShuffleQuestions,
            exam.ShuffleOptions,
            exam.IsPublished,
            exam.CreatedByTeacherId,
            exam.CreatedAt,
            exam.MatrixRules
                .Select(r => new ExamMatrixRuleDto(
                    r.Id,
                    r.TopicId,
                    validTopics[r.TopicId],
                    r.Difficulty,
                    r.QuestionCount,
                    r.PointsPerQuestion))
                .ToList(),
            exam.MaxAttempts,
            exam.WrongAnswerPenaltyRatio,
            exam.ResultPolicy,
            exam.ShowCorrectAnswers,
            exam.AccessCode is not null,
            exam.AssignedClassGroupId,
            exam.IsArchived,
            exam.IsTemplate,
            exam.LateEntryMinutes,
            exam.CooldownMinutes,
            exam.ScoringMethod,
            AttemptCount: 0,
            classIds,
            studentIds);
    }
}

public sealed record PublishExamCommand(Guid ExamId) : IRequest;

internal sealed class PublishExamCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<PublishExamCommand>
{
    public async Task Handle(PublishExamCommand request, CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams
            .Include(e => e.MatrixRules)
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(exam.CreatedByTeacherId, currentUser);

        // Verify the question bank has enough APPROVED questions to satisfy every matrix rule before publishing.
        var topicIds = exam.MatrixRules.Select(r => r.TopicId).Distinct().ToList();
        var availableCounts = await dbContext.Questions
            .AsNoTracking()
            .Where(q => q.SubjectId == exam.SubjectId
                && topicIds.Contains(q.TopicId)
                && q.ApprovalStatus == QuestionApprovalStatus.Approved)
            .GroupBy(q => new { q.TopicId, q.Difficulty })
            .Select(g => new { g.Key.TopicId, g.Key.Difficulty, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var countMap = availableCounts.ToDictionary(x => (x.TopicId, x.Difficulty), x => x.Count);
        foreach (var rule in exam.MatrixRules)
        {
            var available = countMap.GetValueOrDefault((rule.TopicId, rule.Difficulty), 0);
            if (available < rule.QuestionCount)
            {
                throw new DomainException(
                    $"Cannot publish exam: topic '{rule.TopicId}' ({rule.Difficulty}) requires {rule.QuestionCount} questions, " +
                    $"but only {available} exist in the question bank.");
            }
        }

        exam.Publish();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
