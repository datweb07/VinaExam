using System.Globalization;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Questions;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.TeacherPortal;

// --- 1. Question Folders (Free: exam.core) ---

public sealed record QuestionFolderDto(
    Guid Id,
    string Name,
    Guid? SubjectId,
    Guid? ParentFolderId,
    Guid OwnerTeacherId,
    QuestionShareScope ShareScope,
    int QuestionCount,
    DateTimeOffset CreatedAt);

public sealed record GetQuestionFoldersQuery(Guid? SubjectId = null) : IRequest<IReadOnlyList<QuestionFolderDto>>;

internal sealed class GetQuestionFoldersQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetQuestionFoldersQuery, IReadOnlyList<QuestionFolderDto>>
{
    public async Task<IReadOnlyList<QuestionFolderDto>> Handle(GetQuestionFoldersQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var query = dbContext.QuestionFolders
            .AsNoTracking()
            .Where(f => isAdmin || f.OwnerTeacherId == userId || f.ShareScope != QuestionShareScope.Private);

        if (request.SubjectId.HasValue)
        {
            query = query.Where(f => f.SubjectId == request.SubjectId.Value);
        }

        var folders = await query.OrderBy(f => f.Name).ToListAsync(cancellationToken);
        var folderIds = folders.Select(f => f.Id).ToList();

        var counts = folderIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await dbContext.Questions
                .AsNoTracking()
                .Where(q => q.FolderId != null && folderIds.Contains(q.FolderId.Value))
                .GroupBy(q => q.FolderId!.Value)
                .Select(g => new { FolderId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.FolderId, x => x.Count, cancellationToken);

        return folders.Select(f => new QuestionFolderDto(
            f.Id,
            f.Name,
            f.SubjectId,
            f.ParentFolderId,
            f.OwnerTeacherId,
            f.ShareScope,
            counts.GetValueOrDefault(f.Id, 0),
            f.CreatedAt)).ToList();
    }
}

public sealed record UpsertQuestionFolderCommand(
    Guid? FolderId,
    string Name,
    Guid? SubjectId,
    Guid? ParentFolderId,
    QuestionShareScope ShareScope) : IRequest<QuestionFolderDto>;

internal sealed class UpsertQuestionFolderCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UpsertQuestionFolderCommand, QuestionFolderDto>
{
    public async Task<QuestionFolderDto> Handle(UpsertQuestionFolderCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        QuestionFolder entity;

        if (request.FolderId.HasValue)
        {
            entity = await dbContext.QuestionFolders
                .SingleOrDefaultAsync(f => f.Id == request.FolderId.Value, cancellationToken)
                ?? throw NotFoundException.For<QuestionFolder>(request.FolderId.Value);

            if (currentUser.Role != UserRole.Admin && entity.OwnerTeacherId != userId)
            {
                throw new ForbiddenException("You can only edit folders that you created.");
            }

            entity.Update(request.Name, request.SubjectId, request.ShareScope);
        }
        else
        {
            entity = QuestionFolder.Create(request.Name, userId, request.SubjectId, request.ParentFolderId, request.ShareScope);
            dbContext.QuestionFolders.Add(entity);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new QuestionFolderDto(entity.Id, entity.Name, entity.SubjectId, entity.ParentFolderId, entity.OwnerTeacherId, entity.ShareScope, 0, entity.CreatedAt);
    }
}

public sealed record DeleteQuestionFolderCommand(Guid FolderId) : IRequest;

internal sealed class DeleteQuestionFolderCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<DeleteQuestionFolderCommand>
{
    public async Task Handle(DeleteQuestionFolderCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entity = await dbContext.QuestionFolders
            .SingleOrDefaultAsync(f => f.Id == request.FolderId, cancellationToken)
            ?? throw NotFoundException.For<QuestionFolder>(request.FolderId);

        if (currentUser.Role != UserRole.Admin && entity.OwnerTeacherId != userId)
        {
            throw new ForbiddenException("You can only delete folders that you created.");
        }

        // Detach questions from this folder before soft-deleting folder.
        var questions = await dbContext.Questions
            .Where(q => q.FolderId == request.FolderId)
            .ToListAsync(cancellationToken);
        foreach (var q in questions)
        {
            q.SetFolder(null);
        }

        dbContext.QuestionFolders.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 2. Duplicate Question, Duplicate Detection & Bulk Practice Toggle (Free) ---

public sealed record DuplicateQuestionCommand(Guid QuestionId) : IRequest<QuestionDto>;

internal sealed class DuplicateQuestionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<DuplicateQuestionCommand, QuestionDto>
{
    public async Task<QuestionDto> Handle(DuplicateQuestionCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var source = await dbContext.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .Include(q => q.Topic)
            .Include(q => q.Passage)
            .SingleOrDefaultAsync(q => q.Id == request.QuestionId, cancellationToken)
            ?? throw NotFoundException.For<Question>(request.QuestionId);

        if (currentUser.Role == UserRole.Teacher
            && source.CreatedByTeacherId != teacherId
            && source.ShareScope == QuestionShareScope.Private)
        {
            throw new ForbiddenException("You do not have permission to duplicate this private question.");
        }

        var options = source.Options
            .OrderBy(o => o.DisplayOrder)
            .Select(o => new QuestionOptionInput(o.Content, o.IsCorrect))
            .ToList();

        var clone = Question.Create(
            source.SubjectId,
            source.TopicId,
            source.Difficulty,
            source.Type,
            $"{source.Content} (Copy)",
            teacherId,
            options,
            source.ImageUrl,
            source.Explanation,
            source.GetTags(),
            source.MetadataJson,
            QuestionApprovalStatus.Draft,
            source.PassageId,
            isPracticeEligible: false,
            folderId: source.FolderId,
            shareScope: QuestionShareScope.Private,
            audioUrl: source.AudioUrl,
            maxAudioPlays: source.MaxAudioPlays);

        dbContext.Questions.Add(clone);
        await dbContext.SaveChangesAsync(cancellationToken);

        dbContext.QuestionVersions.Add(QuestionVersion.CreateFromQuestion(clone, 1, teacherId, timeProvider.GetUtcNow()));
        await dbContext.SaveChangesAsync(cancellationToken);

        return CreateQuestionCommandHandler.MapToDto(clone, source.Topic.Name, source.Passage?.Title);
    }
}

public sealed record DuplicateCandidateDto(Guid QuestionId, string Content, Difficulty Difficulty, QuestionApprovalStatus ApprovalStatus);

public sealed record CheckDuplicateQuestionsQuery(Guid SubjectId, string Content) : IRequest<IReadOnlyList<DuplicateCandidateDto>>;

internal sealed class CheckDuplicateQuestionsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<CheckDuplicateQuestionsQuery, IReadOnlyList<DuplicateCandidateDto>>
{
    public async Task<IReadOnlyList<DuplicateCandidateDto>> Handle(
        CheckDuplicateQuestionsQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Content) || request.Content.Trim().Length < 8)
        {
            return [];
        }

        var snippet = request.Content.Trim();
        var probe = (snippet.Length > 48 ? snippet[..48] : snippet).ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862
        return await dbContext.Questions
            .AsNoTracking()
            .Where(q => q.SubjectId == request.SubjectId && q.Content.ToLower().Contains(probe))
            .Take(5)
            .Select(q => new DuplicateCandidateDto(q.Id, q.Content, q.Difficulty, q.ApprovalStatus))
            .ToListAsync(cancellationToken);
#pragma warning restore CA1304, CA1311, CA1862
    }
}

public sealed record BulkPracticeToggleResultDto(int UpdatedCount, IReadOnlyList<Guid> OpenExamWarningQuestionIds);

public sealed record BulkSetPracticeEligibilityCommand(
    IReadOnlyList<Guid> QuestionIds,
    bool IsPracticeEligible) : IRequest<BulkPracticeToggleResultDto>;

internal sealed class BulkSetPracticeEligibilityCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<BulkSetPracticeEligibilityCommand, BulkPracticeToggleResultDto>
{
    public async Task<BulkPracticeToggleResultDto> Handle(
        BulkSetPracticeEligibilityCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (request.QuestionIds.Count == 0)
        {
            return new BulkPracticeToggleResultDto(0, []);
        }

        var questions = await dbContext.Questions
            .Where(q => request.QuestionIds.Contains(q.Id))
            .ToListAsync(cancellationToken);

        var warningIds = new List<Guid>();
        if (request.IsPracticeEligible)
        {
            var now = timeProvider.GetUtcNow();
            var openExamPools = await dbContext.Exams
                .AsNoTracking()
                .Where(e => e.IsPublished && !e.IsArchived && !e.IsTemplate && (e.EndsAt == null || e.EndsAt > now))
                .SelectMany(e => e.MatrixRules.Select(r => new { r.TopicId, r.Difficulty }))
                .Distinct()
                .ToListAsync(cancellationToken);

            var poolSet = openExamPools.Select(p => (p.TopicId, p.Difficulty)).ToHashSet();
            var picked = await dbContext.Exams.AsNoTracking()
                .Where(e => e.IsPublished && !e.IsArchived && !e.IsTemplate && (e.EndsAt == null || e.EndsAt > now))
                .SelectMany(e => e.FixedQuestions.Select(f => f.QuestionId))
                .Where(id => request.QuestionIds.Contains(id))
                .ToListAsync(cancellationToken);
            foreach (var q in questions)
            {
                if (poolSet.Contains((q.TopicId, q.Difficulty)) || picked.Contains(q.Id))
                {
                    warningIds.Add(q.Id);
                }
            }
        }

        var updated = 0;
        foreach (var q in questions)
        {
            if (currentUser.Role == UserRole.Teacher && q.CreatedByTeacherId != userId)
            {
                continue;
            }

            q.SetPracticeEligibility(request.IsPracticeEligible);
            updated++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new BulkPracticeToggleResultDto(updated, warningIds);
    }
}

// --- 3. Question Bank Export (Pro) & Review Candidates (Pro: analytics.item_analysis) ---

public sealed record ExportQuestionsCsvQuery(Guid? SubjectId = null) : IRequest<(string FileName, byte[] Content)>;

internal sealed class ExportQuestionsCsvQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<ExportQuestionsCsvQuery, (string FileName, byte[] Content)>
{
    public async Task<(string FileName, byte[] Content)> Handle(
        ExportQuestionsCsvQuery request,
        CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("analytics.item_analysis", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var query = dbContext.Questions
            .AsNoTracking()
            .Include(q => q.Topic)
            .Include(q => q.Options)
            .AsQueryable();

        if (currentUser.Role == UserRole.Teacher)
        {
            query = query.Where(q =>
                q.CreatedByTeacherId == userId
                || q.ShareScope != QuestionShareScope.Private);
        }

        if (request.SubjectId.HasValue)
        {
            query = query.Where(q => q.SubjectId == request.SubjectId.Value);
        }

        var items = await query.OrderBy(q => q.Topic.Name).ThenBy(q => q.CreatedAt).Take(2000).ToListAsync(cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("Topic,Difficulty,Type,Content,OptionA,OptionB,OptionC,OptionD,CorrectAnswers,Explanation,Tags,ShareScope,IsPracticeEligible,AudioUrl");
        foreach (var q in items)
        {
            var opts = q.Options.OrderBy(o => o.DisplayOrder).ToList();
            string OptAt(int idx) => idx < opts.Count ? CsvEsc(opts[idx].Content) : string.Empty;
            var letters = new[] { "A", "B", "C", "D", "E", "F" };
            var correct = string.Join(';', opts
                .Select((o, idx) => (o.IsCorrect, Letter: idx < letters.Length ? letters[idx] : (idx + 1).ToString(CultureInfo.InvariantCulture)))
                .Where(x => x.IsCorrect)
                .Select(x => x.Letter));

            sb.AppendLine(string.Join(',',
                CsvEsc(q.Topic.Name),
                q.Difficulty,
                q.Type,
                CsvEsc(q.Content),
                OptAt(0),
                OptAt(1),
                OptAt(2),
                OptAt(3),
                CsvEsc(correct),
                CsvEsc(q.Explanation ?? string.Empty),
                CsvEsc(q.TagsCsv ?? string.Empty),
                q.ShareScope,
                q.IsPracticeEligible,
                CsvEsc(q.AudioUrl ?? string.Empty)));
        }

        return ("question-bank-export.csv", Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray());
    }

    private static string CsvEsc(string value) =>
        $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal).Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal)}\"";
}

public sealed record QuestionReviewCandidateDto(
    Guid QuestionId,
    Guid SubjectId,
    string TopicName,
    Difficulty Difficulty,
    string ContentPreview,
    int UsageCount,
    int TotalAttempts,
    decimal? CorrectRatePercent,
    int OpenIssueCount,
    string FlagReason);

public sealed record GetQuestionReviewCandidatesQuery(Guid? SubjectId = null) : IRequest<IReadOnlyList<QuestionReviewCandidateDto>>;

internal sealed class GetQuestionReviewCandidatesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<GetQuestionReviewCandidatesQuery, IReadOnlyList<QuestionReviewCandidateDto>>
{
    public async Task<IReadOnlyList<QuestionReviewCandidateDto>> Handle(
        GetQuestionReviewCandidatesQuery request,
        CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("analytics.item_analysis", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var qQuery = dbContext.Questions.AsNoTracking();
        if (currentUser.Role == UserRole.Teacher)
        {
            qQuery = qQuery.Where(q => q.CreatedByTeacherId == userId || q.ShareScope != QuestionShareScope.Private);
        }

        if (request.SubjectId.HasValue)
        {
            qQuery = qQuery.Where(q => q.SubjectId == request.SubjectId.Value);
        }

        var questions = await qQuery
            .Select(q => new { q.Id, q.SubjectId, TopicName = q.Topic.Name, q.Difficulty, q.Content, q.UsageCount })
            .Take(500)
            .ToListAsync(cancellationToken);

        var qIds = questions.Select(q => q.Id).ToList();
        if (qIds.Count == 0)
        {
            return [];
        }

        var openIssues = await dbContext.QuestionIssueReports
            .AsNoTracking()
            .Where(r => r.Status == QuestionIssueStatus.Open && qIds.Contains(r.QuestionId))
            .GroupBy(r => r.QuestionId)
            .Select(g => new { QuestionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.QuestionId, x => x.Count, cancellationToken);

        var answerStats = await dbContext.AttemptAnswers
            .AsNoTracking()
            .Where(a => qIds.Contains(a.QuestionId) && a.IsCorrect != null)
            .GroupBy(a => a.QuestionId)
            .Select(g => new
            {
                QuestionId = g.Key,
                Total = g.Count(),
                Correct = g.Count(x => x.IsCorrect == true),
            })
            .ToDictionaryAsync(x => x.QuestionId, cancellationToken);

        var candidates = new List<QuestionReviewCandidateDto>();
        foreach (var q in questions)
        {
            var issues = openIssues.GetValueOrDefault(q.Id, 0);
            answerStats.TryGetValue(q.Id, out var st);
            var total = st?.Total ?? 0;
            decimal? rate = total >= 5 ? Math.Round(st!.Correct / (decimal)total * 100m, 1, MidpointRounding.AwayFromZero) : null;

            string? reason = null;
            if (issues > 0)
            {
                reason = $"OpenIssueReports ({issues})";
            }
            else if (rate.HasValue && rate.Value < 25m)
            {
                reason = "TooHard (<25% correct)";
            }
            else if (rate.HasValue && rate.Value > 90m)
            {
                reason = "TooEasy (>90% correct)";
            }

            if (reason is not null)
            {
                var preview = q.Content.Length > 140 ? q.Content[..140] + "…" : q.Content;
                candidates.Add(new QuestionReviewCandidateDto(
                    q.Id,
                    q.SubjectId,
                    q.TopicName,
                    q.Difficulty,
                    preview,
                    q.UsageCount,
                    total,
                    rate,
                    issues,
                    reason));
            }
        }

        return candidates
            .OrderByDescending(c => c.OpenIssueCount)
            .ThenBy(c => c.CorrectRatePercent ?? 50m)
            .Take(100)
            .ToList();
    }
}

// --- 4. Exam Pre-Publish Checklist, Create From Template (Free) & Class Comparison (Pro) ---

public sealed record ExamChecklistItemDto(string Key, string Severity, bool Passed, string Detail);

public sealed record ExamPrePublishChecklistDto(
    Guid ExamId,
    string ExamTitle,
    bool ReadyToPublish,
    int TotalQuestions,
    decimal TotalPoints,
    decimal PassScore,
    int AssignedClassCount,
    int ConflictingExamsCount,
    IReadOnlyList<ExamChecklistItemDto> Checks);

public sealed record GetExamPrePublishChecklistQuery(Guid ExamId) : IRequest<ExamPrePublishChecklistDto>;

internal sealed class GetExamPrePublishChecklistQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetExamPrePublishChecklistQuery, ExamPrePublishChecklistDto>
{
    public async Task<ExamPrePublishChecklistDto> Handle(
        GetExamPrePublishChecklistQuery request,
        CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams
            .AsNoTracking()
            .Include(e => e.MatrixRules)
            .Include(e => e.Sections)
            .Include(e => e.FixedQuestions)
            .AsSplitQuery()
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            var classIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
            var examIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, teacherId, classIds, cancellationToken);
            if (!examIds.Contains(exam.Id))
            {
                throw new ForbiddenException("You can only inspect exams within your scope.");
            }
        }

        var checks = new List<ExamChecklistItemDto>();
        var totalQ = exam.TotalQuestions;
        var totalPts = exam.TotalPoints;

        checks.Add(new ExamChecklistItemDto(
            "matrix_questions",
            "error",
            totalQ > 0 && totalPts > 0m,
            totalQ > 0 ? $"{totalQ} questions / {totalPts} pts" : "No matrix rules configured."));

        checks.Add(new ExamChecklistItemDto(
            "pass_score",
            "error",
            exam.PassScore >= 0m && exam.PassScore <= totalPts,
            $"Pass score {exam.PassScore} / {totalPts}"));

        // Verify approved question supply per matrix rule
        var (unusable, shortRules) = await ExamPool.CheckSupplyAsync(dbContext, exam, cancellationToken);
        var unapprovedPoolIssues = shortRules.Count + unusable;

        checks.Add(new ExamChecklistItemDto(
            "approved_pool",
            "error",
            unapprovedPoolIssues == 0,
            unapprovedPoolIssues == 0
                ? "All matrix rules and picked questions have approved questions."
                : $"{shortRules.Count} matrix rule(s) lack enough approved questions, {unusable} picked question(s) cannot be used."));

        var assignedClassIds = await dbContext.ExamAssignments
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id && a.ClassGroupId != null)
            .Select(a => a.ClassGroupId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (exam.AssignedClassGroupId.HasValue && !assignedClassIds.Contains(exam.AssignedClassGroupId.Value))
        {
            assignedClassIds.Add(exam.AssignedClassGroupId.Value);
        }

        checks.Add(new ExamChecklistItemDto(
            "class_assignment",
            "warning",
            assignedClassIds.Count > 0,
            assignedClassIds.Count > 0
                ? $"Assigned to {assignedClassIds.Count} class(es)."
                : "No specific class assigned (open to all students in tenant)."));

        var scheduleOk = !exam.StartsAt.HasValue || !exam.EndsAt.HasValue || exam.EndsAt.Value > exam.StartsAt.Value;
        checks.Add(new ExamChecklistItemDto(
            "schedule_window",
            "error",
            scheduleOk,
            exam.StartsAt.HasValue && exam.EndsAt.HasValue
                ? $"{exam.StartsAt:u} -> {exam.EndsAt:u}"
                : "Flexible / no fixed window."));

        // Conflict detection with other published exams on overlapping window & same class
        var conflictCount = 0;
        if (assignedClassIds.Count > 0 && exam.StartsAt.HasValue && exam.EndsAt.HasValue)
        {
            conflictCount = await dbContext.Exams
                .AsNoTracking()
                .Where(other =>
                    other.Id != exam.Id
                    && other.IsPublished
                    && !other.IsArchived
                    && !other.IsTemplate
                    && other.StartsAt != null
                    && other.EndsAt != null
                    && other.StartsAt < exam.EndsAt
                    && other.EndsAt > exam.StartsAt
                    && ((other.AssignedClassGroupId != null && assignedClassIds.Contains(other.AssignedClassGroupId.Value))
                        || dbContext.ExamAssignments.Any(a =>
                            a.ExamId == other.Id
                            && a.ClassGroupId != null
                            && assignedClassIds.Contains(a.ClassGroupId.Value))))
                .CountAsync(cancellationToken);
        }

        checks.Add(new ExamChecklistItemDto(
            "schedule_conflicts",
            "warning",
            conflictCount == 0,
            conflictCount == 0
                ? "No overlapping exams detected for assigned classes."
                : $"{conflictCount} overlapping published exam(s) detected on assigned classes."));

        var ready = checks.Where(c => c.Severity == "error").All(c => c.Passed);
        return new ExamPrePublishChecklistDto(
            exam.Id,
            exam.Title,
            ready,
            totalQ,
            totalPts,
            exam.PassScore,
            assignedClassIds.Count,
            conflictCount,
            checks);
    }
}

public sealed record CreateExamFromTemplateCommand(
    Guid TemplateExamId,
    string Title,
    DateTimeOffset? StartsAt = null,
    DateTimeOffset? EndsAt = null,
    Guid? AssignedClassGroupId = null) : IRequest<Guid>;

internal sealed class CreateExamFromTemplateCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<CreateExamFromTemplateCommand, Guid>
{
    public async Task<Guid> Handle(CreateExamFromTemplateCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var template = await dbContext.Exams
            .AsNoTracking()
            .Include(e => e.MatrixRules)
            .Include(e => e.Sections)
            .Include(e => e.FixedQuestions)
            .AsSplitQuery()
            .SingleOrDefaultAsync(e => e.Id == request.TemplateExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.TemplateExamId);

        var created = Exam.Create(
            template.SubjectId,
            request.Title,
            template.DurationMinutes,
            0m,
            teacherId,
            [],
            template.Description,
            request.StartsAt,
            request.EndsAt,
            template.ShuffleQuestions,
            template.ShuffleOptions,
            template.MaxAttempts,
            template.WrongAnswerPenaltyRatio,
            template.ResultPolicy,
            template.ShowCorrectAnswers,
            accessCode: null,
            assignedClassGroupId: request.AssignedClassGroupId,
            isTemplate: false,
            lateEntryMinutes: template.LateEntryMinutes,
            cooldownMinutes: template.CooldownMinutes,
            scoringMethod: template.ScoringMethod,
            allowEmptyMatrix: true);
        created.CopyStructure(template, template.PassScore);

        dbContext.Exams.Add(created);
        await dbContext.SaveChangesAsync(cancellationToken);
        return created.Id;
    }
}

public sealed record ExamClassComparisonRowDto(
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    int EnrolledStudents,
    int SubmittedStudents,
    decimal? AverageScore,
    decimal? HighestScore,
    decimal? LowestScore,
    decimal PassRatePercent);

public sealed record GetExamClassComparisonQuery(Guid ExamId) : IRequest<IReadOnlyList<ExamClassComparisonRowDto>>;

internal sealed class GetExamClassComparisonQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<GetExamClassComparisonQuery, IReadOnlyList<ExamClassComparisonRowDto>>
{
    public async Task<IReadOnlyList<ExamClassComparisonRowDto>> Handle(
        GetExamClassComparisonQuery request,
        CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("analytics.item_analysis", cancellationToken);
        var exam = await dbContext.Exams
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        var classIds = await dbContext.ExamAssignments
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id && a.ClassGroupId != null)
            .Select(a => a.ClassGroupId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (exam.AssignedClassGroupId.HasValue && !classIds.Contains(exam.AssignedClassGroupId.Value))
        {
            classIds.Add(exam.AssignedClassGroupId.Value);
        }

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            var accessible = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
            classIds = classIds.Count == 0 ? accessible : classIds.Where(id => accessible.Contains(id)).ToList();
        }
        else if (classIds.Count == 0)
        {
            classIds = await dbContext.ClassGroups.AsNoTracking().Where(c => c.IsActive).Select(c => c.Id).ToListAsync(cancellationToken);
        }

        if (classIds.Count == 0)
        {
            return [];
        }

        var classes = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => classIds.Contains(c.Id))
            .Select(c => new { c.Id, c.Code, c.Name })
            .ToListAsync(cancellationToken);

        var enrollments = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => classIds.Contains(e.ClassGroupId) && e.Status == EnrollmentStatus.Active)
            .Select(e => new { e.ClassGroupId, e.StudentId })
            .ToListAsync(cancellationToken);

        var attempts = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id && a.Status != AttemptStatus.InProgress && a.Score != null)
            .Select(a => new { a.StudentId, Score = a.Score!.Value, IsPassed = a.IsPassed ?? false })
            .ToListAsync(cancellationToken);

        var bestByStudent = attempts
            .GroupBy(a => a.StudentId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Score).First());

        var rows = new List<ExamClassComparisonRowDto>(classes.Count);
        foreach (var cls in classes)
        {
            var students = enrollments.Where(e => e.ClassGroupId == cls.Id).Select(e => e.StudentId).Distinct().ToList();
            var submitted = students.Where(s => bestByStudent.ContainsKey(s)).Select(s => bestByStudent[s]).ToList();
            decimal? avg = submitted.Count > 0 ? Math.Round(submitted.Average(x => x.Score), 2, MidpointRounding.AwayFromZero) : null;
            decimal? high = submitted.Count > 0 ? submitted.Max(x => x.Score) : null;
            decimal? low = submitted.Count > 0 ? submitted.Min(x => x.Score) : null;
            var passRate = submitted.Count > 0
                ? Math.Round(submitted.Count(x => x.IsPassed) / (decimal)submitted.Count * 100m, 1, MidpointRounding.AwayFromZero)
                : 0m;

            rows.Add(new ExamClassComparisonRowDto(cls.Id, cls.Code, cls.Name, students.Count, submitted.Count, avg, high, low, passRate));
        }

        return rows.OrderByDescending(r => r.AverageScore ?? -1m).ToList();
    }
}
