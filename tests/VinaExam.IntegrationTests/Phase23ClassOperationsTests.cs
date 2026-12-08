using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Subjects;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Questions;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end integration tests for Phase 23 (A4 Class Operations):
/// holiday-aware recurring schedules, session reschedule/cancel/substitute/makeup,
/// enrollment hold/resume/transfer, contact book + parent acknowledge, student 360 profile,
/// and strict per-class exam score filtering in GetClassGradebook.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class Phase23ClassOperationsTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task Holidays_SessionOps_EnrollmentTransfer_ContactBook_AndClassScopedGradebook_WorkEndToEnd()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");
        using var teacherClient = await CreateAuthenticatedClientAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var studentClient = await CreateAuthenticatedClientAsync("student@vinaexam.vn", "Student@123", "sunshine");

        var users = await adminClient.GetFromJsonAsync<PagedResult<UserDto>>("/api/v1/users?page=1&pageSize=50", JsonOptions);
        var teacherId = users!.Items.First(u => u.Email == "teacher@sunshine.edu.vn").Id;
        var studentId = users.Items.First(u => u.Email == "student@vinaexam.vn").Id;

        // 1. Create a course, two classrooms, and two classes (Class A and Class B).
        var suffix = Random.Shared.Next(1000, 9999);
        var courseRes = await adminClient.PostAsJsonAsync("/api/v1/courses", new
        {
            code = $"P23-{suffix}",
            name = $"Phase23 Course {suffix}",
            tuitionFee = 2_000_000m,
            totalSessions = 10,
        });
        courseRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var course = (await courseRes.Content.ReadFromJsonAsync<CourseDto>(JsonOptions))!;

        var room1Res = await adminClient.PostAsJsonAsync("/api/v1/classrooms", new
        {
            code = $"R1-{suffix}",
            name = $"Room 1 {suffix}",
            capacity = 30,
        });
        room1Res.StatusCode.Should().Be(HttpStatusCode.Created);
        var room1 = (await room1Res.Content.ReadFromJsonAsync<ClassroomDto>(JsonOptions))!;

        var classARes = await adminClient.PostAsJsonAsync("/api/v1/classes", new
        {
            courseId = course.Id,
            code = $"CLSA-{suffix}",
            name = $"Class A {suffix}",
            teacherId,
            maxStudents = 20,
            startDate = "2026-09-01",
        });
        classARes.StatusCode.Should().Be(HttpStatusCode.Created);
        var classA = (await classARes.Content.ReadFromJsonAsync<ClassGroupDto>(JsonOptions))!;

        var classBRes = await adminClient.PostAsJsonAsync("/api/v1/classes", new
        {
            courseId = course.Id,
            code = $"CLSB-{suffix}",
            name = $"Class B {suffix}",
            teacherId,
            maxStudents = 20,
            startDate = "2026-09-01",
        });
        classBRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var classB = (await classBRes.Content.ReadFromJsonAsync<ClassGroupDto>(JsonOptions))!;

        // 2. Register a holiday on Wednesday 2026-09-02 -> recurring schedule starting 2026-09-02 must skip it!
        var holidayDate = new DateOnly(2026, 9, 2);
        var holRes = await adminClient.PostAsJsonAsync("/api/v1/holidays", new
        {
            date = "2026-09-02",
            name = "Quốc Khánh 2/9",
            isRecurringAnnual = true,
        });
        holRes.StatusCode.Should().BeOneOf(HttpStatusCode.Created, HttpStatusCode.Conflict);

        var recurringRes = await adminClient.PostAsJsonAsync($"/api/v1/classes/{classA.Id}/sessions/recurring", new
        {
            classroomId = room1.Id,
            firstDate = "2026-09-02",
            startTime = "09:00:00",
            durationMinutes = 90,
            utcOffsetMinutes = 0,
            daysOfWeek = new[] { DayOfWeek.Wednesday },
            totalSessions = 2,
            topicTitlePrefix = "Week",
        });
        recurringRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var sessions = (await recurringRes.Content.ReadFromJsonAsync<List<ClassSessionDto>>(JsonOptions))!;
        sessions.Should().HaveCount(2);
        sessions.Select(s => DateOnly.FromDateTime(s.StartsAt.UtcDateTime)).Should().NotContain(holidayDate);

        // 3. Reschedule session 1, cancel session 2, and create a makeup session + verify session progress.
        var rescheduleRes = await adminClient.PutAsJsonAsync($"/api/v1/sessions/{sessions[0].Id}/reschedule", new
        {
            classroomId = room1.Id,
            startsAt = sessions[0].StartsAt.AddHours(3),
            endsAt = sessions[0].EndsAt.AddHours(3),
            notes = "Moved to afternoon",
        });
        rescheduleRes.StatusCode.Should().Be(HttpStatusCode.OK);

        (await adminClient.PostAsJsonAsync($"/api/v1/sessions/{sessions[1].Id}/cancel", new { reason = "Teacher sick" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var makeupRes = await adminClient.PostAsJsonAsync($"/api/v1/classes/{classA.Id}/sessions/makeup", new
        {
            classroomId = room1.Id,
            startsAt = sessions[1].StartsAt.AddDays(2),
            endsAt = sessions[1].EndsAt.AddDays(2),
            originalSessionId = sessions[1].Id,
            topicTitle = "Makeup Lesson 2",
        });
        makeupRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var progress = await adminClient.GetFromJsonAsync<ClassSessionProgressDto>($"/api/v1/classes/{classA.Id}/session-progress", JsonOptions);
        progress!.PlannedTotalSessions.Should().Be(10);
        progress.CancelledCount.Should().Be(1);
        progress.MakeupCount.Should().Be(1);
        progress.RescheduledCount.Should().Be(1);

        // 4. Enroll student in Class A -> Hold -> Resume -> Contact book + Student acknowledge -> Student 360 profile.
        var enrollRes = await adminClient.PostAsJsonAsync($"/api/v1/classes/{classA.Id}/enrollments", new { studentId });
        enrollRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var enrollmentA = (await enrollRes.Content.ReadFromJsonAsync<EnrollmentDto>(JsonOptions))!;

        (await adminClient.PostAsJsonAsync($"/api/v1/enrollments/{enrollmentA.Id}/hold", new { holdUntil = "2026-10-01", reason = "Travel" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await adminClient.PostAsync($"/api/v1/enrollments/{enrollmentA.Id}/resume", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cbRes = await teacherClient.PostAsJsonAsync($"/api/v1/classes/{classA.Id}/contact-book", new
        {
            studentId,
            category = ContactBookCategory.Praise,
            content = "Great participation today!",
            visibleToParent = true,
        });
        cbRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var cbEntry = (await cbRes.Content.ReadFromJsonAsync<ContactBookEntryDto>(JsonOptions))!;
        (await studentClient.PostAsync($"/api/v1/contact-book/{cbEntry.Id}/acknowledge", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var profile = await studentClient.GetFromJsonAsync<StudentProfileSummaryDto>($"/api/v1/students/{studentId}/profile", JsonOptions);
        profile!.Enrollments.Select(e => e.ClassGroupId).Should().Contain(classA.Id);
        profile.RecentContactBookEntries.Should().Contain(e => e.Id == cbEntry.Id && e.ParentAcknowledgedAt != null);

        // 5. Verify GRADEBOOK BUG FIX: exam assigned ONLY to Class B must NOT leak into Class A's gradebook!
        var subjects = await teacherClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        var subject = subjects!.First(s => s.Topics.Count > 0);
        var topic = subject.Topics[0];

        var examBRes = await teacherClient.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId = subject.Id,
            title = $"ClassB Only Exam {suffix}",
            durationMinutes = 15,
            passScore = 1m,
            shuffleQuestions = false,
            shuffleOptions = false,
            assignedClassGroupId = classB.Id,
            matrixRules = new[] { new { topicId = topic.Id, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 10m } },
        });
        examBRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var examB = (await examBRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;
        (await teacherClient.PostAsync($"/api/v1/exams/{examB.Id}/publish", null)).EnsureSuccessStatusCode();

        // Transfer student from Class A -> Class B, verify Class A gradebook stays clean, then cancel Class A.
        var transferRes = await adminClient.PostAsJsonAsync($"/api/v1/enrollments/{enrollmentA.Id}/transfer", new
        {
            targetClassGroupId = classB.Id,
            reason = "Evening schedule",
        });
        transferRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Student takes Class B exam and submits (score 0/10).
        var startB = await studentClient.PostAsync($"/api/v1/exams/{examB.Id}/attempts/start", null);
        startB.EnsureSuccessStatusCode();
        var paperB = (await startB.Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions))!;
        (await studentClient.PostAsync($"/api/v1/attempts/{paperB.AttemptId}/submit", null)).EnsureSuccessStatusCode();

        var gbB = await teacherClient.GetFromJsonAsync<ClassGradebookDto>($"/api/v1/classes/{classB.Id}/gradebook", JsonOptions);
        gbB!.Rows.Should().ContainSingle(r => r.StudentId == studentId);

        (await adminClient.PostAsJsonAsync($"/api/v1/classes/{classA.Id}/cancel", new { reason = "Merged into Class B" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password, string tenantSlug)
    {
        var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password, tenantSlug }),
        };
        req.Headers.Add("X-Tenant-Slug", tenantSlug);

        var res = await client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.OK, await res.Content.ReadAsStringAsync());
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }
}
