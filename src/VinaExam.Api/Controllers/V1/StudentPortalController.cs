using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.StudentPortal;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Student self-service portal endpoints strictly scoped to the authenticated student token.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/students/me")]
[Produces("application/json")]
[Authorize(Policy = Policies.StudentOnly)]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class StudentPortalController(ISender sender) : ControllerBase
{
    /// <summary>Returns live sidebar/bottom-nav badge counts for the currently authenticated student.</summary>
    [HttpGet("nav-badges")]
    [ProducesResponseType<StudentNavBadgesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<StudentNavBadgesDto>> GetNavBadges(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentNavBadgesQuery(), cancellationToken));

    /// <summary>Returns the student's personal dashboard (metrics, to-dos, classes, recent results, notifications).</summary>
    [HttpGet("dashboard")]
    [ProducesResponseType<StudentDashboardDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentDashboardDto>> GetDashboard(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentDashboardQuery(), cancellationToken));

    /// <summary>Returns server-paginated exam attempt history for the current student, respecting ResultPolicy.</summary>
    [HttpGet("attempts")]
    [ProducesResponseType<PagedResult<StudentAttemptHistoryItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<StudentAttemptHistoryItemDto>>> GetAttempts(
        [FromQuery] GetStudentAttemptsQuery query,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(query, cancellationToken));

    /// <summary>Returns score trends, subject averages, and topic mastery (only for visible/reviewable results).</summary>
    [HttpGet("progress")]
    [ProducesResponseType<StudentProgressDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentProgressDto>> GetProgress(
        [FromQuery] Guid? subjectId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentProgressQuery(subjectId), cancellationToken));

    /// <summary>Returns weighted class grade components and projected final scores for the student's classes.</summary>
    [HttpGet("grades")]
    [ProducesResponseType<IReadOnlyList<StudentClassGradesDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentClassGradesDto>>> GetGrades(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentGradesQuery(), cancellationToken));

    /// <summary>Returns attendance summary by class and session-by-session attendance history.</summary>
    [HttpGet("attendance")]
    [ProducesResponseType<StudentAttendanceOverviewDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentAttendanceOverviewDto>> GetAttendance(
        [FromQuery] Guid? classGroupId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentAttendanceQuery(classGroupId), cancellationToken));

    /// <summary>Returns passed exams eligible for certificates along with public verification codes.</summary>
    [HttpGet("certificates")]
    [ProducesResponseType<IReadOnlyList<StudentCertificateDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentCertificateDto>>> GetCertificates(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentCertificatesQuery(), cancellationToken));

    /// <summary>Returns pre-exam lobby instructions, personal accommodations, and server time for clock check.</summary>
    [HttpGet("exams/{examId:guid}/lobby")]
    [ProducesResponseType<StudentExamLobbyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudentExamLobbyDto>> GetExamLobby(
        Guid examId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentExamLobbyQuery(examId), cancellationToken));
}
