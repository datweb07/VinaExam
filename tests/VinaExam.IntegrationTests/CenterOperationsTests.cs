using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Api.Controllers.V1;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.CenterCare;
using VinaExam.Application.Features.Files;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Application.Features.Platform;
using VinaExam.Application.Features.StudentPortal;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>Delegated staff access (B3, A1), enrollment approval (B2, A2) and the center care features of V3 §6.</summary>
[Collection(nameof(ApiCollection))]
public sealed class CenterOperationsTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public void EveryStaffAndCenterAction_NamesWhoMayCallIt()
    {
        Type[] controllers =
        [
            typeof(CenterCareController), typeof(EnterpriseAdminController), typeof(PayrollController), typeof(AdminController),
            typeof(AssignmentWorkflowController), typeof(ClassContentController), typeof(FilesController),
        ];
        // Open to every signed-in account on purpose: the handler decides per record or per role.
        string[] signedInOnly = ["GetCertificatePdf", "GetReleaseNotes"];
        var missing = (
            from c in controllers
            from m in c.GetMethods()
            where m.GetCustomAttributes(typeof(HttpMethodAttribute), true).Length > 0
            let rules = m.GetCustomAttributes(true).Concat(c == typeof(CenterCareController) || c == typeof(EnterpriseAdminController) || c == typeof(PayrollController) || c == typeof(AdminController)
                ? [] : c.GetCustomAttributes(true)).ToList()
            where !rules.Any(r => r is IAllowAnonymous || r is IAuthorizeData) && !signedInOnly.Contains(m.Name)
            select $"{c.Name}.{m.Name}").ToList();
        missing.Should().BeEmpty();
    }

    [Fact]
    public async Task StaffPermission_OpensOnlyItsOwnArea_AndRevokingWorksOnTheNextRequest()
    {
        using var staff = await CreateAndSignInAsync(UserRole.Teacher);
        var staffId = await CurrentUserIdAsync(staff);
        (await staff.GetAsync("/api/v1/leads")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var grantId = await GrantAsync(staffId, null, StaffPermissions.LeadsManage);
        (await staff.GetAsync("/api/v1/leads")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await staff.GetAsync("/api/v1/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await staff.GetAsync("/api/v1/staff-permissions")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        (await admin.DeleteAsync($"/api/v1/staff-permissions/grants/{grantId}")).IsSuccessStatusCode.Should().BeTrue();
        (await staff.GetAsync("/api/v1/leads")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FinancePermission_NeedsTwoFactor()
    {
        using var staff = await CreateAndSignInAsync(UserRole.Teacher);
        var staffId = await CurrentUserIdAsync(staff);
        await GrantAsync(staffId, null, StaffPermissions.FinanceLedgerRead);
        const string url = "/api/v1/cash-book?from=2026-01-01&to=2026-01-31";
        (await staff.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await WithDbAsync(Guid.Empty, (db, _) =>
        {
            var user = db.Users.Single(u => u.Id == staffId);
            db.Entry(user).Property(u => u.TwoFactorEnabled).CurrentValue = true;
            return 0;
        });
        (await staff.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Payroll sits in an admin-only controller and still answers only to its own permission.
        (await staff.GetAsync("/api/v1/payroll/rates")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await GrantAsync(staffId, null, StaffPermissions.FinancePayrollManage);
        (await staff.GetAsync("/api/v1/payroll/rates")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task StudentsAndParents_NeverGainAccessThroughAPermissionSet()
    {
        using var student = await CreateAndSignInAsync(UserRole.Student);
        await GrantAsync(await CurrentUserIdAsync(student), null, StaffPermissions.LeadsManage);
        (await student.GetAsync("/api/v1/leads")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BranchStaff_SeeAndChangeOnlyTheirBranch()
    {
        var (mine, other) = await WithDbAsync(Guid.Empty, (db, _) =>
        {
            var a = Branch.Create("A" + Guid.NewGuid().ToString("N")[..6], "Chi nhánh A");
            var b = Branch.Create("B" + Guid.NewGuid().ToString("N")[..6], "Chi nhánh B");
            db.Branches.AddRange(a, b);
            return (a.Id, b.Id);
        });
        using var staff = await CreateAndSignInAsync(UserRole.Teacher);
        await GrantAsync(await CurrentUserIdAsync(staff), mine, StaffPermissions.LeadsManage);
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        var otherLead = await CreateLeadAsync(admin, other);
        var myLead = await CreateLeadAsync(staff, mine);

        var list = await staff.GetStringAsync("/api/v1/leads");
        list.Should().Contain(myLead.ToString()).And.NotContain(otherLead.ToString());
        (await staff.GetAsync($"/api/v1/leads/{otherLead}/activities")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var outside = await staff.PostAsJsonAsync("/api/v1/leads", new { fullName = "Người ngoài", phone = "0900000001", branchId = other });
        outside.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var note = await staff.PostAsJsonAsync($"/api/v1/leads/{myLead}/activities", new { kind = "Call", content = "Đã gọi" });
        note.StatusCode.Should().Be(HttpStatusCode.Created);
        (await staff.GetStringAsync($"/api/v1/leads/{myLead}/activities")).Should().Contain("Đã gọi");
    }

    [Fact]
    public async Task TransferRequestedByParent_MovesTheStudentWhenApproved_AndOnlyOnce()
    {
        var from = await CreateClassAsync();
        var target = await WithDbAsync(Guid.Empty, (db, teacherId) =>
        {
            var c = ClassGroup.Create(db.Courses.Select(x => x.Id).First(), "TG-" + Guid.NewGuid().ToString("N")[..8], "Lớp đích", teacherId, 5, DateOnly.FromDateTime(DateTime.UtcNow));
            db.ClassGroups.Add(c);
            return c.Id;
        });
        var childId = await UserIdAsync("student@vinaexam.vn");
        using var parent = await SignInAsync("parent@vinaexam.vn", "Parent@123");
        using var stranger = await CreateAndSignInAsync(UserRole.Parent);
        var body = new { requestType = "Transfer", fromClassGroupId = from, targetClassGroupId = target, reason = "Đổi giờ", studentId = childId };
        (await stranger.PostAsJsonAsync("/api/v1/parents/me/enrollment-requests", body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var created = await parent.PostAsJsonAsync("/api/v1/parents/me/enrollment-requests", body);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var request = (await created.Content.ReadFromJsonAsync<StudentEnrollmentRequestDto>(JsonOptions))!;
        (await parent.PostAsJsonAsync("/api/v1/parents/me/enrollment-requests", body)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        var queue = (await admin.GetFromJsonAsync<List<StudentEnrollmentRequestDto>>("/api/v1/classes/enrollment-requests?status=Pending", JsonOptions))!;
        queue.Single(r => r.Id == request.Id).Review!.TargetMaxStudents.Should().Be(5);

        var approve = await admin.PostAsJsonAsync($"/api/v1/classes/enrollment-requests/{request.Id}/resolve", new { approve = true });
        approve.StatusCode.Should().Be(HttpStatusCode.NoContent, await approve.Content.ReadAsStringAsync());
        var statuses = await WithDbAsync(Guid.Empty, (db, _) => db.Enrollments.Where(e => e.StudentId == childId && (e.ClassGroupId == from || e.ClassGroupId == target))
            .ToDictionary(e => e.ClassGroupId, e => e.Status));
        statuses[target].Should().Be(EnrollmentStatus.Active);
        statuses[from].Should().NotBe(EnrollmentStatus.Active);

        var again = await admin.PostAsJsonAsync($"/api/v1/classes/enrollment-requests/{request.Id}/resolve", new { approve = true });
        ((int)again.StatusCode).Should().BeInRange(400, 422);
    }

    [Fact]
    public async Task ParentMessage_ReachesTheTeacherWithItsFile_AndNobodyElse()
    {
        var classId = await CreateClassAsync();
        var childId = await UserIdAsync("student@vinaexam.vn");
        var teacherId = await UserIdAsync("teacher@vinaexam.vn");
        using var parent = await SignInAsync("parent@vinaexam.vn", "Parent@123");
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        using var stranger = await CreateAndSignInAsync(UserRole.Teacher);
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent("%PDF-1.4\n%%EOF\n"u8.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", "don-xin-phep.pdf");
        var uploaded = await parent.PostAsync("/api/v1/files", form);
        uploaded.IsSuccessStatusCode.Should().BeTrue(await uploaded.Content.ReadAsStringAsync());
        var asset = (await uploaded.Content.ReadFromJsonAsync<FileAssetDto>(JsonOptions))!;

        var subject = "Xin gặp " + classId;
        var sent = await parent.PostAsJsonAsync("/api/v1/parents/messages/threads", new { studentId = childId, teacherUserId = teacherId, classGroupId = classId, subject, body = "Nhờ thầy xem đơn", fileIds = new[] { asset.Id } });
        sent.StatusCode.Should().Be(HttpStatusCode.Created, await sent.Content.ReadAsStringAsync());
        var thread = (await sent.Content.ReadFromJsonAsync<ParentThreadSummaryDto>(JsonOptions))!;

        var inbox = (await teacher.GetFromJsonAsync<List<ParentThreadSummaryDto>>("/api/v1/parents/messages/threads", JsonOptions))!;
        inbox.Single(t => t.Id == thread.Id).UnreadCount.Should().Be(1);
        var detail = (await teacher.GetFromJsonAsync<ParentThreadDetailDto>($"/api/v1/parents/messages/threads/{thread.Id}", JsonOptions))!;
        detail.Messages.Single().Files!.Single().FileName.Should().Be("don-xin-phep.pdf");
        (await teacher.GetAsync(asset.Url)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await stranger.GetAsync(asset.Url)).IsSuccessStatusCode.Should().BeFalse();
        (await stranger.GetAsync($"/api/v1/parents/messages/threads/{thread.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await teacher.PostAsJsonAsync($"/api/v1/parents/messages/threads/{thread.Id}/replies", new { body = "Tôi đã nhận" })).IsSuccessStatusCode.Should().BeTrue();
        var mine = (await parent.GetFromJsonAsync<List<ParentThreadSummaryDto>>("/api/v1/parents/messages/threads", JsonOptions))!;
        mine.Single(t => t.Id == thread.Id).UnreadCount.Should().Be(1);
    }

    [Fact]
    public async Task StudentImport_DryRunSavesNothing_AndAppliedRowsKeepTheirFields()
    {
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        var email = $"import-{Guid.NewGuid():N}@vinaexam.vn";
        var code = "HV" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        object Row(string mail, string? studentCode) => new { email = mail, fullName = "Lê Văn Nhập", fields = new { studentCode, dateOfBirth = "2012-05-01", school = "THCS A", guardianPhone = "0901234567" } };

        var dry = await PostAsync<StudentImportResult>(admin, "/api/v1/student-records/import", new { dryRun = true, rows = new[] { Row(email, code) } });
        dry.Created.Should().Be(1);
        dry.Applied.Should().BeFalse();
        (await WithDbAsync(Guid.Empty, (db, _) => db.Users.Any(u => u.Email == email))).Should().BeFalse();

        var bad = await PostAsync<StudentImportResult>(admin, "/api/v1/student-records/import", new { dryRun = false, rows = new[] { Row(email, code), Row(email, null), Row("teacher@vinaexam.vn", null) } });
        bad.Applied.Should().BeFalse();
        bad.Rows.Select(r => r.Error).Should().Equal(null, "duplicateEmail", "notStudent");

        (await PostAsync<StudentImportResult>(admin, "/api/v1/student-records/import", new { dryRun = false, rows = new[] { Row(email, code) } })).Applied.Should().BeTrue();
        var id = await UserIdAsync(email);
        var record = (await admin.GetFromJsonAsync<StudentRecordFields>($"/api/v1/users/{id}/student-record", JsonOptions))!;
        record.StudentCode.Should().Be(code);
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        (await teacher.GetAsync($"/api/v1/users/{id}/student-record")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ConsentAndFeedback_StayBetweenTheParentAndTheCenter()
    {
        var classId = await CreateClassAsync();
        var childId = await UserIdAsync("student@vinaexam.vn");
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        using var parent = await SignInAsync("parent@vinaexam.vn", "Parent@123");
        using var stranger = await CreateAndSignInAsync(UserRole.Parent);
        using var otherCenter = await SignInAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");

        var formId = await CreatedIdAsync(await admin.PostAsJsonAsync("/api/v1/consent-forms", new { classGroupId = classId, title = "Dùng ảnh lớp", body = "Đăng ảnh hoạt động", purpose = "Giới thiệu lớp học" }));
        var answer = $"/api/v1/parents/me/consent-forms/{formId}/answers";
        (await stranger.PostAsJsonAsync(answer, new { studentId = childId, agreed = true })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await parent.PostAsJsonAsync(answer, new { studentId = childId, agreed = true })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await parent.PostAsJsonAsync(answer, new { studentId = childId, agreed = false, note = "Đổi ý" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var answers = (await admin.GetFromJsonAsync<List<ConsentAnswerDto>>($"/api/v1/consent-forms/{formId}/answers", JsonOptions))!;
        answers.Single(a => a.StudentId == childId).Agreed.Should().BeFalse();
        (await WithDbAsync(Guid.Empty, (db, _) => db.ConsentFormResponses.Count(r => r.ConsentFormId == formId))).Should().Be(2);
        (await otherCenter.GetAsync($"/api/v1/consent-forms/{formId}/answers")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.PostAsync($"/api/v1/consent-forms/{formId}/close", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await parent.PostAsJsonAsync(answer, new { studentId = childId, agreed = true })).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var feedbackId = await CreatedIdAsync(await parent.PostAsJsonAsync("/api/v1/center-feedback", new { studentId = childId, isComplaint = true, subject = "Phòng học nóng", body = "Nhờ trung tâm kiểm tra" }));
        (await stranger.GetAsync($"/api/v1/center-feedback/{feedbackId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otherCenter.GetAsync($"/api/v1/center-feedback/{feedbackId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.PostAsJsonAsync($"/api/v1/center-feedback/{feedbackId}/replies", new { body = "Đã sửa máy lạnh" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var detail = (await parent.GetFromJsonAsync<CenterFeedbackDetailDto>($"/api/v1/center-feedback/{feedbackId}", JsonOptions))!;
        detail.Feedback.Status.Should().Be(CenterFeedbackStatus.InProgress);
        detail.Messages.Should().HaveCount(2);
    }

    [Fact]
    public async Task CashVoucher_CountsUntilItIsVoided_AndNeverTouchesTuition()
    {
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        var category = "Điện " + Guid.NewGuid().ToString("N")[..6];
        (await admin.PostAsJsonAsync("/api/v1/cash-book/vouchers", new { direction = "Payment", category, amount = 1000.5, occurredOn = "2026-03-02" })).IsSuccessStatusCode.Should().BeFalse();
        var ledgerBefore = await WithDbAsync(Guid.Empty, (db, _) => db.LedgerEntries.Count());
        var id = await CreatedIdAsync(await admin.PostAsJsonAsync("/api/v1/cash-book/vouchers", new { direction = "Payment", category, amount = 1000, occurredOn = "2026-03-02" }));
        const string url = "/api/v1/cash-book?from=2026-03-01&to=2026-03-31";
        (await admin.GetFromJsonAsync<CashBookDto>(url, JsonOptions))!.ByCategory.Should().Contain(c => c.Category == category && c.Amount == 1000);

        (await admin.PostAsJsonAsync($"/api/v1/cash-book/vouchers/{id}/void", new { reason = "Nhập nhầm" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var after = (await admin.GetFromJsonAsync<CashBookDto>(url, JsonOptions))!;
        after.ByCategory.Should().NotContain(c => c.Category == category);
        after.Vouchers.Should().Contain(v => v.Id == id && v.VoidReason == "Nhập nhầm");
        (await WithDbAsync(Guid.Empty, (db, _) => db.LedgerEntries.Count())).Should().Be(ledgerBefore);
    }

    [Fact]
    public async Task Certificate_NeedsTheConditions_AndStopsBeingValidWhenRevoked()
    {
        var courseId = await WithDbAsync(Guid.Empty, (db, _) =>
        {
            var c = Course.Create("CERT" + Guid.NewGuid().ToString("N")[..6], "Khóa có chứng nhận", 1_000_000m, 10);
            db.Courses.Add(c);
            return c.Id;
        });
        var classId = await CreateClassAsync(courseId: courseId);
        var studentId = await UserIdAsync("student@vinaexam.vn");
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        var issueUrl = $"/api/v1/classes/{classId}/certificates";
        var issueBody = new { studentIds = new[] { studentId } };
        (await admin.PutAsJsonAsync($"/api/v1/courses/{courseId}/certificate-rule", new { minProgressPercent = 0, minAttendancePercent = 80, minAverageScore = 0, isEnabled = true })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.PostAsJsonAsync(issueUrl, issueBody)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await admin.PutAsJsonAsync($"/api/v1/courses/{courseId}/certificate-rule", new { minProgressPercent = 0, minAttendancePercent = 0, minAverageScore = 0, isEnabled = true })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.PostAsJsonAsync(issueUrl, issueBody)).StatusCode.Should().Be(HttpStatusCode.OK);

        var mine = (await student.GetFromJsonAsync<List<MyCertificateDto>>("/api/v1/students/me/course-certificates", JsonOptions))!.Single(c => c.CourseName == "Khóa có chứng nhận");
        (await student.GetByteArrayAsync($"/api/v1/course-certificates/{mine.Id}/pdf"))[..4].Should().Equal("%PDF"u8.ToArray());
        using var other = await CreateAndSignInAsync(UserRole.Student);
        (await other.GetAsync($"/api/v1/course-certificates/{mine.Id}/pdf")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var visitor = factory.CreateClient();
        (await visitor.GetFromJsonAsync<PublicCourseCertificateDto>($"/api/v1/verify/course/{mine.Code}", JsonOptions))!.IsValid.Should().BeTrue();
        (await admin.PostAsJsonAsync($"/api/v1/course-certificates/{mine.Id}/revoke", new { reason = "Cấp nhầm" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await visitor.GetFromJsonAsync<PublicCourseCertificateDto>($"/api/v1/verify/course/{mine.Code}", JsonOptions))!.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task AdmissionPage_ShowsOnlyWhatTheCenterChose_AndMakesOneLeadPerPerson()
    {
        await CreateClassAsync();
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        using var visitor = factory.CreateClient();
        object Settings(bool on) => new { isEnabled = on, introduction = "Xin chào", showSchedule = true, showTeachers = false, showFees = false };
        (await admin.PutAsJsonAsync("/api/v1/admission-page", Settings(false))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await visitor.GetAsync("/api/v1/public/admission/default")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.PutAsJsonAsync("/api/v1/admission-page", Settings(true))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var page = (await visitor.GetFromJsonAsync<PublicAdmissionPageDto>("/api/v1/public/admission/default", JsonOptions))!;
        page.Courses.Should().NotBeEmpty().And.OnlyContain(c => c.TuitionFee == null && c.Classes.All(g => g.TeacherName == null));

        var phone = "09" + Random.Shared.Next(10_000_000, 99_999_999);
        var lead = new { fullName = "Khách quan tâm", phone, agreeToContact = true };
        (await visitor.PostAsJsonAsync("/api/v1/public/admission/default/leads", new { fullName = "Khách", phone, agreeToContact = false })).IsSuccessStatusCode.Should().BeFalse();
        (await visitor.PostAsJsonAsync("/api/v1/public/admission/default/leads", lead)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await visitor.PostAsJsonAsync("/api/v1/public/admission/default/leads", lead)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await WithDbAsync(Guid.Empty, (db, _) => db.AdmissionLeads.Count(l => l.Phone == phone))).Should().Be(1);
    }

    [Fact]
    public async Task ChildAlerts_AreSentOncePerEvent_AndRespectSharing()
    {
        var classId = await CreateClassAsync();
        var childId = await UserIdAsync("student@vinaexam.vn");
        var parentId = await UserIdAsync("parent@vinaexam.vn");
        var title = "Bài quá hạn " + classId;
        await WithDbAsync(Guid.Empty, (db, teacherId) =>
        {
            db.Assignments.Add(Assignment.Create(classId, title, DateTimeOffset.UtcNow.AddDays(-1), 10m, true, teacherId));
            return 0;
        });
        using var parent = await SignInAsync("parent@vinaexam.vn", "Parent@123");
        (await parent.PutAsJsonAsync("/api/v1/parents/me/alert-rules", new { studentId = childId, onMissingWork = true, weeklyEmail = false })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        Task<int> Count() => WithDbAsync(Guid.Empty, (db, _) => db.Notifications.Count(n => n.UserId == parentId && n.Message.Contains(title)));
        await SetShareScheduleAsync(false);
        await RunAlertsAsync();
        (await Count()).Should().Be(0);
        await SetShareScheduleAsync(true);
        await RunAlertsAsync();
        await RunAlertsAsync();
        (await Count()).Should().Be(1);

        async Task RunAlertsAsync()
        {
            using var scope = factory.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(Tenant.DefaultTenantId, Tenant.DefaultTenantSlug);
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(new RunChildAlertsCommand());
        }

        Task<int> SetShareScheduleAsync(bool share) => WithDbAsync(Guid.Empty, (db, _) =>
        {
            var link = db.ParentStudentLinks.Single(l => l.ParentId == parentId && l.StudentId == childId);
            db.Entry(link).Property(l => l.StudentShareScheduleConsent).CurrentValue = share;
            return 0;
        });
    }

    private async Task<Guid> GrantAsync(Guid userId, Guid? branchId, params string[] permissions) => await WithDbAsync(Guid.Empty, (db, _) =>
    {
        var set = StaffPermissionSet.Create("T" + Guid.NewGuid().ToString("N")[..8], "Bộ quyền thử", permissions);
        db.StaffPermissionSets.Add(set);
        var grant = UserPermissionGrant.Create(userId, set.Id, branchId);
        db.UserPermissionGrants.Add(grant);
        return grant.Id;
    });

    private static async Task<Guid> CurrentUserIdAsync(HttpClient client)
    {
        using var json = JsonDocument.Parse(await client.GetStringAsync("/api/v1/auth/me"));
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateLeadAsync(HttpClient client, Guid branchId) =>
        await CreatedIdAsync(await client.PostAsJsonAsync("/api/v1/leads", new { fullName = "Khách " + Guid.NewGuid().ToString("N")[..6], phone = "0900000000", branchId }));

    private static async Task<Guid> CreatedIdAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.Created, body);
        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    private async Task<Guid> CreateClassAsync(DateOnly? startDate = null, Guid? courseId = null)
    {
        var studentId = await UserIdAsync("student@vinaexam.vn");
        return await WithDbAsync(Guid.Empty, (db, teacherId) =>
        {
            var group = ClassGroup.Create(
                courseId ?? db.Courses.Select(c => c.Id).First(),
                "CC-" + Guid.NewGuid().ToString("N")[..8],
                "Lớp kiểm thử",
                teacherId,
                20,
                startDate ?? DateOnly.FromDateTime(DateTime.UtcNow));
            db.ClassGroups.Add(group);
            db.Enrollments.Add(Enrollment.Create(group.Id, studentId, DateTimeOffset.UtcNow));
            return group.Id;
        });
    }

    [Fact]
    public async Task Todo_ListsOpenWork_AndDropsItOnceDone()
    {
        var classId = await CreateClassAsync();
        var studentId = await UserIdAsync("student@vinaexam.vn");
        var title = "Bài cần làm " + Guid.NewGuid().ToString("N")[..6];
        var invoiceCode = "TD" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var assignmentId = await WithDbAsync(Guid.Empty, (db, teacherId) =>
        {
            var a = Assignment.Create(classId, title, DateTimeOffset.UtcNow.AddDays(2), 10m, true, teacherId);
            db.Assignments.Add(a);
            db.Invoices.Add(Invoice.Create(invoiceCode, studentId, classId, "Học phí " + invoiceCode, 900_000m, 0m, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3)), null, DateTimeOffset.UtcNow));
            return a.Id;
        });
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        var todo = (await student.GetFromJsonAsync<List<StudentWorkItemDto>>("/api/v1/students/me/todo", JsonOptions))!;
        todo.Should().ContainSingle(t => t.ItemId == assignmentId).Which.IsOverdue.Should().BeFalse();
        var tuition = todo.Should().ContainSingle(t => t.Title.Contains(invoiceCode)).Subject;
        tuition.IsOverdue.Should().BeTrue();
        tuition.Amount.Should().Be(900_000m);

        await WithDbAsync(Guid.Empty, (db, _) =>
        {
            db.Assignments.Remove(db.Assignments.Single(a => a.Id == assignmentId));
            db.Invoices.Include(i => i.LedgerEntries).Single(i => i.InvoiceCode == invoiceCode).RecordPayment(900_000m, null, null, null, DateTimeOffset.UtcNow);
            return 0;
        });
        todo = (await student.GetFromJsonAsync<List<StudentWorkItemDto>>("/api/v1/students/me/todo", JsonOptions))!;
        todo.Should().NotContain(t => t.ItemId == assignmentId || t.Title.Contains(invoiceCode));
    }

    [Fact]
    public async Task LeaveEvidence_IsReadableByTheTeacher_ButNotByOthers()
    {
        var classId = await CreateClassAsync();
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        using var form = new MultipartFormDataContent { { new ByteArrayContent("don xin nghi"u8.ToArray()), "file", "don.txt" } };
        using var uploaded = await student.PostAsync("/api/v1/files", form);
        uploaded.StatusCode.Should().Be(HttpStatusCode.Created, await uploaded.Content.ReadAsStringAsync());
        var file = (await uploaded.Content.ReadFromJsonAsync<FileAssetDto>(JsonOptions))!;
        var leave = await PostAsync<StudentLeaveRequestDto>(student, "/api/v1/students/me/leave-requests", new { classGroupId = classId, reason = "Ốm", fileId = file.Id });
        leave.AttachmentUrl.Should().Be(file.Url);

        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        using var stranger = await CreateAndSignInAsync(UserRole.Teacher);
        (await teacher.GetAsync(file.Url)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await stranger.GetAsync(file.Url)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // A file ID alone must not be enough to attach (and so publish) somebody else's file.
        using var other = await CreateAndSignInAsync(UserRole.Student);
        var otherId = await CurrentUserIdAsync(other);
        await WithDbAsync(Guid.Empty, (db, _) => { db.Enrollments.Add(Enrollment.Create(classId, otherId, DateTimeOffset.UtcNow)); return 0; });
        (await other.PostAsJsonAsync("/api/v1/students/me/leave-requests", new { classGroupId = classId, reason = "x", fileId = file.Id }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FamilyTuitionAndReceipt_StayWithinTheFamily()
    {
        var studentId = await UserIdAsync("student@vinaexam.vn");
        var (invoiceId, entryId) = await WithDbAsync(Guid.Empty, (db, _) =>
        {
            var invoice = Invoice.Create("FT" + Guid.NewGuid().ToString("N")[..8], studentId, null, "Học phí tháng 1", 1_000_000m, 0m, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(9)), null, DateTimeOffset.UtcNow);
            db.Invoices.Add(invoice);
            var entry = invoice.RecordPayment(400_000m, "PT-1", null, null, DateTimeOffset.UtcNow);
            db.SaveChanges();
            return (invoice.Id, entry.Id);
        });
        using var parent = await SignInAsync("parent@vinaexam.vn", "Parent@123");
        var family = (await parent.GetFromJsonAsync<FamilyTuitionDto>("/api/v1/parents/me/tuition", JsonOptions))!;
        family.Payments.Should().Contain(p => p.EntryId == entryId && p.Amount == 400_000m);
        family.BalanceDue.Should().Be(family.Children.Sum(c => c.BalanceDue)).And.BeGreaterThanOrEqualTo(600_000m);

        var url = $"/api/v1/invoices/{invoiceId}/payments/{entryId}/receipt.pdf";
        var pdf = await parent.GetByteArrayAsync(url);
        pdf.Take(4).Should().Equal("%PDF"u8.ToArray());
        using var stranger = await CreateAndSignInAsync(UserRole.Parent);
        (await stranger.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        (await teacher.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await parent.GetAsync($"/api/v1/invoices/{invoiceId}/payments/{Guid.NewGuid()}/receipt.pdf")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Settlement_CountsOnlySessionsSinceEnrolling()
    {
        using var newStudent = await CreateAndSignInAsync(UserRole.Student);
        var studentId = await CurrentUserIdAsync(newStudent);
        var enrollmentId = await WithDbAsync(Guid.Empty, (db, teacherId) =>
        {
            var now = DateTimeOffset.UtcNow;
            var course = Course.Create("ST" + Guid.NewGuid().ToString("N")[..6], "Khóa tính phí", 1_000_000m, 10);
            db.Courses.Add(course);
            var room = Classroom.Create("R" + Guid.NewGuid().ToString("N")[..6], "Phòng tính phí", 10);
            db.Classrooms.Add(room);
            var group = ClassGroup.Create(course.Id, "ST-" + Guid.NewGuid().ToString("N")[..8], "Lớp tính phí", teacherId, 10, DateOnly.FromDateTime(now.UtcDateTime));
            db.ClassGroups.Add(group);
            foreach (var day in new[] { -40, -20, -10, 10 }) // The first one is before the student joined.
            {
                db.ClassSessions.Add(ClassSession.Create(group.Id, room.Id, teacherId, now.AddDays(day), now.AddDays(day).AddHours(2)));
            }

            var enrollment = Enrollment.Create(group.Id, studentId, now.AddDays(-30));
            db.Enrollments.Add(enrollment);
            var invoice = Invoice.Create("ST" + Guid.NewGuid().ToString("N")[..8], studentId, group.Id, "Học phí", 900_000m, 0m, DateOnly.FromDateTime(now.UtcDateTime), null, now);
            db.Invoices.Add(invoice);
            invoice.RecordPayment(900_000m, null, null, null, now);
            db.SaveChanges();
            return enrollment.Id;
        });
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        var result = (await admin.GetFromJsonAsync<EnrollmentSettlementDto>($"/api/v1/enrollments/{enrollmentId}/settlement", JsonOptions))!;
        result.TotalSessions.Should().Be(9);
        result.DeliveredSessions.Should().Be(2);
        result.Balance.Should().Be(700_000m);
        (await newStudent.GetAsync($"/api/v1/enrollments/{enrollmentId}/settlement")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SurveyReport_HidesAnswersUntilFiveStudentsHaveReplied()
    {
        var classId = await CreateClassAsync();
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        async Task<ClassSurveyReportDto> ReportAfterAsync(int answers)
        {
            await WithDbAsync(Guid.Empty, (db, _) =>
            {
                var tenantId = db.Tenants.Single(t => t.Slug == "default").Id;
                for (var i = 0; i < answers; i++)
                {
                    db.ClassFeedbackSurveys.Add(ClassFeedbackSurvey.Create(tenantId, classId, Guid.NewGuid(), 4, "Góp ý", DateTimeOffset.UtcNow));
                }

                return 0;
            });
            var report = await admin.GetFromJsonAsync<ClassSurveyReportResult>("/api/v1/reports/class-surveys", JsonOptions);
            return report!.Classes.Single(c => c.ClassGroupId == classId);
        }

        var early = await ReportAfterAsync(4);
        early.Responses.Should().Be(4);
        early.AverageRating.Should().BeNull();
        early.Comments.Should().BeNull();
        var full = await ReportAfterAsync(1);
        full.AverageRating.Should().Be(4);
        full.RatingCounts.Should().Equal(0, 0, 0, 5, 0);
        full.Comments.Should().HaveCount(5);

        (await admin.GetAsync("/api/v1/reports/room-usage?from=2026-01-01&to=2026-01-31")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.GetAsync("/api/v1/reports/room-usage?from=2026-02-01&to=2026-01-31")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PaperExam_PrintsForTheOwner_AndSupportTicketsShowReplyDeadline()
    {
        var examId = await WithDbAsync(Guid.Empty, (db, _) => db.Exams.Where(e => e.IsPublished && e.MatrixRules.Count > 0).Select(e => e.Id).First());
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        using var printed = await admin.GetAsync($"/api/v1/exams/{examId}/print.pdf?versions=2");
        printed.StatusCode.Should().Be(HttpStatusCode.OK, await printed.Content.ReadAsStringAsync());
        (await printed.Content.ReadAsByteArrayAsync()).Take(4).Should().Equal("%PDF"u8.ToArray());
        (await admin.GetAsync($"/api/v1/exams/{examId}/print.pdf?versions=99")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var stranger = await CreateAndSignInAsync(UserRole.Teacher);
        (await stranger.GetAsync($"/api/v1/exams/{examId}/print.pdf")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var platform = await SignInAsync("superadmin@vinaexam.vn", "SuperAdmin@123");
        var ticket = await PostAsync<JsonElement>(admin, "/api/v1/tenants/support-tickets",
            new { subject = "Hạn trả lời", category = "General", priority = "Urgent", initialMessage = "Xin chào" });
        var id = ticket.GetProperty("id").GetGuid();
        async Task<PlatformSupportTicketDto> ReadAsync() =>
            (await platform.GetFromJsonAsync<PlatformSupportTicketDetailDto>($"/api/v1/platform/growth/tickets/{id}", JsonOptions))!.Ticket;
        var waiting = await ReadAsync();
        waiting.ReplyDueAt.Should().BeCloseTo(waiting.CreatedAt.AddHours(4), TimeSpan.FromMinutes(1));
        (await platform.PostAsJsonAsync($"/api/v1/platform/growth/tickets/{id}/reply", new { body = "Đang xử lý", isInternalNote = false })).EnsureSuccessStatusCode();
        var answered = await ReadAsync();
        answered.FirstRepliedAt.Should().NotBeNull();
        answered.ReplyDueAt.Should().BeNull();
    }

    [Fact]
    public async Task Payroll_CountsHoursAndStudents_AndStaysFrozenAfterClosing()
    {
        using var teacher = await CreateAndSignInAsync(UserRole.Teacher);
        var teacherId = await CurrentUserIdAsync(teacher);
        var classId = await CreateClassAsync();
        var studentId = await UserIdAsync("student@vinaexam.vn");
        var monthStart = new DateTimeOffset(2023, 3, 1, 0, 0, 0, TimeSpan.FromHours(7));
        await WithDbAsync(Guid.Empty, (db, _) =>
        {
            var room = Classroom.Create("P" + Guid.NewGuid().ToString("N")[..6], "Phòng lương", 10);
            db.Classrooms.Add(room);
            // 05:00 on 1 March in Vietnam is still February in UTC.
            foreach (var start in new[] { monthStart.AddHours(5), monthStart.AddDays(3), monthStart.AddHours(-3) })
            {
                var session = ClassSession.Create(classId, room.Id, teacherId, start.ToUniversalTime(), start.AddHours(1.5).ToUniversalTime());
                db.ClassSessions.Add(session);
                db.AttendanceRecords.Add(AttendanceRecord.Create(session.Id, studentId, AttendanceStatus.Present));
            }

            return 0;
        });
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        async Task SetRateAsync(decimal perHour) => (await admin.PutAsJsonAsync("/api/v1/payroll/rates",
            new { teacherId, ratePerSession = 100_000, makeupBonusPerSession = 0, effectiveFrom = "2023-01-01", ratePerHour = perHour, ratePerStudent = 5_000 })).EnsureSuccessStatusCode();
        async Task<TeacherPayrollRowDto> RowAsync() =>
            (await admin.GetFromJsonAsync<MonthlyPayrollSummaryDto>("/api/v1/payroll/summary?year=2023&month=3", JsonOptions))!.Teachers.Single(t => t.TeacherId == teacherId);

        await SetRateAsync(20_000m);
        await PostAsync<PayrollAdjustmentDto>(admin, "/api/v1/payroll/adjustments", new { teacherId, year = 2023, month = 3, amount = -50_000, reason = "Tạm ứng" });
        var open = await RowAsync();
        open.TotalTaughtSessions.Should().Be(2);
        open.TaughtHours.Should().Be(3m);
        open.AttendedStudents.Should().Be(2);
        open.TotalPayVnd.Should().Be(200_000m + 60_000m + 10_000m - 50_000m);

        var payslip = $"/api/v1/payroll/periods/2023/3/payslips/{teacherId}.pdf";
        (await admin.GetAsync(payslip)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await PostAsync<MonthlyPayrollSummaryDto>(admin, "/api/v1/payroll/periods/2023/3/close", new { });
        await SetRateAsync(999_000m);
        (await RowAsync()).TotalPayVnd.Should().Be(open.TotalPayVnd);
        (await admin.PostAsJsonAsync("/api/v1/payroll/adjustments", new { teacherId, year = 2023, month = 3, amount = 1, reason = "x" }))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await admin.GetByteArrayAsync(payslip)).Take(4).Should().Equal("%PDF"u8.ToArray());
        (await teacher.GetAsync(payslip)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await admin.PostAsync("/api/v1/payroll/periods/2023/3/reopen", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await RowAsync()).TotalPayVnd.Should().BeGreaterThan(open.TotalPayVnd);
        var next = DateTime.UtcNow.AddMonths(1);
        (await admin.PostAsJsonAsync($"/api/v1/payroll/periods/{next.Year}/{next.Month}/close", new { })).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Gradebook_ExemptsDropsAndLocks_TheSameForTeacherAndStudent()
    {
        var classId = await CreateClassAsync();
        var studentId = await UserIdAsync("student@vinaexam.vn");
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        object Cell(string title, decimal? score, bool isExempt = false, Guid? gradeId = null, decimal weight = 1m) =>
            new { gradeId, studentId, title, maxScore = 10, weight, score, isExempt };
        async Task<HttpStatusCode> SaveAsync(params object[] cells) =>
            (await teacher.PutAsJsonAsync($"/api/v1/classes/{classId}/grades/cells", new { cells })).StatusCode;
        async Task<decimal> ProgressAsync()
        {
            var book = (await teacher.GetFromJsonAsync<ClassGradebookDto>($"/api/v1/classes/{classId}/gradebook", JsonOptions))!;
            var mine = (await student.GetFromJsonAsync<List<StudentClassGradesDto>>("/api/v1/students/me/grades", JsonOptions))!.Single(g => g.ClassGroupId == classId);
            mine.FinalScore10.Should().Be(book.Rows.Single().FinalScore10);
            mine.ProgressScore10.Should().Be(book.Rows.Single().ProgressScore10);
            return mine.ProgressScore10;
        }

        (await SaveAsync(Cell("Miệng", 4), Cell("15 phút", 8), Cell("Giữa kỳ", 10, weight: 2), Cell("Vắng có phép", null, isExempt: true))).Should().Be(HttpStatusCode.NoContent);
        (await ProgressAsync()).Should().Be(8m); // (4 + 8 + 10 x 2) / 4
        (await teacher.PutAsJsonAsync($"/api/v1/classes/{classId}/gradebook/options", new { dropLowestAssignments = 0, dropLowestProgress = 1 })).EnsureSuccessStatusCode();
        (await ProgressAsync()).Should().Be(9.33m);

        var grades = (await teacher.GetFromJsonAsync<List<ProgressGradeDto>>($"/api/v1/classes/{classId}/grades", JsonOptions))!;
        var first = grades.Single(g => g.Title == "Miệng");
        (await SaveAsync(Cell("Miệng", 11, gradeId: first.Id))).Should().Be(HttpStatusCode.BadRequest);
        (await SaveAsync(Cell("Miệng", null, gradeId: first.Id))).Should().Be(HttpStatusCode.NoContent);
        (await teacher.GetFromJsonAsync<List<ProgressGradeDto>>($"/api/v1/classes/{classId}/grades", JsonOptions))!.Should().HaveCount(3);

        using var stranger = await CreateAndSignInAsync(UserRole.Teacher);
        (await stranger.PutAsJsonAsync($"/api/v1/classes/{classId}/grades/cells", new { cells = new[] { Cell("x", 1) } })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await teacher.PutAsJsonAsync($"/api/v1/classes/{classId}/gradebook/lock", new { isLocked = true })).EnsureSuccessStatusCode();
        (await SaveAsync(Cell("Mới", 5))).Should().Be(HttpStatusCode.UnprocessableEntity);
        (await teacher.PutAsJsonAsync($"/api/v1/classes/{classId}/gradebook/lock", new { isLocked = false })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        (await admin.PutAsJsonAsync($"/api/v1/classes/{classId}/gradebook/lock", new { isLocked = false })).EnsureSuccessStatusCode();
        (await SaveAsync(Cell("Mới", 5))).Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task MovingStudents_IsAllOrNothing()
    {
        var source = await CreateClassAsync();
        using var second = await CreateAndSignInAsync(UserRole.Student);
        var secondId = await CurrentUserIdAsync(second);
        var (target, enrollments) = await WithDbAsync(Guid.Empty, (db, teacherId) =>
        {
            db.Enrollments.Add(Enrollment.Create(source, secondId, DateTimeOffset.UtcNow));
            var small = ClassGroup.Create(db.Courses.Select(c => c.Id).First(), "MV-" + Guid.NewGuid().ToString("N")[..8], "Lớp nhỏ", teacherId, 1, DateOnly.FromDateTime(DateTime.UtcNow));
            db.ClassGroups.Add(small);
            db.SaveChanges();
            return (small.Id, db.Enrollments.Where(e => e.ClassGroupId == source).Select(e => e.Id).ToList());
        });
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        var url = $"/api/v1/classes/{source}/move-students";
        (await admin.PostAsJsonAsync(url, new { targetClassGroupId = target, enrollmentIds = enrollments, reason = "Gộp lớp" })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await WithDbAsync(Guid.Empty, (db, _) => db.Enrollments.Count(e => e.ClassGroupId == source && e.Status == EnrollmentStatus.Active))).Should().Be(2);

        var moved = await PostAsync<MoveStudentsResultDto>(admin, url, new { targetClassGroupId = target, enrollmentIds = enrollments.Take(1), reason = "Tách lớp" });
        moved.Moved.Should().Be(1);
        (await WithDbAsync(Guid.Empty, (db, _) => db.Enrollments.Count(e => e.ClassGroupId == target && e.Status == EnrollmentStatus.Active))).Should().Be(1);
        (await second.PostAsJsonAsync(url, new { targetClassGroupId = target, enrollmentIds = enrollments, reason = "x" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FeatureRollout_OpensAndSwitchesOffAtOnce()
    {
        const string Key = "lms.teaching_assistants";
        using var platform = await SignInAsync("superadmin@vinaexam.vn", "SuperAdmin@123");
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        async Task<bool> HasAsync() => (await admin.GetStringAsync("/api/v1/tenants/entitlements")).Contains($"\"{Key}\"", StringComparison.Ordinal);
        async Task<HttpStatusCode> SetAsync(string key, int percent, bool isOff) =>
            (await platform.PutAsJsonAsync($"/api/v1/platform/plans/feature-rollouts/{key}", new { percent, isOff, reason = "Kiểm thử" })).StatusCode;

        (await SetAsync(Key, 100, false)).Should().Be(HttpStatusCode.OK);
        (await HasAsync()).Should().BeTrue();
        (await SetAsync(Key, 100, true)).Should().Be(HttpStatusCode.OK);
        (await HasAsync()).Should().BeFalse();
        (await SetAsync(Key, 0, false)).Should().Be(HttpStatusCode.OK);
        (await platform.GetFromJsonAsync<List<FeatureRolloutDto>>("/api/v1/platform/plans/feature-rollouts", JsonOptions))!.Should().BeEmpty();
        (await SetAsync("lms.core", 0, true)).Should().Be(HttpStatusCode.BadRequest);
        (await SetAsync("nope", 10, false)).Should().Be(HttpStatusCode.BadRequest);
        (await admin.PutAsJsonAsync($"/api/v1/platform/plans/feature-rollouts/{Key}", new { percent = 100, isOff = false, reason = "x" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SupportTicket_GoesBothWaysAndStaysInsideTheCenter()
    {
        var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        var platform = await SignInAsync("superadmin@vinaexam.vn", "SuperAdmin@123");
        var otherCenter = await SignInAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");
        using var created = await admin.PostAsJsonAsync("/api/v1/tenants/support-tickets",
            new { subject = "Cần hỗ trợ", category = "Billing", priority = "Normal", initialMessage = "Xin chào" });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        (await platform.PostAsJsonAsync($"/api/v1/platform/growth/tickets/{id}/reply", new { body = "Trả lời khách", isInternalNote = false })).EnsureSuccessStatusCode();
        (await platform.PostAsJsonAsync($"/api/v1/platform/growth/tickets/{id}/reply", new { body = "Ghi chú kín", isInternalNote = true })).EnsureSuccessStatusCode();
        (await platform.PutAsJsonAsync($"/api/v1/platform/growth/tickets/{id}", new { status = "Resolved", priority = "Normal" })).EnsureSuccessStatusCode();

        var seen = await admin.GetStringAsync($"/api/v1/tenants/support-tickets/{id}");
        seen.Should().Contain("Trả lời khách").And.NotContain("Ghi chú kín");
        (await admin.PostAsJsonAsync($"/api/v1/tenants/support-tickets/{id}/reply", new { body = "Vẫn còn lỗi" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await admin.GetStringAsync($"/api/v1/tenants/support-tickets/{id}")).Should().Contain("\"status\":\"Open\"");

        (await otherCenter.GetAsync($"/api/v1/tenants/support-tickets/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otherCenter.PostAsJsonAsync($"/api/v1/tenants/support-tickets/{id}/reply", new { body = "x" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Student_CanStartASelfStudyGroup()
    {
        var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        var classes = JsonDocument.Parse(await student.GetStringAsync("/api/v1/classes")).RootElement;
        var classId = classes[0].GetProperty("id").GetGuid();
        using var response = await student.PostAsJsonAsync(
            $"/api/v1/students/me/classes/{classId}/self-study-groups", new { name = "Nhóm ôn tập", studyGoal = "Ôn thi", maxMembers = 5 });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsStringAsync()).Should().Contain("\"isLeader\":true");
    }

    private Task<Guid> UserIdAsync(string email) =>
        WithDbAsync(Guid.Empty, (db, _) => db.Users.Where(u => u.Email == email).Select(u => u.Id).Single());

    private async Task<T> WithDbAsync<T>(Guid classId, Func<AppDbContext, Guid, T> action)
    {
        _ = classId;
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(Tenant.DefaultTenantId, Tenant.DefaultTenantSlug);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var teacherId = await db.Users.Where(u => u.Email == "teacher@vinaexam.vn").Select(u => u.Id).SingleAsync();
        var result = action(db, teacherId);
        await db.SaveChangesAsync();
        return result;
    }

    private async Task<HttpClient> CreateAndSignInAsync(UserRole role)
    {
        var email = $"{Guid.NewGuid():N}@vinaexam.vn";
        using (var scope = factory.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(Tenant.DefaultTenantId, Tenant.DefaultTenantSlug);
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = User.Create(email, "Người khác", role);
            user.SetPasswordHash(scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(user, "Other@12345"));
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        return await SignInAsync(email, "Other@12345");
    }

    private async Task<HttpClient> SignInAsync(string email, string password, string tenant = "default")
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Slug", tenant);
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }
}
