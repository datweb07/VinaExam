using System.Security.Cryptography;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Application.Features.Lms;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CenterCare;

public sealed record CertificateRuleDto(int MinProgressPercent, int MinAttendancePercent, decimal MinAverageScore, bool IsEnabled);

public sealed record CertificateCandidateDto(
    Guid StudentId, string StudentName, int ProgressPercent, int AttendancePercent, decimal? AverageScore, bool IsEligible,
    Guid? CertificateId, string? Code);

public sealed record ClassCertificatesDto(CertificateRuleDto Rule, IReadOnlyList<CertificateCandidateDto> Students);

public sealed record GetClassCertificatesQuery(Guid ClassGroupId) : IRequest<ClassCertificatesDto>;

public sealed record UpdateCertificateRuleCommand(Guid CourseId, CertificateRuleDto Rule) : IRequest;

public sealed record IssueCertificatesCommand(Guid ClassGroupId, IReadOnlyList<Guid> StudentIds) : IRequest<int>;

public sealed record RevokeCertificateCommand(Guid Id, string Reason) : IRequest;

public sealed class UpdateCertificateRuleCommandValidator : AbstractValidator<UpdateCertificateRuleCommand>
{
    public UpdateCertificateRuleCommandValidator()
    {
        RuleFor(x => x.Rule).NotNull();
        RuleFor(x => x.Rule.MinProgressPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.Rule.MinAttendancePercent).InclusiveBetween(0, 100);
        RuleFor(x => x.Rule.MinAverageScore).InclusiveBetween(0, 10);
    }
}

public sealed class IssueCertificatesCommandValidator : AbstractValidator<IssueCertificatesCommand>
{
    public IssueCertificatesCommandValidator() => RuleFor(x => x.StudentIds).NotEmpty().Must(s => s is null || s.Count <= 200);
}

public sealed class RevokeCertificateCommandValidator : AbstractValidator<RevokeCertificateCommand>
{
    public RevokeCertificateCommandValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
}

internal sealed class CertificateHandlers(IAppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider) :
    IRequestHandler<GetClassCertificatesQuery, ClassCertificatesDto>,
    IRequestHandler<UpdateCertificateRuleCommand>,
    IRequestHandler<IssueCertificatesCommand, int>,
    IRequestHandler<RevokeCertificateCommand>
{
    public async Task<ClassCertificatesDto> Handle(GetClassCertificatesQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.Role is not (UserRole.Teacher or UserRole.Admin))
        {
            throw new ForbiddenException("You do not have access to this class.");
        }

        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        var rule = await RuleForClassAsync(request.ClassGroupId, cancellationToken);
        var minimum = rule is null
            ? new CertificateRuleDto(80, 80, 5, false)
            : new CertificateRuleDto(rule.MinProgressPercent, rule.MinAttendancePercent, rule.MinAverageScore, rule.IsEnabled);

        var students = await (from e in dbContext.Enrollments.AsNoTracking()
                              join u in dbContext.Users.AsNoTracking() on e.StudentId equals u.Id
                              where e.ClassGroupId == request.ClassGroupId
                                  && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed)
                              orderby u.FullName
                              select new { u.Id, u.FullName }).ToListAsync(cancellationToken);
        var ids = students.Select(s => s.Id).ToList();
        var now = timeProvider.GetUtcNow();
        var course = await CourseContentState.LoadAsync(dbContext, request.ClassGroupId, cancellationToken);
        var progress = await LearnerCourseProgress.LoadAsync(dbContext, [course], ids, now, cancellationToken);
        var attendance = (await dbContext.AttendanceRecords.AsNoTracking()
            .Where(a => a.ClassSession.ClassGroupId == request.ClassGroupId && ids.Contains(a.StudentId) && a.Status != AttendanceStatus.Excused)
            .GroupBy(a => a.StudentId)
            .Select(g => new { g.Key, Total = g.Count(), Came = g.Count(a => a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late) })
            .ToListAsync(cancellationToken)).ToDictionary(x => x.Key, x => x.Came * 100 / x.Total);
        var scores = (await (from s in dbContext.AssignmentSubmissions.AsNoTracking()
                             join a in dbContext.Assignments.AsNoTracking() on s.AssignmentId equals a.Id
                             where a.ClassGroupId == request.ClassGroupId && ids.Contains(s.StudentId)
                                 && s.Status == AssignmentSubmissionStatus.Graded && s.IsGradePublished && s.Score != null
                             group s.Score!.Value * 10m / a.MaxScore by s.StudentId into g
                             select new { g.Key, Average = g.Average() }).ToListAsync(cancellationToken)).ToDictionary(x => x.Key, x => x.Average);
        var issued = await dbContext.CourseCertificates.AsNoTracking()
            .Where(c => c.ClassGroupId == request.ClassGroupId && c.RevokedAt == null)
            .ToDictionaryAsync(c => c.StudentId, cancellationToken);

        var rows = students.Select(s =>
        {
            var access = course.Evaluate(progress[s.Id], now);
            var tracked = course.Items.Where(i => i.CompletionRule != ContentCompletionRule.None && access.TryGetValue(i.Id, out var x) && x.IsListed).ToList();
            var percent = ContentDtoBuilder.Percent(tracked.Count(i => access[i.Id].IsCompleted), tracked.Count);
            var came = attendance.GetValueOrDefault(s.Id);
            decimal? average = scores.TryGetValue(s.Id, out var value) ? Math.Round(value, 2, MidpointRounding.AwayFromZero) : null;
            var certificate = issued.GetValueOrDefault(s.Id);
            return new CertificateCandidateDto(
                s.Id, s.FullName, percent, came, average,
                percent >= minimum.MinProgressPercent && came >= minimum.MinAttendancePercent && (average ?? 0) >= minimum.MinAverageScore,
                certificate?.Id, certificate?.Code);
        }).ToList();
        return new ClassCertificatesDto(minimum, rows);
    }

    public async Task Handle(UpdateCertificateRuleCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Courses.AnyAsync(c => c.Id == request.CourseId, cancellationToken))
        {
            throw NotFoundException.For<Course>(request.CourseId);
        }

        var rule = await dbContext.CourseCertificateRules.SingleOrDefaultAsync(r => r.CourseId == request.CourseId, cancellationToken);
        if (rule is null)
        {
            rule = CourseCertificateRule.Create(request.CourseId);
            dbContext.CourseCertificateRules.Add(rule);
        }

        rule.Update(request.Rule.MinProgressPercent, request.Rule.MinAttendancePercent, request.Rule.MinAverageScore, request.Rule.IsEnabled);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> Handle(IssueCertificatesCommand request, CancellationToken cancellationToken)
    {
        var state = await Handle(new GetClassCertificatesQuery(request.ClassGroupId), cancellationToken);
        if (!state.Rule.IsEnabled)
        {
            throw new DomainException("Set and enable the certificate conditions of this course first.");
        }

        var chosen = state.Students.Where(s => request.StudentIds.Contains(s.StudentId) && s.CertificateId is null).ToList();
        if (chosen.Any(s => !s.IsEligible))
        {
            throw new DomainException("A selected student has not met the conditions yet.");
        }

        var courseName = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.Id == request.ClassGroupId).Select(c => c.Course.Name).SingleAsync(cancellationToken);
        var issuer = currentUser.UserId!.Value;
        var now = timeProvider.GetUtcNow();
        foreach (var s in chosen)
        {
            dbContext.CourseCertificates.Add(CourseCertificate.Issue(
                $"CC-{Convert.ToHexString(RandomNumberGenerator.GetBytes(8))}", s.StudentId, request.ClassGroupId, s.StudentName, courseName, issuer, now));
            dbContext.Notifications.Add(Notification.Create(
                s.StudentId, NotificationType.System, "Bạn có chứng nhận mới", $"Hoàn thành khóa học {courseName}.", now, "/student/certificates"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return chosen.Count;
    }

    public async Task Handle(RevokeCertificateCommand request, CancellationToken cancellationToken)
    {
        var certificate = await dbContext.CourseCertificates.SingleOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<CourseCertificate>(request.Id);
        certificate.Revoke(request.Reason, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<CourseCertificateRule?> RuleForClassAsync(Guid classId, CancellationToken cancellationToken) =>
        await dbContext.CourseCertificateRules.AsNoTracking()
            .SingleOrDefaultAsync(r => dbContext.ClassGroups.Any(c => c.Id == classId && c.CourseId == r.CourseId), cancellationToken);
}

public sealed record MyCertificateDto(Guid Id, string Code, string CourseName, DateTimeOffset IssuedAt);

public sealed record GetMyCertificatesQuery : IRequest<IReadOnlyList<MyCertificateDto>>;

internal sealed class GetMyCertificatesQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetMyCertificatesQuery, IReadOnlyList<MyCertificateDto>>
{
    public async Task<IReadOnlyList<MyCertificateDto>> Handle(GetMyCertificatesQuery request, CancellationToken cancellationToken) =>
        await dbContext.CourseCertificates.AsNoTracking()
            .Where(c => c.StudentId == currentUser.UserId && c.RevokedAt == null)
            .OrderByDescending(c => c.IssuedAt)
            .Select(c => new MyCertificateDto(c.Id, c.Code, c.CourseName, c.IssuedAt))
            .ToListAsync(cancellationToken);
}

public sealed record CourseCertificateFile(string FileName, byte[] Content);

public sealed record GetCourseCertificatePdfQuery(Guid Id) : IRequest<CourseCertificateFile>;

internal sealed class GetCourseCertificatePdfQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IPdfDocumentGenerator pdf,
    IOptions<TenantSignupOptions> options) : IRequestHandler<GetCourseCertificatePdfQuery, CourseCertificateFile>
{
    public async Task<CourseCertificateFile> Handle(GetCourseCertificatePdfQuery request, CancellationToken cancellationToken)
    {
        var c = await dbContext.CourseCertificates.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == request.Id && x.RevokedAt == null, cancellationToken)
            ?? throw NotFoundException.For<CourseCertificate>(request.Id);
        if (currentUser.Role is UserRole.Teacher or UserRole.Admin)
        {
            await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, c.ClassGroupId, cancellationToken);
        }
        else if (c.StudentId != currentUser.UserId)
        {
            throw NotFoundException.For<CourseCertificate>(request.Id);
        }

        var tenant = await dbContext.Tenants.AsNoTracking().SingleAsync(t => t.Id == c.TenantId, cancellationToken);
        var issued = TimeZoneInfo.ConvertTime(c.IssuedAt, TenantClock.Zone(tenant.Timezone));
        var bytes = pdf.GenerateCourseCertificatePdf(new CourseCertificateDocumentModel(
            tenant.Name, tenant.AccentColor, c.StudentName, c.CourseName, DateOnly.FromDateTime(issued.DateTime), c.Code,
            $"{PublicLinks.Base(options.Value, tenant.Slug, tenant.DefaultLocale)}/verify/{c.Code}"));
        return new CourseCertificateFile($"certificate-{c.Code}.pdf", bytes);
    }
}

public sealed record PublicCourseCertificateDto(
    string Code, string TenantName, string StudentName, string CourseName, DateTimeOffset IssuedAt, bool IsValid);

public sealed record VerifyCourseCertificateQuery(string Code) : IRequest<PublicCourseCertificateDto>;

internal sealed class VerifyCourseCertificateQueryHandler(IAppDbContext dbContext, ITenantContext tenantContext)
    : IRequestHandler<VerifyCourseCertificateQuery, PublicCourseCertificateDto>
{
    public async Task<PublicCourseCertificateDto> Handle(VerifyCourseCertificateQuery request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        using var bypass = tenantContext.BeginBypassScope("Public course certificate verification by code");
        return await (from c in dbContext.CourseCertificates.AsNoTracking()
                      join t in dbContext.Tenants.AsNoTracking() on c.TenantId equals t.Id
                      where c.Code == code
                      select new PublicCourseCertificateDto(c.Code, t.Name, c.StudentName, c.CourseName, c.IssuedAt, c.RevokedAt == null))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("No certificate was found for this code.");
    }
}
