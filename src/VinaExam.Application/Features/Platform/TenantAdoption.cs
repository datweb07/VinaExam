using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Platform;

public sealed record FeatureUseDto(string Key, int Total, int Last30Days);

public sealed record SetupStepDto(string Key, bool IsDone);

public sealed record TenantAdoptionDto(IReadOnlyList<FeatureUseDto> Features, IReadOnlyList<SetupStepDto> Setup, bool HasDemoData);

/// <summary>
/// Which features a center uses and what it has not set up yet. Counts rows that already exist: nothing about what a
/// student does is recorded for this, and no names or content leave the center.
/// </summary>
public sealed record GetTenantAdoptionQuery(Guid TenantId) : IRequest<TenantAdoptionDto>;

internal sealed class GetTenantAdoptionQueryHandler(IAppDbContext dbContext, ITenantContext tenantContext, TimeProvider timeProvider)
    : IRequestHandler<GetTenantAdoptionQuery, TenantAdoptionDto>
{
    public async Task<TenantAdoptionDto> Handle(GetTenantAdoptionQuery request, CancellationToken cancellationToken)
    {
        using var scope = tenantContext.BeginBypassScope("SuperAdmin counting feature use of a tenant (no business content)");
        var id = request.TenantId;
        var since = timeProvider.GetUtcNow().AddDays(-30);
        var tenant = await dbContext.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(id);

        async Task<FeatureUseDto> CountAsync<T>(string key, IQueryable<T> rows, string dateColumn = "CreatedAt")
            where T : class, ITenantEntity
        {
            var counts = await rows
                .Where(e => EF.Property<Guid>(e, "TenantId") == id)
                .GroupBy(_ => 1)
                .Select(g => new { Total = g.Count(), Recent = g.Count(e => EF.Property<DateTimeOffset?>(e, dateColumn) >= since) })
                .SingleOrDefaultAsync(cancellationToken);
            return new FeatureUseDto(key, counts?.Total ?? 0, counts?.Recent ?? 0);
        }

        List<FeatureUseDto> features =
        [
            await CountAsync("classes", dbContext.ClassGroups),
            await CountAsync("sessions", dbContext.ClassSessions),
            await CountAsync("attendance", dbContext.AttendanceRecords),
            await CountAsync("questions", dbContext.Questions),
            await CountAsync("exams", dbContext.Exams),
            await CountAsync("attempts", dbContext.ExamAttempts, "StartedAt"),
            await CountAsync("assignments", dbContext.Assignments),
            await CountAsync("submissions", dbContext.AssignmentSubmissions, "SubmittedAt"),
            await CountAsync("materials", dbContext.LearningMaterials),
            await CountAsync("grades", dbContext.ProgressGrades),
            await CountAsync("invoices", dbContext.Invoices),
            await CountAsync("payroll", dbContext.PayrollPeriods),
            await CountAsync("leads", dbContext.AdmissionLeads),
            await CountAsync("parents", dbContext.ParentStudentLinks),
            await CountAsync("ai", dbContext.TenantAiUsages, "OccurredAt"),
        ];

        int Total(string key) => features.Single(f => f.Key == key).Total;
        var roles = await dbContext.Users.AsNoTracking()
            .Where(u => u.TenantId == id && u.IsActive).Select(u => u.Role).Distinct().ToListAsync(cancellationToken);
        List<SetupStepDto> setup =
        [
            new("branding", tenant.LogoUrl is not null),
            new("payment", tenant.VietQrBankCode is not null),
            new("teachers", roles.Contains(UserRole.Teacher)),
            new("students", roles.Contains(UserRole.Student)),
            new("courses", await dbContext.Courses.AnyAsync(c => c.TenantId == id, cancellationToken)),
            new("classes", Total("classes") > 0),
            new("schedule", Total("sessions") > 0),
            new("questions", Total("questions") > 0),
            new("exams", await dbContext.Exams.AnyAsync(e => e.TenantId == id && e.IsPublished, cancellationToken)),
            new("invoices", Total("invoices") > 0),
        ];

        return new TenantAdoptionDto(features, setup, await dbContext.DemoDataItems.AnyAsync(d => d.TenantId == id, cancellationToken));
    }
}
