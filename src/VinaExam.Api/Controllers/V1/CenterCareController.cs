using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.CenterCare;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Users;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Student records, lead care, admission page, cash book, consent forms, feedback, child alerts, certificates and release notes.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class CenterCareController(ISender sender) : ControllerBase
{
    private const string AdminOrParent = nameof(UserRole.Admin) + "," + nameof(UserRole.Parent);

    // --- Student records (A4) ---

    [HttpGet("users/{id:guid}/student-record")]
    [RequireStaffPermission(StaffPermissions.UsersRead)]
    public async Task<ActionResult<StudentRecordFields>> GetStudentRecord(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetStudentRecordQuery(id), cancellationToken));

    [HttpPut("users/{id:guid}/student-record")]
    [RequireStaffPermission(StaffPermissions.UsersManage)]
    public async Task<IActionResult> UpdateStudentRecord(Guid id, [FromBody] StudentRecordFields body, CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateStudentRecordCommand(id, body), cancellationToken);
        return NoContent();
    }

    [HttpPost("student-records/import")]
    [RequireStaffPermission(StaffPermissions.UsersManage)]
    [EnableRateLimiting(RateLimitSettings.UploadPolicyName)]
    public async Task<ActionResult<StudentImportResult>> ImportStudents([FromBody] ImportStudentRecordsCommand command, CancellationToken cancellationToken) =>
        Ok(await sender.Send(command, cancellationToken));

    // --- Reports (A12, A13) ---

    [HttpGet("reports/class-surveys")]
    [RequireStaffPermission(StaffPermissions.ReportsRead, branchAware: true)]
    public async Task<ActionResult<ClassSurveyReportResult>> GetClassSurveyReport([FromQuery] Guid? academicTermId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassSurveyReportQuery(academicTermId), cancellationToken));

    [HttpGet("reports/room-usage")]
    [RequireStaffPermission(StaffPermissions.ReportsRead, branchAware: true)]
    public async Task<ActionResult<RoomUsageReportDto>> GetRoomUsage(
        [FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] int openHoursPerDay = 12, CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new GetRoomUsageQuery(from, to, openHoursPerDay), cancellationToken));

    // --- Lead care (A8) ---

    [HttpGet("leads/{leadId:guid}/activities")]
    [RequireStaffPermission(StaffPermissions.LeadsManage, branchAware: true)]
    public async Task<ActionResult<IReadOnlyList<LeadActivityDto>>> GetLeadActivities(Guid leadId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetLeadActivitiesQuery(leadId), cancellationToken));

    public sealed record AddLeadActivityBody(LeadActivityKind Kind, string Content, DateTimeOffset? NextFollowUpAt);

    [HttpPost("leads/{leadId:guid}/activities")]
    [RequireStaffPermission(StaffPermissions.LeadsManage, branchAware: true)]
    public async Task<IActionResult> AddLeadActivity(Guid leadId, [FromBody] AddLeadActivityBody body, CancellationToken cancellationToken) =>
        Created(string.Empty, new { id = await sender.Send(new AddLeadActivityCommand(leadId, body.Kind, body.Content, body.NextFollowUpAt), cancellationToken) });

    [HttpGet("leads/conversion-report")]
    [RequireStaffPermission(StaffPermissions.LeadsManage, branchAware: true)]
    public async Task<ActionResult<LeadConversionReportDto>> GetLeadConversion(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetLeadConversionReportQuery(from, to), cancellationToken));

    // --- Placement tests for leads (A7) ---

    [HttpGet("placement/exams")]
    [RequireStaffPermission(StaffPermissions.LeadsManage, branchAware: true)]
    public async Task<ActionResult<IReadOnlyList<PlacementExamDto>>> GetPlacementExams(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlacementExamsQuery(), cancellationToken));

    [HttpGet("placement/exams/{examId:guid}/bands")]
    [RequireStaffPermission(StaffPermissions.LeadsManage, branchAware: true)]
    public async Task<ActionResult<IReadOnlyList<PlacementBandInput>>> GetPlacementBands(Guid examId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlacementBandsQuery(examId), cancellationToken));

    public sealed record PlacementBandsBody(IReadOnlyList<PlacementBandInput> Bands);

    [HttpPut("placement/exams/{examId:guid}/bands")]
    [RequireStaffPermission(StaffPermissions.LeadsManage)]
    public async Task<IActionResult> SavePlacementBands(Guid examId, [FromBody] PlacementBandsBody body, CancellationToken cancellationToken)
    {
        await sender.Send(new SavePlacementBandsCommand(examId, body.Bands), cancellationToken);
        return NoContent();
    }

    [HttpGet("leads/{leadId:guid}/placement-tests")]
    [RequireStaffPermission(StaffPermissions.LeadsManage, branchAware: true)]
    public async Task<ActionResult<IReadOnlyList<PlacementTestDto>>> GetPlacementTests(Guid leadId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlacementTestsQuery(leadId), cancellationToken));

    public sealed record CreatePlacementTestBody(Guid ExamId, int ValidDays = 7);

    [HttpPost("leads/{leadId:guid}/placement-tests")]
    [RequireStaffPermission(StaffPermissions.LeadsManage, branchAware: true)]
    public async Task<ActionResult<PlacementLinkDto>> CreatePlacementTest(
        Guid leadId, [FromBody] CreatePlacementTestBody body, CancellationToken cancellationToken) =>
        Created(string.Empty, await sender.Send(new CreatePlacementTestCommand(leadId, body.ExamId, body.ValidDays), cancellationToken));

    [HttpGet("placement-tests/{testId:guid}/answers")]
    [RequireStaffPermission(StaffPermissions.LeadsManage, branchAware: true)]
    public async Task<ActionResult<IReadOnlyList<PlacementAnswerDto>>> GetPlacementAnswers(Guid testId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlacementAnswersQuery(testId), cancellationToken));

    [HttpPost("placement-tests/{testId:guid}/revoke")]
    [RequireStaffPermission(StaffPermissions.LeadsManage, branchAware: true)]
    public async Task<IActionResult> RevokePlacementTest(Guid testId, CancellationToken cancellationToken)
    {
        await sender.Send(new RevokePlacementTestCommand(testId), cancellationToken);
        return NoContent();
    }

    public sealed record PlacementTokenBody(string Token);

    public sealed record PlacementAnswersBody(string Token, IReadOnlyList<PlacementAnswerInput>? Answers);

    /// <summary>Shows what the link is for, or the paper again when the test is already running.</summary>
    [HttpPost("public/placement/{slug}/open")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    public async Task<ActionResult<PublicPlacementDto>> OpenPlacement(string slug, [FromBody] PlacementTokenBody body, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new PublicPlacementCommand(slug, body.Token, PlacementStep.Open), cancellationToken));

    [HttpPost("public/placement/{slug}/start")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    public async Task<ActionResult<PublicPlacementDto>> StartPlacement(string slug, [FromBody] PlacementTokenBody body, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new PublicPlacementCommand(slug, body.Token, PlacementStep.Start), cancellationToken));

    // Several leads may take the test on the Wi-Fi of the center, so saving and handing in use the wider limit.
    [HttpPut("public/placement/{slug}/answers")]
    [AllowAnonymous]
    public async Task<ActionResult<PublicPlacementDto>> SavePlacement(string slug, [FromBody] PlacementAnswersBody body, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new PublicPlacementCommand(slug, body.Token, PlacementStep.Save, body.Answers), cancellationToken));

    [HttpPost("public/placement/{slug}/submit")]
    [AllowAnonymous]
    public async Task<ActionResult<PublicPlacementDto>> SubmitPlacement(string slug, [FromBody] PlacementAnswersBody body, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new PublicPlacementCommand(slug, body.Token, PlacementStep.Submit, body.Answers), cancellationToken));

    // --- Admission page (A6) ---

    [HttpGet("admission-page")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<AdmissionPageSettingsDto>> GetAdmissionPage(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetAdmissionPageSettingsQuery(), cancellationToken));

    [HttpPut("admission-page")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> UpdateAdmissionPage([FromBody] AdmissionPageSettingsDto body, CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateAdmissionPageCommand(body), cancellationToken);
        return NoContent();
    }

    [HttpGet("public/admission/{slug}")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    public async Task<ActionResult<PublicAdmissionPageDto>> GetPublicAdmission(string slug, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPublicAdmissionPageQuery(slug), cancellationToken));

    public sealed record PublicLeadBody(string FullName, string Phone, string? Email, Guid? CourseId, string? Message, bool AgreeToContact, string? Website);

    [HttpPost("public/admission/{slug}/leads")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    public async Task<IActionResult> SubmitPublicLead(string slug, [FromBody] PublicLeadBody b, CancellationToken cancellationToken)
    {
        await sender.Send(
            new SubmitPublicLeadCommand(slug, b.FullName, b.Phone, b.Email, b.CourseId, b.Message, b.AgreeToContact, b.Website), cancellationToken);
        return Accepted();
    }

    // --- Cash book (A9) ---

    [HttpGet("cash-book")]
    [RequireStaffPermission(StaffPermissions.FinanceLedgerRead, branchAware: true)]
    public async Task<ActionResult<CashBookDto>> GetCashBook(
        [FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] Guid? branchId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetCashBookQuery(from, to, branchId), cancellationToken));

    [HttpPost("cash-book/vouchers")]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite, branchAware: true)]
    public async Task<IActionResult> CreateCashVoucher([FromBody] CreateCashVoucherCommand command, CancellationToken cancellationToken) =>
        Created(string.Empty, new { id = await sender.Send(command, cancellationToken) });

    public sealed record VoidReasonBody(string Reason);

    [HttpPost("cash-book/vouchers/{voucherId:guid}/void")]
    [RequireStaffPermission(StaffPermissions.FinancePaymentsWrite, branchAware: true)]
    public async Task<IActionResult> VoidCashVoucher(Guid voucherId, [FromBody] VoidReasonBody body, CancellationToken cancellationToken)
    {
        await sender.Send(new VoidCashVoucherCommand(voucherId, body.Reason), cancellationToken);
        return NoContent();
    }

    // --- Consent forms (H7) ---

    [HttpGet("consent-forms")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<IReadOnlyList<ConsentFormDto>>> GetConsentForms(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetConsentFormsQuery(), cancellationToken));

    [HttpPost("consent-forms")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> CreateConsentForm([FromBody] CreateConsentFormCommand command, CancellationToken cancellationToken) =>
        Created(string.Empty, new { id = await sender.Send(command, cancellationToken) });

    [HttpGet("consent-forms/{formId:guid}/answers")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<IReadOnlyList<ConsentAnswerDto>>> GetConsentAnswers(Guid formId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetConsentFormAnswersQuery(formId), cancellationToken));

    [HttpPost("consent-forms/{formId:guid}/close")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> CloseConsentForm(Guid formId, CancellationToken cancellationToken)
    {
        await sender.Send(new CloseConsentFormCommand(formId), cancellationToken);
        return NoContent();
    }

    [HttpGet("parents/me/consent-forms")]
    [Authorize(Policy = Policies.ParentOnly)]
    public async Task<ActionResult<IReadOnlyList<ParentConsentItemDto>>> GetMyConsentForms(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMyConsentFormsQuery(), cancellationToken));

    public sealed record AnswerConsentBody(Guid StudentId, bool Agreed, string? Note);

    [HttpPost("parents/me/consent-forms/{formId:guid}/answers")]
    [Authorize(Policy = Policies.ParentOnly)]
    public async Task<IActionResult> AnswerConsentForm(Guid formId, [FromBody] AnswerConsentBody body, CancellationToken cancellationToken)
    {
        await sender.Send(new AnswerConsentFormCommand(formId, body.StudentId, body.Agreed, body.Note), cancellationToken);
        return NoContent();
    }

    // --- Feedback to the center (H8) ---

    [HttpGet("center-feedback")]
    [Authorize(Roles = AdminOrParent)]
    public async Task<ActionResult<IReadOnlyList<CenterFeedbackDto>>> GetFeedback([FromQuery] CenterFeedbackStatus? status, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetCenterFeedbackQuery(status), cancellationToken));

    [HttpGet("center-feedback/{feedbackId:guid}")]
    [Authorize(Roles = AdminOrParent)]
    public async Task<ActionResult<CenterFeedbackDetailDto>> GetFeedbackDetail(Guid feedbackId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetCenterFeedbackDetailQuery(feedbackId), cancellationToken));

    [HttpPost("center-feedback")]
    [Authorize(Policy = Policies.ParentOnly)]
    public async Task<IActionResult> CreateFeedback([FromBody] CreateCenterFeedbackCommand command, CancellationToken cancellationToken) =>
        Created(string.Empty, new { id = await sender.Send(command, cancellationToken) });

    public sealed record FeedbackReplyBody(string Body);

    [HttpPost("center-feedback/{feedbackId:guid}/replies")]
    [Authorize(Roles = AdminOrParent)]
    public async Task<IActionResult> ReplyFeedback(Guid feedbackId, [FromBody] FeedbackReplyBody body, CancellationToken cancellationToken)
    {
        await sender.Send(new ReplyCenterFeedbackCommand(feedbackId, body.Body), cancellationToken);
        return NoContent();
    }

    public sealed record FeedbackStatusBody(CenterFeedbackStatus Status);

    [HttpPut("center-feedback/{feedbackId:guid}/status")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> SetFeedbackStatus(Guid feedbackId, [FromBody] FeedbackStatusBody body, CancellationToken cancellationToken)
    {
        await sender.Send(new SetCenterFeedbackStatusCommand(feedbackId, body.Status), cancellationToken);
        return NoContent();
    }

    // --- Child alerts and weekly email (H3, H4) ---

    [HttpGet("parents/me/alert-rules")]
    [Authorize(Policy = Policies.ParentOnly)]
    public async Task<ActionResult<IReadOnlyList<ChildAlertRuleDto>>> GetAlertRules(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetChildAlertRulesQuery(), cancellationToken));

    [HttpPut("parents/me/alert-rules")]
    [Authorize(Policy = Policies.ParentOnly)]
    public async Task<IActionResult> UpdateAlertRule([FromBody] UpdateChildAlertRuleCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    public sealed record UnsubscribeBody(Guid Token);

    [HttpPost("public/weekly-email/unsubscribe")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    public async Task<IActionResult> StopWeeklyEmail([FromBody] UnsubscribeBody body, CancellationToken cancellationToken)
    {
        await sender.Send(new StopWeeklyEmailCommand(body.Token), cancellationToken);
        return NoContent();
    }

    // --- Course certificates (S7) ---

    [HttpGet("classes/{classId:guid}/certificates")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ClassCertificatesDto>> GetClassCertificates(Guid classId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassCertificatesQuery(classId), cancellationToken));

    public sealed record IssueCertificatesBody(IReadOnlyList<Guid> StudentIds);

    [HttpPost("classes/{classId:guid}/certificates")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<IActionResult> IssueCertificates(Guid classId, [FromBody] IssueCertificatesBody body, CancellationToken cancellationToken) =>
        Ok(new { issued = await sender.Send(new IssueCertificatesCommand(classId, body.StudentIds), cancellationToken) });

    [HttpPut("courses/{courseId:guid}/certificate-rule")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> UpdateCertificateRule(Guid courseId, [FromBody] CertificateRuleDto body, CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateCertificateRuleCommand(courseId, body), cancellationToken);
        return NoContent();
    }

    [HttpPost("course-certificates/{certificateId:guid}/revoke")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> RevokeCertificate(Guid certificateId, [FromBody] VoidReasonBody body, CancellationToken cancellationToken)
    {
        await sender.Send(new RevokeCertificateCommand(certificateId, body.Reason), cancellationToken);
        return NoContent();
    }

    [HttpGet("students/me/course-certificates")]
    [Authorize(Policy = Policies.StudentOnly)]
    public async Task<ActionResult<IReadOnlyList<MyCertificateDto>>> GetMyCertificates(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMyCertificatesQuery(), cancellationToken));

    [HttpGet("course-certificates/{certificateId:guid}/pdf")]
    [EnableRateLimiting(RateLimitSettings.HeavyExportPolicyName)]
    public async Task<IActionResult> GetCertificatePdf(Guid certificateId, CancellationToken cancellationToken)
    {
        var file = await sender.Send(new GetCourseCertificatePdfQuery(certificateId), cancellationToken);
        return File(file.Content, "application/pdf", file.FileName);
    }

    [HttpGet("verify/course/{code}")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSettings.PublicFormPolicyName)]
    public async Task<ActionResult<PublicCourseCertificateDto>> VerifyCertificate(string code, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new VerifyCourseCertificateQuery(code), cancellationToken));

    // --- Release notes (N6) ---

    [HttpGet("release-notes")]
    public async Task<ActionResult<IReadOnlyList<ReleaseNoteDto>>> GetReleaseNotes([FromQuery] bool includeDrafts, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetReleaseNotesQuery(includeDrafts), cancellationToken));

    [HttpPost("platform/release-notes")]
    [Authorize(Policy = Policies.SuperAdminOnly)]
    public async Task<IActionResult> SaveReleaseNote([FromBody] SaveReleaseNoteCommand command, CancellationToken cancellationToken) =>
        Ok(new { id = await sender.Send(command, cancellationToken) });
}
