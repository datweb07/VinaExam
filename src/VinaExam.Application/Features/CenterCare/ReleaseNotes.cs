using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CenterCare;

public sealed record ReleaseNoteDto(
    Guid Id, string Version, string TitleVi, string TitleEn, string BodyVi, string BodyEn, IReadOnlyList<UserRole> Roles, DateTimeOffset? PublishedAt);

/// <summary>Published notes for the caller's role. The platform team can also list drafts.</summary>
public sealed record GetReleaseNotesQuery(bool IncludeDrafts = false) : IRequest<IReadOnlyList<ReleaseNoteDto>>;

internal sealed class GetReleaseNotesQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetReleaseNotesQuery, IReadOnlyList<ReleaseNoteDto>>
{
    public async Task<IReadOnlyList<ReleaseNoteDto>> Handle(GetReleaseNotesQuery request, CancellationToken cancellationToken)
    {
        var isPlatform = currentUser.Role == UserRole.SuperAdmin;
        var notes = await dbContext.ReleaseNotes.AsNoTracking()
            .Where(n => n.PublishedAt != null || (isPlatform && request.IncludeDrafts))
            .OrderByDescending(n => n.PublishedAt ?? n.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);
        return notes
            .Select(n => new ReleaseNoteDto(
                n.Id, n.Version, n.TitleVi, n.TitleEn, n.BodyVi, n.BodyEn,
                n.Roles.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<UserRole>).ToList(), n.PublishedAt))
            .Where(n => isPlatform || n.Roles.Count == 0 || n.Roles.Contains(currentUser.Role!.Value))
            .ToList();
    }
}

public sealed record SaveReleaseNoteCommand(
    Guid? Id, string Version, string TitleVi, string TitleEn, string BodyVi, string BodyEn, IReadOnlyList<UserRole> Roles, bool Publish) : IRequest<Guid>;

public sealed class SaveReleaseNoteCommandValidator : AbstractValidator<SaveReleaseNoteCommand>
{
    public SaveReleaseNoteCommandValidator()
    {
        RuleFor(x => x.Version).NotEmpty().MaximumLength(32);
        RuleFor(x => x.TitleVi).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TitleEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BodyVi).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.BodyEn).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Roles).NotNull();
        RuleForEach(x => x.Roles).IsInEnum();
    }
}

internal sealed class SaveReleaseNoteCommandHandler(IAppDbContext dbContext, TimeProvider timeProvider) : IRequestHandler<SaveReleaseNoteCommand, Guid>
{
    public async Task<Guid> Handle(SaveReleaseNoteCommand request, CancellationToken cancellationToken)
    {
        ReleaseNote note;
        if (request.Id is { } id)
        {
            note = await dbContext.ReleaseNotes.SingleOrDefaultAsync(n => n.Id == id, cancellationToken) ?? throw NotFoundException.For<ReleaseNote>(id);
        }
        else
        {
            note = ReleaseNote.Create();
            dbContext.ReleaseNotes.Add(note);
        }

        note.Update(
            request.Version, request.TitleVi, request.TitleEn, request.BodyVi, request.BodyEn,
            request.Roles.Distinct().Select(r => r.ToString()), request.Publish, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
        return note.Id;
    }
}
