using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Users;

// --- 1. Update User Profile (Admin) ---

public sealed record UpdateUserProfileByAdminCommand(Guid UserId, string FullName) : IRequest<UserDto>;

internal sealed class UpdateUserProfileByAdminCommandValidator : AbstractValidator<UpdateUserProfileByAdminCommand>
{
    public UpdateUserProfileByAdminCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
    }
}

internal sealed class UpdateUserProfileByAdminCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpdateUserProfileByAdminCommand, UserDto>
{
    public async Task<UserDto> Handle(UpdateUserProfileByAdminCommand request, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw NotFoundException.For<User>(request.UserId);

        user.UpdateProfile(request.FullName);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new UserDto(
            user.Id,
            user.Email,
            user.FullName,
            user.Role,
            user.IsActive,
            user.LastLoginAt,
            user.CreatedAt,
            user.TwoFactorEnabled);
    }
}

// --- 2. Change User Role (blocks demoting sole active Admin; revokes Google login when promoting to Admin) ---

public sealed record ChangeUserRoleCommand(Guid UserId, UserRole NewRole, string Reason) : IRequest<UserDto>;

internal sealed class ChangeUserRoleCommandValidator : AbstractValidator<ChangeUserRoleCommand>
{
    public ChangeUserRoleCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.NewRole).IsInEnum();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class ChangeUserRoleCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ChangeUserRoleCommand, UserDto>
{
    public async Task<UserDto> Handle(ChangeUserRoleCommand request, CancellationToken cancellationToken)
    {
        if (request.NewRole == UserRole.SuperAdmin)
        {
            throw new ForbiddenException("Cannot assign SuperAdmin role inside a tenant.");
        }

        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw NotFoundException.For<User>(request.UserId);

        var oldRole = user.Role;
        if (oldRole == request.NewRole)
        {
            return new UserDto(
                user.Id, user.Email, user.FullName, user.Role,
                user.IsActive, user.LastLoginAt, user.CreatedAt, user.TwoFactorEnabled);
        }

        if (oldRole == UserRole.Admin && request.NewRole != UserRole.Admin)
        {
            var otherActiveAdmins = await dbContext.Users
                .CountAsync(u => u.Id != user.Id && u.Role == UserRole.Admin && u.IsActive, cancellationToken);
            if (otherActiveAdmins == 0)
            {
                throw new DomainException(
                    "Cannot change the role of the only active Admin in this organization.",
                    ErrorCodes.LastAdminCannotBeModified);
            }
        }

        var now = timeProvider.GetUtcNow();
        user.SetRole(request.NewRole);

        // Per google-login.md: Admins must never have Google login linked.
        var revokedExternalLogins = 0;
        if (request.NewRole == UserRole.Admin)
        {
            var links = await dbContext.UserExternalLogins
                .Where(l => l.UserId == user.Id)
                .ToListAsync(cancellationToken);
            if (links.Count > 0)
            {
                dbContext.UserExternalLogins.RemoveRange(links);
                revokedExternalLogins = links.Count;
            }
        }

        // Revoke active sessions so JWT role claims refresh immediately.
        await dbContext.RefreshTokens
            .Where(t => t.UserId == user.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "UserRoleChanged",
            nameof(User),
            user.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { Role = oldRole.ToString() }),
            newValues: JsonSerializer.Serialize(new
            {
                Role = request.NewRole.ToString(),
                Reason = request.Reason.Trim(),
                RevokedGoogleLinks = revokedExternalLogins,
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        dbContext.Notifications.Add(Notification.Create(
            user.Id,
            NotificationType.System,
            "Cập nhật vai trò tài khoản",
            $"Vai trò của bạn đã được thay đổi từ {oldRole} sang {request.NewRole}. Lý do: {request.Reason.Trim()}",
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new UserDto(
            user.Id, user.Email, user.FullName, user.Role,
            user.IsActive, user.LastLoginAt, user.CreatedAt, user.TwoFactorEnabled);
    }
}

// --- 3. Admin Send Password Reset Link (never exposes password) ---

public sealed record AdminSendPasswordResetCommand(Guid UserId, string? ResetBaseUrl = null) : IRequest;

internal sealed class AdminSendPasswordResetCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AdminSendPasswordResetCommand>
{
    public async Task Handle(AdminSendPasswordResetCommand request, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw NotFoundException.For<User>(request.UserId);

        var now = timeProvider.GetUtcNow();
        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);

        dbContext.PasswordResetTokens.Add(PasswordResetToken.Create(user.Id, tokenHash, now, now.AddMinutes(30)));

        var baseUrl = string.IsNullOrWhiteSpace(request.ResetBaseUrl)
            ? "http://localhost:5173/vi/reset-password"
            : request.ResetBaseUrl.TrimEnd('/');
        var resetLink = $"{baseUrl}?token={rawToken}";

        var payload = new EmailOutboxPayload(
            user.Email,
            "VinaExam - Đặt lại mật khẩu theo yêu cầu quản trị viên",
            $"<p>Xin chào <strong>{System.Net.WebUtility.HtmlEncode(user.FullName)}</strong>,</p>" +
            $"<p>Quản trị viên trung tâm đã gửi liên kết đặt lại mật khẩu cho tài khoản của bạn (hiệu lực 30 phút):</p>" +
            $"<p><a href=\"{resetLink}\">Đặt lại mật khẩu</a></p>");

        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(payload),
            now));

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "AdminPasswordResetSent",
            nameof(User),
            user.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { TargetUserId = user.Id }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 4. Force Logout User (Revoke all sessions) ---

public sealed record ForceLogoutUserCommand(Guid UserId) : IRequest<int>;

internal sealed class ForceLogoutUserCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ForceLogoutUserCommand, int>
{
    public async Task<int> Handle(ForceLogoutUserCommand request, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Users.AsNoTracking().AnyAsync(u => u.Id == request.UserId, cancellationToken);
        if (!exists)
        {
            throw NotFoundException.For<User>(request.UserId);
        }

        var now = timeProvider.GetUtcNow();
        var revoked = await dbContext.RefreshTokens
            .Where(t => t.UserId == request.UserId && t.RevokedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "UserForceLoggedOut",
            nameof(User),
            request.UserId.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { RevokedSessions = revoked }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return revoked;
    }
}

// --- 5. Admin Disable 2FA (lost device recovery) ---

public sealed record AdminDisableUserTwoFactorCommand(Guid UserId, string Reason) : IRequest;

internal sealed class AdminDisableUserTwoFactorCommandValidator : AbstractValidator<AdminDisableUserTwoFactorCommand>
{
    public AdminDisableUserTwoFactorCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class AdminDisableUserTwoFactorCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AdminDisableUserTwoFactorCommand>
{
    public async Task Handle(AdminDisableUserTwoFactorCommand request, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw NotFoundException.For<User>(request.UserId);

        if (!user.TwoFactorEnabled)
        {
            throw new DomainException("Two-factor authentication is not enabled for this account.");
        }

        var now = timeProvider.GetUtcNow();
        user.DisableTwoFactor();

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "AdminDisabledTwoFactor",
            nameof(User),
            user.Id.ToString(),
            oldValues: "{\"TwoFactorEnabled\":true}",
            newValues: JsonSerializer.Serialize(new { TwoFactorEnabled = false, Reason = request.Reason.Trim() }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        dbContext.Notifications.Add(Notification.Create(
            user.Id,
            NotificationType.System,
            "Xác thực 2 lớp (2FA) đã được tắt bởi quản trị viên",
            $"Quản trị viên đã tắt 2FA cho tài khoản của bạn. Lý do: {request.Reason.Trim()}. Hãy thiết lập lại 2FA khi có thiết bị mới.",
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 6. Soft Delete User (with sole-Admin & unsettled-accounting guards; restorable via Recycle Bin) ---

public sealed record SoftDeleteUserCommand(Guid UserId, string Reason) : IRequest;

internal sealed class SoftDeleteUserCommandValidator : AbstractValidator<SoftDeleteUserCommand>
{
    public SoftDeleteUserCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class SoftDeleteUserCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SoftDeleteUserCommand>
{
    public async Task Handle(SoftDeleteUserCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId == request.UserId)
        {
            throw new DomainException("You cannot delete your own account from user management.");
        }

        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw NotFoundException.For<User>(request.UserId);

        if (user.Role == UserRole.Admin)
        {
            var otherActiveAdmins = await dbContext.Users
                .CountAsync(u => u.Id != user.Id && u.Role == UserRole.Admin && u.IsActive, cancellationToken);
            if (otherActiveAdmins == 0)
            {
                throw new DomainException(
                    "Cannot delete the only active Admin in this organization.",
                    ErrorCodes.LastAdminCannotBeModified);
            }
        }

        // Guard: block soft-delete if unsettled tuition invoices or pending refund requests exist.
        var hasUnsettledInvoices = await dbContext.Invoices
            .AsNoTracking()
            .AnyAsync(
                i => i.StudentId == user.Id &&
                     (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid || i.Status == InvoiceStatus.Overdue),
                cancellationToken);

        var hasPendingRefunds = await (
            from r in dbContext.RefundApprovalRequests.AsNoTracking()
            join i in dbContext.Invoices.AsNoTracking() on r.InvoiceId equals i.Id
            where i.StudentId == user.Id && r.Status == RefundRequestStatus.Pending
            select r.Id).AnyAsync(cancellationToken);

        if (hasUnsettledInvoices || hasPendingRefunds)
        {
            throw new DomainException(
                "Cannot delete this user because they have unsettled invoices or pending refund requests. Settle or cancel them first.",
                ErrorCodes.UserHasUnsettledAccounting);
        }

        var now = timeProvider.GetUtcNow();
        user.Suspend(request.Reason);

        await dbContext.RefreshTokens
            .Where(t => t.UserId == user.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

        dbContext.Users.Remove(user);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "UserSoftDeleted",
            nameof(User),
            user.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { user.Email, user.FullName, Role = user.Role.ToString() }),
            newValues: JsonSerializer.Serialize(new { IsDeleted = true, Reason = request.Reason.Trim() }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 7. View & Revoke Active Sessions of a User ---

public sealed record GetUserActiveSessionsQuery(Guid UserId) : IRequest<IReadOnlyList<UserActiveSessionDto>>;

internal sealed class GetUserActiveSessionsQueryHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<GetUserActiveSessionsQuery, IReadOnlyList<UserActiveSessionDto>>
{
    public async Task<IReadOnlyList<UserActiveSessionDto>> Handle(
        GetUserActiveSessionsQuery request,
        CancellationToken cancellationToken)
    {
        var exists = await dbContext.Users.AsNoTracking().AnyAsync(u => u.Id == request.UserId, cancellationToken);
        if (!exists)
        {
            throw NotFoundException.For<User>(request.UserId);
        }

        var now = timeProvider.GetUtcNow();
        return await dbContext.RefreshTokens
            .AsNoTracking()
            .Where(t => t.UserId == request.UserId && t.RevokedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new UserActiveSessionDto(t.Id, t.CreatedByIp, t.CreatedAt, t.ExpiresAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record AdminRevokeUserSessionCommand(Guid UserId, Guid SessionId) : IRequest;

internal sealed class AdminRevokeUserSessionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AdminRevokeUserSessionCommand>
{
    public async Task Handle(AdminRevokeUserSessionCommand request, CancellationToken cancellationToken)
    {
        var token = await dbContext.RefreshTokens
            .SingleOrDefaultAsync(t => t.Id == request.SessionId && t.UserId == request.UserId, cancellationToken)
            ?? throw NotFoundException.For<RefreshToken>(request.SessionId);

        if (token.RevokedAt is null)
        {
            token.Revoke(timeProvider.GetUtcNow(), currentUser.IpAddress, "Revoked by administrator.");
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}

// --- 8. Bulk User Actions (Suspend / Unsuspend / EnrollToClass) ---

public enum BulkUserActionType
{
    Suspend = 1,
    Unsuspend = 2,
    EnrollToClass = 3,
}

public sealed record BulkUserActionResultDto(int SucceededCount, int SkippedCount, IReadOnlyList<string> Notes);

public sealed record BulkUserActionCommand(
    IReadOnlyList<Guid> UserIds,
    BulkUserActionType Action,
    string? Reason = null,
    Guid? ClassGroupId = null) : IRequest<BulkUserActionResultDto>;

internal sealed class BulkUserActionCommandValidator : AbstractValidator<BulkUserActionCommand>
{
    public BulkUserActionCommandValidator()
    {
        RuleFor(x => x.UserIds).NotEmpty().Must(ids => ids.Count <= 200).WithMessage("Maximum 200 users per bulk action.");
        RuleFor(x => x.Action).IsInEnum();
    }
}

internal sealed class BulkUserActionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<BulkUserActionCommand, BulkUserActionResultDto>
{
    public async Task<BulkUserActionResultDto> Handle(BulkUserActionCommand request, CancellationToken cancellationToken)
    {
        var ids = request.UserIds.Distinct().ToList();
        var users = await dbContext.Users
            .Where(u => ids.Contains(u.Id))
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var succeeded = 0;
        var skipped = 0;
        var notes = new List<string>();

        if (request.Action == BulkUserActionType.Suspend)
        {
            var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Suspended by administrator." : request.Reason.Trim();
            var activeAdminIds = (await dbContext.Users
                .AsNoTracking()
                .Where(u => u.Role == UserRole.Admin && u.IsActive)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken)).ToHashSet();

            var suspendedIds = new List<Guid>();
            foreach (var u in users)
            {
                if (u.Id == currentUser.UserId)
                {
                    skipped++;
                    notes.Add($"Skipped {u.Email}: cannot suspend your own account.");
                    continue;
                }

                if (u.Role == UserRole.Admin && activeAdminIds.Count <= 1 && activeAdminIds.Contains(u.Id))
                {
                    skipped++;
                    notes.Add($"Skipped {u.Email}: last active Admin.");
                    continue;
                }

                u.Suspend(reason);
                activeAdminIds.Remove(u.Id);
                suspendedIds.Add(u.Id);
                succeeded++;
            }

            if (suspendedIds.Count > 0)
            {
                await dbContext.RefreshTokens
                    .Where(t => suspendedIds.Contains(t.UserId) && t.RevokedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
            }
        }
        else if (request.Action == BulkUserActionType.Unsuspend)
        {
            foreach (var u in users)
            {
                if (!u.IsActive)
                {
                    u.Unsuspend();
                    succeeded++;
                }
                else
                {
                    skipped++;
                }
            }
        }
        else if (request.Action == BulkUserActionType.EnrollToClass)
        {
            if (!request.ClassGroupId.HasValue)
            {
                throw new DomainException("ClassGroupId is required for EnrollToClass bulk action.");
            }

            var cls = await dbContext.ClassGroups
                .AsNoTracking()
                .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId.Value, cancellationToken)
                ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId.Value);

            var existingActive = (await dbContext.Enrollments
                .AsNoTracking()
                .Where(e => e.ClassGroupId == cls.Id && e.Status == EnrollmentStatus.Active)
                .Select(e => e.StudentId)
                .ToListAsync(cancellationToken)).ToHashSet();

            var currentCount = existingActive.Count;
            foreach (var u in users)
            {
                if (u.Role != UserRole.Student || existingActive.Contains(u.Id))
                {
                    skipped++;
                    continue;
                }

                if (currentCount >= cls.MaxStudents)
                {
                    skipped++;
                    notes.Add($"Skipped {u.Email}: class '{cls.Name}' reached capacity ({cls.MaxStudents}).");
                    continue;
                }

                dbContext.Enrollments.Add(Enrollment.Create(cls.Id, u.Id, now));
                existingActive.Add(u.Id);
                currentCount++;
                succeeded++;
            }
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            $"BulkUserAction:{request.Action}",
            nameof(User),
            "bulk",
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { request.Action, Requested = ids.Count, Succeeded = succeeded, Skipped = skipped }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return new BulkUserActionResultDto(succeeded, skipped, notes);
    }
}
