using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Subjects;

public sealed record TopicDto(Guid Id, Guid SubjectId, string Name, string? Description);

public sealed record SubjectDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    IReadOnlyList<TopicDto> Topics);

public sealed record GetSubjectsQuery : IRequest<IReadOnlyList<SubjectDto>>;

internal sealed class GetSubjectsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache,
    IOptions<CacheOptions> cacheOptions)
    : IRequestHandler<GetSubjectsQuery, IReadOnlyList<SubjectDto>>
{
    public Task<IReadOnlyList<SubjectDto>> Handle(GetSubjectsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        return cache.GetOrCreateAsync<IReadOnlyList<SubjectDto>>(
            CacheKeys.TenantSubjects(tenantId),
            async ct => await dbContext.Subjects
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .Select(s => new SubjectDto(
                    s.Id,
                    s.Code,
                    s.Name,
                    s.Description,
                    s.Topics
                        .OrderBy(t => t.Name)
                        .Select(t => new TopicDto(t.Id, t.SubjectId, t.Name, t.Description))
                        .ToList()))
                .ToListAsync(ct),
            TimeSpan.FromSeconds(cacheOptions.Value.SubjectsTtlSeconds),
            cancellationToken);
    }
}

public sealed record CreateSubjectCommand(string Code, string Name, string? Description) : IRequest<SubjectDto>;

internal sealed class CreateSubjectCommandValidator : AbstractValidator<CreateSubjectCommand>
{
    public CreateSubjectCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

internal sealed class CreateSubjectCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache)
    : IRequestHandler<CreateSubjectCommand, SubjectDto>
{
    public async Task<SubjectDto> Handle(CreateSubjectCommand request, CancellationToken cancellationToken)
    {
        var normalizedCode = Subject.NormalizeCode(request.Code);
        var exists = await dbContext.Subjects
            .IncludeSoftDeletedForTenant(tenantContext)
            .AnyAsync(s => s.Code == normalizedCode, cancellationToken);

        if (exists)
        {
            throw new ConflictException($"Subject with code '{normalizedCode}' already exists.");
        }

        var subject = Subject.Create(request.Code, request.Name, request.Description);
        dbContext.Subjects.Add(subject);
        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantSubjects(tenantContext.GetRequiredTenantId());

        return new SubjectDto(subject.Id, subject.Code, subject.Name, subject.Description, []);
    }
}

public sealed record CreateTopicCommand(Guid SubjectId, string Name, string? Description) : IRequest<TopicDto>;

internal sealed class CreateTopicCommandValidator : AbstractValidator<CreateTopicCommand>
{
    public CreateTopicCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

internal sealed class CreateTopicCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache)
    : IRequestHandler<CreateTopicCommand, TopicDto>
{
    public async Task<TopicDto> Handle(CreateTopicCommand request, CancellationToken cancellationToken)
    {
        var subjectExists = await dbContext.Subjects.AnyAsync(s => s.Id == request.SubjectId, cancellationToken);
        if (!subjectExists)
        {
            throw NotFoundException.For<Subject>(request.SubjectId);
        }

        var trimmedName = request.Name.Trim();
        var duplicate = await dbContext.Topics.AnyAsync(
            t => t.SubjectId == request.SubjectId && t.Name == trimmedName,
            cancellationToken);
        if (duplicate)
        {
            throw new ConflictException($"Topic '{trimmedName}' already exists in this subject.");
        }

        var topic = Topic.Create(request.SubjectId, trimmedName, request.Description);
        dbContext.Topics.Add(topic);
        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantSubjects(tenantContext.GetRequiredTenantId());

        return new TopicDto(topic.Id, topic.SubjectId, topic.Name, topic.Description);
    }
}
