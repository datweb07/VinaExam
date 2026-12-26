using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.CenterCare;

// AverageRating: Null, like the breakdown and comments, until enough students have answered.
// RatingCounts: Number of answers for 1 to 5 stars.
public sealed record ClassSurveyReportDto(
    Guid ClassGroupId,
    string ClassName,
    string TeacherName,
    int Responses,
    int ActiveStudents,
    double? AverageRating,
    IReadOnlyList<int>? RatingCounts,
    IReadOnlyList<string>? Comments);

public sealed record ClassSurveyReportResult(int MinimumResponses, IReadOnlyList<ClassSurveyReportDto> Classes);

public sealed record GetClassSurveyReportQuery(Guid? AcademicTermId = null) : IRequest<ClassSurveyReportResult>;

internal sealed class GetClassSurveyReportQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetClassSurveyReportQuery, ClassSurveyReportResult>
{
    /// <summary>Below this, a rating or comment could be traced to one student by elimination.</summary>
    internal const int MinimumResponses = 5;

    public async Task<ClassSurveyReportResult> Handle(GetClassSurveyReportQuery request, CancellationToken cancellationToken)
    {
        var classes = dbContext.ClassGroups.AsNoTracking();
        if (currentUser.BranchScope is { } scope)
        {
            classes = classes.Where(c => c.BranchId != null && scope.Contains(c.BranchId.Value));
        }

        if (request.AcademicTermId.HasValue)
        {
            classes = classes.Where(c => c.AcademicTermId == request.AcademicTermId.Value);
        }

        var rows = await (
            from c in classes
            join u in dbContext.Users.AsNoTracking() on c.TeacherId equals u.Id into teachers
            from teacher in teachers.DefaultIfEmpty()
            where dbContext.ClassFeedbackSurveys.Any(s => s.ClassGroupId == c.Id)
            select new { c.Id, c.Name, Teacher = teacher.FullName, Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active) })
            .ToListAsync(cancellationToken);
        var ids = rows.Select(r => r.Id).ToList();
        var answers = (await dbContext.ClassFeedbackSurveys.AsNoTracking()
                .Where(s => ids.Contains(s.ClassGroupId))
                .Select(s => new { s.ClassGroupId, s.Rating, s.Comment })
                .ToListAsync(cancellationToken))
            .ToLookup(s => s.ClassGroupId);

        return new ClassSurveyReportResult(MinimumResponses, rows
            .Select(r =>
            {
                var own = answers[r.Id].ToList();
                var isOpen = own.Count >= MinimumResponses;
                return new ClassSurveyReportDto(
                    r.Id,
                    r.Name,
                    r.Teacher ?? string.Empty,
                    own.Count,
                    r.Active,
                    isOpen ? Math.Round(own.Average(a => a.Rating), 1) : null,
                    isOpen ? Enumerable.Range(1, 5).Select(star => own.Count(a => a.Rating == star)).ToList() : null,
                    // Sorted by text, not time: the order of arrival would hint at who wrote what.
                    isOpen ? own.Where(a => a.Comment != null).Select(a => a.Comment!).Order(StringComparer.Ordinal).ToList() : null);
            })
            .OrderBy(r => r.AverageRating ?? double.MaxValue)
            .ThenBy(r => r.ClassName, StringComparer.Ordinal)
            .ToList());
    }
}

public sealed record RoomUsageDto(
    Guid ClassroomId, string Code, string Name, string? BranchName, int Capacity, int Sessions, double BookedHours, double UsagePercent, double? AverageFillPercent);

public sealed record RoomUsageReportDto(double OpenHoursPerRoom, IReadOnlyList<RoomUsageDto> Rooms);

public sealed record GetRoomUsageQuery(DateOnly From, DateOnly To, int OpenHoursPerDay = 12) : IRequest<RoomUsageReportDto>;

internal sealed class GetRoomUsageQueryValidator : AbstractValidator<GetRoomUsageQuery>
{
    public GetRoomUsageQueryValidator()
    {
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From);
        RuleFor(x => x).Must(x => x.To.DayNumber - x.From.DayNumber <= 366).WithMessage("Choose a period of at most one year.").OverridePropertyName("To");
        RuleFor(x => x.OpenHoursPerDay).InclusiveBetween(1, 24);
    }
}

internal sealed class GetRoomUsageQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser, ITenantContext tenantContext)
    : IRequestHandler<GetRoomUsageQuery, RoomUsageReportDto>
{
    public async Task<RoomUsageReportDto> Handle(GetRoomUsageQuery request, CancellationToken cancellationToken)
    {
        var zone = await TenantClock.GetZoneAsync(dbContext, tenantContext, cancellationToken);
        var from = TenantClock.StartOfDay(request.From, zone);
        var to = TenantClock.StartOfDay(request.To.AddDays(1), zone);
        var openHours = (request.To.DayNumber - request.From.DayNumber + 1) * (double)request.OpenHoursPerDay;

        var rooms = await dbContext.Classrooms.AsNoTracking()
            .Select(r => new
            {
                r.Id, r.Code, r.Name, r.Capacity, r.BranchId,
                Branch = dbContext.Branches.Where(b => b.Id == r.BranchId).Select(b => b.Name).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        if (currentUser.BranchScope is { } scope)
        {
            rooms = rooms.Where(r => r.BranchId.HasValue && scope.Contains(r.BranchId.Value)).ToList();
        }

        var sessions = (await dbContext.ClassSessions.AsNoTracking()
                .Where(s => s.StartsAt < to && s.EndsAt > from
                    && s.Status != ClassSessionStatus.Cancelled && s.Status != ClassSessionStatus.Rescheduled)
                .Select(s => new
                {
                    s.ClassroomId, s.StartsAt, s.EndsAt,
                    Students = s.ClassGroup.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                })
                .ToListAsync(cancellationToken))
            .ToLookup(s => s.ClassroomId);

        return new RoomUsageReportDto(openHours, rooms
            .Select(r =>
            {
                var own = sessions[r.Id].ToList();
                var hours = own.Sum(s => (s.EndsAt - s.StartsAt).TotalHours);
                return new RoomUsageDto(
                    r.Id, r.Code, r.Name, r.Branch, r.Capacity, own.Count, Math.Round(hours, 1),
                    Math.Round(hours / openHours * 100, 1),
                    own.Count == 0 || r.Capacity <= 0 ? null : Math.Round(own.Average(s => s.Students * 100d / r.Capacity), 1));
            })
            .OrderByDescending(r => r.UsagePercent)
            .ThenBy(r => r.Code, StringComparer.Ordinal)
            .ToList());
    }
}
