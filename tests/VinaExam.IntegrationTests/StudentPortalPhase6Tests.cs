using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.StudentPortal;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class StudentPortalPhase6Tests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private HttpClient CreateClient(string? bearerToken = null)
    {
        var client = factory.CreateClient();
        if (!string.IsNullOrWhiteSpace(bearerToken))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        return client;
    }

    private async Task<AuthResponse> LoginAsync(string email, string password)
    {
        using var client = CreateClient();
        var response = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new LoginCommand(email, password));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
    }

    [Fact]
    public async Task StudentAssignmentDetail_RejectsNonStudentRolesWith401Or403()
    {
        var route = $"/api/v1/students/me/assignments/{Guid.NewGuid()}";

        using var anon = CreateClient();
        (await anon.GetAsync(new Uri(route, UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);
        (await adminClient.GetAsync(new Uri(route, UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        (await teacherClient.GetAsync(new Uri(route, UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var parentAuth = await LoginAsync("parent@vinaexam.vn", "Parent@123");
        using var parentClient = CreateClient(parentAuth.AccessToken);
        (await parentClient.GetAsync(new Uri(route, UriKind.Relative))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task StudentAssignments_ManualBatchAndScheduledGradesNeverLeakBeforePublish_AndIdorIsBlocked()
    {
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);
        using var teacherClient = CreateClient(teacherAuth.AccessToken);

        // Pick an existing class where seeded student@vinaexam.vn is enrolled
        var classes = await teacherClient.GetFromJsonAsync<List<ClassGroupDto>>(
            new Uri("/api/v1/classes", UriKind.Relative),
            JsonOptions);
        classes.Should().NotBeNullOrEmpty();

        var studentAuth = await LoginAsync("student@vinaexam.vn", "Student@123");
        using var studentClient = CreateClient(studentAuth.AccessToken);

        var studentClasses = await studentClient.GetFromJsonAsync<List<ClassGroupDto>>(
            new Uri("/api/v1/classes", UriKind.Relative),
            JsonOptions);
        studentClasses.Should().NotBeNullOrEmpty();
        var classId = studentClasses![0].Id;

        // Create an unenrolled student for IDOR verification
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var outsiderEmail = $"sp6-outsider-{suffix}@vinaexam.vn";
        var createOutsider = await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(outsiderEmail, "Outsider Student", "Student@123", UserRole.Student));
        createOutsider.StatusCode.Should().Be(HttpStatusCode.Created);
        var outsiderAuth = await LoginAsync(outsiderEmail, "Student@123");
        using var outsiderClient = CreateClient(outsiderAuth.AccessToken);

        // 1. Teacher creates a ManualBatch assignment with late penalty (past due by 1 day so late penalty triggers)
        var manualTitle = $"Phase6 ManualBatch {suffix}";
        var createManualRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classId}/assignments", UriKind.Relative),
            new
            {
                title = manualTitle,
                description = "Write a concise analysis.",
                dueAt = DateTimeOffset.UtcNow.AddHours(-25),
                maxScore = 10m,
                allowLateSubmission = true,
                latePenaltyPercentPerDay = 10m,
                allowResubmission = false,
                gradeReleasePolicy = AssignmentGradeReleasePolicy.ManualBatch,
            });
        createManualRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var manualAssignment = (await createManualRes.Content.ReadFromJsonAsync<AssignmentDto>(JsonOptions))!;

        // 2. Outsider cannot view assignment detail (IDOR -> 404)
        var idorRes = await outsiderClient.GetAsync(
            new Uri($"/api/v1/students/me/assignments/{manualAssignment.Id}", UriKind.Relative));
        idorRes.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 3. Enrolled student submits late
        var submitRes = await studentClient.PostAsJsonAsync(
            new Uri($"/api/v1/assignments/{manualAssignment.Id}/submissions", UriKind.Relative),
            new { textContent = "My Phase 6.1 essay submission.", fileUrl = (string?)null });
        submitRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var submission = (await submitRes.Content.ReadFromJsonAsync<AssignmentSubmissionDto>(JsonOptions))!;

        // 4. Teacher grades submission with publishImmediately = false + rubricScoresJson + feedback
        var rubricScoresJson = "[{\"criterionId\":\"c1\",\"points\":8,\"note\":\"Solid argument\"}]";
        var gradeRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/assignments/submissions/{submission.Id}/grade", UriKind.Relative),
            new
            {
                score = 8m,
                feedback = "Secret feedback before publish",
                rubricScoresJson,
                publishImmediately = false,
            });
        gradeRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 5. BEFORE PUBLISH: student must NOT see score, feedback, rubricScoresJson, or latePenaltyApplied
        var detailBefore = await studentClient.GetFromJsonAsync<StudentAssignmentItemDto>(
            new Uri($"/api/v1/students/me/assignments/{manualAssignment.Id}", UriKind.Relative),
            JsonOptions);
        detailBefore.Should().NotBeNull();
        detailBefore!.SubmissionStatus.Should().Be("AwaitingRelease");
        detailBefore.GradeVisibilityState.Should().Be("PendingRelease");
        detailBefore.IsGradePublished.Should().BeFalse();
        detailBefore.Score.Should().BeNull();
        detailBefore.Feedback.Should().BeNull();
        detailBefore.RubricScoresJson.Should().BeNull();
        detailBefore.LatePenaltyApplied.Should().Be(0m);
        detailBefore.LatePenaltyPercentPerDay.Should().Be(10m);
        detailBefore.AllowResubmission.Should().BeFalse();

        // List endpoint + AwaitingRelease filter must also hide score/feedback
        var awaitingList = await studentClient.GetFromJsonAsync<List<StudentAssignmentItemDto>>(
            new Uri($"/api/v1/students/me/assignments?classGroupId={classId}&status=AwaitingRelease", UriKind.Relative),
            JsonOptions);
        awaitingList.Should().Contain(x => x.AssignmentId == manualAssignment.Id && x.Score == null && x.Feedback == null);

        // /students/me/grades must NOT include the unpublished assignment grade
        var gradesBefore = await studentClient.GetFromJsonAsync<List<StudentClassGradesDto>>(
            new Uri("/api/v1/students/me/grades", UriKind.Relative),
            JsonOptions);
        gradesBefore.Should().NotBeNull();
        var classGradesBefore = gradesBefore!.FirstOrDefault(g => g.ClassGroupId == classId);
        classGradesBefore?.Components.Should().NotContain(i => i.Title == manualTitle);

        // 6. Teacher publishes grades
        var publishRes = await teacherClient.PostAsync(
            new Uri($"/api/v1/assignments/{manualAssignment.Id}/publish-grades", UriKind.Relative),
            content: null);
        publishRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 7. AFTER PUBLISH: student sees final score (with late penalty), feedback, and rubricScoresJson
        var detailAfter = await studentClient.GetFromJsonAsync<StudentAssignmentItemDto>(
            new Uri($"/api/v1/students/me/assignments/{manualAssignment.Id}", UriKind.Relative),
            JsonOptions);
        detailAfter.Should().NotBeNull();
        detailAfter!.SubmissionStatus.Should().Be("Graded");
        detailAfter.GradeVisibilityState.Should().Be("Published");
        detailAfter.IsGradePublished.Should().BeTrue();
        detailAfter.Score.Should().NotBeNull();
        detailAfter.LatePenaltyApplied.Should().BeGreaterThan(0m);
        detailAfter.Feedback.Should().Be("Secret feedback before publish");
        detailAfter.RubricScoresJson.Should().Be(rubricScoresJson);

        // /students/me/grades now includes the published assignment grade
        var gradesAfter = await studentClient.GetFromJsonAsync<List<StudentClassGradesDto>>(
            new Uri("/api/v1/students/me/grades", UriKind.Relative),
            JsonOptions);
        var classGradesAfter = gradesAfter!.FirstOrDefault(g => g.ClassGroupId == classId);
        classGradesAfter.Should().NotBeNull();
        classGradesAfter!.Components.Should().Contain(i => i.Title == manualTitle);

        // 8. Scheduled grade release in the future: must report GradeVisibilityState == "Scheduled" and hide score
        var scheduledTitle = $"Phase6 Scheduled {suffix}";
        var scheduledReleaseAt = DateTimeOffset.UtcNow.AddHours(6);
        var createScheduledRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classId}/assignments", UriKind.Relative),
            new
            {
                title = scheduledTitle,
                description = "Scheduled release test.",
                dueAt = DateTimeOffset.UtcNow.AddDays(2),
                maxScore = 10m,
                allowLateSubmission = true,
                latePenaltyPercentPerDay = 0m,
                allowResubmission = true,
                gradeReleasePolicy = AssignmentGradeReleasePolicy.Scheduled,
                gradesPublishedAt = scheduledReleaseAt,
            });
        createScheduledRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var scheduledAssignment = (await createScheduledRes.Content.ReadFromJsonAsync<AssignmentDto>(JsonOptions))!;

        var schedSubRes = await studentClient.PostAsJsonAsync(
            new Uri($"/api/v1/assignments/{scheduledAssignment.Id}/submissions", UriKind.Relative),
            new { textContent = "Scheduled release answer.", fileUrl = (string?)null });
        schedSubRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var schedSub = (await schedSubRes.Content.ReadFromJsonAsync<AssignmentSubmissionDto>(JsonOptions))!;

        var schedGradeRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/assignments/submissions/{schedSub.Id}/grade", UriKind.Relative),
            new
            {
                score = 9.5m,
                feedback = "Future scheduled feedback",
                publishImmediately = true,
            });
        schedGradeRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var schedDetail = await studentClient.GetFromJsonAsync<StudentAssignmentItemDto>(
            new Uri($"/api/v1/students/me/assignments/{scheduledAssignment.Id}", UriKind.Relative),
            JsonOptions);
        schedDetail.Should().NotBeNull();
        schedDetail!.SubmissionStatus.Should().Be("AwaitingRelease");
        schedDetail.GradeVisibilityState.Should().Be("Scheduled");
        schedDetail.IsGradePublished.Should().BeFalse();
        schedDetail.Score.Should().BeNull();
        schedDetail.Feedback.Should().BeNull();
    }

    [Fact]
    public async Task StudentAssignmentAttachments_UploadIdempotencySignedDownloadAndIdorProtectionWork()
    {
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        var studentAuth = await LoginAsync("student@vinaexam.vn", "Student@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        using var studentClient = CreateClient(studentAuth.AccessToken);

        var studentClasses = await studentClient.GetFromJsonAsync<List<ClassGroupDto>>(
            new Uri("/api/v1/classes", UriKind.Relative),
            JsonOptions);
        studentClasses.Should().NotBeNullOrEmpty();
        var classId = studentClasses![0].Id;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var createRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classId}/assignments", UriKind.Relative),
            new
            {
                title = $"Phase6.2 Upload {suffix}",
                description = "Upload a PDF file.",
                dueAt = DateTimeOffset.UtcNow.AddDays(3),
                maxScore = 10m,
                allowLateSubmission = true,
            });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var assignment = (await createRes.Content.ReadFromJsonAsync<AssignmentDto>(JsonOptions))!;

        // Upload a valid PDF
        var pdfBytes = "%PDF-1.7\nPhase 6.2 attachment content"u8.ToArray();
        using var form1 = new MultipartFormDataContent();
        var fileContent1 = new ByteArrayContent(pdfBytes);
        fileContent1.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form1.Add(fileContent1, "file", "solution.pdf");

        var upload1 = await studentClient.PostAsync(
            new Uri($"/api/v1/students/me/assignments/{assignment.Id}/attachments", UriKind.Relative),
            form1);
        upload1.StatusCode.Should().Be(HttpStatusCode.Created);
        var att1 = (await upload1.Content.ReadFromJsonAsync<AssignmentAttachmentDto>(JsonOptions))!;
        att1.FileName.Should().Be("solution.pdf");
        att1.DownloadUrl.Should().Contain("sig=");

        // Idempotent retry with identical content returns same attachment Id
        using var form2 = new MultipartFormDataContent();
        var fileContent2 = new ByteArrayContent(pdfBytes);
        fileContent2.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form2.Add(fileContent2, "file", "solution.pdf");

        var upload2 = await studentClient.PostAsync(
            new Uri($"/api/v1/students/me/assignments/{assignment.Id}/attachments", UriKind.Relative),
            form2);
        upload2.StatusCode.Should().Be(HttpStatusCode.Created);
        var att2 = (await upload2.Content.ReadFromJsonAsync<AssignmentAttachmentDto>(JsonOptions))!;
        att2.Id.Should().Be(att1.Id);

        // Owner downloads via signed URL -> 200
        var dlOwner = await studentClient.GetAsync(new Uri(att1.DownloadUrl, UriKind.Relative));
        dlOwner.StatusCode.Should().Be(HttpStatusCode.OK);
        (await dlOwner.Content.ReadAsByteArrayAsync()).Should().Equal(pdfBytes);

        // Unauthenticated cannot download -> 401
        using var anonClient = CreateClient();
        (await anonClient.GetAsync(new Uri(att1.DownloadUrl, UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Another student using Student A's signed URL -> 403
        var outsiderEmail = $"sp62-other-{suffix}@vinaexam.vn";
        await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(outsiderEmail, "Other Student", "Student@123", UserRole.Student));
        var outsiderAuth = await LoginAsync(outsiderEmail, "Student@123");
        using var outsiderClient = CreateClient(outsiderAuth.AccessToken);

        var dlOther = await outsiderClient.GetAsync(new Uri(att1.DownloadUrl, UriKind.Relative));
        dlOther.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Submit assignment with attachment only (no textContent, no fileUrl) -> 201
        var submitRes = await studentClient.PostAsJsonAsync(
            new Uri($"/api/v1/assignments/{assignment.Id}/submissions", UriKind.Relative),
            new { textContent = (string?)null, fileUrl = (string?)null });
        submitRes.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task StudentGroupAssignments_MinorSafeRoster_GroupSubmit_DuplicateBlocked_SharedGrade_AndIdor()
    {
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        var studentAAuth = await LoginAsync("student@vinaexam.vn", "Student@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        using var studentAClient = CreateClient(studentAAuth.AccessToken);

        var studentClasses = await studentAClient.GetFromJsonAsync<List<ClassGroupDto>>(
            new Uri("/api/v1/classes", UriKind.Relative),
            JsonOptions);
        studentClasses.Should().NotBeNullOrEmpty();
        var classId = studentClasses![0].Id;

        // Create Student B (enrolled in same class & same study group) and Student C (outsider, not in class/group)
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var emailB = $"sp63-mate-{suffix}@vinaexam.vn";
        var emailC = $"sp63-outsider-{suffix}@vinaexam.vn";

        var createBRes = await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(emailB, "Teammate B", "Student@123", UserRole.Student));
        createBRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var userB = (await createBRes.Content.ReadFromJsonAsync<UserDto>(JsonOptions))!;

        var createCRes = await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(emailC, "Outsider C", "Student@123", UserRole.Student));
        createCRes.StatusCode.Should().Be(HttpStatusCode.Created);

        // Enroll Student B into classId
        var enrollB = await adminClient.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classId}/enrollments", UriKind.Relative),
            new { studentId = userB.Id });
        enrollB.IsSuccessStatusCode.Should().BeTrue();

        var studentBAuth = await LoginAsync(emailB, "Student@123");
        var studentCAuth = await LoginAsync(emailC, "Student@123");
        using var studentBClient = CreateClient(studentBAuth.AccessToken);
        using var studentCClient = CreateClient(studentCAuth.AccessToken);

        // Teacher creates a study group with Student A + Student B
        var groupName = $"Alpha Team {suffix}";
        var createGroupRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/teachers/me/classes/{classId}/study-groups", UriKind.Relative),
            new
            {
                name = groupName,
                description = "Phase 6.3 group",
                memberStudentIds = new[] { studentAAuth.User.Id, userB.Id },
                leaderStudentId = studentAAuth.User.Id,
            });
        createGroupRes.StatusCode.Should().Be(HttpStatusCode.Created);

        // 1. Student B sees group with full names only (no email in payload)
        var groupsJson = await studentBClient.GetStringAsync(new Uri($"/api/v1/students/me/study-groups?classGroupId={classId}", UriKind.Relative));
        groupsJson.Should().Contain(groupName);
        groupsJson.Should().NotContain(emailB);
        groupsJson.Should().NotContain("student@vinaexam.vn");

        // Outsider C sees no groups
        var outsiderGroups = await studentCClient.GetFromJsonAsync<List<StudentStudyGroupDto>>(
            new Uri("/api/v1/students/me/study-groups", UriKind.Relative),
            JsonOptions);
        outsiderGroups.Should().NotContain(g => g.GroupName == groupName);

        // 2. Teacher creates a group assignment (AllowResubmission = false)
        var createAsgRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classId}/assignments", UriKind.Relative),
            new
            {
                title = $"Group Project {suffix}",
                description = "Work together.",
                dueAt = DateTimeOffset.UtcNow.AddDays(5),
                maxScore = 10m,
                allowLateSubmission = true,
                allowResubmission = false,
            });
        createAsgRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var asg = (await createAsgRes.Content.ReadFromJsonAsync<AssignmentDto>(JsonOptions))!;

        var setGroupRes = await teacherClient.PutAsJsonAsync(
            new Uri($"/api/v1/teachers/me/assignments/{asg.Id}/group-mode", UriKind.Relative),
            new { isGroupAssignment = true });
        setGroupRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 3. Outsider C cannot submit -> 403
        var outsiderSub = await studentCClient.PostAsJsonAsync(
            new Uri($"/api/v1/assignments/{asg.Id}/submissions", UriKind.Relative),
            new { textContent = "Unauthorized submit", fileUrl = (string?)null });
        outsiderSub.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 4. Student A submits on behalf of the group -> 201
        var subARes = await studentAClient.PostAsJsonAsync(
            new Uri($"/api/v1/assignments/{asg.Id}/submissions", UriKind.Relative),
            new { textContent = "Our group final report", fileUrl = (string?)null });
        subARes.StatusCode.Should().Be(HttpStatusCode.Created);
        var subA = (await subARes.Content.ReadFromJsonAsync<AssignmentSubmissionDto>(JsonOptions))!;

        // 5. Student B sees the group submission attributed to Student A
        var detailB = await studentBClient.GetFromJsonAsync<StudentAssignmentItemDto>(
            new Uri($"/api/v1/students/me/assignments/{asg.Id}", UriKind.Relative),
            JsonOptions);
        detailB.Should().NotBeNull();
        detailB!.SubmissionStatus.Should().Be("Submitted");
        detailB.StudyGroupName.Should().Be(groupName);
        detailB.SubmittedByStudentName.Should().NotBeNullOrWhiteSpace();
        detailB.CanSubmitOrResubmit.Should().BeFalse();

        // 6. Duplicate submit by Student B is blocked with 409 Conflict
        var dupRes = await studentBClient.PostAsJsonAsync(
            new Uri($"/api/v1/assignments/{asg.Id}/submissions", UriKind.Relative),
            new { textContent = "Duplicate attempt", fileUrl = (string?)null });
        dupRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 7. Teacher grades Student A's submission -> Student B automatically gets the shared group score
        var gradeRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/assignments/submissions/{subA.Id}/grade", UriKind.Relative),
            new { score = 9.5m, feedback = "Great teamwork!", publishImmediately = true });
        gradeRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var gradedB = await studentBClient.GetFromJsonAsync<StudentAssignmentItemDto>(
            new Uri($"/api/v1/students/me/assignments/{asg.Id}", UriKind.Relative),
            JsonOptions);
        gradedB!.Score.Should().Be(9.5m);
        gradedB.Feedback.Should().Be("Great teamwork!");
    }

    [Fact]
    public async Task StudentHomework_RespectsShareFlagAndOccurredSessions_RedactsRemarks_AndBlocksIdor()
    {
        using var anon = CreateClient();
        (await anon.GetAsync(new Uri("/api/v1/students/me/homework", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        var studentAuth = await LoginAsync("student@vinaexam.vn", "Student@123");
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        using var adminClient = CreateClient(adminAuth.AccessToken);
        using var studentClient = CreateClient(studentAuth.AccessToken);

        (await teacherClient.GetAsync(new Uri("/api/v1/students/me/homework", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var studentClasses = await studentClient.GetFromJsonAsync<List<ClassGroupDto>>(
            new Uri("/api/v1/classes", UriKind.Relative),
            JsonOptions);
        studentClasses.Should().NotBeNullOrEmpty();
        var classId = studentClasses![0].Id;

        var sessions = await studentClient.GetFromJsonAsync<List<ClassSessionDto>>(
            new Uri($"/api/v1/sessions?classGroupId={classId}", UriKind.Relative),
            JsonOptions);
        var pastSession = sessions?.FirstOrDefault(s => s.StartsAt <= DateTimeOffset.UtcNow && s.Status != ClassSessionStatus.Cancelled);
        if (pastSession is null)
        {
            return;
        }

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var secretRemark = $"INTERNAL_TEACHER_REMARK_{suffix}";
        var sharedHw = $"Read chapter 4 and solve exercises 1-5 ({suffix})";

        // 1. Save with ShareHomeworkWithStudents = false -> student must NOT see it
        var saveHidden = await teacherClient.PutAsJsonAsync(
            new Uri($"/api/v1/sessions/{pastSession.Id}/logbook", UriKind.Relative),
            new
            {
                topicTaught = $"Topic {suffix}",
                lessonSummary = "Covered core concepts.",
                homeworkAssigned = sharedHw,
                generalRemarks = secretRemark,
                shareHomeworkWithStudents = false,
            });
        saveHidden.IsSuccessStatusCode.Should().BeTrue();

        var hiddenList = await studentClient.GetFromJsonAsync<List<StudentSessionHomeworkDto>>(
            new Uri($"/api/v1/students/me/homework?sessionId={pastSession.Id}", UriKind.Relative),
            JsonOptions);
        hiddenList.Should().BeEmpty();

        // 2. Enable ShareHomeworkWithStudents = true -> student sees topic/summary/homework, NEVER generalRemarks
        var saveShared = await teacherClient.PutAsJsonAsync(
            new Uri($"/api/v1/sessions/{pastSession.Id}/logbook", UriKind.Relative),
            new
            {
                topicTaught = $"Topic {suffix}",
                lessonSummary = "Covered core concepts.",
                homeworkAssigned = sharedHw,
                generalRemarks = secretRemark,
                shareHomeworkWithStudents = true,
            });
        saveShared.IsSuccessStatusCode.Should().BeTrue();

        var rawJson = await studentClient.GetStringAsync(
            new Uri($"/api/v1/students/me/homework?sessionId={pastSession.Id}", UriKind.Relative));
        rawJson.Should().Contain(sharedHw);
        rawJson.Should().NotContain(secretRemark);
        rawJson.Should().NotContain("generalRemarks");
        rawJson.Should().NotContain("absentStudentNames");

        // 3. IDOR: unenrolled student must get empty list for this sessionId
        var outsiderEmail = $"sp64-outsider-{suffix}@vinaexam.vn";
        await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(outsiderEmail, "Outsider 64", "Student@123", UserRole.Student));
        var outsiderAuth = await LoginAsync(outsiderEmail, "Student@123");
        using var outsiderClient = CreateClient(outsiderAuth.AccessToken);

        var outsiderList = await outsiderClient.GetFromJsonAsync<List<StudentSessionHomeworkDto>>(
            new Uri($"/api/v1/students/me/homework?sessionId={pastSession.Id}", UriKind.Relative),
            JsonOptions);
        outsiderList.Should().BeEmpty();
    }

    [Fact]
    public async Task StudentReportCards_HidesDrafts_BlocksIdor_AndExportsBrandedPdfWhenPublished()
    {
        using var anon = CreateClient();
        (await anon.GetAsync(new Uri("/api/v1/students/me/report-cards", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        var studentAuth = await LoginAsync("student@vinaexam.vn", "Student@123");
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        using var adminClient = CreateClient(adminAuth.AccessToken);
        using var studentClient = CreateClient(studentAuth.AccessToken);

        (await teacherClient.GetAsync(new Uri("/api/v1/students/me/report-cards", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var studentClasses = await studentClient.GetFromJsonAsync<List<ClassGroupDto>>(
            new Uri("/api/v1/classes", UriKind.Relative),
            JsonOptions);
        studentClasses.Should().NotBeNullOrEmpty();
        var classId = studentClasses![0].Id;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var periodLabel = $"Term-6.5-{suffix}";

        // 1. Teacher generates Draft report cards for the class (requires Pro certificates.pdf)
        var genRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/teachers/me/classes/{classId}/report-cards/generate", UriKind.Relative),
            new { periodLabel });
        if (genRes.StatusCode == HttpStatusCode.Forbidden || genRes.StatusCode == HttpStatusCode.PaymentRequired)
        {
            // Tenant is on Free plan without certificates.pdf -> PDF download must also be blocked
            var pdfBlocked = await studentClient.GetAsync(
                new Uri($"/api/v1/students/me/report-cards/{Guid.NewGuid()}/pdf", UriKind.Relative));
            pdfBlocked.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.PaymentRequired);
            return;
        }

        genRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var teacherCards = await teacherClient.GetFromJsonAsync<List<VinaExam.Application.Features.TeacherPortal.StudentReportCardDto>>(
            new Uri($"/api/v1/teachers/me/classes/{classId}/report-cards?periodLabel={Uri.EscapeDataString(periodLabel)}", UriKind.Relative),
            JsonOptions);
        var myDraftCard = teacherCards!.First(c => c.StudentId == studentAuth.User.Id);

        // 2. BEFORE PUBLISH: Draft report card must NOT appear in list, and PDF endpoint must return 404
        var studentBefore = await studentClient.GetFromJsonAsync<List<StudentPublishedReportCardDto>>(
            new Uri($"/api/v1/students/me/report-cards?classGroupId={classId}", UriKind.Relative),
            JsonOptions);
        studentBefore.Should().NotContain(c => c.PeriodLabel == periodLabel);

        var draftPdfRes = await studentClient.GetAsync(
            new Uri($"/api/v1/students/me/report-cards/{myDraftCard.Id}/pdf", UriKind.Relative));
        draftPdfRes.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 3. Teacher publishes report cards
        var pubRes = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/teachers/me/classes/{classId}/report-cards/publish", UriKind.Relative),
            new { periodLabel });
        pubRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. AFTER PUBLISH: student sees card and downloads valid PDF (%PDF-)
        var studentAfter = await studentClient.GetFromJsonAsync<List<StudentPublishedReportCardDto>>(
            new Uri($"/api/v1/students/me/report-cards?classGroupId={classId}", UriKind.Relative),
            JsonOptions);
        studentAfter.Should().Contain(c => c.Id == myDraftCard.Id && c.PeriodLabel == periodLabel);

        var pubPdfRes = await studentClient.GetAsync(
            new Uri($"/api/v1/students/me/report-cards/{myDraftCard.Id}/pdf", UriKind.Relative));
        pubPdfRes.StatusCode.Should().Be(HttpStatusCode.OK);
        pubPdfRes.Content.Headers.ContentType?.MediaType.Should().Be("application/pdf");
        var pdfBytes = await pubPdfRes.Content.ReadAsByteArrayAsync();
        pdfBytes.Length.Should().BeGreaterThan(100);
        pdfBytes[0].Should().Be((byte)'%');
        pdfBytes[1].Should().Be((byte)'P');
        pdfBytes[2].Should().Be((byte)'D');
        pdfBytes[3].Should().Be((byte)'F');

        // 5. IDOR: another student cannot download Student A's published report card PDF -> 404
        var outsiderEmail = $"sp65-other-{suffix}@vinaexam.vn";
        await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(outsiderEmail, "Other 65", "Student@123", UserRole.Student));
        var outsiderAuth = await LoginAsync(outsiderEmail, "Student@123");
        using var outsiderClient = CreateClient(outsiderAuth.AccessToken);

        var idorPdfRes = await outsiderClient.GetAsync(
            new Uri($"/api/v1/students/me/report-cards/{myDraftCard.Id}/pdf", UriKind.Relative));
        idorPdfRes.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task StudentCloAndSyllabus_RespectProEntitlement_SharingFlag_AndBlockSessionProgressIdor()
    {
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        var studentAuth = await LoginAsync("student@vinaexam.vn", "Student@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        using var studentClient = CreateClient(studentAuth.AccessToken);

        // Role gating on CLO endpoint
        (await teacherClient.GetAsync(new Uri("/api/v1/students/me/learning-outcomes", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var studentClasses = await studentClient.GetFromJsonAsync<List<ClassGroupDto>>(
            new Uri("/api/v1/classes", UriKind.Relative),
            JsonOptions);
        studentClasses.Should().NotBeNullOrEmpty();
        var classId = studentClasses![0].Id;

        // Create unenrolled student to test IDOR on session-progress and lesson-plan
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var outsiderEmail = $"sp66-outsider-{suffix}@vinaexam.vn";
        await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(outsiderEmail, "Outsider 66", "Student@123", UserRole.Student));
        var outsiderAuth = await LoginAsync(outsiderEmail, "Student@123");
        using var outsiderClient = CreateClient(outsiderAuth.AccessToken);

        // 1. IDOR on GET /classes/{id}/session-progress must return 404 for unenrolled student
        (await outsiderClient.GetAsync(new Uri($"/api/v1/classes/{classId}/session-progress", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Enrolled student can read session-progress -> 200
        (await studentClient.GetAsync(new Uri($"/api/v1/classes/{classId}/session-progress", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. IDOR on GET /students/me/classes/{id}/lesson-plan -> 404 for unenrolled student
        (await outsiderClient.GetAsync(new Uri($"/api/v1/students/me/classes/{classId}/lesson-plan", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 3. Default sharing is false -> student sees IsShared == false and empty Items
        var syllabusBefore = await studentClient.GetFromJsonAsync<StudentClassLessonPlanDto>(
            new Uri($"/api/v1/students/me/classes/{classId}/lesson-plan", UriKind.Relative),
            JsonOptions);
        syllabusBefore.Should().NotBeNull();
        if (syllabusBefore!.HasProFeature)
        {
            syllabusBefore.IsShared.Should().BeFalse();
            syllabusBefore.Items.Should().BeEmpty();

            // Teacher enables sharing -> student now sees IsShared == true
            var shareRes = await teacherClient.PutAsJsonAsync(
                new Uri($"/api/v1/classes/{classId}/lesson-plan/sharing", UriKind.Relative),
                new { shareWithStudents = true });
            shareRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

            var syllabusAfter = await studentClient.GetFromJsonAsync<StudentClassLessonPlanDto>(
                new Uri($"/api/v1/students/me/classes/{classId}/lesson-plan", UriKind.Relative),
                JsonOptions);
            syllabusAfter!.IsShared.Should().BeTrue();
        }

        // 4. Student CLO overview returns 200 and never includes peer ranking fields
        var cloRes = await studentClient.GetAsync(new Uri("/api/v1/students/me/learning-outcomes", UriKind.Relative));
        cloRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var cloBody = await cloRes.Content.ReadAsStringAsync();
        cloBody.Should().NotContain("rank");
        cloBody.Should().NotContain("classAverage");
    }
}
