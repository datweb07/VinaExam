using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Operations;

public sealed record AdmissionLeadDto(
    Guid Id,
    string FullName,
    string? Email,
    string Phone,
    string Source,
    LeadStatus Status,
    Guid? InterestedCourseId,
    string? InterestedCourseName,
    Guid? TrialClassGroupId,
    string? TrialClassName,
    DateTimeOffset? TrialScheduledAt,
    Guid? BranchId,
    string? BranchName,
    Guid? AssignedStaffUserId,
    string? AssignedStaffName,
    DateTimeOffset? NextFollowUpAt,
    string? Notes,
    string? LostReason,
    Guid? ConvertedStudentId,
    DateTimeOffset? ConvertedAt,
    DateTimeOffset CreatedAt);

public sealed record GetAdmissionLeadsQuery(
    LeadStatus? Status = null,
    Guid? BranchId = null,
    string? Search = null,
    bool DueFollowUpOnly = false) : IRequest<IReadOnlyList<AdmissionLeadDto>>;

internal sealed class GetAdmissionLeadsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetAdmissionLeadsQuery, IReadOnlyList<AdmissionLeadDto>>
{
    public async Task<IReadOnlyList<AdmissionLeadDto>> Handle(
        GetAdmissionLeadsQuery request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.AdmissionLeads.AsNoTracking();
        if (currentUser.BranchScope is { } scope)
        {
            query = query.Where(l => scope.Contains(l.BranchId!.Value));
        }

        if (request.Status.HasValue)
        {
            query = query.Where(l => l.Status == request.Status.Value);
        }

        if (request.BranchId.HasValue)
        {
            query = query.Where(l => l.BranchId == request.BranchId.Value);
        }

        if (request.DueFollowUpOnly)
        {
            var now = timeProvider.GetUtcNow();
            query = query.Where(l =>
                l.NextFollowUpAt != null &&
                l.NextFollowUpAt <= now &&
                l.Status != LeadStatus.Converted &&
                l.Status != LeadStatus.Lost);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862
            query = query.Where(l =>
                l.FullName.ToLower().Contains(term) ||
                l.Phone.Contains(term) ||
                (l.Email != null && l.Email.ToLower().Contains(term)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var leads = await query
            .OrderByDescending(l => l.CreatedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        var courseIds = leads.Where(l => l.InterestedCourseId.HasValue).Select(l => l.InterestedCourseId!.Value).Distinct().ToList();
        var classIds = leads.Where(l => l.TrialClassGroupId.HasValue).Select(l => l.TrialClassGroupId!.Value).Distinct().ToList();
        var branchIds = leads.Where(l => l.BranchId.HasValue).Select(l => l.BranchId!.Value).Distinct().ToList();
        var staffIds = leads.Where(l => l.AssignedStaffUserId.HasValue).Select(l => l.AssignedStaffUserId!.Value).Distinct().ToList();

        var courses = courseIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Courses.AsNoTracking().Where(c => courseIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        var classes = classIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.ClassGroups.AsNoTracking().Where(c => classIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        var branches = branchIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Branches.AsNoTracking().Where(b => branchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.Name, cancellationToken);
        var staff = staffIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking().Where(u => staffIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return leads.Select(l => new AdmissionLeadDto(
            l.Id,
            l.FullName,
            l.Email,
            l.Phone,
            l.Source,
            l.Status,
            l.InterestedCourseId,
            l.InterestedCourseId.HasValue ? courses.GetValueOrDefault(l.InterestedCourseId.Value) : null,
            l.TrialClassGroupId,
            l.TrialClassGroupId.HasValue ? classes.GetValueOrDefault(l.TrialClassGroupId.Value) : null,
            l.TrialScheduledAt,
            l.BranchId,
            l.BranchId.HasValue ? branches.GetValueOrDefault(l.BranchId.Value) : null,
            l.AssignedStaffUserId,
            l.AssignedStaffUserId.HasValue ? staff.GetValueOrDefault(l.AssignedStaffUserId.Value) : null,
            l.NextFollowUpAt,
            l.Notes,
            l.LostReason,
            l.ConvertedStudentId,
            l.ConvertedAt,
            l.CreatedAt)).ToList();
    }
}

public sealed record CreateAdmissionLeadCommand(
    string FullName,
    string Phone,
    string? Email = null,
    string? Source = null,
    Guid? InterestedCourseId = null,
    Guid? BranchId = null,
    Guid? AssignedStaffUserId = null,
    DateTimeOffset? NextFollowUpAt = null,
    string? Notes = null) : IRequest<Guid>;

internal sealed class CreateAdmissionLeadCommandValidator : AbstractValidator<CreateAdmissionLeadCommand>
{
    public CreateAdmissionLeadCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

internal sealed class CreateAdmissionLeadCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<CreateAdmissionLeadCommand, Guid>
{
    public async Task<Guid> Handle(CreateAdmissionLeadCommand request, CancellationToken cancellationToken)
    {
        currentUser.EnsureBranch(request.BranchId);
        var lead = AdmissionLead.Create(
            request.FullName,
            request.Phone,
            request.Email,
            request.Source,
            request.InterestedCourseId,
            request.BranchId,
            request.AssignedStaffUserId,
            request.NextFollowUpAt,
            request.Notes);

        dbContext.AdmissionLeads.Add(lead);
        await dbContext.SaveChangesAsync(cancellationToken);
        return lead.Id;
    }
}

public sealed record UpdateAdmissionLeadCommand(
    Guid LeadId,
    LeadStatus Status,
    Guid? InterestedCourseId,
    Guid? TrialClassGroupId,
    DateTimeOffset? TrialScheduledAt,
    Guid? BranchId,
    Guid? AssignedStaffUserId,
    DateTimeOffset? NextFollowUpAt,
    string? Notes,
    string? LostReason) : IRequest;

internal sealed class UpdateAdmissionLeadCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<UpdateAdmissionLeadCommand>
{
    public async Task Handle(UpdateAdmissionLeadCommand request, CancellationToken cancellationToken)
    {
        currentUser.EnsureBranch(request.BranchId);
        var lead = await dbContext.AdmissionLeads
            .SingleOrDefaultAsync(l => l.Id == request.LeadId, cancellationToken)
            ?? throw NotFoundException.For<AdmissionLead>(request.LeadId);

        lead.UpdatePipeline(
            request.Status,
            request.InterestedCourseId,
            request.TrialClassGroupId,
            request.TrialScheduledAt,
            request.BranchId,
            request.AssignedStaffUserId,
            request.NextFollowUpAt,
            request.Notes,
            request.LostReason);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ConvertLeadResultDto(Guid LeadId, Guid StudentId, bool CreatedNewAccount, bool EnrolledInClass);

public sealed record ConvertLeadToStudentCommand(
    Guid LeadId,
    string? EmailOverride = null,
    Guid? EnrollClassGroupId = null,
    string? ResetBaseUrl = null) : IRequest<ConvertLeadResultDto>;

internal sealed class ConvertLeadToStudentCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ConvertLeadToStudentCommand, ConvertLeadResultDto>
{
    public async Task<ConvertLeadResultDto> Handle(ConvertLeadToStudentCommand request, CancellationToken cancellationToken)
    {
        var lead = await dbContext.AdmissionLeads
            .SingleOrDefaultAsync(l => l.Id == request.LeadId, cancellationToken)
            ?? throw NotFoundException.For<AdmissionLead>(request.LeadId);

        var email = !string.IsNullOrWhiteSpace(request.EmailOverride) ? request.EmailOverride.Trim() : lead.Email;
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new DomainException("An email address is required to convert this lead into a student account.");
        }

        var now = timeProvider.GetUtcNow();
        var normalized = User.NormalizeEmail(email);
        var existingUser = await dbContext.Users
            .IncludeSoftDeletedForTenant(tenantContext)
            .SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, cancellationToken);

        User student;
        var createdNew = false;
        if (existingUser is null)
        {
            student = User.Create(email, lead.FullName, UserRole.Student);
            dbContext.Users.Add(student);
            createdNew = true;

            var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);
            dbContext.PasswordResetTokens.Add(PasswordResetToken.Create(student.Id, tokenHash, now, now.AddHours(24)));

            var baseUrl = string.IsNullOrWhiteSpace(request.ResetBaseUrl)
                ? "http://localhost:5173/vi/reset-password"
                : request.ResetBaseUrl.TrimEnd('/');
            var link = $"{baseUrl}?token={rawToken}";

            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(
                    student.Email,
                    "Chào mừng đến với VinaExam - Thiết lập mật khẩu học viên",
                    $"<p>Xin chào <strong>{System.Net.WebUtility.HtmlEncode(student.FullName)}</strong>,</p>" +
                    $"<p>Hồ sơ học viên của bạn đã được kích hoạt. Vui lòng bấm vào liên kết sau để đặt mật khẩu (hiệu lực 24 giờ):</p>" +
                    $"<p><a href=\"{link}\">Thiết lập mật khẩu</a></p>")),
                now));
        }
        else
        {
            student = existingUser;
        }

        var enrolled = false;
        if (request.EnrollClassGroupId.HasValue)
        {
            var cls = await dbContext.ClassGroups
                .AsNoTracking()
                .SingleOrDefaultAsync(c => c.Id == request.EnrollClassGroupId.Value, cancellationToken)
                ?? throw NotFoundException.For<ClassGroup>(request.EnrollClassGroupId.Value);
            currentUser.EnsureBranch(cls.BranchId);

            var alreadyEnrolled = await dbContext.Enrollments
                .AnyAsync(e => e.ClassGroupId == cls.Id && e.StudentId == student.Id && e.Status == EnrollmentStatus.Active, cancellationToken);
            if (!alreadyEnrolled)
            {
                dbContext.Enrollments.Add(Enrollment.Create(cls.Id, student.Id, now));
                enrolled = true;
            }
        }

        lead.MarkConverted(student.Id, now);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "AdmissionLeadConverted",
            nameof(AdmissionLead),
            lead.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { StudentId = student.Id, CreatedNewAccount = createdNew, Enrolled = enrolled }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return new ConvertLeadResultDto(lead.Id, student.Id, createdNew, enrolled);
    }
}

public sealed record DeleteAdmissionLeadCommand(Guid LeadId) : IRequest;

internal sealed class DeleteAdmissionLeadCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteAdmissionLeadCommand>
{
    public async Task Handle(DeleteAdmissionLeadCommand request, CancellationToken cancellationToken)
    {
        var lead = await dbContext.AdmissionLeads
            .SingleOrDefaultAsync(l => l.Id == request.LeadId, cancellationToken)
            ?? throw NotFoundException.For<AdmissionLead>(request.LeadId);

        dbContext.AdmissionLeads.Remove(lead);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
