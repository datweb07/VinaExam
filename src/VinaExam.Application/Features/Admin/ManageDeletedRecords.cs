using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;

namespace VinaExam.Application.Features.Admin;

public sealed record DeletedRecordDto(
    Guid Id,
    string EntityType,
    string Label,
    DateTimeOffset? DeletedAt);

public sealed record GetDeletedRecordsQuery(string EntityType) : IRequest<IReadOnlyList<DeletedRecordDto>>;

internal sealed class GetDeletedRecordsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetDeletedRecordsQuery, IReadOnlyList<DeletedRecordDto>>
{
    public async Task<IReadOnlyList<DeletedRecordDto>> Handle(
        GetDeletedRecordsQuery request,
        CancellationToken cancellationToken)
    {
        return request.EntityType.Trim().ToLowerInvariant() switch
        {
            "users" => await dbContext.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt)
                .Select(x => new DeletedRecordDto(x.Id, "Users", $"{x.FullName} ({x.Email})", x.DeletedAt))
                .ToListAsync(cancellationToken),

            "questions" => await dbContext.Questions.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt)
                .Select(x => new DeletedRecordDto(x.Id, "Questions", x.Content, x.DeletedAt))
                .ToListAsync(cancellationToken),

            "exams" => await dbContext.Exams.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt)
                .Select(x => new DeletedRecordDto(x.Id, "Exams", x.Title, x.DeletedAt))
                .ToListAsync(cancellationToken),

            "courses" => await dbContext.Courses.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt)
                .Select(x => new DeletedRecordDto(x.Id, "Courses", $"{x.Code} — {x.Name}", x.DeletedAt))
                .ToListAsync(cancellationToken),

            "classes" => await dbContext.ClassGroups.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.IsDeleted)
                .OrderByDescending(x => x.DeletedAt)
                .Select(x => new DeletedRecordDto(x.Id, "Classes", $"{x.Code} — {x.Name}", x.DeletedAt))
                .ToListAsync(cancellationToken),

            _ => throw new DomainException($"Unsupported entity type '{request.EntityType}'."),
        };
    }
}

public sealed record RestoreDeletedRecordCommand(string EntityType, Guid Id) : IRequest;

internal sealed class RestoreDeletedRecordCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RestoreDeletedRecordCommand>
{
    public async Task Handle(RestoreDeletedRecordCommand request, CancellationToken cancellationToken)
    {
        var key = request.EntityType.Trim().ToLowerInvariant();
        ISoftDeletable? target = key switch
        {
            "users" => await dbContext.Users.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == request.Id && x.IsDeleted, cancellationToken),
            "questions" => await dbContext.Questions.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == request.Id && x.IsDeleted, cancellationToken),
            "exams" => await dbContext.Exams.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == request.Id && x.IsDeleted, cancellationToken),
            "courses" => await dbContext.Courses.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == request.Id && x.IsDeleted, cancellationToken),
            "classes" => await dbContext.ClassGroups.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == request.Id && x.IsDeleted, cancellationToken),
            _ => throw new DomainException($"Unsupported entity type '{request.EntityType}'."),
        };

        if (target is null)
        {
            throw new NotFoundException($"Deleted {request.EntityType} record '{request.Id}' was not found.");
        }

        dbContext.RestoreSoftDeleted(target);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "Restore",
            target.GetType().Name,
            request.Id.ToString(),
            oldValues: "{\"IsDeleted\":true}",
            newValues: "{\"IsDeleted\":false}",
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
