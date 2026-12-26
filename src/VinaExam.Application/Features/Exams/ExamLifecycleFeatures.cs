using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Questions;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Exams;

public sealed record UpdateExamCommand(
    Guid ExamId,
    string Title,
    string? Description,
    int DurationMinutes,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    decimal PassScore,
    bool ShuffleQuestions,
    bool ShuffleOptions,
    IReadOnlyList<ExamMatrixRuleInput>? MatrixRules,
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
    IReadOnlyList<ExamSectionInput>? Sections = null,
    IReadOnlyList<ExamFixedQuestionInput>? FixedQuestions = null) : IRequest<ExamDetailDto>;

internal sealed class UpdateExamCommandValidator : AbstractValidator<UpdateExamCommand>
{
    public UpdateExamCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.DurationMinutes).InclusiveBetween(1, 480);
        RuleFor(x => x.PassScore).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxAttempts).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CooldownMinutes).GreaterThanOrEqualTo(0);
        RuleFor(x => x.LateEntryMinutes).GreaterThan(0).When(x => x.LateEntryMinutes.HasValue);
        RuleFor(x => x.ScoringMethod).IsInEnum();
        RuleForEach(x => x.MatrixRules).ChildRules(r =>
        {
            r.RuleFor(x => x.TopicId).NotEmpty();
            r.RuleFor(x => x.Difficulty).IsInEnum();
            r.RuleFor(x => x.QuestionCount).InclusiveBetween(1, 200);
            r.RuleFor(x => x.PointsPerQuestion).GreaterThan(0);
        }).When(x => x.MatrixRules is not null);
        RuleFor(x => x.Sections).Must(s => s is null || s.Count <= 20).WithMessage("An exam can have at most 20 parts.");
        RuleFor(x => x.FixedQuestions).Must(q => q is null || q.Count <= 200).WithMessage("At most 200 questions can be picked by hand.");
        ExamStructureValidation.Sections(this, x => x.Sections);
        ExamStructureValidation.FixedQuestions(this, x => x.FixedQuestions);
    }
}

internal sealed class UpdateExamCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache) : IRequestHandler<UpdateExamCommand, ExamDetailDto>
{
    public async Task<ExamDetailDto> Handle(UpdateExamCommand request, CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams
            .Include(e => e.MatrixRules)
            .Include(e => e.Sections)
            .Include(e => e.FixedQuestions)
            .AsSplitQuery()
            .Include(e => e.Subject)
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(exam.CreatedByTeacherId, currentUser);

        var attemptCount = await dbContext.ExamAttempts.CountAsync(a => a.ExamId == exam.Id, cancellationToken);

        if (attemptCount > 0)
        {
            var matrixChanged = (request.MatrixRules is not null && !AreMatrixRulesEquivalent(exam.MatrixRules, request.MatrixRules))
                || !IsStructureEquivalent(exam, request);
            if (matrixChanged || request.DurationMinutes != exam.DurationMinutes || request.PassScore != exam.PassScore)
            {
                throw new DomainException(
                    "Cannot modify matrix rules, duration, or pass score after students have started attempts. " +
                    "Only safe metadata/schedule fields (title, description, end time, result policy, retake policy) may be updated.",
                    ErrorCodes.ExamLockedByAttempts);
            }

            exam.UpdateSafeFields(
                request.Title,
                request.Description,
                request.EndsAt,
                request.MaxAttempts,
                request.ResultPolicy,
                request.ShowCorrectAnswers,
                request.AccessCode,
                request.LateEntryMinutes,
                request.CooldownMinutes,
                request.ScoringMethod,
                request.IsTemplate);
        }
        else
        {
            var rules = request.MatrixRules
                ?? exam.MatrixRules.Select(r => new ExamMatrixRuleInput(r.TopicId, r.Difficulty, r.QuestionCount, r.PointsPerQuestion, r.SectionOrder)).ToList();

            var requestedTopicIds = rules.Select(r => r.TopicId).Distinct().ToList();
            var validTopicIds = await dbContext.Topics
                .AsNoTracking()
                .Where(t => t.SubjectId == exam.SubjectId && requestedTopicIds.Contains(t.Id))
                .Select(t => t.Id)
                .ToListAsync(cancellationToken);

            var missingTopic = requestedTopicIds.FirstOrDefault(id => !validTopicIds.Contains(id));
            if (missingTopic != Guid.Empty)
            {
                throw new NotFoundException($"Topic '{missingTopic}' does not belong to subject '{exam.Subject.Name}'.");
            }

            await ExamPool.EnsureFixedQuestionsAsync(
                dbContext, exam.SubjectId, (request.FixedQuestions ?? []).Select(q => q.QuestionId).ToList(), cancellationToken);

            dbContext.ExamMatrixRules.RemoveRange(exam.MatrixRules);
            if (request.Sections is not null || request.FixedQuestions is not null)
            {
                dbContext.ExamSections.RemoveRange(exam.Sections);
                dbContext.ExamFixedQuestions.RemoveRange(exam.FixedQuestions);
            }

            exam.UpdateFull(
                request.Title,
                request.Description,
                request.DurationMinutes,
                request.StartsAt,
                request.EndsAt,
                request.PassScore,
                request.ShuffleQuestions,
                request.ShuffleOptions,
                rules,
                request.MaxAttempts,
                request.WrongAnswerPenaltyRatio,
                request.ResultPolicy,
                request.ShowCorrectAnswers,
                request.AccessCode,
                request.AssignedClassGroupId,
                request.LateEntryMinutes,
                request.CooldownMinutes,
                request.ScoringMethod,
                request.IsTemplate,
                request.Sections,
                request.FixedQuestions);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateClosedExamStats(tenantContext.CurrentTenantId.Value, exam.Id);
        }

        return await new GetExamByIdQueryHandler(dbContext).Handle(new GetExamByIdQuery(exam.Id), cancellationToken);
    }

    private static bool IsStructureEquivalent(Exam exam, UpdateExamCommand request) =>
        (request.Sections is null || exam.Sections.OrderBy(s => s.DisplayOrder).Select(s => (s.Title, s.Instructions ?? string.Empty))
            .SequenceEqual(request.Sections.Select(s => (s.Title.Trim(), s.Instructions?.Trim() ?? string.Empty))))
        && (request.FixedQuestions is null || exam.FixedQuestions.OrderBy(q => q.DisplayOrder).Select(q => (q.QuestionId, q.Points, q.SectionOrder))
            .SequenceEqual(request.FixedQuestions.Select(q => (q.QuestionId, q.Points, q.SectionOrder))));

    private static bool AreMatrixRulesEquivalent(
        IReadOnlyCollection<ExamMatrixRule> existing,
        IReadOnlyList<ExamMatrixRuleInput> incoming)
    {
        if (existing.Count != incoming.Count)
        {
            return false;
        }

        var existingSet = existing
            .Select(r => (r.TopicId, r.Difficulty, r.QuestionCount, r.PointsPerQuestion))
            .OrderBy(x => x.TopicId)
            .ThenBy(x => x.Difficulty)
            .ToList();
        var incomingSet = incoming
            .Select(r => (r.TopicId, r.Difficulty, r.QuestionCount, r.PointsPerQuestion))
            .OrderBy(x => x.TopicId)
            .ThenBy(x => x.Difficulty)
            .ToList();

        return existingSet.SequenceEqual(incomingSet);
    }
}

public sealed record UnpublishExamCommand(Guid ExamId) : IRequest;

internal sealed class UnpublishExamCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UnpublishExamCommand>
{
    public async Task Handle(UnpublishExamCommand request, CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(exam.CreatedByTeacherId, currentUser);

        var hasAttempts = await dbContext.ExamAttempts.AnyAsync(a => a.ExamId == exam.Id, cancellationToken);
        if (hasAttempts)
        {
            throw new DomainException(
                "Cannot unpublish an exam that already has student attempts. Archive it instead to hide it from new students.",
                ErrorCodes.ExamLockedByAttempts);
        }

        exam.Unpublish();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ArchiveExamCommand(Guid ExamId, bool Archive) : IRequest;

internal sealed class ArchiveExamCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<ArchiveExamCommand>
{
    public async Task Handle(ArchiveExamCommand request, CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(exam.CreatedByTeacherId, currentUser);

        if (request.Archive)
        {
            exam.Archive();
        }
        else
        {
            exam.Unarchive();
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteExamCommand(Guid ExamId) : IRequest;

internal sealed class DeleteExamCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<DeleteExamCommand>
{
    public async Task Handle(DeleteExamCommand request, CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(exam.CreatedByTeacherId, currentUser);

        var hasAttempts = await dbContext.ExamAttempts.AnyAsync(a => a.ExamId == exam.Id, cancellationToken);
        if (hasAttempts)
        {
            throw new DomainException(
                "Cannot delete an exam that already has student attempts. Archive the exam instead to preserve historical results.",
                ErrorCodes.ExamLockedByAttempts);
        }

        dbContext.Exams.Remove(exam); // Soft-deleted by AuditableEntityInterceptor.
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DuplicateExamCommand(
    Guid ExamId,
    string? NewTitle = null,
    bool AsTemplate = false,
    bool CopyAssignments = false) : IRequest<ExamDetailDto>;

internal sealed class DuplicateExamCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<DuplicateExamCommand, ExamDetailDto>
{
    public async Task<ExamDetailDto> Handle(DuplicateExamCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var source = await dbContext.Exams
            .AsNoTracking()
            .Include(e => e.MatrixRules)
            .Include(e => e.Sections)
            .Include(e => e.FixedQuestions)
            .AsSplitQuery()
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        var duplicate = source.Duplicate(teacherId, request.NewTitle, request.AsTemplate);
        dbContext.Exams.Add(duplicate);

        if (request.CopyAssignments)
        {
            var now = timeProvider.GetUtcNow();
            var existingAssignments = await dbContext.ExamAssignments
                .AsNoTracking()
                .Where(a => a.ExamId == source.Id)
                .ToListAsync(cancellationToken);

            foreach (var a in existingAssignments)
            {
                if (a.ClassGroupId.HasValue)
                {
                    dbContext.ExamAssignments.Add(ExamAssignment.ForClass(duplicate.Id, a.ClassGroupId.Value, teacherId, now));
                }
                else if (a.StudentId.HasValue)
                {
                    dbContext.ExamAssignments.Add(ExamAssignment.ForStudent(duplicate.Id, a.StudentId.Value, teacherId, now));
                }
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return await new GetExamByIdQueryHandler(dbContext).Handle(new GetExamByIdQuery(duplicate.Id), cancellationToken);
    }
}

public sealed record GetExamAssignmentsQuery(Guid ExamId) : IRequest<IReadOnlyList<ExamAssignmentDto>>;

internal sealed class GetExamAssignmentsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetExamAssignmentsQuery, IReadOnlyList<ExamAssignmentDto>>
{
    public async Task<IReadOnlyList<ExamAssignmentDto>> Handle(GetExamAssignmentsQuery request, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Exams.AnyAsync(e => e.Id == request.ExamId, cancellationToken);
        if (!exists)
        {
            throw NotFoundException.For<Exam>(request.ExamId);
        }

        var rows = await dbContext.ExamAssignments
            .AsNoTracking()
            .Where(a => a.ExamId == request.ExamId)
            .OrderByDescending(a => a.AssignedAt)
            .ToListAsync(cancellationToken);

        var classIds = rows.Where(r => r.ClassGroupId.HasValue).Select(r => r.ClassGroupId!.Value).Distinct().ToList();
        var studentIds = rows.Where(r => r.StudentId.HasValue).Select(r => r.StudentId!.Value).Distinct().ToList();

        var classes = classIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.ClassGroups
                .AsNoTracking()
                .Where(c => classIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var students = studentIds.Count == 0
            ? new Dictionary<Guid, (string Name, string Email)>()
            : await dbContext.Users
                .AsNoTracking()
                .Where(u => studentIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => (Name: u.FullName, u.Email), cancellationToken);

        return rows.Select(r =>
        {
            string? className = r.ClassGroupId.HasValue && classes.TryGetValue(r.ClassGroupId.Value, out var cn) ? cn : null;
            string? studentName = null;
            string? studentEmail = null;
            if (r.StudentId.HasValue && students.TryGetValue(r.StudentId.Value, out var st))
            {
                studentName = st.Name;
                studentEmail = st.Email;
            }

            return new ExamAssignmentDto(
                r.Id,
                r.ExamId,
                r.ClassGroupId,
                className,
                r.StudentId,
                studentName,
                studentEmail,
                r.AssignedAt);
        }).ToList();
    }
}

public sealed record SetExamAssignmentsCommand(
    Guid ExamId,
    IReadOnlyList<Guid> ClassGroupIds,
    IReadOnlyList<Guid> StudentIds,
    bool NotifyNewStudents = true) : IRequest<IReadOnlyList<ExamAssignmentDto>>;

internal sealed class SetExamAssignmentsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<SetExamAssignmentsCommand, IReadOnlyList<ExamAssignmentDto>>
{
    public async Task<IReadOnlyList<ExamAssignmentDto>> Handle(SetExamAssignmentsCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var exam = await dbContext.Exams
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(exam.CreatedByTeacherId, currentUser);

        var requestedClassIds = (request.ClassGroupIds ?? []).Distinct().ToList();
        var requestedStudentIds = (request.StudentIds ?? []).Distinct().ToList();

        if (requestedClassIds.Count > 0)
        {
            var validClassIds = await dbContext.ClassGroups
                .AsNoTracking()
                .Where(c => requestedClassIds.Contains(c.Id))
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);
            var missingClass = requestedClassIds.FirstOrDefault(id => !validClassIds.Contains(id));
            if (missingClass != Guid.Empty)
            {
                throw NotFoundException.For<ClassGroup>(missingClass);
            }
        }

        if (requestedStudentIds.Count > 0)
        {
            var validStudentIds = await dbContext.Users
                .AsNoTracking()
                .Where(u => requestedStudentIds.Contains(u.Id) && u.Role == UserRole.Student)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);
            var missingStudent = requestedStudentIds.FirstOrDefault(id => !validStudentIds.Contains(id));
            if (missingStudent != Guid.Empty)
            {
                throw NotFoundException.For<User>(missingStudent);
            }
        }

        var existing = await dbContext.ExamAssignments
            .Where(a => a.ExamId == exam.Id)
            .ToListAsync(cancellationToken);

        var oldClassSet = existing.Where(a => a.ClassGroupId.HasValue).Select(a => a.ClassGroupId!.Value).ToHashSet();
        var oldStudentSet = existing.Where(a => a.StudentId.HasValue).Select(a => a.StudentId!.Value).ToHashSet();

        var newlyAddedClasses = requestedClassIds.Where(id => !oldClassSet.Contains(id)).ToList();
        var newlyAddedStudents = requestedStudentIds.Where(id => !oldStudentSet.Contains(id)).ToList();

        dbContext.ExamAssignments.RemoveRange(existing);
        var now = timeProvider.GetUtcNow();

        foreach (var cid in requestedClassIds)
        {
            dbContext.ExamAssignments.Add(ExamAssignment.ForClass(exam.Id, cid, actorId, now));
        }

        foreach (var sid in requestedStudentIds)
        {
            dbContext.ExamAssignments.Add(ExamAssignment.ForStudent(exam.Id, sid, actorId, now));
        }

        // Notify newly assigned students (in-app + email outbox) when exam is already published.
        if (request.NotifyNewStudents && exam.IsPublished && (newlyAddedClasses.Count > 0 || newlyAddedStudents.Count > 0))
        {
            var notifyStudentIds = new HashSet<Guid>(newlyAddedStudents);
            if (newlyAddedClasses.Count > 0)
            {
                var enrolled = await dbContext.Enrollments
                    .AsNoTracking()
                    .Where(en => newlyAddedClasses.Contains(en.ClassGroupId) && en.Status == EnrollmentStatus.Active)
                    .Select(en => en.StudentId)
                    .ToListAsync(cancellationToken);
                foreach (var sid in enrolled)
                {
                    notifyStudentIds.Add(sid);
                }
            }

            if (notifyStudentIds.Count > 0)
            {
                var studentInfos = await dbContext.Users
                    .AsNoTracking()
                    .Where(u => notifyStudentIds.Contains(u.Id) && u.IsActive)
                    .Select(u => new { u.Id, u.Email, u.FullName })
                    .ToListAsync(cancellationToken);

                var slug = tenantContext.CurrentTenantSlug ?? "default";
                var linkUrl = $"/t/{slug}/student/exams";
                foreach (var st in studentInfos)
                {
                    dbContext.Notifications.Add(Notification.Create(
                        st.Id,
                        NotificationType.ExamUpcoming,
                        $"Bạn được gán kỳ thi mới: {exam.Title}",
                        exam.StartsAt.HasValue
                            ? $"Kỳ thi \"{exam.Title}\" sẽ mở lúc {exam.StartsAt.Value:dd/MM/yyyy HH:mm} UTC."
                            : $"Kỳ thi \"{exam.Title}\" đã sẵn sàng để làm bài.",
                        now,
                        linkUrl));

                    if (!string.IsNullOrWhiteSpace(st.Email))
                    {
                        var emailPayload = JsonSerializer.Serialize(new EmailOutboxPayload(
                            st.Email,
                            $"Thông báo kỳ thi mới: {exam.Title}",
                            $"<p>Xin chào <strong>{st.FullName}</strong>,</p>" +
                            $"<p>Bạn vừa được gán kỳ thi <strong>{exam.Title}</strong>.</p>"));
                        dbContext.OutboxMessages.Add(OutboxMessage.Create(EmailOutboxPayload.OutboxType, emailPayload, now));
                    }
                }
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return await new GetExamAssignmentsQueryHandler(dbContext).Handle(new GetExamAssignmentsQuery(exam.Id), cancellationToken);
    }
}

public sealed record GetMyExamSummaryQuery(Guid ExamId) : IRequest<StudentExamSummaryDto>;

internal sealed class GetMyExamSummaryQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetMyExamSummaryQuery, StudentExamSummaryDto>
{
    public async Task<StudentExamSummaryDto> Handle(GetMyExamSummaryQuery request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var exam = await dbContext.Exams
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        var accommodation = await dbContext.ExamAccommodations
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.ExamId == exam.Id && a.StudentId == studentId, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var resultsVisible = exam.AreResultsVisibleToStudent(now);

        var rawAttempts = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id && a.StudentId == studentId && a.Status != AttemptStatus.InProgress)
            .OrderBy(a => a.SubmittedAt ?? a.CreatedAt)
            .Select(a => new StudentExamAttemptBriefDto(
                a.Id,
                a.Score ?? 0m,
                a.MaxScore,
                a.IsPassed ?? false,
                a.SubmittedAt))
            .ToListAsync(cancellationToken);

        var finishedAttempts = resultsVisible
            ? rawAttempts
            : rawAttempts
                .Select(a => new StudentExamAttemptBriefDto(a.AttemptId, 0m, a.MaxScore, false, a.SubmittedAt))
                .ToList();

        decimal? officialScore = resultsVisible
            ? ExamScoringCalculator.CalculateFinalScore(
                rawAttempts.Select(a => a.Score).ToList(),
                exam.ScoringMethod)
            : null;

        var effectiveMax = exam.MaxAttempts > 0 ? exam.MaxAttempts + (accommodation?.ExtraAttempts ?? 0) : 0;
        int? remaining = effectiveMax > 0 ? Math.Max(0, effectiveMax - finishedAttempts.Count) : null;

        DateTimeOffset? nextRetakeAt = null;
        if (exam.CooldownMinutes > 0 && finishedAttempts.Count > 0)
        {
            var lastSubmitted = finishedAttempts[^1].SubmittedAt;
            if (lastSubmitted.HasValue)
            {
                var candidate = lastSubmitted.Value.AddMinutes(exam.CooldownMinutes);
                if (candidate > now)
                {
                    nextRetakeAt = candidate;
                }
            }
        }

        return new StudentExamSummaryDto(
            exam.Id,
            exam.ScoringMethod,
            officialScore,
            exam.PassScore,
            resultsVisible && officialScore.HasValue && officialScore.Value >= exam.PassScore,
            finishedAttempts.Count,
            effectiveMax,
            remaining,
            nextRetakeAt,
            finishedAttempts,
            resultsVisible,
            exam.ResultsPublishedAt);
    }
}
