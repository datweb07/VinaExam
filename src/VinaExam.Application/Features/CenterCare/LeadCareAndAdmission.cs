using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CenterCare;

// --- Lead care log (A8) ---

public sealed record LeadActivityDto(Guid Id, LeadActivityKind Kind, string Content, string AuthorName, DateTimeOffset CreatedAt);

public sealed record GetLeadActivitiesQuery(Guid LeadId) : IRequest<IReadOnlyList<LeadActivityDto>>;

internal sealed class GetLeadActivitiesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetLeadActivitiesQuery, IReadOnlyList<LeadActivityDto>>
{
    public async Task<IReadOnlyList<LeadActivityDto>> Handle(GetLeadActivitiesQuery request, CancellationToken cancellationToken)
    {
        await PlacementTests.GetLeadAsync(dbContext, currentUser, request.LeadId, cancellationToken);
        return await (from a in dbContext.LeadActivities.AsNoTracking()
               join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.AuthorUserId equals u.Id
               where a.LeadId == request.LeadId
               orderby a.CreatedAt descending
               select new LeadActivityDto(a.Id, a.Kind, a.Content, u.FullName, a.CreatedAt))
            .Take(200)
            .ToListAsync(cancellationToken);
    }
}

public sealed record AddLeadActivityCommand(Guid LeadId, LeadActivityKind Kind, string Content, DateTimeOffset? NextFollowUpAt) : IRequest<Guid>;

public sealed class AddLeadActivityCommandValidator : AbstractValidator<AddLeadActivityCommand>
{
    public AddLeadActivityCommandValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
    }
}

internal sealed class AddLeadActivityCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AddLeadActivityCommand, Guid>
{
    public async Task<Guid> Handle(AddLeadActivityCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var lead = await dbContext.AdmissionLeads.SingleOrDefaultAsync(l => l.Id == request.LeadId, cancellationToken)
            ?? throw NotFoundException.For<AdmissionLead>(request.LeadId);
        currentUser.EnsureBranch(lead.BranchId);
        var activity = LeadActivity.Create(lead.Id, userId, request.Kind, request.Content, timeProvider.GetUtcNow());
        dbContext.LeadActivities.Add(activity);
        if (lead.Status != LeadStatus.Converted)
        {
            lead.UpdatePipeline(
                lead.Status == LeadStatus.New && request.Kind != LeadActivityKind.Note ? LeadStatus.Contacted : lead.Status,
                lead.InterestedCourseId, lead.TrialClassGroupId, lead.TrialScheduledAt, lead.BranchId, lead.AssignedStaffUserId,
                request.NextFollowUpAt?.ToUniversalTime(), lead.Notes, lead.LostReason);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return activity.Id;
    }
}

public sealed record LeadConversionRowDto(string Label, int Total, int Converted, int Lost, decimal ConversionPercent);

public sealed record LeadConversionReportDto(IReadOnlyList<LeadConversionRowDto> BySource, IReadOnlyList<LeadConversionRowDto> ByStaff);

public sealed record GetLeadConversionReportQuery(DateOnly? From, DateOnly? To) : IRequest<LeadConversionReportDto>;

internal sealed class GetLeadConversionReportQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetLeadConversionReportQuery, LeadConversionReportDto>
{
    public async Task<LeadConversionReportDto> Handle(GetLeadConversionReportQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AdmissionLeads.AsNoTracking();
        if (currentUser.BranchScope is { } scope)
        {
            query = query.Where(l => scope.Contains(l.BranchId!.Value));
        }

        var zone = await TenantClock.GetZoneAsync(dbContext, tenantContext, cancellationToken);
        if (request.From is { } from)
        {
            var start = TenantClock.StartOfDay(from, zone);
            query = query.Where(l => l.CreatedAt >= start);
        }

        if (request.To is { } to)
        {
            var end = TenantClock.StartOfDay(to.AddDays(1), zone);
            query = query.Where(l => l.CreatedAt < end);
        }

        var groups = await query
            .GroupBy(l => new { l.Source, l.AssignedStaffUserId })
            .Select(g => new
            {
                g.Key.Source,
                g.Key.AssignedStaffUserId,
                Total = g.Count(),
                Converted = g.Count(l => l.Status == LeadStatus.Converted),
                Lost = g.Count(l => l.Status == LeadStatus.Lost),
            })
            .ToListAsync(cancellationToken);
        var staffIds = groups.Select(g => g.AssignedStaffUserId).Where(id => id.HasValue).Distinct().ToList();
        var names = await dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => staffIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return new LeadConversionReportDto(
            Rows(groups.GroupBy(g => g.Source, g => (g.Total, g.Converted, g.Lost))),
            Rows(groups.GroupBy(
                g => g.AssignedStaffUserId is { } id ? names.GetValueOrDefault(id, string.Empty) : string.Empty,
                g => (g.Total, g.Converted, g.Lost))));

        static List<LeadConversionRowDto> Rows(IEnumerable<IGrouping<string, (int Total, int Converted, int Lost)>> source) => source
            .Select(g =>
            {
                var total = g.Sum(x => x.Total);
                var converted = g.Sum(x => x.Converted);
                return new LeadConversionRowDto(g.Key, total, converted, g.Sum(x => x.Lost), Math.Round(converted * 100m / total, 1));
            })
            .OrderByDescending(r => r.Total)
            .ToList();
    }
}

// --- Public admission page (A6) ---

public sealed record AdmissionPageSettingsDto(
    bool IsEnabled, string? Introduction, string? Address, string? Phone, bool ShowSchedule, bool ShowTeachers, bool ShowFees);

public sealed record GetAdmissionPageSettingsQuery : IRequest<AdmissionPageSettingsDto>;

internal sealed class GetAdmissionPageSettingsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetAdmissionPageSettingsQuery, AdmissionPageSettingsDto>
{
    public async Task<AdmissionPageSettingsDto> Handle(GetAdmissionPageSettingsQuery request, CancellationToken cancellationToken)
    {
        var p = await dbContext.AdmissionPages.AsNoTracking().SingleOrDefaultAsync(cancellationToken) ?? AdmissionPage.Create();
        return new AdmissionPageSettingsDto(p.IsEnabled, p.Introduction, p.Address, p.Phone, p.ShowSchedule, p.ShowTeachers, p.ShowFees);
    }
}

public sealed record UpdateAdmissionPageCommand(AdmissionPageSettingsDto Settings) : IRequest;

public sealed class UpdateAdmissionPageCommandValidator : AbstractValidator<UpdateAdmissionPageCommand>
{
    public UpdateAdmissionPageCommandValidator()
    {
        RuleFor(x => x.Settings).NotNull();
        RuleFor(x => x.Settings.Introduction).MaximumLength(4000);
        RuleFor(x => x.Settings.Address).MaximumLength(500);
        RuleFor(x => x.Settings.Phone).MaximumLength(32);
    }
}

internal sealed class UpdateAdmissionPageCommandHandler(IAppDbContext dbContext) : IRequestHandler<UpdateAdmissionPageCommand>
{
    public async Task Handle(UpdateAdmissionPageCommand request, CancellationToken cancellationToken)
    {
        var page = await dbContext.AdmissionPages.SingleOrDefaultAsync(cancellationToken);
        if (page is null)
        {
            page = AdmissionPage.Create();
            dbContext.AdmissionPages.Add(page);
        }

        var s = request.Settings;
        page.Update(s.IsEnabled, s.Introduction, s.Address, s.Phone, s.ShowSchedule, s.ShowTeachers, s.ShowFees);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record PublicSlotDto(DayOfWeek Day, string StartTime, string EndTime, string? Location);

public sealed record PublicAdmissionClassDto(
    string Name, DateOnly StartDate, DateOnly? EndDate, string? TeacherName, int SeatsLeft, IReadOnlyList<PublicSlotDto> Slots);

public sealed record PublicAdmissionCourseDto(
    Guid Id, string Name, string? Description, int TotalSessions, decimal? TuitionFee, IReadOnlyList<PublicAdmissionClassDto> Classes);

public sealed record PublicAdmissionPageDto(
    string CenterName, string? LogoUrl, string? Introduction, string? Address, string? Phone, IReadOnlyList<PublicAdmissionCourseDto> Courses);

public sealed record GetPublicAdmissionPageQuery(string Slug) : IRequest<PublicAdmissionPageDto>;

internal sealed class GetPublicAdmissionPageQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetPublicAdmissionPageQuery, PublicAdmissionPageDto>
{
    public async Task<PublicAdmissionPageDto> Handle(GetPublicAdmissionPageQuery request, CancellationToken cancellationToken)
    {
        var (tenant, page) = await PublicAdmission.OpenAsync(dbContext, tenantContext, request.Slug, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var zone = TenantClock.Zone(tenant.Timezone);
        var classes = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.IsActive && (c.Status == ClassGroupStatus.Planned || c.Status == ClassGroupStatus.Active))
            .Select(c => new
            {
                c.Id, c.CourseId, c.Name, c.StartDate, c.EndDate, c.TeacherId, c.MaxStudents,
                Enrolled = dbContext.Enrollments.Count(e => e.ClassGroupId == c.Id && e.Status == EnrollmentStatus.Active),
            })
            .OrderBy(c => c.StartDate).ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);
        var courseIds = classes.Select(c => c.CourseId).Distinct().ToList();
        var courses = await dbContext.Courses.AsNoTracking().Where(c => courseIds.Contains(c.Id)).OrderBy(c => c.Name).ToListAsync(cancellationToken);

        var teachers = new Dictionary<Guid, string>();
        if (page.ShowTeachers)
        {
            var ids = classes.Select(c => c.TeacherId).Distinct().ToList();
            teachers = await dbContext.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
        }

        ILookup<Guid, PublicSlotDto> slots = Array.Empty<(Guid, PublicSlotDto)>().ToLookup(x => x.Item1, x => x.Item2);
        if (page.ShowSchedule)
        {
            var ids = classes.Select(c => c.Id).ToList();
            var horizon = now.AddDays(28);
            slots = (await dbContext.ClassSessions.AsNoTracking()
                .Where(s => ids.Contains(s.ClassGroupId) && s.Status == ClassSessionStatus.Scheduled && s.StartsAt >= now && s.StartsAt < horizon)
                .Select(s => new { s.ClassGroupId, s.StartsAt, s.EndsAt, s.Classroom.Location })
                .ToListAsync(cancellationToken))
                .Select(s => (s.ClassGroupId, Start: TimeZoneInfo.ConvertTime(s.StartsAt, zone), End: TimeZoneInfo.ConvertTime(s.EndsAt, zone), s.Location))
                .Select(s => (s.ClassGroupId, Slot: new PublicSlotDto(
                    s.Start.DayOfWeek,
                    s.Start.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    s.End.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    s.Location)))
                .Distinct()
                .OrderBy(s => ((int)s.Slot.Day + 6) % 7).ThenBy(s => s.Slot.StartTime, StringComparer.Ordinal)
                .ToLookup(s => s.ClassGroupId, s => s.Slot);
        }

        return new PublicAdmissionPageDto(
            tenant.Name, tenant.LogoUrl, page.Introduction, page.Address, page.Phone,
            courses.Select(c => new PublicAdmissionCourseDto(
                c.Id, c.Name, c.Description, c.TotalSessions, page.ShowFees ? c.TuitionFee : null,
                classes.Where(g => g.CourseId == c.Id).Select(g => new PublicAdmissionClassDto(
                    g.Name, g.StartDate, g.EndDate, teachers.GetValueOrDefault(g.TeacherId),
                    Math.Max(0, g.MaxStudents - g.Enrolled), slots[g.Id].ToList())).ToList())).ToList());
    }
}

public sealed record SubmitPublicLeadCommand(
    string Slug, string FullName, string Phone, string? Email, Guid? CourseId, string? Message, bool AgreeToContact, string? Website)
    : IRequest;

public sealed class SubmitPublicLeadCommandValidator : AbstractValidator<SubmitPublicLeadCommand>
{
    public SubmitPublicLeadCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Phone).NotEmpty().Matches(@"^[0-9+()\-. ]{8,20}$");
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Message).MaximumLength(1000);
        RuleFor(x => x.AgreeToContact).Equal(true).WithMessage("Please agree to be contacted.");
    }
}

internal sealed class SubmitPublicLeadCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<SubmitPublicLeadCommand>
{
    public async Task Handle(SubmitPublicLeadCommand request, CancellationToken cancellationToken)
    {
        await PublicAdmission.OpenAsync(dbContext, tenantContext, request.Slug, cancellationToken);
        if (!string.IsNullOrEmpty(request.Website))
        {
            return; // Hidden field that only bots fill in.
        }

        var now = timeProvider.GetUtcNow();
        var phone = request.Phone.Trim();
        var recently = now.AddHours(-1);
        if (await dbContext.AdmissionLeads.AnyAsync(l => l.Phone == phone && l.CreatedAt >= recently, cancellationToken))
        {
            return; // A second tap must not make a second lead.
        }

        var courseId = request.CourseId is { } id && await dbContext.Courses.AnyAsync(c => c.Id == id, cancellationToken) ? id : (Guid?)null;
        dbContext.AdmissionLeads.Add(AdmissionLead.Create(
            request.FullName, phone, request.Email, "Website", courseId, nextFollowUpAt: now, notes: request.Message));
        var admins = await dbContext.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Admin && u.IsActive).Select(u => u.Id).ToListAsync(cancellationToken);
        foreach (var admin in admins)
        {
            dbContext.Notifications.Add(Notification.Create(
                admin, NotificationType.PendingApprovalAlert, "Đăng ký tư vấn mới", $"{request.FullName.Trim()} vừa đăng ký từ trang tuyển sinh.",
                now, "/admin/leads"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

internal static class PublicAdmission
{
    /// <summary>Resolves the center from the public address. A page that is switched off looks like one that does not exist.</summary>
    public static async Task<(Tenant Tenant, AdmissionPage Page)> OpenAsync(
        IAppDbContext dbContext, ITenantContext tenantContext, string slug, CancellationToken cancellationToken)
    {
        var normalized = (slug ?? string.Empty).Trim().ToLowerInvariant();
        var tenant = await dbContext.Tenants.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Slug == normalized && t.Status == TenantStatus.Active, cancellationToken)
            ?? throw new NotFoundException("This admission page is not available.");
        tenantContext.SetTenant(tenant.Id, tenant.Slug);
        var page = await dbContext.AdmissionPages.AsNoTracking().SingleOrDefaultAsync(p => p.IsEnabled, cancellationToken)
            ?? throw new NotFoundException("This admission page is not available.");
        return (tenant, page);
    }
}

internal static class TenantClock
{
    public static TimeZoneInfo Zone(string? id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id ?? string.Empty, out var zone) ? zone : TimeZoneInfo.Utc;

    public static async Task<TimeZoneInfo> GetZoneAsync(IAppDbContext dbContext, ITenantContext tenantContext, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        return Zone(await dbContext.Tenants.AsNoTracking().Where(t => t.Id == tenantId).Select(t => t.Timezone).SingleAsync(cancellationToken));
    }

    public static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }

    public static DateOnly Today(DateTimeOffset now, TimeZoneInfo zone) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
}
