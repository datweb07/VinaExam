using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Exams;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CenterCare;

// --- Stored with each test: what the lead saw, including the right answers. Never sent to the public page as is. ---

internal sealed record PlacementOption(Guid Id, string Content, bool IsCorrect, int StoredOrder);

internal sealed record PlacementQuestion(
    Guid Id, int Order, decimal Points, QuestionType Type, string Content, string? ImageUrl,
    IReadOnlyList<PlacementOption> Options, AttemptPassageViewDto? Passage, int? SectionOrder)
{
    public GradableQuestion ToGradable()
    {
        var stored = Options.OrderBy(o => o.StoredOrder).Select(o => o.Content).ToList();
        return new GradableQuestion(
            Id, Type, Points, Options.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet(),
            AcceptedAnswers: Type == QuestionType.FillInTheBlank ? stored : null,
            ExpectedSequence: Type is QuestionType.Matching or QuestionType.Ordering ? stored : null);
    }
}

internal sealed record PlacementPaper(IReadOnlyList<ExamSectionDto> Sections, IReadOnlyList<PlacementQuestion> Questions);

public sealed record PlacementAnswerInput(Guid QuestionId, IReadOnlyList<Guid>? SelectedOptionIds, string? TextAnswer);

internal static class PlacementTests
{
    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static PlacementPaper Paper(PlacementTest test) => JsonSerializer.Deserialize<PlacementPaper>(test.PaperJson!)!;

    public static IReadOnlyList<PlacementAnswerInput> Answers(PlacementTest test) =>
        test.AnswersJson is null ? [] : JsonSerializer.Deserialize<List<PlacementAnswerInput>>(test.AnswersJson)!;

    /// <summary>Keeps only answers to questions and options that are really in this paper.</summary>
    public static string Clean(PlacementPaper paper, IReadOnlyList<PlacementAnswerInput> answers)
    {
        var questions = paper.Questions.ToDictionary(q => q.Id);
        return JsonSerializer.Serialize(answers
            .Where(a => questions.ContainsKey(a.QuestionId))
            .GroupBy(a => a.QuestionId)
            .Select(g => g.Last())
            .Select(a => a with
            {
                SelectedOptionIds = (a.SelectedOptionIds ?? []).Distinct().Where(id => questions[a.QuestionId].Options.Any(o => o.Id == id)).ToList(),
            }));
    }

    /// <summary>Essays are left out of the score, because nobody grades them here. Staff read them in the answer sheet.</summary>
    public static GradingResult Grade(PlacementPaper paper, IReadOnlyList<PlacementAnswerInput> answers) =>
        ExamGrader.Grade(
            paper.Questions.Where(q => q.Type != QuestionType.Essay).Select(q => q.ToGradable()).ToList(),
            answers.ToDictionary(a => a.QuestionId, a => new SubmittedAnswerPayload((a.SelectedOptionIds ?? []).ToHashSet(), a.TextAnswer)));

    public static void Finish(PlacementTest test, DateTimeOffset now)
    {
        var paper = Paper(test);
        var result = Grade(paper, Answers(test));
        test.Finish(result.TotalScore, result.MaxScore, paper.Questions.Any(q => q.Type == QuestionType.Essay), now);
    }

    public static async Task<AdmissionLead> GetLeadAsync(IAppDbContext dbContext, ICurrentUser currentUser, Guid leadId, CancellationToken cancellationToken)
    {
        var lead = await dbContext.AdmissionLeads.AsNoTracking().SingleOrDefaultAsync(l => l.Id == leadId, cancellationToken)
            ?? throw NotFoundException.For<AdmissionLead>(leadId);
        currentUser.EnsureBranch(lead.BranchId);
        return lead;
    }
}

// --- For staff ---

public sealed record PlacementExamDto(Guid Id, string Title, string SubjectName, int DurationMinutes, int TotalQuestions, int BandCount);

public sealed record GetPlacementExamsQuery : IRequest<IReadOnlyList<PlacementExamDto>>;

internal sealed class GetPlacementExamsQueryHandler(IAppDbContext dbContext) : IRequestHandler<GetPlacementExamsQuery, IReadOnlyList<PlacementExamDto>>
{
    public async Task<IReadOnlyList<PlacementExamDto>> Handle(GetPlacementExamsQuery request, CancellationToken cancellationToken) =>
        await dbContext.Exams.AsNoTracking()
            .Where(e => !e.IsArchived)
            .OrderBy(e => e.Title)
            .Select(e => new PlacementExamDto(
                e.Id, e.Title, e.Subject.Name, e.DurationMinutes,
                e.MatrixRules.Sum(r => r.QuestionCount) + e.FixedQuestions.Count,
                dbContext.PlacementBands.Count(b => b.ExamId == e.Id)))
            .Take(500)
            .ToListAsync(cancellationToken);
}

public sealed record PlacementBandInput(int MinPercent, Guid CourseId);

public sealed record GetPlacementBandsQuery(Guid ExamId) : IRequest<IReadOnlyList<PlacementBandInput>>;

internal sealed class GetPlacementBandsQueryHandler(IAppDbContext dbContext) : IRequestHandler<GetPlacementBandsQuery, IReadOnlyList<PlacementBandInput>>
{
    public async Task<IReadOnlyList<PlacementBandInput>> Handle(GetPlacementBandsQuery request, CancellationToken cancellationToken) =>
        await dbContext.PlacementBands.AsNoTracking()
            .Where(b => b.ExamId == request.ExamId).OrderBy(b => b.MinPercent)
            .Select(b => new PlacementBandInput(b.MinPercent, b.CourseId)).ToListAsync(cancellationToken);
}

public sealed record SavePlacementBandsCommand(Guid ExamId, IReadOnlyList<PlacementBandInput> Bands) : IRequest;

internal sealed class SavePlacementBandsCommandValidator : AbstractValidator<SavePlacementBandsCommand>
{
    public SavePlacementBandsCommandValidator()
    {
        RuleFor(x => x.Bands).NotNull()
            .Must(b => b is null || b.Count <= 20).WithMessage("At most 20 score ranges are allowed.")
            .Must(b => b is null || b.Select(x => x.MinPercent).Distinct().Count() == b.Count).WithMessage("Two score ranges start at the same percentage.");
        RuleForEach(x => x.Bands).ChildRules(b =>
        {
            b.RuleFor(x => x.MinPercent).InclusiveBetween(0, 100);
            b.RuleFor(x => x.CourseId).NotEmpty();
        });
    }
}

internal sealed class SavePlacementBandsCommandHandler(IAppDbContext dbContext) : IRequestHandler<SavePlacementBandsCommand>
{
    public async Task Handle(SavePlacementBandsCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Exams.AnyAsync(e => e.Id == request.ExamId, cancellationToken))
        {
            throw NotFoundException.For<Exam>(request.ExamId);
        }

        var courseIds = request.Bands.Select(b => b.CourseId).Distinct().ToList();
        if (await dbContext.Courses.CountAsync(c => courseIds.Contains(c.Id), cancellationToken) != courseIds.Count)
        {
            throw new NotFoundException("A course in the score ranges does not exist.");
        }

        var existing = await dbContext.PlacementBands.Where(b => b.ExamId == request.ExamId).ToListAsync(cancellationToken);
        var wanted = request.Bands.Select(b => (b.MinPercent, b.CourseId)).ToHashSet();
        dbContext.PlacementBands.RemoveRange(existing.Where(b => !wanted.Contains((b.MinPercent, b.CourseId))));
        dbContext.PlacementBands.AddRange(request.Bands
            .Where(b => !existing.Any(e => e.MinPercent == b.MinPercent && e.CourseId == b.CourseId))
            .Select(b => PlacementBand.Create(request.ExamId, b.MinPercent, b.CourseId)));
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record PlacementLinkDto(Guid Id, string Token, DateTimeOffset ExpiresAt);

/// <summary>Makes a one-time link. The token is shown now and never again: only its hash is stored.</summary>
public sealed record CreatePlacementTestCommand(Guid LeadId, Guid ExamId, int ValidDays) : IRequest<PlacementLinkDto>;

internal sealed class CreatePlacementTestCommandValidator : AbstractValidator<CreatePlacementTestCommand>
{
    public CreatePlacementTestCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.ValidDays).InclusiveBetween(1, 30);
    }
}

internal sealed class CreatePlacementTestCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CreatePlacementTestCommand, PlacementLinkDto>
{
    public async Task<PlacementLinkDto> Handle(CreatePlacementTestCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var lead = await PlacementTests.GetLeadAsync(dbContext, currentUser, request.LeadId, cancellationToken);
        var exam = await dbContext.Exams.AsNoTracking()
            .Include(e => e.MatrixRules).Include(e => e.FixedQuestions).AsSplitQuery()
            .SingleOrDefaultAsync(e => e.Id == request.ExamId && !e.IsArchived, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);
        var (unusable, shortRules) = await ExamPool.CheckSupplyAsync(dbContext, exam, cancellationToken);
        if (unusable > 0 || shortRules.Count > 0)
        {
            throw new DomainException("This exam does not have enough approved questions yet.");
        }

        var now = timeProvider.GetUtcNow();
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var test = PlacementTest.Create(lead.Id, exam.Id, PlacementTests.Hash(token), now.AddDays(request.ValidDays));
        dbContext.PlacementTests.Add(test);
        dbContext.LeadActivities.Add(LeadActivity.Create(lead.Id, userId, LeadActivityKind.Note, $"Đã tạo link bài kiểm tra đầu vào: {exam.Title}", now));
        await dbContext.SaveChangesAsync(cancellationToken);
        return new PlacementLinkDto(test.Id, token, test.ExpiresAt);
    }
}

public enum PlacementTestStatus
{
    Waiting = 1,
    Running = 2,
    Finished = 3,
    Expired = 4,
    Revoked = 5,
}

public sealed record PlacementClassDto(Guid Id, string Name, DateOnly StartDate, int SeatsLeft);

public sealed record PlacementTestDto(
    Guid Id,
    string ExamTitle,
    PlacementTestStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? SubmittedAt,
    decimal? Score,
    decimal? MaxScore,
    decimal? Percent,
    bool HasUngradedAnswers,
    string? SuggestedCourse,
    IReadOnlyList<PlacementClassDto> SuggestedClasses);

public sealed record GetPlacementTestsQuery(Guid LeadId) : IRequest<IReadOnlyList<PlacementTestDto>>;

internal sealed class GetPlacementTestsQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetPlacementTestsQuery, IReadOnlyList<PlacementTestDto>>
{
    public async Task<IReadOnlyList<PlacementTestDto>> Handle(GetPlacementTestsQuery request, CancellationToken cancellationToken)
    {
        await PlacementTests.GetLeadAsync(dbContext, currentUser, request.LeadId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var tests = await dbContext.PlacementTests.Where(t => t.LeadId == request.LeadId).OrderByDescending(t => t.CreatedAt).ToListAsync(cancellationToken);
        if (tests.Exists(t => t.NeedsClosing(now)))
        {
            // The lead closed the page before handing in: grade what was saved.
            tests.Where(t => t.NeedsClosing(now)).ToList().ForEach(t => PlacementTests.Finish(t, t.DeadlineAt!.Value));
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var examIds = tests.Select(t => t.ExamId).Distinct().ToList();
        var titles = await dbContext.Exams.AsNoTracking().Where(e => examIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.Title, cancellationToken);
        var bands = (await dbContext.PlacementBands.AsNoTracking().Where(b => examIds.Contains(b.ExamId)).ToListAsync(cancellationToken)).ToLookup(b => b.ExamId);
        var suggested = tests.ToDictionary(t => t.Id, t => t.Percent is { } percent ? PlacementBand.Match(bands[t.ExamId], percent)?.CourseId : null);
        var courseIds = suggested.Values.OfType<Guid>().Distinct().ToList();
        var courses = await dbContext.Courses.AsNoTracking().Where(c => courseIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        var open = dbContext.ClassGroups.AsNoTracking()
            .Where(c => courseIds.Contains(c.CourseId) && c.IsActive && (c.Status == ClassGroupStatus.Planned || c.Status == ClassGroupStatus.Active));
        if (currentUser.BranchScope is { } scope)
        {
            open = open.Where(c => c.BranchId != null && scope.Contains(c.BranchId.Value));
        }

        var classes = (await open
                .Select(c => new { c.Id, c.CourseId, c.Name, c.StartDate, Seats = c.MaxStudents - c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active) })
                .Where(c => c.Seats > 0)
                .OrderBy(c => c.StartDate)
                .ToListAsync(cancellationToken))
            .ToLookup(c => c.CourseId);

        return tests.Select(t => new PlacementTestDto(
            t.Id,
            titles.GetValueOrDefault(t.ExamId, string.Empty),
            t.SubmittedAt.HasValue ? PlacementTestStatus.Finished
                : t.RevokedAt.HasValue ? PlacementTestStatus.Revoked
                : t.StartedAt.HasValue ? PlacementTestStatus.Running
                : now > t.ExpiresAt ? PlacementTestStatus.Expired : PlacementTestStatus.Waiting,
            t.CreatedAt, t.ExpiresAt, t.SubmittedAt, t.Score, t.MaxScore, t.Percent, t.HasUngradedAnswers,
            suggested[t.Id] is { } courseId ? courses.GetValueOrDefault(courseId) : null,
            suggested[t.Id] is { } id ? classes[id].Select(c => new PlacementClassDto(c.Id, c.Name, c.StartDate, c.Seats)).ToList() : [])).ToList();
    }
}

public sealed record PlacementAnswerDto(
    int Order, string Content, QuestionType Type, string Answer, string CorrectAnswer, decimal? EarnedPoints, decimal Points);

public sealed record GetPlacementAnswersQuery(Guid TestId) : IRequest<IReadOnlyList<PlacementAnswerDto>>;

internal sealed class GetPlacementAnswersQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetPlacementAnswersQuery, IReadOnlyList<PlacementAnswerDto>>
{
    public async Task<IReadOnlyList<PlacementAnswerDto>> Handle(GetPlacementAnswersQuery request, CancellationToken cancellationToken)
    {
        var test = await dbContext.PlacementTests.AsNoTracking().SingleOrDefaultAsync(t => t.Id == request.TestId, cancellationToken)
            ?? throw NotFoundException.For<PlacementTest>(request.TestId);
        await PlacementTests.GetLeadAsync(dbContext, currentUser, test.LeadId, cancellationToken);
        if (test.SubmittedAt is null)
        {
            throw new DomainException("This test has not been handed in yet.");
        }

        var paper = PlacementTests.Paper(test);
        var answers = PlacementTests.Answers(test);
        var grades = PlacementTests.Grade(paper, answers).PerQuestion;
        return paper.Questions.OrderBy(q => q.Order).Select(q =>
        {
            var answer = answers.FirstOrDefault(a => a.QuestionId == q.Id);
            var chosen = q.Options.Where(o => (answer?.SelectedOptionIds ?? []).Contains(o.Id)).Select(o => o.Content).ToList();
            var correct = q.Type is QuestionType.FillInTheBlank or QuestionType.Matching or QuestionType.Ordering
                ? q.Options.OrderBy(o => o.StoredOrder).Select(o => o.Content)
                : q.Options.Where(o => o.IsCorrect).Select(o => o.Content);
            return new PlacementAnswerDto(
                q.Order, q.Content, q.Type, chosen.Count > 0 ? string.Join("; ", chosen) : answer?.TextAnswer ?? string.Empty,
                string.Join("; ", correct), grades.GetValueOrDefault(q.Id)?.EarnedPoints, q.Points);
        }).ToList();
    }
}

public sealed record RevokePlacementTestCommand(Guid TestId) : IRequest;

internal sealed class RevokePlacementTestCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RevokePlacementTestCommand>
{
    public async Task Handle(RevokePlacementTestCommand request, CancellationToken cancellationToken)
    {
        var test = await dbContext.PlacementTests.SingleOrDefaultAsync(t => t.Id == request.TestId, cancellationToken)
            ?? throw NotFoundException.For<PlacementTest>(request.TestId);
        await PlacementTests.GetLeadAsync(dbContext, currentUser, test.LeadId, cancellationToken);
        test.Revoke(timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- For the lead, without an account ---

public sealed record PublicPlacementDto(
    string CenterName,
    string? LogoUrl,
    string ExamTitle,
    int DurationMinutes,
    int TotalQuestions,
    PlacementTestStatus Status,
    DateTimeOffset ExpiresAt,
    int RemainingSeconds,
    IReadOnlyList<ExamSectionDto> Sections,
    IReadOnlyList<AttemptQuestionViewDto> Questions);

public enum PlacementStep
{
    Open = 1,
    Start = 2,
    Save = 3,
    Submit = 4,
}

/// <summary>
/// Everything the public page does with a link. The token travels in the request body, so it never ends up in address logs.
/// A wrong, cancelled or expired link always gives the same answer.
/// </summary>
public sealed record PublicPlacementCommand(string Slug, string Token, PlacementStep Step, IReadOnlyList<PlacementAnswerInput>? Answers = null)
    : IRequest<PublicPlacementDto>;

internal sealed class PublicPlacementCommandValidator : AbstractValidator<PublicPlacementCommand>
{
    public PublicPlacementCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Answers).Must(a => a is null || a.Count <= 400).WithMessage("Too many answers.");
        RuleForEach(x => x.Answers).ChildRules(a =>
        {
            a.RuleFor(x => x.TextAnswer).MaximumLength(10_000);
            a.RuleFor(x => x.SelectedOptionIds).Must(o => o is null || o.Count <= 50).WithMessage("Too many options.");
        });
    }
}

internal sealed class PublicPlacementCommandHandler(IAppDbContext dbContext, ITenantContext tenantContext, TimeProvider timeProvider)
    : IRequestHandler<PublicPlacementCommand, PublicPlacementDto>
{
    private const int MaxTries = 3;

    public async Task<PublicPlacementDto> Handle(PublicPlacementCommand request, CancellationToken cancellationToken)
    {
        var slug = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();
        var tenant = await dbContext.Tenants.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Slug == slug && t.Status == TenantStatus.Active, cancellationToken)
            ?? throw Unavailable();
        tenantContext.SetTenant(tenant.Id, tenant.Slug);
        for (var tries = 1; ; tries++)
        {
            try
            {
                return await RunAsync(request, tenant, cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (tries < MaxTries)
            {
                // Two tabs, or an autosave that met the final hand-in: read the winner's state and go on from there.
                dbContext.ClearChangeTracker();
            }
        }
    }

    private async Task<PublicPlacementDto> RunAsync(PublicPlacementCommand request, Tenant tenant, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var hash = PlacementTests.Hash(request.Token);
        var test = await dbContext.PlacementTests.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (test is null || test.RevokedAt.HasValue || (test.StartedAt is null && now > test.ExpiresAt))
        {
            throw Unavailable();
        }

        var exam = await dbContext.Exams.AsNoTracking()
            .Include(e => e.MatrixRules).Include(e => e.FixedQuestions).Include(e => e.Sections).AsSplitQuery()
            .SingleOrDefaultAsync(e => e.Id == test.ExamId, cancellationToken) ?? throw Unavailable();

        if (request.Step == PlacementStep.Start && test.CanStart(now))
        {
            test.Start(JsonSerializer.Serialize(await BuildPaperAsync(exam, cancellationToken)), exam.DurationMinutes, now);
        }
        else if (request.Step is PlacementStep.Save or PlacementStep.Submit && test.IsRunning(now) && request.Answers is not null)
        {
            test.SaveAnswers(PlacementTests.Clean(PlacementTests.Paper(test), request.Answers), now);
        }

        if (test.NeedsClosing(now) || (request.Step == PlacementStep.Submit && test.IsRunning(now)))
        {
            PlacementTests.Finish(test, now);
            await NotifyAsync(test, exam.Title, now, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        var isRunning = test.IsRunning(now);
        var paper = isRunning ? PlacementTests.Paper(test) : null;
        var answers = isRunning ? PlacementTests.Answers(test).ToDictionary(a => a.QuestionId) : [];
        return new PublicPlacementDto(
            tenant.Name, tenant.LogoUrl, exam.Title, exam.DurationMinutes, exam.TotalQuestions,
            test.SubmittedAt.HasValue ? PlacementTestStatus.Finished : isRunning ? PlacementTestStatus.Running : PlacementTestStatus.Waiting,
            test.ExpiresAt,
            isRunning ? Math.Max(0, (int)(test.DeadlineAt!.Value - now).TotalSeconds) : 0,
            paper?.Sections ?? [],
            // The same view students get: it never carries right answers or the order of matching items.
            paper?.Questions.Select(q => AttemptPaperLoader.BuildSafeQuestionView(
                test.Id, q.Id, q.Order, q.Points, q.Type, q.Content, q.ImageUrl,
                q.Options.Select((o, i) => new AttemptOptionViewDto(o.Id, o.Content, i + 1)).ToList(),
                answers.GetValueOrDefault(q.Id)?.SelectedOptionIds ?? [],
                answers.GetValueOrDefault(q.Id)?.TextAnswer,
                q.Passage) with { SectionOrder = q.SectionOrder }).ToList() ?? []);
    }

    private async Task<PlacementPaper> BuildPaperAsync(Exam exam, CancellationToken cancellationToken)
    {
        var pool = await ExamPool.LoadAsync(dbContext, exam, cancellationToken);
        var paper = ExamPool.Generate(exam, pool, RandomNumberGenerator.GetInt32(1, int.MaxValue));
        var stored = pool.ToDictionary(q => q.Id);
        var passageIds = paper.Questions.Where(q => q.PassageId.HasValue).Select(q => q.PassageId!.Value).Distinct().ToList();
        var passages = await dbContext.QuestionPassages.AsNoTracking()
            .Where(p => passageIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => new AttemptPassageViewDto(p.Id, p.Title, p.Content, p.AudioUrl, p.ImageUrl), cancellationToken);
        return new PlacementPaper(
            exam.Sections.OrderBy(s => s.DisplayOrder).Select(s => new ExamSectionDto(s.DisplayOrder, s.Title, s.Instructions)).ToList(),
            paper.Questions.Select(q =>
            {
                var order = stored[q.QuestionId].Options.ToDictionary(o => o.Id, o => o.DisplayOrder);
                return new PlacementQuestion(
                    q.QuestionId, q.Order, q.Points, q.Type, q.Content, q.ImageUrl,
                    q.Options.OrderBy(o => o.Order).Select(o => new PlacementOption(o.OptionId, o.Content, o.IsCorrect, order[o.OptionId])).ToList(),
                    q.PassageId is { } id ? passages.GetValueOrDefault(id) : null, q.SectionOrder);
            }).ToList());
    }

    private async Task NotifyAsync(PlacementTest test, string examTitle, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var lead = await dbContext.AdmissionLeads.AsNoTracking().SingleOrDefaultAsync(l => l.Id == test.LeadId, cancellationToken);
        if (lead is null)
        {
            return;
        }

        var receivers = lead.AssignedStaffUserId is { } staff
            ? [staff]
            : await dbContext.Users.AsNoTracking().Where(u => u.Role == UserRole.Admin && u.IsActive).Select(u => u.Id).ToListAsync(cancellationToken);
        dbContext.Notifications.AddRange(receivers.Select(userId => Notification.Create(
            userId, NotificationType.PendingApprovalAlert, "Bài kiểm tra đầu vào đã nộp", $"{lead.FullName} đã làm xong: {examTitle}.", now, "/admin/leads")));
    }

    private static NotFoundException Unavailable() => new("This test link is not valid or has expired.");
}
