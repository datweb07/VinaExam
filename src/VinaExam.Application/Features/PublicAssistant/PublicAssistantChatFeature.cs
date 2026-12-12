using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Common;

namespace VinaExam.Application.Features.PublicAssistant;

public sealed record PublicAssistantChatMessage(string Role, string Content);

public sealed record PublicAssistantChatCommand(
    IReadOnlyList<PublicAssistantChatMessage> Messages,
    string Locale = "vi") : IRequest<PublicAssistantChatResultDto>;

public sealed record PublicAssistantChatResultDto(
    string Reply,
    bool SuggestHumanContact);

public sealed class PublicAssistantChatCommandValidator : AbstractValidator<PublicAssistantChatCommand>
{
    public const int MaxMessages = 8;
    public const int MaxCharsPerMessage = 500;
    public const int MaxTotalChars = 3000;

    public PublicAssistantChatCommandValidator()
    {
        RuleFor(x => x.Locale)
            .Must(l => string.Equals(l, "vi", StringComparison.OrdinalIgnoreCase)
                || string.Equals(l, "en", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Locale must be 'vi' or 'en'.");

        RuleFor(x => x.Messages)
            .NotNull()
            .NotEmpty()
            .WithMessage("At least one message is required.")
            .Must(m => m is { Count: <= MaxMessages })
            .WithMessage($"At most {MaxMessages} recent messages are allowed.")
            .Must(m => m is not null && m.Sum(item => item?.Content?.Length ?? 0) <= MaxTotalChars)
            .WithMessage($"Total message length cannot exceed {MaxTotalChars} characters.");

        RuleForEach(x => x.Messages).ChildRules(msg =>
        {
            msg.RuleFor(m => m.Role)
                .NotEmpty()
                .Must(role => string.Equals(role, "user", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(role, "assistant", StringComparison.OrdinalIgnoreCase))
                .WithMessage("Role must be 'user' or 'assistant'.");

            msg.RuleFor(m => m.Content)
                .NotEmpty()
                .MaximumLength(MaxCharsPerMessage);
        });
    }
}

internal sealed partial class PublicAssistantChatCommandHandler(
    IAiProvider aiProvider,
    IPublicChatQuotaTracker quotaTracker,
    ISender sender,
    IOptionsMonitor<AiOptions> aiOptionsMonitor,
    IOptionsMonitor<PublicChatOptions> publicChatOptionsMonitor,
    ILogger<PublicAssistantChatCommandHandler> logger)
    : IRequestHandler<PublicAssistantChatCommand, PublicAssistantChatResultDto>
{
    private static readonly string[] EscalationHints =
    [
        "zalo",
        "form liên hệ",
        "contact form",
        "tư vấn viên",
        "speak to",
        "human",
        "không chắc",
        "cannot confirm",
        "chưa có thông tin",
    ];

    public async Task<PublicAssistantChatResultDto> Handle(
        PublicAssistantChatCommand request,
        CancellationToken cancellationToken)
    {
        var chatOpts = publicChatOptionsMonitor.CurrentValue;
        var aiOpts = aiOptionsMonitor.CurrentValue;
        var locale = string.Equals(request.Locale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";
        var totalChars = request.Messages.Sum(m => m.Content.Length);

        if (!chatOpts.Enabled || !aiProvider.IsConfigured)
        {
            LogPublicChatStatus(logger, "disabled", locale, request.Messages.Count, totalChars);
            throw new ServiceUnavailableException(
                "Public assistant is currently unavailable.",
                ErrorCodes.PublicChatDisabled);
        }

        if (!quotaTracker.TryConsumeGlobalDaily(chatOpts.DailyRequestLimit))
        {
            LogPublicChatStatus(logger, "daily_limit_reached", locale, request.Messages.Count, totalChars);
            throw new ServiceUnavailableException(
                "Public assistant has reached its daily capacity. Please use Zalo or the contact form.",
                ErrorCodes.PublicChatDailyLimitReached);
        }

        IReadOnlyList<PublicPlanDto> plans;
        try
        {
            plans = await sender.Send(new GetPublicPlansQuery(), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            plans = [];
        }

        var systemPrompt = PublicAssistantKnowledge.BuildSystemPrompt(plans, locale);

        // Strictly normalize roles to user/assistant — never trust client-supplied system prompts.
        var normalizedMessages = request.Messages
            .Select(m => new AiChatMessage(
                string.Equals(m.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user",
                m.Content.Trim()))
            .ToList();

        var lastUserPrompt = normalizedMessages.LastOrDefault(m => m.Role == "user")?.Content
            ?? normalizedMessages[^1].Content;

        var modelOverride = string.IsNullOrWhiteSpace(aiOpts.PublicModel) ? null : aiOpts.PublicModel.Trim();
        var maxTokens = Math.Clamp(chatOpts.MaxTokens, 64, 400);
        var timeoutSeconds = Math.Clamp(chatOpts.TimeoutSeconds, 5, 20);

        AiChatResponse completion;
        try
        {
            completion = await aiProvider.CompleteAsync(
                new AiChatRequest(
                    SystemPrompt: systemPrompt,
                    UserPrompt: lastUserPrompt,
                    ExpectJson: false,
                    MaxTokens: maxTokens,
                    Temperature: 0.3,
                    ModelOverride: modelOverride,
                    TimeoutSecondsOverride: timeoutSeconds,
                    Messages: normalizedMessages),
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Never leak upstream AI provider error details or keys to anonymous visitors.
            LogPublicChatStatus(logger, "upstream_failed", locale, request.Messages.Count, totalChars);
            throw new ServiceUnavailableException(
                "Public assistant is temporarily unavailable. Please try again later or contact us via Zalo.",
                ErrorCodes.PublicChatUnavailable);
        }

        var reply = completion.Content.Trim();
        var suggestHumanContact = ShouldSuggestHumanContact(reply, lastUserPrompt);

        // Privacy: log only metadata (status, locale, message count, char length) — never conversation content.
        LogPublicChatStatus(logger, "ok", locale, request.Messages.Count, totalChars);

        return new PublicAssistantChatResultDto(reply, suggestHumanContact);
    }

    private static bool ShouldSuggestHumanContact(string reply, string lastUserMessage)
    {
        foreach (var hint in EscalationHints)
        {
            if (reply.Contains(hint, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return lastUserMessage.Contains("tư vấn", StringComparison.OrdinalIgnoreCase)
            || lastUserMessage.Contains("liên hệ", StringComparison.OrdinalIgnoreCase)
            || lastUserMessage.Contains("giảm giá", StringComparison.OrdinalIgnoreCase)
            || lastUserMessage.Contains("thương lượng", StringComparison.OrdinalIgnoreCase)
            || lastUserMessage.Contains("sales", StringComparison.OrdinalIgnoreCase)
            || lastUserMessage.Contains("human", StringComparison.OrdinalIgnoreCase)
            || lastUserMessage.Contains("discount", StringComparison.OrdinalIgnoreCase);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Public assistant chat handled: Status={Status} Locale={Locale} MessageCount={MessageCount} TotalChars={TotalChars}")]
    private static partial void LogPublicChatStatus(
        ILogger logger,
        string status,
        string locale,
        int messageCount,
        int totalChars);
}
