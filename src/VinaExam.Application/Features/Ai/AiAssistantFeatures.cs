using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Ai;

public static class AiFeatureKeys
{
    public const string QuestionGeneration = "ai.question_gen";
    public const string EssayGradingAssist = "ai.essay_assist";
    public const string StudyPlan = "ai.study_plan";
}

public sealed record AiQuotaStatusDto(
    bool IsConfigured,
    string Provider,
    string Model,
    string PlanCode,
    string PlanName,
    bool HasAiAccess,
    int MonthlyLimit,
    int UsedThisMonth,
    int RemainingThisMonth,
    string YearMonth);

public sealed record GeneratedQuestionOptionDto(string Text, bool IsCorrect);

public sealed record GeneratedQuestionDto(
    string Stem,
    string Difficulty,
    IReadOnlyList<GeneratedQuestionOptionDto> Options,
    string? Explanation);

public sealed record GenerateQuestionsResultDto(
    IReadOnlyList<GeneratedQuestionDto> Questions,
    string Provider,
    string Model,
    int PromptTokens,
    int CompletionTokens,
    int RemainingQuota);

public sealed record EssayGradingAssistResultDto(
    decimal SuggestedScore,
    decimal MaxScore,
    string Feedback,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Improvements,
    string Provider,
    string Model,
    int RemainingQuota);

public sealed record StudyPlanResultDto(
    string Summary,
    string MarkdownPlan,
    string Provider,
    string Model,
    int RemainingQuota);

public sealed record GetAiQuotaStatusQuery : IRequest<AiQuotaStatusDto>;

public sealed record GenerateQuestionsWithAiCommand(
    string SubjectName,
    string TopicName,
    string Difficulty = "Medium",
    int Count = 5,
    string Language = "vi",
    string? AdditionalInstructions = null) : IRequest<GenerateQuestionsResultDto>;

public sealed record AssistEssayGradingCommand(
    string QuestionPrompt,
    string Rubric,
    string StudentAnswer,
    decimal MaxScore = 10m,
    string Language = "vi") : IRequest<EssayGradingAssistResultDto>;

public sealed record GenerateStudyPlanCommand(
    string Goal,
    IReadOnlyList<string> WeakTopics,
    int HoursPerWeek = 6,
    int Weeks = 4,
    string Language = "vi") : IRequest<StudyPlanResultDto>;

internal sealed class GenerateQuestionsWithAiValidator : AbstractValidator<GenerateQuestionsWithAiCommand>
{
    public GenerateQuestionsWithAiValidator()
    {
        RuleFor(x => x.SubjectName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.TopicName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Difficulty).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Count).InclusiveBetween(1, 10);
        RuleFor(x => x.Language).NotEmpty().MaximumLength(8);
        RuleFor(x => x.AdditionalInstructions).MaximumLength(1000);
    }
}

internal sealed class AssistEssayGradingValidator : AbstractValidator<AssistEssayGradingCommand>
{
    public AssistEssayGradingValidator()
    {
        RuleFor(x => x.QuestionPrompt).NotEmpty().MaximumLength(3000);
        RuleFor(x => x.Rubric).NotEmpty().MaximumLength(3000);
        RuleFor(x => x.StudentAnswer).NotEmpty().MaximumLength(8000);
        RuleFor(x => x.MaxScore).GreaterThan(0m).LessThanOrEqualTo(1000m);
        RuleFor(x => x.Language).NotEmpty().MaximumLength(8);
    }
}

internal sealed class GenerateStudyPlanValidator : AbstractValidator<GenerateStudyPlanCommand>
{
    public GenerateStudyPlanValidator()
    {
        RuleFor(x => x.Goal).NotEmpty().MaximumLength(500);
        RuleFor(x => x.WeakTopics).NotEmpty();
        RuleFor(x => x.HoursPerWeek).InclusiveBetween(1, 60);
        RuleFor(x => x.Weeks).InclusiveBetween(1, 24);
        RuleFor(x => x.Language).NotEmpty().MaximumLength(8);
    }
}

internal sealed class GetAiQuotaStatusQueryHandler(
    IAppDbContext dbContext,
    IEntitlementService entitlementService,
    IAiProvider aiProvider,
    TimeProvider timeProvider) : IRequestHandler<GetAiQuotaStatusQuery, AiQuotaStatusDto>
{
    public async Task<AiQuotaStatusDto> Handle(GetAiQuotaStatusQuery request, CancellationToken cancellationToken)
    {
        var entitlements = await entitlementService.GetCurrentEntitlementsAsync(cancellationToken);
        var yearMonth = timeProvider.GetUtcNow().ToString("yyyy-MM", CultureInfo.InvariantCulture);

        var used = await dbContext.TenantAiUsages
            .AsNoTracking()
            .CountAsync(u => u.YearMonth == yearMonth && u.Succeeded, cancellationToken);

        var hasAiAccess = entitlements.AiMonthlyRequests > 0
            && entitlements.Features.Contains(AiFeatureKeys.QuestionGeneration, StringComparer.OrdinalIgnoreCase);

        var remaining = Math.Max(0, entitlements.AiMonthlyRequests - used);

        return new AiQuotaStatusDto(
            aiProvider.IsConfigured,
            aiProvider.ActiveProvider,
            aiProvider.ActiveModel,
            entitlements.PlanCode,
            entitlements.PlanName,
            hasAiAccess,
            entitlements.AiMonthlyRequests,
            used,
            remaining,
            yearMonth);
    }
}

internal sealed class GenerateQuestionsWithAiCommandHandler(
    IAppDbContext dbContext,
    IEntitlementService entitlementService,
    IAiProvider aiProvider,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GenerateQuestionsWithAiCommand, GenerateQuestionsResultDto>
{
    public async Task<GenerateQuestionsResultDto> Handle(
        GenerateQuestionsWithAiCommand request,
        CancellationToken cancellationToken)
    {
        var (remainingBefore, now) = await AiExecutionHelper.EnsureEntitlementAndQuotaAsync(
            dbContext,
            entitlementService,
            AiFeatureKeys.QuestionGeneration,
            timeProvider,
            cancellationToken);

        var langLabel = string.Equals(request.Language, "en", StringComparison.OrdinalIgnoreCase) ? "English" : "Vietnamese";
        var systemPrompt =
            "You are an expert educational assessment author. Return ONLY valid JSON matching the requested schema. No markdown fences or extra prose.";
        var userPrompt =
            $"Generate {request.Count} multiple-choice questions in {langLabel} for Subject: '{request.SubjectName}', Topic: '{request.TopicName}', Difficulty: '{request.Difficulty}'. " +
            (string.IsNullOrWhiteSpace(request.AdditionalInstructions) ? string.Empty : $"Extra instructions: {request.AdditionalInstructions}. ") +
            "Each question must have exactly 4 options with exactly 1 correct option. " +
            "Return JSON strictly in this schema: " +
            "{\"questions\":[{\"stem\":\"...\",\"difficulty\":\"Easy|Medium|Hard\",\"options\":[{\"text\":\"...\",\"isCorrect\":true}],\"explanation\":\"...\"}]}";

        var response = await AiExecutionHelper.ExecuteAndTrackAsync(
            dbContext,
            aiProvider,
            currentUser,
            AiFeatureKeys.QuestionGeneration,
            new AiChatRequest(systemPrompt, userPrompt, ExpectJson: true),
            now,
            cancellationToken);

        var questions = ParseQuestions(response.Content, request.Difficulty);

        return new GenerateQuestionsResultDto(
            questions,
            response.Provider,
            response.Model,
            response.PromptTokens,
            response.CompletionTokens,
            Math.Max(0, remainingBefore - 1));
    }

    private static List<GeneratedQuestionDto> ParseQuestions(string rawContent, string fallbackDifficulty)
    {
        var json = AiExecutionHelper.StripMarkdownCodeFence(rawContent);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var arrayEl = root.ValueKind == JsonValueKind.Array
            ? root
            : root.TryGetProperty("questions", out var qEl) && qEl.ValueKind == JsonValueKind.Array
                ? qEl
                : throw new DomainException("AI returned an unexpected JSON structure for generated questions.");

        var list = new List<GeneratedQuestionDto>();
        foreach (var item in arrayEl.EnumerateArray())
        {
            var stem = item.TryGetProperty("stem", out var sEl) ? sEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(stem))
            {
                continue;
            }

            var diff = item.TryGetProperty("difficulty", out var dEl) && !string.IsNullOrWhiteSpace(dEl.GetString())
                ? dEl.GetString()!
                : fallbackDifficulty;
            var explanation = item.TryGetProperty("explanation", out var eEl) ? eEl.GetString() : null;

            var options = new List<GeneratedQuestionOptionDto>();
            if (item.TryGetProperty("options", out var optsEl) && optsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var opt in optsEl.EnumerateArray())
                {
                    var text = opt.TryGetProperty("text", out var tEl) ? tEl.GetString() : null;
                    var isCorrect = opt.TryGetProperty("isCorrect", out var cEl) && cEl.ValueKind == JsonValueKind.True;
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        options.Add(new GeneratedQuestionOptionDto(text.Trim(), isCorrect));
                    }
                }
            }

            if (options.Count >= 2)
            {
                list.Add(new GeneratedQuestionDto(stem.Trim(), diff, options, explanation?.Trim()));
            }
        }

        if (list.Count == 0)
        {
            throw new DomainException("AI did not return any valid multiple-choice questions.");
        }

        return list;
    }
}

internal sealed class AssistEssayGradingCommandHandler(
    IAppDbContext dbContext,
    IEntitlementService entitlementService,
    IAiProvider aiProvider,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AssistEssayGradingCommand, EssayGradingAssistResultDto>
{
    public async Task<EssayGradingAssistResultDto> Handle(
        AssistEssayGradingCommand request,
        CancellationToken cancellationToken)
    {
        var (remainingBefore, now) = await AiExecutionHelper.EnsureEntitlementAndQuotaAsync(
            dbContext,
            entitlementService,
            AiFeatureKeys.EssayGradingAssist,
            timeProvider,
            cancellationToken);

        var langLabel = string.Equals(request.Language, "en", StringComparison.OrdinalIgnoreCase) ? "English" : "Vietnamese";
        var systemPrompt =
            "You are a fair, constructive grading assistant for teachers. Return ONLY valid JSON matching the schema.";
        var userPrompt =
            $"Evaluate the following student essay in {langLabel} on a scale from 0 to {request.MaxScore.ToString("0.##", CultureInfo.InvariantCulture)}.\n" +
            $"Prompt: {request.QuestionPrompt}\n" +
            $"Rubric: {request.Rubric}\n" +
            $"Student Answer: {request.StudentAnswer}\n" +
            "Return JSON strictly in this schema: " +
            "{\"suggestedScore\":7.5,\"feedback\":\"...\",\"strengths\":[\"...\"],\"improvements\":[\"...\"]}";

        var response = await AiExecutionHelper.ExecuteAndTrackAsync(
            dbContext,
            aiProvider,
            currentUser,
            AiFeatureKeys.EssayGradingAssist,
            new AiChatRequest(systemPrompt, userPrompt, ExpectJson: true),
            now,
            cancellationToken);

        var json = AiExecutionHelper.StripMarkdownCodeFence(response.Content);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var suggestedScore = root.TryGetProperty("suggestedScore", out var scoreEl) && scoreEl.TryGetDecimal(out var sc)
            ? Math.Clamp(sc, 0m, request.MaxScore)
            : 0m;
        var feedback = root.TryGetProperty("feedback", out var fbEl) ? fbEl.GetString() ?? string.Empty : string.Empty;
        var strengths = ReadStringArray(root, "strengths");
        var improvements = ReadStringArray(root, "improvements");

        return new EssayGradingAssistResultDto(
            suggestedScore,
            request.MaxScore,
            feedback.Trim(),
            strengths,
            improvements,
            response.Provider,
            response.Model,
            Math.Max(0, remainingBefore - 1));
    }

    private static List<string> ReadStringArray(JsonElement root, string propertyName)
    {
        var result = new List<string>();
        if (root.TryGetProperty(propertyName, out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                var value = item.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    result.Add(value.Trim());
                }
            }
        }

        return result;
    }
}

internal sealed class GenerateStudyPlanCommandHandler(
    IAppDbContext dbContext,
    IEntitlementService entitlementService,
    IAiProvider aiProvider,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GenerateStudyPlanCommand, StudyPlanResultDto>
{
    public async Task<StudyPlanResultDto> Handle(
        GenerateStudyPlanCommand request,
        CancellationToken cancellationToken)
    {
        var (remainingBefore, now) = await AiExecutionHelper.EnsureEntitlementAndQuotaAsync(
            dbContext,
            entitlementService,
            AiFeatureKeys.StudyPlan,
            timeProvider,
            cancellationToken);

        var langLabel = string.Equals(request.Language, "en", StringComparison.OrdinalIgnoreCase) ? "English" : "Vietnamese";
        var topicsCsv = string.Join(", ", request.WeakTopics.Where(t => !string.IsNullOrWhiteSpace(t)));

        var systemPrompt =
            "You are an experienced academic coach. Create practical, week-by-week study plans in clean Markdown.";
        var userPrompt =
            $"Create a {request.Weeks}-week study plan ({request.HoursPerWeek} hours/week) in {langLabel}.\n" +
            $"Goal: {request.Goal}\n" +
            $"Priority weak topics: {topicsCsv}\n" +
            "Include clear weekly milestones, daily practice blocks, and self-check tips.";

        var response = await AiExecutionHelper.ExecuteAndTrackAsync(
            dbContext,
            aiProvider,
            currentUser,
            AiFeatureKeys.StudyPlan,
            new AiChatRequest(systemPrompt, userPrompt, ExpectJson: false),
            now,
            cancellationToken);

        var firstLine = response.Content
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?.Trim().TrimStart('#', ' ')
            ?? request.Goal;

        return new StudyPlanResultDto(
            firstLine,
            response.Content,
            response.Provider,
            response.Model,
            Math.Max(0, remainingBefore - 1));
    }
}

internal static class AiExecutionHelper
{
    public static async Task<(int RemainingBefore, DateTimeOffset Now)> EnsureEntitlementAndQuotaAsync(
        IAppDbContext dbContext,
        IEntitlementService entitlementService,
        string featureKey,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        await entitlementService.EnsureFeatureAsync(featureKey, cancellationToken);
        var entitlements = await entitlementService.GetCurrentEntitlementsAsync(cancellationToken);

        if (entitlements.AiMonthlyRequests <= 0)
        {
            throw new ForbiddenException("AI features require the Max subscription plan.");
        }

        var now = timeProvider.GetUtcNow();
        var yearMonth = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);

        var used = await dbContext.TenantAiUsages
            .AsNoTracking()
            .CountAsync(u => u.YearMonth == yearMonth && u.Succeeded, cancellationToken);

        if (used >= entitlements.AiMonthlyRequests)
        {
            throw new ForbiddenException(
                $"Monthly AI request quota ({entitlements.AiMonthlyRequests}) has been reached for {yearMonth}.");
        }

        return (entitlements.AiMonthlyRequests - used, now);
    }

    public static async Task<AiChatResponse> ExecuteAndTrackAsync(
        IAppDbContext dbContext,
        IAiProvider aiProvider,
        ICurrentUser currentUser,
        string featureKey,
        AiChatRequest request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var response = await aiProvider.CompleteAsync(request, cancellationToken);
            sw.Stop();

            var usage = TenantAiUsage.Record(
                currentUser.UserId ?? Guid.Empty,
                featureKey,
                response.Provider,
                response.Model,
                response.PromptTokens,
                response.CompletionTokens,
                (int)sw.ElapsedMilliseconds,
                succeeded: true,
                now);
            dbContext.TenantAiUsages.Add(usage);

            dbContext.AuditLogs.Add(AuditLog.Create(
                currentUser.UserId,
                currentUser.Email ?? "user",
                "AiRequestCompleted",
                nameof(TenantAiUsage),
                usage.Id.ToString(),
                oldValues: null,
                newValues: JsonSerializer.Serialize(new
                {
                    featureKey,
                    response.Provider,
                    response.Model,
                    response.PromptTokens,
                    response.CompletionTokens,
                }),
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));

            await dbContext.SaveChangesAsync(cancellationToken);
            return response;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            sw.Stop();
            dbContext.TenantAiUsages.Add(TenantAiUsage.Record(
                currentUser.UserId ?? Guid.Empty,
                featureKey,
                aiProvider.ActiveProvider,
                aiProvider.ActiveModel,
                0,
                0,
                (int)sw.ElapsedMilliseconds,
                succeeded: false,
                now,
                errorCode: ex.GetType().Name));
            await dbContext.SaveChangesAsync(cancellationToken);
            throw;
        }
    }

    public static string StripMarkdownCodeFence(string raw)
    {
        var trimmed = raw.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var firstNewLine = trimmed.IndexOf('\n');
        if (firstNewLine >= 0)
        {
            trimmed = trimmed[(firstNewLine + 1)..];
        }

        if (trimmed.EndsWith("```", StringComparison.Ordinal))
        {
            trimmed = trimmed[..^3];
        }

        return trimmed.Trim();
    }
}
