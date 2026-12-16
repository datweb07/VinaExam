using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.StudentPortal;

// =========================================================================
// Phase 7.2 — Student Onboarding Checklist Status & Center Contact Info
// =========================================================================

public sealed record StudentCenterContactDto(
    string CenterName,
    string? ContactEmail,
    string? ContactPhone,
    string? Address,
    string? Website);

public sealed record StudentOnboardingStatusDto(
    bool HasJoinedClass,
    bool HasConfiguredNotifications,
    bool HasLinkedParent,
    StudentCenterContactDto CenterContact);

public sealed record GetStudentOnboardingStatusQuery : IRequest<StudentOnboardingStatusDto>;

internal sealed class GetStudentOnboardingStatusQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetStudentOnboardingStatusQuery, StudentOnboardingStatusDto>
{
    public async Task<StudentOnboardingStatusDto> Handle(
        GetStudentOnboardingStatusQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        var hasJoinedClass = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.StudentId == studentId
                    && (e.Status == EnrollmentStatus.Active
                        || e.Status == EnrollmentStatus.OnHold
                        || e.Status == EnrollmentStatus.Completed),
                cancellationToken);

        var hasConfiguredNotifications = await dbContext.NotificationPreferences
            .AsNoTracking()
            .AnyAsync(p => p.UserId == studentId, cancellationToken);

        var hasLinkedParent = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .AnyAsync(l => l.StudentId == studentId, cancellationToken);

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => new
            {
                t.Name,
                t.ContactEmail,
                t.ContactPhone,
                t.Province,
                t.Website,
            })
            .FirstOrDefaultAsync(cancellationToken);

        var primaryBranchAddress = await dbContext.Branches
            .AsNoTracking()
            .Where(b => b.IsActive && !string.IsNullOrWhiteSpace(b.Address))
            .OrderBy(b => b.CreatedAt)
            .Select(b => b.Address)
            .FirstOrDefaultAsync(cancellationToken);

        var contact = new StudentCenterContactDto(
            tenant?.Name ?? "VinaExam",
            tenant?.ContactEmail,
            tenant?.ContactPhone,
            primaryBranchAddress ?? tenant?.Province,
            tenant?.Website);

        return new StudentOnboardingStatusDto(
            hasJoinedClass,
            hasConfiguredNotifications,
            hasLinkedParent,
            contact);
    }
}
