using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CenterCare;

// --- Consent forms (H7) ---

public sealed record ConsentFormDto(
    Guid Id, Guid? ClassGroupId, string? ClassName, string Title, string Body, string Purpose, DateTimeOffset? ClosesAt, bool IsOpen,
    int Agreed, int Declined, DateTimeOffset CreatedAt);

public sealed record GetConsentFormsQuery : IRequest<IReadOnlyList<ConsentFormDto>>;

internal sealed class GetConsentFormsQueryHandler(IAppDbContext dbContext, TimeProvider timeProvider)
    : IRequestHandler<GetConsentFormsQuery, IReadOnlyList<ConsentFormDto>>
{
    public async Task<IReadOnlyList<ConsentFormDto>> Handle(GetConsentFormsQuery request, CancellationToken cancellationToken)
    {
        var forms = await dbContext.ConsentForms.AsNoTracking().OrderByDescending(f => f.CreatedAt).Take(200).ToListAsync(cancellationToken);
        var ids = forms.Select(f => f.Id).ToList();
        var latest = ConsentAnswers.Latest(await dbContext.ConsentFormResponses.AsNoTracking()
            .Where(r => ids.Contains(r.ConsentFormId)).ToListAsync(cancellationToken));
        var classes = await ConsentAnswers.ClassNamesAsync(dbContext, forms, cancellationToken);
        var now = timeProvider.GetUtcNow();
        return forms.Select(f => new ConsentFormDto(
            f.Id, f.ClassGroupId, f.ClassGroupId is { } c ? classes.GetValueOrDefault(c) : null, f.Title, f.Body, f.Purpose, f.ClosesAt, f.IsOpen(now),
            latest.Count(r => r.ConsentFormId == f.Id && r.Agreed), latest.Count(r => r.ConsentFormId == f.Id && !r.Agreed), f.CreatedAt)).ToList();
    }
}

public sealed record ConsentAnswerDto(Guid StudentId, string StudentName, string? ParentName, bool? Agreed, string? Note, DateTimeOffset? RespondedAt);

public sealed record GetConsentFormAnswersQuery(Guid Id) : IRequest<IReadOnlyList<ConsentAnswerDto>>;

internal sealed class GetConsentFormAnswersQueryHandler(IAppDbContext dbContext, ITenantContext tenantContext)
    : IRequestHandler<GetConsentFormAnswersQuery, IReadOnlyList<ConsentAnswerDto>>
{
    public async Task<IReadOnlyList<ConsentAnswerDto>> Handle(GetConsentFormAnswersQuery request, CancellationToken cancellationToken)
    {
        var form = await dbContext.ConsentForms.AsNoTracking().SingleOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<ConsentForm>(request.Id);
        var students = await dbContext.Enrollments.AsNoTracking()
            .Where(e => e.Status == EnrollmentStatus.Active && (form.ClassGroupId == null || e.ClassGroupId == form.ClassGroupId))
            .Select(e => e.StudentId).Distinct().ToListAsync(cancellationToken);
        var latest = ConsentAnswers.Latest(await dbContext.ConsentFormResponses.AsNoTracking()
            .Where(r => r.ConsentFormId == form.Id).ToListAsync(cancellationToken)).ToDictionary(r => r.StudentId);
        var ids = students.Concat(latest.Keys).Concat(latest.Values.Select(r => r.ParentUserId)).Distinct().ToList();
        var names = await dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
        return students.Union(latest.Keys)
            .Select(id =>
            {
                var r = latest.GetValueOrDefault(id);
                return new ConsentAnswerDto(
                    id, names.GetValueOrDefault(id, string.Empty), r is null ? null : names.GetValueOrDefault(r.ParentUserId), r?.Agreed, r?.Note, r?.RespondedAt);
            })
            .OrderBy(a => a.StudentName, StringComparer.CurrentCulture)
            .ToList();
    }
}

public sealed record CreateConsentFormCommand(Guid? ClassGroupId, string Title, string Body, string Purpose, DateTimeOffset? ClosesAt) : IRequest<Guid>;

public sealed class CreateConsentFormCommandValidator : AbstractValidator<CreateConsentFormCommand>
{
    public CreateConsentFormCommandValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.Purpose).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.ClosesAt).Must(c => c is null || c > timeProvider.GetUtcNow()).WithMessage("The closing time must be in the future.");
    }
}

internal sealed class CreateConsentFormCommandHandler(IAppDbContext dbContext, TimeProvider timeProvider)
    : IRequestHandler<CreateConsentFormCommand, Guid>
{
    public async Task<Guid> Handle(CreateConsentFormCommand request, CancellationToken cancellationToken)
    {
        if (request.ClassGroupId is { } classId && !await dbContext.ClassGroups.AnyAsync(c => c.Id == classId, cancellationToken))
        {
            throw NotFoundException.For<ClassGroup>(classId);
        }

        var form = ConsentForm.Create(request.ClassGroupId, request.Title, request.Body, request.Purpose, request.ClosesAt);
        dbContext.ConsentForms.Add(form);
        var now = timeProvider.GetUtcNow();
        var parents = await dbContext.ParentStudentLinks.AsNoTracking()
            .Where(l => dbContext.Enrollments.Any(e => e.StudentId == l.StudentId && e.Status == EnrollmentStatus.Active
                && (request.ClassGroupId == null || e.ClassGroupId == request.ClassGroupId)))
            .Select(l => l.ParentId).Distinct().ToListAsync(cancellationToken);
        foreach (var parent in parents)
        {
            dbContext.Notifications.Add(Notification.Create(
                parent, NotificationType.System, "Phiếu cần xác nhận", form.Title, now, "/parent/center?tab=consents"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return form.Id;
    }
}

public sealed record CloseConsentFormCommand(Guid Id) : IRequest;

internal sealed class CloseConsentFormCommandHandler(IAppDbContext dbContext, TimeProvider timeProvider) : IRequestHandler<CloseConsentFormCommand>
{
    public async Task Handle(CloseConsentFormCommand request, CancellationToken cancellationToken)
    {
        var form = await dbContext.ConsentForms.SingleOrDefaultAsync(f => f.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<ConsentForm>(request.Id);
        form.Close(timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ParentConsentItemDto(
    Guid FormId, Guid StudentId, string StudentName, string? ClassName, string Title, string Body, string Purpose, DateTimeOffset? ClosesAt,
    bool IsOpen, bool? Agreed, string? Note, DateTimeOffset? RespondedAt);

public sealed record GetMyConsentFormsQuery : IRequest<IReadOnlyList<ParentConsentItemDto>>;

internal sealed class GetMyConsentFormsQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetMyConsentFormsQuery, IReadOnlyList<ParentConsentItemDto>>
{
    public async Task<IReadOnlyList<ParentConsentItemDto>> Handle(GetMyConsentFormsQuery request, CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var children = (await ParentScopeHelper.GetLinkedChildrenAsync(dbContext, parentId, cancellationToken)).Select(l => l.StudentId).ToList();
        var enrollments = await dbContext.Enrollments.AsNoTracking()
            .Where(e => children.Contains(e.StudentId) && e.Status == EnrollmentStatus.Active)
            .Select(e => new { e.StudentId, e.ClassGroupId }).ToListAsync(cancellationToken);
        var classIds = enrollments.Select(e => e.ClassGroupId).Distinct().ToList();
        var forms = await dbContext.ConsentForms.AsNoTracking()
            .Where(f => f.ClassGroupId == null || classIds.Contains(f.ClassGroupId.Value)
                || dbContext.ConsentFormResponses.Any(r => r.ConsentFormId == f.Id && children.Contains(r.StudentId)))
            .OrderByDescending(f => f.CreatedAt).Take(100).ToListAsync(cancellationToken);
        var formIds = forms.Select(f => f.Id).ToList();
        var latest = ConsentAnswers.Latest(await dbContext.ConsentFormResponses.AsNoTracking()
            .Where(r => formIds.Contains(r.ConsentFormId) && children.Contains(r.StudentId)).ToListAsync(cancellationToken))
            .ToDictionary(r => (r.ConsentFormId, r.StudentId));
        var names = await dbContext.Users.AsNoTracking().Where(u => children.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
        var classes = await ConsentAnswers.ClassNamesAsync(dbContext, forms, cancellationToken);
        var now = timeProvider.GetUtcNow();
        return (from f in forms
                from child in children
                let answer = latest.GetValueOrDefault((f.Id, child))
                where answer is not null || enrollments.Any(e => e.StudentId == child && (f.ClassGroupId == null || e.ClassGroupId == f.ClassGroupId))
                select new ParentConsentItemDto(
                    f.Id, child, names.GetValueOrDefault(child, string.Empty), f.ClassGroupId is { } c ? classes.GetValueOrDefault(c) : null,
                    f.Title, f.Body, f.Purpose, f.ClosesAt, f.IsOpen(now), answer?.Agreed, answer?.Note, answer?.RespondedAt)).ToList();
    }
}

public sealed record AnswerConsentFormCommand(Guid FormId, Guid StudentId, bool Agreed, string? Note) : IRequest;

public sealed class AnswerConsentFormCommandValidator : AbstractValidator<AnswerConsentFormCommand>
{
    public AnswerConsentFormCommandValidator() => RuleFor(x => x.Note).MaximumLength(1000);
}

internal sealed class AnswerConsentFormCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<AnswerConsentFormCommand>
{
    public async Task Handle(AnswerConsentFormCommand request, CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        await ParentScopeHelper.RequireLinkedChildAsync(dbContext, parentId, request.StudentId, cancellationToken);
        var form = await dbContext.ConsentForms.AsNoTracking().SingleOrDefaultAsync(f => f.Id == request.FormId, cancellationToken)
            ?? throw NotFoundException.For<ConsentForm>(request.FormId);
        var now = timeProvider.GetUtcNow();
        if (!form.IsOpen(now))
        {
            throw new DomainException("This form is closed.");
        }

        if (!await dbContext.Enrollments.AnyAsync(
            e => e.StudentId == request.StudentId && e.Status == EnrollmentStatus.Active
                && (form.ClassGroupId == null || e.ClassGroupId == form.ClassGroupId), cancellationToken))
        {
            throw new ForbiddenException("This form is not addressed to this student.");
        }

        dbContext.ConsentFormResponses.Add(ConsentFormResponse.Create(form.Id, request.StudentId, parentId, request.Agreed, request.Note, now));
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

internal static class ConsentAnswers
{
    public static List<ConsentFormResponse> Latest(IEnumerable<ConsentFormResponse> all) =>
        all.GroupBy(r => (r.ConsentFormId, r.StudentId)).Select(g => g.MaxBy(r => r.RespondedAt)!).ToList();

    public static async Task<Dictionary<Guid, string>> ClassNamesAsync(
        IAppDbContext dbContext, IEnumerable<ConsentForm> forms, CancellationToken cancellationToken)
    {
        var ids = forms.Where(f => f.ClassGroupId.HasValue).Select(f => f.ClassGroupId!.Value).Distinct().ToList();
        return await dbContext.ClassGroups.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
    }
}

// --- Feedback to the center (H8) ---

public sealed record CenterFeedbackDto(
    Guid Id, string ParentName, Guid? StudentId, string? StudentName, bool IsComplaint, string Subject, CenterFeedbackStatus Status,
    DateTimeOffset CreatedAt, DateTimeOffset LastMessageAt);

public sealed record CenterFeedbackMessageDto(Guid Id, string AuthorName, bool FromCenter, string Body, DateTimeOffset SentAt);

public sealed record CenterFeedbackDetailDto(CenterFeedbackDto Feedback, IReadOnlyList<CenterFeedbackMessageDto> Messages);

/// <summary>Parents get their own; the center gets all of them.</summary>
public sealed record GetCenterFeedbackQuery(CenterFeedbackStatus? Status) : IRequest<IReadOnlyList<CenterFeedbackDto>>;

public sealed record GetCenterFeedbackDetailQuery(Guid Id) : IRequest<CenterFeedbackDetailDto>;

public sealed record CreateCenterFeedbackCommand(Guid? StudentId, bool IsComplaint, string Subject, string Body) : IRequest<Guid>;

public sealed record ReplyCenterFeedbackCommand(Guid Id, string Body) : IRequest;

public sealed record SetCenterFeedbackStatusCommand(Guid Id, CenterFeedbackStatus Status) : IRequest;

public sealed class CreateCenterFeedbackCommandValidator : AbstractValidator<CreateCenterFeedbackCommand>
{
    public CreateCenterFeedbackCommandValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
    }
}

public sealed class ReplyCenterFeedbackCommandValidator : AbstractValidator<ReplyCenterFeedbackCommand>
{
    public ReplyCenterFeedbackCommandValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
}

public sealed class SetCenterFeedbackStatusCommandValidator : AbstractValidator<SetCenterFeedbackStatusCommand>
{
    public SetCenterFeedbackStatusCommandValidator() => RuleFor(x => x.Status).IsInEnum();
}

internal sealed class CenterFeedbackHandlers(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) :
    IRequestHandler<GetCenterFeedbackQuery, IReadOnlyList<CenterFeedbackDto>>,
    IRequestHandler<GetCenterFeedbackDetailQuery, CenterFeedbackDetailDto>,
    IRequestHandler<CreateCenterFeedbackCommand, Guid>,
    IRequestHandler<ReplyCenterFeedbackCommand>,
    IRequestHandler<SetCenterFeedbackStatusCommand>
{
    private bool IsCenter => currentUser.Role == UserRole.Admin;

    private Guid UserId => currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

    public async Task<IReadOnlyList<CenterFeedbackDto>> Handle(GetCenterFeedbackQuery request, CancellationToken cancellationToken)
    {
        var query = Visible().AsNoTracking();
        if (request.Status is { } status)
        {
            query = query.Where(f => f.Status == status);
        }

        return await MapAsync(await query.OrderByDescending(f => f.LastMessageAt).Take(200).ToListAsync(cancellationToken), cancellationToken);
    }

    public async Task<CenterFeedbackDetailDto> Handle(GetCenterFeedbackDetailQuery request, CancellationToken cancellationToken)
    {
        var feedback = await FindAsync(request.Id, cancellationToken);
        var messages = await (from m in dbContext.CenterFeedbackMessages.AsNoTracking()
                              join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on m.AuthorUserId equals u.Id
                              where m.FeedbackId == feedback.Id
                              orderby m.SentAt
                              select new CenterFeedbackMessageDto(m.Id, u.FullName, m.FromCenter, m.Body, m.SentAt)).ToListAsync(cancellationToken);
        return new CenterFeedbackDetailDto((await MapAsync([feedback], cancellationToken))[0], messages);
    }

    public async Task<Guid> Handle(CreateCenterFeedbackCommand request, CancellationToken cancellationToken)
    {
        if (request.StudentId is { } studentId)
        {
            await ParentScopeHelper.RequireLinkedChildAsync(dbContext, UserId, studentId, cancellationToken);
        }

        var now = timeProvider.GetUtcNow();
        var feedback = CenterFeedback.Create(UserId, request.StudentId, request.IsComplaint, request.Subject, now);
        dbContext.CenterFeedbacks.Add(feedback);
        dbContext.CenterFeedbackMessages.Add(CenterFeedbackMessage.Create(feedback.Id, UserId, false, request.Body, now));
        await NotifyCenterAsync(feedback, now, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return feedback.Id;
    }

    public async Task Handle(ReplyCenterFeedbackCommand request, CancellationToken cancellationToken)
    {
        var feedback = await FindAsync(request.Id, cancellationToken);
        var now = timeProvider.GetUtcNow();
        dbContext.CenterFeedbackMessages.Add(CenterFeedbackMessage.Create(feedback.Id, UserId, IsCenter, request.Body, now));
        feedback.RecordMessage(IsCenter, now);
        if (IsCenter)
        {
            dbContext.Notifications.Add(Notification.Create(
                feedback.ParentUserId, NotificationType.System, "Trung tâm đã trả lời góp ý", feedback.Subject, now, "/parent/center?tab=feedback"));
        }
        else
        {
            await NotifyCenterAsync(feedback, now, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(SetCenterFeedbackStatusCommand request, CancellationToken cancellationToken)
    {
        if (!IsCenter)
        {
            throw new ForbiddenException("Only the center can change the status.");
        }

        (await FindAsync(request.Id, cancellationToken)).SetStatus(request.Status);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<CenterFeedback> Visible()
    {
        var userId = UserId;
        return IsCenter ? dbContext.CenterFeedbacks : dbContext.CenterFeedbacks.Where(f => f.ParentUserId == userId);
    }

    private async Task<CenterFeedback> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await Visible().SingleOrDefaultAsync(f => f.Id == id, cancellationToken) ?? throw NotFoundException.For<CenterFeedback>(id);

    private async Task NotifyCenterAsync(CenterFeedback feedback, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var admins = await dbContext.Users.AsNoTracking().Where(u => u.Role == UserRole.Admin && u.IsActive).Select(u => u.Id).ToListAsync(cancellationToken);
        foreach (var admin in admins)
        {
            dbContext.Notifications.Add(Notification.Create(
                admin, NotificationType.PendingApprovalAlert, feedback.IsComplaint ? "Khiếu nại từ phụ huynh" : "Góp ý từ phụ huynh",
                feedback.Subject, now, "/admin/parent-care?tab=feedback"));
        }
    }

    private async Task<List<CenterFeedbackDto>> MapAsync(List<CenterFeedback> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(r => r.ParentUserId).Concat(rows.Where(r => r.StudentId.HasValue).Select(r => r.StudentId!.Value)).Distinct().ToList();
        var names = await dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
        return rows.Select(f => new CenterFeedbackDto(
            f.Id, names.GetValueOrDefault(f.ParentUserId, string.Empty), f.StudentId, f.StudentId is { } s ? names.GetValueOrDefault(s) : null,
            f.IsComplaint, f.Subject, f.Status, f.CreatedAt, f.LastMessageAt)).ToList();
    }
}
