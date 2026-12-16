using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Questions;

public sealed record GetQuestionsQuery : PagedRequest, IRequest<PagedResult<QuestionDto>>
{
    public Guid? SubjectId { get; init; }

    public Guid? TopicId { get; init; }

    public Difficulty? Difficulty { get; init; }

    public QuestionType? Type { get; init; }

    public string? Tag { get; init; }

    public QuestionApprovalStatus? ApprovalStatus { get; init; }

    public Guid? PassageId { get; init; }

    public Guid? FolderId { get; init; }

    public QuestionShareScope? ShareScope { get; init; }

    public bool? IsPracticeEligible { get; init; }
}

internal sealed class GetQuestionsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetQuestionsQuery, PagedResult<QuestionDto>>
{
    public async Task<PagedResult<QuestionDto>> Handle(GetQuestionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Questions.AsNoTracking();

        // ADR-054: Teachers see their own questions + shared (Subject / Tenant); Admins see all.
        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            query = query.Where(q =>
                q.CreatedByTeacherId == teacherId
                || q.ShareScope == QuestionShareScope.Tenant
                || q.ShareScope == QuestionShareScope.Subject);
        }

        if (request.FolderId.HasValue)
        {
            query = query.Where(q => q.FolderId == request.FolderId.Value);
        }

        if (request.ShareScope.HasValue)
        {
            query = query.Where(q => q.ShareScope == request.ShareScope.Value);
        }

        if (request.IsPracticeEligible.HasValue)
        {
            query = query.Where(q => q.IsPracticeEligible == request.IsPracticeEligible.Value);
        }

        if (request.SubjectId.HasValue)
        {
            query = query.Where(q => q.SubjectId == request.SubjectId.Value);
        }

        if (request.TopicId.HasValue)
        {
            query = query.Where(q => q.TopicId == request.TopicId.Value);
        }

        if (request.Difficulty.HasValue)
        {
            query = query.Where(q => q.Difficulty == request.Difficulty.Value);
        }

        if (request.Type.HasValue)
        {
            query = query.Where(q => q.Type == request.Type.Value);
        }

        if (request.ApprovalStatus.HasValue)
        {
            query = query.Where(q => q.ApprovalStatus == request.ApprovalStatus.Value);
        }

        if (request.PassageId.HasValue)
        {
            query = query.Where(q => q.PassageId == request.PassageId.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates ToLower() to SQL LOWER().
            query = query.Where(q => q.Content.ToLower().Contains(term));
#pragma warning restore CA1304, CA1311, CA1862
        }

        if (!string.IsNullOrWhiteSpace(request.Tag))
        {
            var exactBoundedTag = $",{request.Tag.Trim().ToLowerInvariant()},";
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates ToLower() to SQL LOWER().
            query = query.Where(q => q.TagsCsv != null && ("," + q.TagsCsv.ToLower() + ",").Contains(exactBoundedTag));
#pragma warning restore CA1304, CA1311, CA1862
        }

        query = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
        {
            ("DIFFICULTY", false) => query.OrderBy(q => q.Difficulty).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
            ("DIFFICULTY", true) => query.OrderByDescending(q => q.Difficulty).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
            ("USAGECOUNT", false) => query.OrderBy(q => q.UsageCount).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
            ("USAGECOUNT", true) => query.OrderByDescending(q => q.UsageCount).ThenByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
            ("CREATEDAT", false) => query.OrderBy(q => q.CreatedAt).ThenBy(q => q.Id),
            _ => query.OrderByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id),
        };

        return await query
            .Select(q => new QuestionDto(
                q.Id,
                q.SubjectId,
                q.TopicId,
                q.Topic.Name,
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
                q.TagsCsv == null ? new List<string>() : q.TagsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                q.UsageCount,
                q.MetadataJson,
                q.CurrentVersion,
                q.ApprovalStatus,
                q.ReviewNotes,
                q.PassageId,
                q.Passage != null ? q.Passage.Title : null,
                q.IsPracticeEligible,
                q.FolderId,
                q.ShareScope,
                q.AudioUrl,
                q.MaxAudioPlays))
            .ToPagedResultAsync(request.NormalizedPage, request.NormalizedPageSize, cancellationToken);
    }
}

public sealed record GetQuestionByIdQuery(Guid Id) : IRequest<QuestionDto>;

internal sealed class GetQuestionByIdQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetQuestionByIdQuery, QuestionDto>
{
    public async Task<QuestionDto> Handle(GetQuestionByIdQuery request, CancellationToken cancellationToken) =>
        await dbContext.Questions
            .AsNoTracking()
            .Where(q => q.Id == request.Id)
            .Select(q => new QuestionDto(
                q.Id,
                q.SubjectId,
                q.TopicId,
                q.Topic.Name,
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
                q.TagsCsv == null ? new List<string>() : q.TagsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                q.UsageCount,
                q.MetadataJson,
                q.CurrentVersion,
                q.ApprovalStatus,
                q.ReviewNotes,
                q.PassageId,
                q.Passage != null ? q.Passage.Title : null,
                q.IsPracticeEligible,
                q.FolderId,
                q.ShareScope,
                q.AudioUrl,
                q.MaxAudioPlays))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw NotFoundException.For<Question>(request.Id);
}
