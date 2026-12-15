using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using VinaExam.Api.Auth;
using VinaExam.Api.Controllers.V1;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.TeacherPortal;

public sealed class TeacherPortalPhase4Tests
{
    [Fact]
    public void FeatureCatalog_IncludesLessonPlansProFeature()
    {
        FeatureCatalog.IsValidKey("lms.lesson_plans").Should().BeTrue();
    }

    [Fact]
    public void MyTeachingHoursDto_ExposesOnlyCountsAndHours_NeverPayRatesOrSalary()
    {
        var dtoProps = typeof(TeacherMonthlyTeachingHoursDto).GetProperties().Select(p => p.Name).ToList();
        dtoProps.Should().Contain(nameof(TeacherMonthlyTeachingHoursDto.RegularSessionsCount));
        dtoProps.Should().Contain(nameof(TeacherMonthlyTeachingHoursDto.SubstituteSessionsCount));
        dtoProps.Should().Contain(nameof(TeacherMonthlyTeachingHoursDto.MakeupSessionsCount));
        dtoProps.Should().Contain(nameof(TeacherMonthlyTeachingHoursDto.TotalHours));

        // ADR-053 strict privacy check: no salary/rate/pay fields exposed.
        dtoProps.Should().NotContain(n => n.Contains("Pay", StringComparison.OrdinalIgnoreCase));
        dtoProps.Should().NotContain(n => n.Contains("Rate", StringComparison.OrdinalIgnoreCase));
        dtoProps.Should().NotContain(n => n.Contains("Salary", StringComparison.OrdinalIgnoreCase));
        dtoProps.Should().NotContain(n => n.Contains("Amount", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PayrollController_RemainsStrictlyAdminOnly_WhileTeachingHoursIsTeacherOrAdmin()
    {
        var payrollAuth = typeof(PayrollController).GetCustomAttribute<AuthorizeAttribute>();
        payrollAuth.Should().NotBeNull();
        payrollAuth!.Policy.Should().Be(Policies.AdminOnly);

        var teacherControllerAuth = typeof(TeacherPortalController).GetCustomAttribute<AuthorizeAttribute>();
        teacherControllerAuth.Should().NotBeNull();
        teacherControllerAuth!.Policy.Should().Be(Policies.TeacherOrAdmin);

        var adminResolveAuth = typeof(TeacherPortalController)
            .GetMethod(nameof(TeacherPortalController.ResolveScheduleRequest))!
            .GetCustomAttribute<AuthorizeAttribute>();
        adminResolveAuth.Should().NotBeNull();
        adminResolveAuth!.Policy.Should().Be(Policies.AdminOnly);
    }

    [Fact]
    public void TeacherScheduleRequest_ResolvesOnceAndRequiresNoteOnRejection()
    {
        var now = new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
        var req = TeacherScheduleRequest.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            TeacherScheduleRequestType.Leave,
            "Family emergency");

        var rejectNoNote = () => req.Resolve(false, Guid.NewGuid(), null, now);
        rejectNoNote.Should().Throw<DomainException>();

        req.Resolve(true, Guid.NewGuid(), "Approved substitute", now);
        req.Status.Should().Be(TeacherScheduleRequestStatus.Approved);

        var secondResolve = () => req.Resolve(false, Guid.NewGuid(), "Changed mind", now.AddMinutes(5));
        secondResolve.Should().Throw<DomainException>();
    }

    [Fact]
    public void SessionLogbook_And_LessonPlanItem_ValidateAndUpdateCleanly()
    {
        var now = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        var logbook = SessionLogbook.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Unit 3: Conditionals",
            "Covered type 1 & 2 conditionals",
            "Workbook p.24",
            "Class engaged well",
            shareHomeworkWithStudents: true,
            now);

        logbook.Update("Unit 3: Conditionals (Updated)", "Covered type 1, 2 & 3", "Workbook p.24-25", "Private note", false, now.AddHours(1));
        logbook.ShareHomeworkWithStudents.Should().BeFalse();

        var planItem = LessonPlanItem.Create(Guid.NewGuid(), 1, 1, "Intro & Diagnostics", "Assess baseline");
        planItem.IsCompleted.Should().BeFalse();
        planItem.SetCompleted(true, now);
        planItem.IsCompleted.Should().BeTrue();
        planItem.CompletedAt.Should().Be(now);
    }
}
