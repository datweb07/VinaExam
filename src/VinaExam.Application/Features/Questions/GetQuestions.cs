using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Questions;

public sealed record GetQuestionsQuery : PagedRequest, IRequest<PagedResult<QuestionDto>>
{
    public Guid? SubjectId { get; init; }

    public Guid? TopicId { get; init; }

    public Difficulty? Difficulty { get; init; }

    public QuestionType? Type { get; init; }

    public string? Tag { get; init; }
}

internal sealed class GetQuestionsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetQuestionsQuery, PagedResult<QuestionDto>>
{
    public async Task<PagedResult<QuestionDto>> Handle(GetQuestionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Questions.AsNoTracking();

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

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(q => q.Content.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(request.Tag))
        {
            var tag = request.Tag.Trim().ToLowerInvariant();
            query = query.Where(q => q.TagsCsv != null && q.TagsCsv.Contains(tag));
        }

        query = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
        {
            ("DIFFICULTY", false) => query.OrderBy(q => q.Difficulty).ThenByDescending(q => q.CreatedAt),
            ("DIFFICULTY", true) => query.OrderByDescending(q => q.Difficulty).ThenByDescending(q => q.CreatedAt),
            (_, false) => query.OrderBy(q => q.CreatedAt),
            _ => query.OrderByDescending(q => q.CreatedAt),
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
                q.MetadataJson))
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
                q.MetadataJson))
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw NotFoundException.For<Question>(request.Id);
}
