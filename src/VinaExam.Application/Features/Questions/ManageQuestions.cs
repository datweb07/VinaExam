using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Questions;

public sealed record CreateQuestionCommand(
    Guid SubjectId,
    Guid TopicId,
    Difficulty Difficulty,
    QuestionType Type,
    string Content,
    string? ImageUrl,
    string? Explanation,
    IReadOnlyList<QuestionOptionInput> Options,
    IReadOnlyList<string>? Tags = null,
    string? MetadataJson = null,
    bool SubmitAsDraft = false,
    Guid? PassageId = null,
    bool IsPracticeEligible = false,
    Guid? FolderId = null,
    QuestionShareScope ShareScope = QuestionShareScope.Private,
    string? AudioUrl = null,
    int MaxAudioPlays = 2) : IRequest<QuestionDto>;

internal sealed class CreateQuestionCommandValidator : AbstractValidator<CreateQuestionCommand>
{
    public CreateQuestionCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.TopicId).NotEmpty();
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Content).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.ImageUrl).MaximumLength(1000);
        RuleFor(x => x.Explanation).MaximumLength(4000);
        RuleFor(x => x.Options).NotNull();
        RuleForEach(x => x.Options).ChildRules(o =>
            o.RuleFor(opt => opt.Content).NotEmpty().MaximumLength(1000));
    }
}

internal sealed class CreateQuestionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreateQuestionCommand, QuestionDto>
{
    public async Task<QuestionDto> Handle(CreateQuestionCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var topic = await dbContext.Topics
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TopicId && t.SubjectId == request.SubjectId, cancellationToken)
            ?? throw new NotFoundException($"Topic '{request.TopicId}' was not found in subject '{request.SubjectId}'.");

        string? passageTitle = null;
        if (request.PassageId.HasValue)
        {
            var passage = await dbContext.QuestionPassages
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == request.PassageId.Value && p.SubjectId == request.SubjectId, cancellationToken)
                ?? throw NotFoundException.For<QuestionPassage>(request.PassageId.Value);
            passageTitle = passage.Title;
        }

        var approvalStatus = request.SubmitAsDraft
            ? QuestionApprovalStatus.Draft
            : QuestionApprovalStatus.Approved;

        var question = Question.Create(
            request.SubjectId,
            request.TopicId,
            request.Difficulty,
            request.Type,
            request.Content,
            teacherId,
            request.Options,
            request.ImageUrl,
            request.Explanation,
            request.Tags,
            request.MetadataJson,
            approvalStatus,
            request.PassageId,
            request.IsPracticeEligible,
            request.FolderId,
            request.ShareScope,
            request.AudioUrl,
            request.MaxAudioPlays);

        dbContext.Questions.Add(question);
        await dbContext.SaveChangesAsync(cancellationToken);

        // Persist immutable v1 snapshot immediately so all future edits preserve history.
        dbContext.QuestionVersions.Add(QuestionVersion.CreateFromQuestion(question, 1, teacherId, timeProvider.GetUtcNow()));
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapToDto(question, topic.Name, passageTitle);
    }

    internal static QuestionDto MapToDto(Question q, string topicName, string? passageTitle = null) =>
        new(
            q.Id,
            q.SubjectId,
            q.TopicId,
            topicName,
            q.Difficulty,
            q.Type,
            q.Content,
            q.ImageUrl,
            q.Explanation,
            q.CreatedByTeacherId,
            q.CreatedAt,
            q.Options
                .OrderBy(o => o.DisplayOrder)
                .Select(o => new QuestionOptionDto(o.Id, o.Content, o.IsCorrect, o.DisplayOrder))
                .ToList(),
            q.GetTags(),
            q.UsageCount,
            q.MetadataJson,
            q.CurrentVersion,
            q.ApprovalStatus,
            q.ReviewNotes,
            q.PassageId,
            passageTitle,
            q.IsPracticeEligible,
            q.FolderId,
            q.ShareScope,
            q.AudioUrl,
            q.MaxAudioPlays);
}

public sealed record UpdateQuestionCommand(
    Guid Id,
    Guid TopicId,
    Difficulty Difficulty,
    QuestionType Type,
    string Content,
    string? ImageUrl,
    string? Explanation,
    IReadOnlyList<QuestionOptionInput> Options,
    IReadOnlyList<string>? Tags = null,
    string? MetadataJson = null,
    Guid? PassageId = null,
    bool? IsPracticeEligible = null,
    Guid? FolderId = null,
    QuestionShareScope? ShareScope = null,
    string? AudioUrl = null,
    int? MaxAudioPlays = null) : IRequest<QuestionDto>;

internal sealed class UpdateQuestionCommandValidator : AbstractValidator<UpdateQuestionCommand>
{
    public UpdateQuestionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TopicId).NotEmpty();
        RuleFor(x => x.Difficulty).IsInEnum();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Content).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.ImageUrl).MaximumLength(1000);
        RuleFor(x => x.Explanation).MaximumLength(4000);
        RuleFor(x => x.Options).NotNull();
    }
}

internal sealed class UpdateQuestionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UpdateQuestionCommand, QuestionDto>
{
    public async Task<QuestionDto> Handle(UpdateQuestionCommand request, CancellationToken cancellationToken)
    {
        var question = await dbContext.Questions
            .Include(q => q.Options)
            .SingleOrDefaultAsync(q => q.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<Question>(request.Id);

        EnsureOwnerOrAdmin(question.CreatedByTeacherId, currentUser);

        var topic = await dbContext.Topics
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TopicId && t.SubjectId == question.SubjectId, cancellationToken)
            ?? throw new NotFoundException($"Topic '{request.TopicId}' was not found in subject '{question.SubjectId}'.");

        string? passageTitle = null;
        if (request.PassageId.HasValue)
        {
            var passage = await dbContext.QuestionPassages
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == request.PassageId.Value && p.SubjectId == question.SubjectId, cancellationToken)
                ?? throw NotFoundException.For<QuestionPassage>(request.PassageId.Value);
            passageTitle = passage.Title;
        }

        var now = timeProvider.GetUtcNow();

        // 1. Guarantee an immutable snapshot of the current version exists before mutating options,
        //    and pin any legacy AttemptQuestions (created before Phase 21) to that snapshot so historical
        //    attempts NEVER lose their original wording or option IDs (fixes AUDIT-V2 hard-delete options bug).
        var priorVersion = await dbContext.QuestionVersions
            .SingleOrDefaultAsync(v => v.QuestionId == question.Id && v.VersionNumber == question.CurrentVersion, cancellationToken);
        if (priorVersion is null)
        {
            priorVersion = QuestionVersion.CreateFromQuestion(question, question.CurrentVersion, question.CreatedByTeacherId, question.CreatedAt == default ? now : question.CreatedAt);
            dbContext.QuestionVersions.Add(priorVersion);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await dbContext.AttemptQuestions
            .Where(aq => aq.QuestionId == question.Id && aq.QuestionVersionId == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(aq => aq.QuestionVersionId, priorVersion.Id),
                cancellationToken);

        // 2. Now safely replace options and bump version, saving the new immutable QuestionVersion snapshot.
        dbContext.QuestionOptions.RemoveRange(question.Options);

        question.Update(
            request.TopicId,
            request.Difficulty,
            request.Type,
            request.Content,
            request.Options,
            request.ImageUrl,
            request.Explanation,
            request.Tags,
            request.MetadataJson,
            request.PassageId);
        if (request.IsPracticeEligible.HasValue)
        {
            question.SetPracticeEligibility(request.IsPracticeEligible.Value);
        }

        if (request.FolderId.HasValue)
        {
            question.SetFolder(request.FolderId.Value == Guid.Empty ? null : request.FolderId.Value);
        }

        if (request.ShareScope.HasValue)
        {
            question.SetShareScope(request.ShareScope.Value);
        }

        if (request.AudioUrl is not null || request.MaxAudioPlays.HasValue)
        {
            question.SetAudio(request.AudioUrl ?? question.AudioUrl, request.MaxAudioPlays ?? question.MaxAudioPlays);
        }

        question.IncrementVersion();

        await dbContext.SaveChangesAsync(cancellationToken);

        dbContext.QuestionVersions.Add(QuestionVersion.CreateFromQuestion(question, question.CurrentVersion, currentUser.UserId, now));
        await dbContext.SaveChangesAsync(cancellationToken);

        return CreateQuestionCommandHandler.MapToDto(question, topic.Name, passageTitle);
    }

    internal static void EnsureOwnerOrAdmin(Guid ownerId, ICurrentUser currentUser)
    {
        if (currentUser.Role == UserRole.Admin)
        {
            return;
        }

        if (!currentUser.UserId.HasValue || currentUser.UserId.Value != ownerId)
        {
            throw new ForbiddenException("You can only modify resources that you created.");
        }
    }
}

public sealed record DeleteQuestionCommand(Guid Id) : IRequest;

internal sealed class DeleteQuestionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<DeleteQuestionCommand>
{
    public async Task Handle(DeleteQuestionCommand request, CancellationToken cancellationToken)
    {
        var question = await dbContext.Questions
            .SingleOrDefaultAsync(q => q.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<Question>(request.Id);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(question.CreatedByTeacherId, currentUser);

        if (await dbContext.Exams.AnyAsync(e => !e.IsArchived && e.FixedQuestions.Any(f => f.QuestionId == question.Id), cancellationToken))
        {
            throw new ConflictException("This question was picked for an exam. Remove it from the exam first.");
        }

        dbContext.Questions.Remove(question); // Converted to soft delete by AuditableEntityInterceptor.
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record UploadQuestionImageCommand(
    Guid QuestionId,
    Stream FileStream,
    string FileName,
    string ContentType) : IRequest<StoredFileResult>;

internal sealed class UploadQuestionImageCommandHandler(
    IAppDbContext dbContext,
    IFileAssetStore fileAssets,
    ICurrentUser currentUser) : IRequestHandler<UploadQuestionImageCommand, StoredFileResult>
{
    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/gif",
    };

    public async Task<StoredFileResult> Handle(UploadQuestionImageCommand request, CancellationToken cancellationToken)
    {
        if (!AllowedContentTypes.Contains(request.ContentType))
        {
            throw new DomainException("Only JPEG, PNG, WEBP, or GIF images are allowed.");
        }

        var question = await dbContext.Questions
            .SingleOrDefaultAsync(q => q.Id == request.QuestionId, cancellationToken)
            ?? throw NotFoundException.For<Question>(request.QuestionId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(question.CreatedByTeacherId, currentUser);

        var url = await fileAssets.ReplacePublicImageAsync(
            request.FileStream, request.FileName, "questions", Domain.Lms.FileOwnerType.QuestionImage, question.Id, cancellationToken);
        question.SetImageUrl(url);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new StoredFileResult(url, string.Empty);
    }
}
