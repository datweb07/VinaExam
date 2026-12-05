using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class LmsScheduleAndEnrollmentTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private async Task<HttpClient> LoginAsAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new LoginCommand(email, password));
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    [Fact]
    public async Task SchedulingAndEnrollment_EnforcesRoomTeacherAndStudentConflicts_AndParentPortal()
    {
        using var admin = await LoginAsAsync("admin@vinaexam.vn", "Admin@123");
        using var teacher1Client = await LoginAsAsync("teacher@vinaexam.vn", "Teacher@123");
        using var parentClient = await LoginAsAsync("parent@vinaexam.vn", "Parent@123");

        var teacher1 = await teacher1Client.GetFromJsonAsync<AuthUserDto>(new Uri("/api/v1/auth/me", UriKind.Relative), JsonOptions);
        var teacher2 = await (await admin.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand("teacher2.lms@vinaexam.vn", "Teacher Two", "Teacher@123", UserRole.Teacher)))
            .Content.ReadFromJsonAsync<UserDto>(JsonOptions);
        var student = await (await admin.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand("student.lms@vinaexam.vn", "Student LMS", "Student@123", UserRole.Student)))
            .Content.ReadFromJsonAsync<UserDto>(JsonOptions);

        // 1. Course + 2 Classrooms
        var course = await (await admin.PostAsJsonAsync(
            new Uri("/api/v1/courses", UriKind.Relative),
            new CreateCourseCommand("TOEIC-700", "TOEIC 700+", 3_500_000m, 20, null)))
            .Content.ReadFromJsonAsync<CourseDto>(JsonOptions);

        var room1 = await (await admin.PostAsJsonAsync(
            new Uri("/api/v1/classrooms", UriKind.Relative),
            new CreateClassroomCommand("R201", "Room 201", 20, "Floor 2")))
            .Content.ReadFromJsonAsync<ClassroomDto>(JsonOptions);
        var room2 = await (await admin.PostAsJsonAsync(
            new Uri("/api/v1/classrooms", UriKind.Relative),
            new CreateClassroomCommand("R202", "Room 202", 20, "Floor 2")))
            .Content.ReadFromJsonAsync<ClassroomDto>(JsonOptions);

        // 2. Create 2 classes (Class A with Teacher 1, Class B with Teacher 2)
        var classA = await (await admin.PostAsJsonAsync(
            new Uri("/api/v1/classes", UriKind.Relative),
            new CreateClassGroupCommand(course!.Id, "TOEIC-A", "TOEIC Class A", teacher1!.Id, 15, new DateOnly(2027, 1, 5), null)))
            .Content.ReadFromJsonAsync<ClassGroupDto>(JsonOptions);
        var classB = await (await admin.PostAsJsonAsync(
            new Uri("/api/v1/classes", UriKind.Relative),
            new CreateClassGroupCommand(course.Id, "TOEIC-B", "TOEIC Class B", teacher2!.Id, 15, new DateOnly(2027, 1, 5), null)))
            .Content.ReadFromJsonAsync<ClassGroupDto>(JsonOptions);

        var tStart = new DateTimeOffset(2027, 1, 10, 18, 0, 0, TimeSpan.FromHours(7));
        var tEnd = tStart.AddHours(2); // 18:00 - 20:00

        // 3. Schedule Class A in Room 1 (Teacher 1): succeeds
        var sessA = await (await admin.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classA!.Id}/sessions", UriKind.Relative),
            new { ClassroomId = room1!.Id, StartsAt = tStart, EndsAt = tEnd, TopicTitle = "Unit 1" }))
            .Content.ReadFromJsonAsync<ClassSessionDto>(JsonOptions);
        sessA.Should().NotBeNull();

        // 4. Room conflict: Class B (Teacher 2) in SAME Room 1 at 19:00-21:00 -> 409 Conflict
        var roomConflictResp = await admin.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classB!.Id}/sessions", UriKind.Relative),
            new { ClassroomId = room1.Id, StartsAt = tStart.AddHours(1), EndsAt = tEnd.AddHours(1) });
        roomConflictResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 5. Teacher conflict: Class B in Room 2 but substitute Teacher 1 at 19:00-21:00 -> 409 Conflict
        var teacherConflictResp = await admin.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classB.Id}/sessions", UriKind.Relative),
            new { ClassroomId = room2!.Id, StartsAt = tStart.AddHours(1), EndsAt = tEnd.AddHours(1), SubstituteTeacherId = teacher1.Id });
        teacherConflictResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 6. Schedule Class B in Room 2 with Teacher 2 at overlapping 18:30-20:30 -> succeeds (different room & teacher)
        var sessBResp = await admin.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classB.Id}/sessions", UriKind.Relative),
            new { ClassroomId = room2.Id, StartsAt = tStart.AddMinutes(30), EndsAt = tEnd.AddMinutes(30) });
        sessBResp.StatusCode.Should().Be(HttpStatusCode.Created);

        // 7. Student enrolls in Class A -> succeeds; enrolling same student in Class B (overlapping time!) -> 409 Conflict
        var enrollA = await admin.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classA.Id}/enrollments", UriKind.Relative),
            new { StudentId = student!.Id });
        enrollA.StatusCode.Should().Be(HttpStatusCode.Created);

        var enrollB = await admin.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classB.Id}/enrollments", UriKind.Relative),
            new { StudentId = student.Id });
        enrollB.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 8. Teacher 1 records attendance & progress grade
        var attResp = await teacher1Client.PutAsJsonAsync(
            new Uri($"/api/v1/sessions/{sessA!.Id}/attendance", UriKind.Relative),
            new { Entries = new[] { new AttendanceItemInput(student.Id, AttendanceStatus.Present, "On time") } });
        attResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var gradeResp = await teacher1Client.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classA.Id}/grades", UriKind.Relative),
            new { StudentId = student.Id, Title = "Midterm Speaking", Score = 8.5m, MaxScore = 10.0m, Weight = 1.0m, Comment = "Good" });
        gradeResp.StatusCode.Should().Be(HttpStatusCode.Created);

        // 9. Parent portal sees seeded child's overview
        var children = await parentClient.GetFromJsonAsync<IReadOnlyList<ChildOverviewDto>>(
            new Uri("/api/v1/parents/me/children", UriKind.Relative),
            JsonOptions);
        children.Should().NotBeEmpty();
        children![0].EnrolledClasses.Should().NotBeEmpty();
    }
}
