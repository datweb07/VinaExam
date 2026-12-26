using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Users;

public sealed record CreateUserCommand(
    string Email,
    string FullName,
    string Password,
    UserRole Role) : IRequest<UserDto>;

internal sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");
        RuleFor(x => x.Role).IsInEnum();
    }
}

internal sealed class CreateUserCommandHandler(
    IAppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITenantContext tenantContext,
    ICurrentUser currentUser) : IRequestHandler<CreateUserCommand, UserDto>
{
    public async Task<UserDto> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        currentUser.EnsureCanManageAccount(request.Role);
        if (request.Role == UserRole.SuperAdmin)
        {
            throw new ForbiddenException("SuperAdmin accounts cannot be created inside a tenant.");
        }

        var normalizedEmail = User.NormalizeEmail(request.Email);
        var exists = await dbContext.Users
            .IncludeSoftDeletedForTenant(tenantContext)
            .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (exists)
        {
            throw new ConflictException($"A user with email '{request.Email.Trim()}' already exists.");
        }

        var user = User.Create(request.Email, request.FullName, request.Role);
        user.SetPasswordHash(passwordHasher.Hash(user, request.Password));

        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new UserDto(
            user.Id,
            user.Email,
            user.FullName,
            user.Role,
            user.IsActive,
            user.LastLoginAt,
            user.CreatedAt);
    }
}
