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
using VinaExam.Domain.Onboarding;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Onboarding;

public sealed record TenantInvitationDto(
    Guid Id,
    string Email,
    string? FullName,
    UserRole Role,
    Guid? ClassGroupId,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? RevokedAt,
    DateTimeOffset CreatedAt,
    string? InviteLink = null);

public sealed record ClassJoinCodeDto(
    Guid Id,
    Guid ClassGroupId,
    string Code,
    DateTimeOffset? ExpiresAt,
    int? MaxUses,
    int UsedCount,
    bool IsRevoked,
    DateTimeOffset CreatedAt);

public sealed record ParentLinkCodeDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    string Code,
    DateTimeOffset ExpiresAt);

public sealed record JoinClassResultDto(
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    EnrollmentStatus EnrollmentStatus);

public sealed record ParentLinkResultDto(
    Guid StudentId,
    string StudentName,
    string StudentEmail);

public sealed record GetInvitationsQuery : IRequest<IReadOnlyList<TenantInvitationDto>>;

internal sealed class GetInvitationsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetInvitationsQuery, IReadOnlyList<TenantInvitationDto>>
{
    public async Task<IReadOnlyList<TenantInvitationDto>> Handle(
        GetInvitationsQuery request,
        CancellationToken cancellationToken) =>
        await dbContext.TenantInvitations
            .AsNoTracking()
            .OrderByDescending(i => i.CreatedAt)
            .Take(200)
            .Select(i => new TenantInvitationDto(
                i.Id,
                i.Email,
                i.FullName,
                i.Role,
                i.ClassGroupId,
                i.ExpiresAt,
                i.AcceptedAt,
                i.RevokedAt,
                i.CreatedAt,
                null))
            .ToListAsync(cancellationToken);
}

public sealed record CreateInvitationCommand(
    string Email,
    string? FullName,
    UserRole Role,
    Guid? ClassGroupId = null,
    int ExpiresInDays = 7,
    string? PublicBaseUrl = null) : IRequest<TenantInvitationDto>;

internal sealed class CreateInvitationCommandValidator : AbstractValidator<CreateInvitationCommand>
{
    public CreateInvitationCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FullName).MaximumLength(200);
        RuleFor(x => x.Role).IsInEnum().NotEqual(UserRole.SuperAdmin);
        RuleFor(x => x.ExpiresInDays).InclusiveBetween(1, 30);
    }
}

internal sealed class CreateInvitationCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<CreateInvitationCommand, TenantInvitationDto>
{
    public async Task<TenantInvitationDto> Handle(CreateInvitationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.Role == UserRole.Teacher && request.Role is UserRole.Admin or UserRole.Teacher)
        {
            throw new ForbiddenException("Teachers can only invite Students or Parents.");
        }

        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        var currentUserCount = await dbContext.Users.CountAsync(cancellationToken);
        if (currentUserCount >= tenant.MaxUsers)
        {
            throw new DomainException($"Organization user limit ({tenant.MaxUsers}) has been reached.");
        }

        var normalizedEmail = User.NormalizeEmail(request.Email);
        var userExists = await dbContext.Users
            .IncludeSoftDeletedForTenant(tenantContext)
            .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (userExists)
        {
            throw new ConflictException($"A user with email '{request.Email.Trim()}' already exists in this organization.");
        }

        if (request.ClassGroupId.HasValue)
        {
            var classExists = await dbContext.ClassGroups.AnyAsync(c => c.Id == request.ClassGroupId.Value, cancellationToken);
            if (!classExists)
            {
                throw NotFoundException.For<ClassGroup>(request.ClassGroupId.Value);
            }
        }

        var now = timeProvider.GetUtcNow();
        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);

        var invitation = TenantInvitation.Create(
            request.Email,
            request.FullName,
            request.Role,
            tokenHash,
            now,
            now.AddDays(request.ExpiresInDays),
            currentUser.UserId,
            request.ClassGroupId);

        dbContext.TenantInvitations.Add(invitation);

        var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
            ? "http://localhost:5173"
            : request.PublicBaseUrl.TrimEnd('/');
        var inviteLink = string.Equals(tenant.Slug, Tenant.DefaultTenantSlug, StringComparison.OrdinalIgnoreCase)
            ? $"{baseUrl}/{tenant.DefaultLocale}/accept-invite?token={rawToken}"
            : $"{baseUrl}/t/{tenant.Slug}/{tenant.DefaultLocale}/accept-invite?token={rawToken}";

        var emailPayload = new EmailOutboxPayload(
            invitation.Email,
            $"[{tenant.Name}] Lời mời tham gia / Invitation to join {tenant.Name}",
            $"<p>Xin chào {System.Net.WebUtility.HtmlEncode(invitation.FullName ?? invitation.Email)},</p>" +
            $"<p>Bạn được mời tham gia <strong>{System.Net.WebUtility.HtmlEncode(tenant.Name)}</strong> với vai trò <strong>{invitation.Role}</strong>.</p>" +
            $"<p>Nhấn vào liên kết sau để đặt mật khẩu và kích hoạt tài khoản ngay:</p>" +
            $"<p><a href=\"{inviteLink}\">{inviteLink}</a></p>");

        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(emailPayload),
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new TenantInvitationDto(
            invitation.Id,
            invitation.Email,
            invitation.FullName,
            invitation.Role,
            invitation.ClassGroupId,
            invitation.ExpiresAt,
            invitation.AcceptedAt,
            invitation.RevokedAt,
            invitation.CreatedAt,
            inviteLink);
    }
}

public sealed record RevokeInvitationCommand(Guid InvitationId) : IRequest;

internal sealed class RevokeInvitationCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<RevokeInvitationCommand>
{
    public async Task Handle(RevokeInvitationCommand request, CancellationToken cancellationToken)
    {
        var invitation = await dbContext.TenantInvitations
            .SingleOrDefaultAsync(i => i.Id == request.InvitationId, cancellationToken)
            ?? throw NotFoundException.For<TenantInvitation>(request.InvitationId);

        invitation.Revoke(timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record AcceptInvitationCommand(string Token, string? FullName, string Password) : IRequest<AuthResponse>;

internal sealed class AcceptInvitationCommandValidator : AbstractValidator<AcceptInvitationCommand>
{
    public AcceptInvitationCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(256);
        RuleFor(x => x.FullName).MaximumLength(200);
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");
    }
}

internal sealed class AcceptInvitationCommandHandler(
    IAppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<AcceptInvitationCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(AcceptInvitationCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(request.Token.Trim());

        TenantInvitation? invitation;
        using (tenantContext.BeginBypassScope("Invitation lookup by SHA-256 token hash"))
        {
            invitation = await dbContext.TenantInvitations
                .SingleOrDefaultAsync(i => i.TokenHash == tokenHash, cancellationToken);
        }

        if (invitation is null || !invitation.IsActive(now))
        {
            throw new DomainException("Invitation token is invalid, expired, or has already been used.");
        }

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == invitation.TenantId, cancellationToken);
        if (tenant is null || !tenant.IsActive)
        {
            throw new DomainException("This organization is currently unavailable.");
        }

        tenantContext.SetTenant(tenant.Id, tenant.Slug);

        var currentUserCount = await dbContext.Users.CountAsync(cancellationToken);
        if (currentUserCount >= tenant.MaxUsers)
        {
            throw new DomainException($"Organization user limit ({tenant.MaxUsers}) has been reached.");
        }

        var exists = await dbContext.Users
            .IncludeSoftDeletedForTenant(tenantContext)
            .AnyAsync(u => u.NormalizedEmail == invitation.NormalizedEmail, cancellationToken);
        if (exists)
        {
            throw new ConflictException("An account with this email already exists in this organization.");
        }

        var fullName = !string.IsNullOrWhiteSpace(request.FullName)
            ? request.FullName.Trim()
            : invitation.FullName ?? invitation.Email.Split('@')[0];

        var user = User.Create(invitation.Email, fullName, invitation.Role);
        user.SetPasswordHash(passwordHasher.Hash(user, request.Password));
        user.RecordSuccessfulLogin(now);
        dbContext.Users.Add(user);

        invitation.MarkAccepted(now);

        if (invitation.ClassGroupId.HasValue && user.Role == UserRole.Student)
        {
            var classGroup = await dbContext.ClassGroups
                .AsNoTracking()
                .SingleOrDefaultAsync(c => c.Id == invitation.ClassGroupId.Value, cancellationToken);
            if (classGroup is not null)
            {
                var activeCount = await dbContext.Enrollments.CountAsync(
                    e => e.ClassGroupId == classGroup.Id && e.Status == EnrollmentStatus.Active,
                    cancellationToken);
                var enrollment = activeCount >= classGroup.MaxStudents
                    ? Enrollment.CreateWaitlisted(classGroup.Id, user.Id, now)
                    : Enrollment.Create(classGroup.Id, user.Id, now);
                dbContext.Enrollments.Add(enrollment);
            }
        }

        var refreshToken = tokenService.GenerateRefreshToken();
        dbContext.RefreshTokens.Add(RefreshToken.Create(
            user.Id,
            refreshToken.TokenHash,
            Guid.NewGuid(),
            now,
            refreshToken.ExpiresAt,
            currentUser.IpAddress));

        dbContext.AuditLogs.Add(AuditLog.Create(
            user.Id,
            user.Email,
            "InvitationAccepted",
            nameof(TenantInvitation),
            invitation.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { user.Email, user.Role, invitation.ClassGroupId }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        var accessToken = tokenService.GenerateAccessToken(user, tenant.Slug);
        return new AuthResponse(
            accessToken.Token,
            accessToken.ExpiresAt,
            refreshToken.RawToken,
            refreshToken.ExpiresAt,
            new AuthUserDto(user.Id, user.Email, user.FullName, user.Role, user.AvatarUrl, user.TenantId, tenant.Slug));
    }
}

public sealed record GetClassJoinCodesQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<ClassJoinCodeDto>>;

internal sealed class GetClassJoinCodesQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetClassJoinCodesQuery, IReadOnlyList<ClassJoinCodeDto>>
{
    public async Task<IReadOnlyList<ClassJoinCodeDto>> Handle(
        GetClassJoinCodesQuery request,
        CancellationToken cancellationToken) =>
        await dbContext.ClassJoinCodes
            .AsNoTracking()
            .Where(c => c.ClassGroupId == request.ClassGroupId)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new ClassJoinCodeDto(
                c.Id,
                c.ClassGroupId,
                c.Code,
                c.ExpiresAt,
                c.MaxUses,
                c.UsedCount,
                c.IsRevoked,
                c.CreatedAt))
            .ToListAsync(cancellationToken);
}

public sealed record CreateClassJoinCodeCommand(
    Guid ClassGroupId,
    int? ExpiresInDays = 14,
    int? MaxUses = null) : IRequest<ClassJoinCodeDto>;

internal sealed class CreateClassJoinCodeCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<CreateClassJoinCodeCommand, ClassJoinCodeDto>
{
    public async Task<ClassJoinCodeDto> Handle(CreateClassJoinCodeCommand request, CancellationToken cancellationToken)
    {
        var exists = await dbContext.ClassGroups.AnyAsync(c => c.Id == request.ClassGroupId, cancellationToken);
        if (!exists)
        {
            throw NotFoundException.For<ClassGroup>(request.ClassGroupId);
        }

        var now = timeProvider.GetUtcNow();
        DateTimeOffset? expiresAt = request.ExpiresInDays.HasValue && request.ExpiresInDays.Value > 0
            ? now.AddDays(request.ExpiresInDays.Value)
            : null;

        var joinCode = ClassJoinCode.Create(request.ClassGroupId, now, expiresAt, request.MaxUses);
        dbContext.ClassJoinCodes.Add(joinCode);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClassJoinCodeDto(
            joinCode.Id,
            joinCode.ClassGroupId,
            joinCode.Code,
            joinCode.ExpiresAt,
            joinCode.MaxUses,
            joinCode.UsedCount,
            joinCode.IsRevoked,
            joinCode.CreatedAt);
    }
}

public sealed record RevokeClassJoinCodeCommand(Guid JoinCodeId) : IRequest;

internal sealed class RevokeClassJoinCodeCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<RevokeClassJoinCodeCommand>
{
    public async Task Handle(RevokeClassJoinCodeCommand request, CancellationToken cancellationToken)
    {
        var code = await dbContext.ClassJoinCodes
            .SingleOrDefaultAsync(c => c.Id == request.JoinCodeId, cancellationToken)
            ?? throw NotFoundException.For<ClassJoinCode>(request.JoinCodeId);

        code.Revoke();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record RedeemClassJoinCodeCommand(string Code) : IRequest<JoinClassResultDto>;

internal sealed class RedeemClassJoinCodeCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RedeemClassJoinCodeCommand, JoinClassResultDto>
{
    public async Task<JoinClassResultDto> Handle(RedeemClassJoinCodeCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var normalizedCode = request.Code.Trim().ToUpperInvariant();

        var joinCode = await dbContext.ClassJoinCodes
            .SingleOrDefaultAsync(c => c.Code == normalizedCode, cancellationToken)
            ?? throw new NotFoundException($"Class join code '{normalizedCode}' was not found.");

        var now = timeProvider.GetUtcNow();
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == joinCode.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(joinCode.ClassGroupId);

        var existingEnrollment = await dbContext.Enrollments
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.ClassGroupId == classGroup.Id && e.StudentId == studentId, cancellationToken);
        if (existingEnrollment is not null)
        {
            return new JoinClassResultDto(classGroup.Id, classGroup.Code, classGroup.Name, existingEnrollment.Status);
        }

        joinCode.Redeem(now);

        var activeCount = await dbContext.Enrollments.CountAsync(
            e => e.ClassGroupId == classGroup.Id && e.Status == EnrollmentStatus.Active,
            cancellationToken);

        var enrollment = activeCount >= classGroup.MaxStudents
            ? Enrollment.CreateWaitlisted(classGroup.Id, studentId, now)
            : Enrollment.Create(classGroup.Id, studentId, now);

        dbContext.Enrollments.Add(enrollment);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new JoinClassResultDto(classGroup.Id, classGroup.Code, classGroup.Name, enrollment.Status);
    }
}

public sealed record CreateParentLinkCodeCommand(Guid StudentId, int ExpiresInDays = 7) : IRequest<ParentLinkCodeDto>;

internal sealed class CreateParentLinkCodeCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<CreateParentLinkCodeCommand, ParentLinkCodeDto>
{
    public async Task<ParentLinkCodeDto> Handle(CreateParentLinkCodeCommand request, CancellationToken cancellationToken)
    {
        var student = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.StudentId && u.Role == UserRole.Student, cancellationToken)
            ?? throw new NotFoundException($"Student '{request.StudentId}' was not found.");

        var now = timeProvider.GetUtcNow();
        var linkCode = ParentLinkCode.Create(student.Id, now, now.AddDays(Math.Clamp(request.ExpiresInDays, 1, 30)));
        dbContext.ParentLinkCodes.Add(linkCode);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ParentLinkCodeDto(linkCode.Id, student.Id, student.FullName, linkCode.Code, linkCode.ExpiresAt);
    }
}

public sealed record RedeemParentLinkCodeCommand(string Code) : IRequest<ParentLinkResultDto>;

internal sealed class RedeemParentLinkCodeCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RedeemParentLinkCodeCommand, ParentLinkResultDto>
{
    public async Task<ParentLinkResultDto> Handle(RedeemParentLinkCodeCommand request, CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var normalizedCode = request.Code.Trim().ToUpperInvariant();

        var linkCode = await dbContext.ParentLinkCodes
            .SingleOrDefaultAsync(c => c.Code == normalizedCode, cancellationToken)
            ?? throw new NotFoundException($"Parent link code '{normalizedCode}' was not found.");

        var now = timeProvider.GetUtcNow();
        linkCode.MarkUsed(parentId, now);

        var student = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == linkCode.StudentId, cancellationToken)
            ?? throw NotFoundException.For<User>(linkCode.StudentId);

        var alreadyLinked = await dbContext.ParentStudentLinks.AnyAsync(
            l => l.ParentId == parentId && l.StudentId == student.Id,
            cancellationToken);
        if (!alreadyLinked)
        {
            dbContext.ParentStudentLinks.Add(ParentStudentLink.Create(parentId, student.Id, "Phụ huynh"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new ParentLinkResultDto(student.Id, student.FullName, student.Email);
    }
}
