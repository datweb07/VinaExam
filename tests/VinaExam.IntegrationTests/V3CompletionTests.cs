using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>Grade groups (T7), terms (A12), exam parts (T8), placement tests (A7), feature use (N4) and sample data (N8).</summary>
[Collection(nameof(ApiCollection))]
public sealed class V3CompletionTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static string Unique(string prefix) => prefix + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    [Fact]
    public async Task GradeGroups_CountTowardsTheFinalScore_AndNeedAHundredPercent()
    {
        var studentId = await WithDbAsync(db => db.Users.Single(u => u.Email == "student@vinaexam.vn").Id);
        var classId = await WithDbAsync(db =>
        {
            var teacherId = db.Users.Single(u => u.Email == "teacher@vinaexam.vn").Id;
            var c = ClassGroup.Create(db.Courses.First().Id, Unique("GG"), "Lớp nhóm điểm", teacherId, 10, new DateOnly(2026, 1, 1));
            db.ClassGroups.Add(c);
            db.Enrollments.Add(Enrollment.Create(c.Id, studentId, DateTimeOffset.UtcNow));
            foreach (var (title, score) in new[] { ("Nói 1", 4m), ("Nói 2", 8m), ("Nói 3", 10m), ("Khác", 5m) })
            {
                db.ProgressGrades.Add(ProgressGrade.Create(c.Id, studentId, title, score, 10m, 1m, teacherId, DateTimeOffset.UtcNow));
            }

            return c.Id;
        });
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        var url = $"/api/v1/classes/{classId}/gradebook";
        object Groups(decimal progress, decimal speaking) => new
        {
            attendanceWeight = 0,
            assignmentWeight = 0,
            examWeight = 0,
            progressWeight = progress,
            categories = new[] { new { name = "Thi nói", weight = speaking, dropLowest = 1 } },
        };

        (await teacher.PutAsJsonAsync($"{url}/groups", Groups(50, 40))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await teacher.PutAsJsonAsync($"{url}/groups", Groups(40, 60))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var categoryId = (await GetAsync(teacher, url))["categories"]![0]!["id"]!.GetValue<Guid>();
        foreach (var title in new[] { "Nói 1", "Nói 2", "Nói 3" })
        {
            (await teacher.PutAsJsonAsync($"{url}/columns", new { title, categoryId })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        // Speaking drops its lowest grade: (8 + 10) / 2 = 9. The rest: 5. Final: 9 * 0.6 + 5 * 0.4.
        var row = (await GetAsync(teacher, url))["rows"]!.AsArray().Single()!;
        row["categoryScores"]![0]!["score10"]!.GetValue<decimal>().Should().Be(9m);
        row["finalScore10"]!.GetValue<decimal>().Should().Be(7.4m);

        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        (await student.PutAsJsonAsync($"{url}/groups", Groups(40, 60))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await teacher.PutAsJsonAsync($"{url}/lock", new { isLocked = true })).EnsureSuccessStatusCode();
        (await teacher.PutAsJsonAsync($"{url}/groups", Groups(50, 50))).IsSuccessStatusCode.Should().BeFalse();
        (await teacher.PutAsJsonAsync($"{url}/columns", new { title = "Khác", categoryId })).IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task Term_FiltersClasses_LocksTheirGradebooks_AndCannotBeDeletedWhileInUse()
    {
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        var body = new { schoolYear = "2026-2027", name = Unique("Kỳ "), startDate = "2026-08-01", endDate = "2026-12-31" };
        var created = await admin.PostAsJsonAsync("/api/v1/academic-terms", body);
        created.StatusCode.Should().Be(HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
        var termId = await created.Content.ReadFromJsonAsync<Guid>();
        (await admin.PostAsJsonAsync("/api/v1/academic-terms", body)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        var (inside, outside) = await WithDbAsync(db =>
        {
            var teacherId = db.Users.Single(u => u.Email == "teacher@vinaexam.vn").Id;
            var made = Enumerable.Range(0, 2).Select(_ => ClassGroup.Create(db.Courses.First().Id, Unique("KY"), "Lớp theo kỳ", teacherId, 10, new DateOnly(2026, 9, 1))).ToList();
            db.ClassGroups.AddRange(made);
            return (made[0].Id, made[1].Id);
        });
        (await admin.PutAsJsonAsync($"/api/v1/classes/{inside}/academic-term", new { academicTermId = termId })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var list = await admin.GetStringAsync($"/api/v1/classes?academicTermId={termId}");
        list.Should().Contain(inside.ToString()).And.NotContain(outside.ToString());

        (await (await admin.PutAsJsonAsync($"/api/v1/academic-terms/{termId}/gradebook-lock", new { isLocked = true })).Content.ReadAsStringAsync()).Should().Be("1");
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        (await GetAsync(teacher, $"/api/v1/classes/{inside}/gradebook"))["options"]!["lockedAt"].Should().NotBeNull();
        (await teacher.PutAsJsonAsync($"/api/v1/academic-terms/{termId}/gradebook-lock", new { isLocked = false })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.DeleteAsync($"/api/v1/academic-terms/{termId}")).IsSuccessStatusCode.Should().BeFalse();
        (await admin.GetAsync($"/api/v1/admin/reports/operations?academicTermId={termId}&from=2026-08-01&to=2026-12-31")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ExamParts_ReachTheStudentInOrder_WithTheFixedQuestions_ButNotTheStructure()
    {
        var (exam, fixedId) = await CreateExamAsync(attempts: 2);
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        using var started = await student.PostAsJsonAsync($"/api/v1/exams/{exam}/attempts/start", new { });
        var text = await started.Content.ReadAsStringAsync();
        started.IsSuccessStatusCode.Should().BeTrue(text);
        text.Should().NotContain("isCorrect").And.NotContain("Lời giải mật");

        var paper = JsonNode.Parse(text)!;
        paper["sections"]!.AsArray().Select(s => s!["title"]!.GetValue<string>()).Should().Equal("Phần A", "Phần B");
        var questions = paper["questions"]!.AsArray();
        questions.Should().HaveCount(3);
        questions.Select(q => q!["sectionOrder"]!.GetValue<int>()).Should().BeInAscendingOrder();
        questions[0]!["questionId"]!.GetValue<Guid>().Should().Be(fixedId);
        questions[0]!["points"]!.GetValue<decimal>().Should().Be(4m);
        paper["maxScore"]!.GetValue<decimal>().Should().Be(6m);
        (await student.GetAsync($"/api/v1/exams/{exam}/structure")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        (await GetAsync(teacher, $"/api/v1/exams/{exam}/structure"))["fixedQuestions"]!.AsArray().Should().ContainSingle();
        (await teacher.DeleteAsync($"/api/v1/questions/{fixedId}")).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task PlacementLink_WorksOnce_HidesTheAnswers_AndSuggestsAClass()
    {
        var (exam, _) = await CreateExamAsync(attempts: 1);
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        var (courseId, className) = await WithDbAsync(db =>
        {
            var course = Course.Create(Unique("CD"), Unique("Khóa cao "), 1m, 10);
            db.Courses.Add(course);
            var c = ClassGroup.Create(course.Id, Unique("GY"), Unique("Lớp gợi ý "), db.Users.Single(u => u.Email == "teacher@vinaexam.vn").Id, 3, new DateOnly(2027, 1, 1));
            db.ClassGroups.Add(c);
            return (course.Id, c.Name);
        });
        (await admin.PutAsJsonAsync($"/api/v1/placement/exams/{exam}/bands", new { bands = new[] { new { minPercent = 90, courseId } } })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var leadId = await CreateLeadAsync(admin);
        var link = await SendAsync(await admin.PostAsJsonAsync($"/api/v1/leads/{leadId}/placement-tests", new { examId = exam, validDays = 3 }));
        var token = link["token"]!.GetValue<string>();
        (await WithDbAsync(db => db.PlacementTests.Any(t => t.TokenHash == token))).Should().BeFalse("only the hash is stored");

        using var visitor = factory.CreateClient();
        const string Url = "/api/v1/public/placement/default";
        async Task<HttpResponseMessage> CallAsync(string step, object? answers = null) =>
            step == "answers"
                ? await visitor.PutAsJsonAsync($"{Url}/answers", new { token, answers })
                : await visitor.PostAsJsonAsync($"{Url}/{step}", new { token, answers });

        var wrong = await visitor.PostAsJsonAsync($"{Url}/open", new { token = new string('a', 64) });
        var otherCenter = await visitor.PostAsJsonAsync("/api/v1/public/placement/sunshine/open", new { token });
        wrong.StatusCode.Should().Be(HttpStatusCode.NotFound);
        otherCenter.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var opened = await SendAsync(await CallAsync("open"));
        opened["status"]!.GetValue<string>().Should().Be("Waiting");
        opened["questions"]!.AsArray().Should().BeEmpty();

        var startedText = await (await CallAsync("start")).Content.ReadAsStringAsync();
        startedText.Should().NotContain("isCorrect").And.NotContain("Lời giải mật").And.NotContain("Khách").And.NotContain("0900000000");
        var started = JsonNode.Parse(startedText)!;
        var again = await SendAsync(await CallAsync("start"));
        again["questions"]!.ToJsonString().Should().Be(started["questions"]!.ToJsonString(), "starting twice gives the same paper");

        var ids = started["questions"]!.AsArray().Select(q => q!["questionId"]!.GetValue<Guid>()).ToList();
        var right = await WithDbAsync(db => db.Questions.Include(q => q.Options).Where(q => ids.Contains(q.Id)).ToDictionary(q => q.Id, q => q.Options.Single(o => o.IsCorrect).Id));
        var answers = ids.Select(id => new { questionId = id, selectedOptionIds = new[] { right[id], Guid.NewGuid() } }).ToList();
        (await SendAsync(await CallAsync("answers", answers)))["questions"]![0]!["selectedOptionIds"]!.AsArray().Should().ContainSingle("unknown options are dropped");
        var done = await SendAsync(await CallAsync("submit", answers));
        done["status"]!.GetValue<string>().Should().Be("Finished");
        done["questions"]!.AsArray().Should().BeEmpty();
        (await SendAsync(await CallAsync("start")))["status"]!.GetValue<string>().Should().Be("Finished", "a used link cannot start again");
        (await SendAsync(await CallAsync("submit", Array.Empty<object>())))["status"]!.GetValue<string>().Should().Be("Finished");

        var result = JsonNode.Parse(await admin.GetStringAsync($"/api/v1/leads/{leadId}/placement-tests"))![0]!;
        result["percent"]!.GetValue<decimal>().Should().Be(100m);
        result["suggestedClasses"]!.ToJsonString().Should().Contain(JsonSerializer.Serialize(className).Trim('"'));
        (await admin.GetAsync($"/api/v1/placement-tests/{link["id"]}/answers")).StatusCode.Should().Be(HttpStatusCode.OK);

        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        (await teacher.GetAsync($"/api/v1/leads/{leadId}/placement-tests")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await teacher.GetAsync($"/api/v1/placement-tests/{link["id"]}/answers")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PlacementLink_StopsWhenRevokedOrExpired_AndGradesWhatWasSavedWhenTimeRunsOut()
    {
        var (exam, _) = await CreateExamAsync(attempts: 1);
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        using var visitor = factory.CreateClient();
        var leadId = await CreateLeadAsync(admin);
        async Task<(Guid Id, string Token)> LinkAsync()
        {
            var link = await SendAsync(await admin.PostAsJsonAsync($"/api/v1/leads/{leadId}/placement-tests", new { examId = exam, validDays = 1 }));
            return (link["id"]!.GetValue<Guid>(), link["token"]!.GetValue<string>());
        }

        Task<HttpResponseMessage> CallAsync(string step, string token) => visitor.PostAsJsonAsync($"/api/v1/public/placement/default/{step}", new { token });
        async Task ShiftAsync(Guid id, string column) => await WithDbAsync(db =>
        {
            var test = db.PlacementTests.Single(t => t.Id == id);
            db.Entry(test).Property(column).CurrentValue = DateTimeOffset.UtcNow.AddHours(-1);
            return 0;
        });

        var revoked = await LinkAsync();
        (await CallAsync("start", revoked.Token)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.PostAsync($"/api/v1/placement-tests/{revoked.Id}/revoke", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await CallAsync("open", revoked.Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var expired = await LinkAsync();
        await ShiftAsync(expired.Id, "ExpiresAt");
        (await CallAsync("start", expired.Token)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var late = await LinkAsync();
        (await CallAsync("start", late.Token)).StatusCode.Should().Be(HttpStatusCode.OK);
        await ShiftAsync(late.Id, "DeadlineAt");
        (await SendAsync(await CallAsync("open", late.Token)))["status"]!.GetValue<string>().Should().Be("Finished");
        (await admin.GetStringAsync($"/api/v1/leads/{leadId}/placement-tests")).Should().Contain("\"Revoked\"").And.Contain("\"Expired\"").And.Contain("\"Finished\"");
    }

    [Fact]
    public async Task DemoData_IsRefusedForACenterWithData()
    {
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        (await GetAsync(admin, "/api/v1/admin/demo-data"))["canCreate"]!.GetValue<bool>().Should().BeFalse();
        (await admin.PostAsync("/api/v1/admin/demo-data", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        (await teacher.DeleteAsync("/api/v1/admin/demo-data")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await (await admin.DeleteAsync("/api/v1/admin/demo-data")).Content.ReadAsStringAsync()).Should().Be("0");
    }

    [Fact]
    public async Task DemoData_IsRemovedCompletely_AndNeverTakesRealRecordsWithIt()
    {
        var (tenant, admin) = await CreateCenterAsync();
        using var _ = admin;
        var elsewhere = await CountAllAsync(Tenant.DefaultTenantId);
        var before = await CountAllAsync(tenant.Id);
        (await GetAsync(admin, "/api/v1/admin/demo-data"))["canCreate"]!.GetValue<bool>().Should().BeTrue();
        var created = await admin.PostAsync("/api/v1/admin/demo-data", null);
        created.StatusCode.Should().Be(HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
        (await admin.PostAsync("/api/v1/admin/demo-data", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Someone tries it out: an attempt of a sample student hangs on the sample and has to go with it.
        await WithDbAsync(db =>
        {
            var user = db.Users.OrderBy(u => u.Email).First(u => u.Role == UserRole.Student);
            using var scope = factory.Services.CreateScope();
            user.SetPasswordHash(scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(user, "Other@12345"));
            return 0;
        }, tenant);
        var email = await WithDbAsync(db => db.Users.OrderBy(u => u.Email).First(u => u.Role == UserRole.Student).Email, tenant);
        var examId = await WithDbAsync(db => db.Exams.Single().Id, tenant);
        using (var student = await SignInAsync(email, "Other@12345", tenant.Slug))
        {
            var start = await student.PostAsJsonAsync($"/api/v1/exams/{examId}/attempts/start", new { });
            start.IsSuccessStatusCode.Should().BeTrue(await start.Content.ReadAsStringAsync());
        }

        // A real student in the sample class stops the removal, and nothing at all is deleted.
        var full = await CountAllAsync(tenant.Id);
        var realId = await WithDbAsync(db =>
        {
            var real = User.Create($"{Guid.NewGuid():N}@vinaexam.vn", "Học viên thật", UserRole.Student);
            db.Users.Add(real);
            db.Enrollments.Add(Enrollment.Create(db.ClassGroups.Single().Id, real.Id, DateTimeOffset.UtcNow));
            return real.Id;
        }, tenant);
        var refused = await admin.DeleteAsync("/api/v1/admin/demo-data");
        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("Enrollment");
        (await CountAllAsync(tenant.Id)).Should().Be(full + 2);

        // So does a real class of a sample course.
        await WithDbAsync(db =>
        {
            db.Enrollments.Remove(db.Enrollments.Single(e => e.StudentId == realId));
            var course = db.Courses.Single();
            db.ClassGroups.Add(ClassGroup.Create(course.Id, "THAT", "Lớp thật", db.Users.First(u => u.Role == UserRole.Admin).Id, 10, new DateOnly(2026, 1, 1)));
            return 0;
        }, tenant);
        (await (await admin.DeleteAsync("/api/v1/admin/demo-data")).Content.ReadAsStringAsync()).Should().Contain("ClassGroup");
        await WithDbAsync(db => db.ClassGroups.Where(c => c.Code == "THAT").ExecuteDelete(), tenant);

        var removed = await admin.DeleteAsync("/api/v1/admin/demo-data");
        removed.StatusCode.Should().Be(HttpStatusCode.OK, await removed.Content.ReadAsStringAsync());
        (await CountAllAsync(tenant.Id)).Should().Be(before + 1, "only the real student is left of what was added");
        (await WithDbAsync(db => db.Users.Any(u => u.Id == realId), tenant)).Should().BeTrue();
        (await CountAllAsync(Tenant.DefaultTenantId)).Should().Be(elsewhere, "no other center is touched");
    }

    [Fact]
    public async Task Adoption_CountsFeaturesAndMissingSteps_ForThePlatformOnly()
    {
        var (tenant, admin) = await CreateCenterAsync();
        using var platform = await SignInAsync("superadmin@vinaexam.vn", "SuperAdmin@123");
        var url = $"/api/v1/platform/tenants/{tenant.Id}/adoption";
        var empty = await GetAsync(platform, url);
        empty["setup"]!.AsArray().Should().OnlyContain(s => !s!["isDone"]!.GetValue<bool>());

        (await admin.PostAsync("/api/v1/admin/demo-data", null)).EnsureSuccessStatusCode();
        var used = await GetAsync(platform, url);
        used["hasDemoData"]!.GetValue<bool>().Should().BeTrue();
        used["features"]!.AsArray().Single(f => f!["key"]!.GetValue<string>() == "questions")!["total"]!.GetValue<int>().Should().Be(6);
        used["setup"]!.AsArray().Single(s => s!["key"]!.GetValue<string>() == "exams")!["isDone"]!.GetValue<bool>().Should().BeTrue();
        (await admin.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.DeleteAsync("/api/v1/admin/demo-data")).EnsureSuccessStatusCode();
    }

    // --- Helpers ---

    /// <summary>Two parts: one hand-picked question worth 4 points, then two questions drawn from the bank.</summary>
    private async Task<(Guid ExamId, Guid FixedQuestionId)> CreateExamAsync(int attempts) => await WithDbAsync(db =>
    {
        var teacherId = db.Users.Single(u => u.Email == "teacher@vinaexam.vn").Id;
        var subject = Subject.Create(Unique("SB"), Unique("Môn "));
        db.Subjects.Add(subject);
        var topic = Topic.Create(subject.Id, "Chủ đề");
        db.Topics.Add(topic);
        var questions = Enumerable.Range(1, 4).Select(i => Question.Create(
            subject.Id, topic.Id, i == 1 ? Difficulty.Hard : Difficulty.Easy, QuestionType.SingleChoice, $"Câu {i}", teacherId,
            [new("Đúng", true), new("Sai", false)], explanation: "Lời giải mật")).ToList();
        db.Questions.AddRange(questions);
        var exam = Exam.Create(
            subject.Id, Unique("Đề chia phần "), 30, 1m, teacherId, [], maxAttempts: attempts, allowEmptyMatrix: true);
        exam.SetStructure([new("Phần A", "Đọc kỹ"), new("Phần B", null)], [new(questions[0].Id, 4m, 0)],
            [new(topic.Id, Difficulty.Easy, 2, 1m, 1)]);
        exam.Publish();
        db.Exams.Add(exam);
        return (exam.Id, questions[0].Id);
    });

    private async Task<(Tenant Tenant, HttpClient Admin)> CreateCenterAsync()
    {
        var tenant = Tenant.Create("Trung tâm mới", "demo-" + Guid.NewGuid().ToString("N")[..8]);
        var email = $"{Guid.NewGuid():N}@vinaexam.vn";
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
            context.SetTenant(tenant.Id, tenant.Slug);
            var user = User.Create(email, "Quản trị mới", UserRole.Admin);
            user.SetPasswordHash(scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(user, "Other@12345"));
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        return (tenant, await SignInAsync(email, "Other@12345", tenant.Slug));
    }

    /// <summary>All rows of a center in every table, except the history and what signing in leaves behind.</summary>
    private async Task<int> CountAllAsync(Guid tenantId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        string[] skipped = ["AuditLogs", "RefreshTokens"];
        var tables = db.Model.GetEntityTypes().Where(e => e.FindProperty("TenantId") is not null).Select(e => e.GetTableName()!).Distinct().Except(skipped);
        var sql = string.Join(" + ", tables.Select(t => $"(SELECT count(*) FROM \"{t}\" WHERE \"TenantId\" = '{tenantId}')"));
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"SELECT ({sql})::int";
        return (int)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<Guid> CreateLeadAsync(HttpClient client) =>
        (await SendAsync(await client.PostAsJsonAsync("/api/v1/leads", new { fullName = "Khách " + Unique(""), phone = "0900000000" })))["id"]!.GetValue<Guid>();

    private static async Task<JsonNode> SendAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.Should().BeTrue(body);
        return JsonNode.Parse(body)!;
    }

    private static async Task<JsonNode> GetAsync(HttpClient client, string url) => await SendAsync(await client.GetAsync(url));

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, T> action, Tenant? tenant = null)
    {
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(tenant?.Id ?? Tenant.DefaultTenantId, tenant?.Slug ?? Tenant.DefaultTenantSlug);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var result = action(db);
        await db.SaveChangesAsync();
        return result;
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
