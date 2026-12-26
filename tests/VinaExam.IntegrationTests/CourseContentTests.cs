using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Application.Features.Files;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>Course page (V3 §5) and the visibility rules every other student and parent page shares with it (B0).</summary>
[Collection(nameof(ApiCollection))]
public sealed class CourseContentTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly byte[] PdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\ntrailer\n<<>>\n%%EOF\n");

    [Fact]
    public async Task HiddenContent_IsInvisibleOnEveryStudentAndParentPage()
    {
        var classId = await CreateClassAsync();
        var (shown, archived, later) = await WithDbAsync(classId, (db, teacherId) =>
        {
            var a = LearningMaterial.Create(classId, "C1", "Shown " + classId, MaterialType.Link, "https://example.com/a", teacherId);
            var b = LearningMaterial.Create(classId, "C1", "Archived " + classId, MaterialType.Link, "https://example.com/b", teacherId);
            b.SetArchived(true);
            var c = LearningMaterial.Create(
                classId, "C1", "Later " + classId, MaterialType.Link, "https://example.com/c", teacherId, unlockAt: DateTimeOffset.UtcNow.AddDays(3));
            db.LearningMaterials.AddRange(a, b, c);
            return (a.Id, b.Id, c.Id);
        });
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        using var parent = await SignInAsync("parent@vinaexam.vn", "Parent@123");
        var childId = await UserIdAsync("student@vinaexam.vn");

        var page = await GetPageAsync(student, classId);
        var items = page.Sections.SelectMany(s => s.Items).ToList();
        items.Should().Contain(i => i.ReferenceId == shown && i.Material!.Url == "https://example.com/a");
        items.Should().NotContain(i => i.ReferenceId == archived);
        items.Where(i => i.LockReason == ContentLockReason.NotYetOpen).Should().OnlyContain(i => i.Title == null && i.Material == null);

        string[] pages = ["/api/v1/students/me/materials", $"/api/v1/classes/{classId}/materials"];
        foreach (var url in pages)
        {
            var body = await student.GetStringAsync(url);
            body.Should().Contain("Shown " + classId).And.NotContain("Archived " + classId).And.NotContain("Later " + classId);
        }

        (await parent.GetStringAsync($"/api/v1/classes/{classId}/content?studentId={childId}"))
            .Should().Contain("Shown " + classId).And.NotContain("Archived " + classId).And.NotContain("Later " + classId);

        // Hiding on the course page also hides it from the plain list.
        var staff = await GetPageAsync(teacher, classId);
        var item = staff.Sections.SelectMany(s => s.Items).Single(i => i.ReferenceId == shown);
        await ChangeAsync(teacher, HttpMethod.Post, $"classes/{classId}/content/bulk",
            new { version = staff.Version, action = "Hide", itemIds = new[] { item.Id } });
        (await student.GetStringAsync("/api/v1/students/me/materials")).Should().NotContain("Shown " + classId);
        (await GetPageAsync(student, classId)).Sections.SelectMany(s => s.Items).Should().NotContain(i => i.ReferenceId == shown);
    }

    [Fact]
    public async Task Editing_RequiresTheClassTeacher_AndLatestVersion()
    {
        var classId = await CreateClassAsync();
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        using var otherTeacher = await CreateAndSignInAsync(UserRole.Teacher);
        using var otherStudent = await CreateAndSignInAsync(UserRole.Student);
        using var otherTenant = await SignInAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        var page = await GetPageAsync(teacher, classId);
        var body = new { version = page.Version, title = "Tuần 1" };
        var url = $"/api/v1/classes/{classId}/content/sections";

        (await student.PostAsJsonAsync(url, body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await otherTeacher.PostAsJsonAsync(url, body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await otherTenant.PostAsJsonAsync(url, body)).StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
        (await otherStudent.GetAsync($"/api/v1/classes/{classId}/content")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await otherTenant.GetAsync($"/api/v1/classes/{classId}/content")).StatusCode
            .Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);

        (await teacher.PostAsJsonAsync(url, body)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await teacher.PostAsJsonAsync(url, body)).StatusCode.Should().Be(HttpStatusCode.Conflict, "the version is now out of date");
        (await GetPageAsync(teacher, classId)).Sections.Should().ContainSingle(s => s.Title == "Tuần 1");
    }

    [Fact]
    public async Task Order_IsSavedAsAWhole_AndRejectsAnIncompleteLayout()
    {
        var classId = await CreateClassAsync();
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        var a = await AddSectionAsync(teacher, classId, "A");
        var b = await AddSectionAsync(teacher, classId, "B");
        var one = await AddLabelAsync(teacher, classId, a, "one");
        var two = await AddLabelAsync(teacher, classId, a, "two");
        var version = (await GetPageAsync(teacher, classId)).Version;

        using var missing = await teacher.PutAsJsonAsync(
            $"/api/v1/classes/{classId}/content/order",
            new { version, sections = new[] { new { id = b, items = new[] { new { id = two } } }, new { id = a, items = Array.Empty<object>().Select(_ => new { id = one }).ToArray() } } });
        missing.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var ok = await teacher.PutAsJsonAsync(
            $"/api/v1/classes/{classId}/content/order",
            new { version, sections = new[] { new { id = b, items = new[] { new { id = two, indent = 1 }, new { id = one, indent = 0 } } }, new { id = a, items = Array.Empty<object>().Select(_ => new { id = one, indent = 0 }).ToArray() } } });
        ok.StatusCode.Should().Be(HttpStatusCode.OK);
        var saved = await GetPageAsync(teacher, classId);
        saved.Sections.Select(s => s.Title).Should().Equal("B", "A");
        saved.Sections[0].Items.Select(i => (i.Title, i.Indent)).Should().Equal(("two", 1), ("one", 0));
    }

    [Fact]
    public async Task Prerequisites_LockUntilDone_AndCannotFormACircle()
    {
        var classId = await CreateClassAsync();
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        var section = await AddSectionAsync(teacher, classId, "Chương 1");
        var first = await AddPageAsync(teacher, classId, section, "Đọc trước", "<p>Hi</p><script>alert(1)</script><img src=x onerror=alert(1)>");
        var second = await AddPageAsync(teacher, classId, section, "Đọc sau", "<p>Bí mật</p>");
        (await UpdateItemAsync(teacher, classId, first, "Manual", [])).EnsureSuccessStatusCode();
        (await UpdateItemAsync(teacher, classId, second, "Manual", [first])).EnsureSuccessStatusCode();

        (await UpdateItemAsync(teacher, classId, first, "Manual", [second])).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var opened = await student.GetFromJsonAsync<ContentItemDto>($"/api/v1/classes/{classId}/content/items/{first}", JsonOptions);
        opened!.Body.Should().Contain("Hi").And.NotContain("script").And.NotContain("onerror");
        (await student.GetAsync($"/api/v1/classes/{classId}/content/items/{second}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await student.PutAsJsonAsync($"/api/v1/classes/{classId}/content/items/{second}/progress", new { isCompleted = true }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await student.GetStringAsync($"/api/v1/classes/{classId}/content")).Should().NotContain("Bí mật");

        (await student.PutAsJsonAsync($"/api/v1/classes/{classId}/content/items/{first}/progress", new { isCompleted = true }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await student.GetStringAsync($"/api/v1/classes/{classId}/content/items/{second}")).Should().NotBeEmpty();
        var page = await GetPageAsync(student, classId);
        (page.CompletedCount, page.TrackedCount, page.ProgressPercent).Should().Be((1, 2, 50));

        var progress = await teacher.GetFromJsonAsync<ContentProgressDto>($"/api/v1/classes/{classId}/content/progress", JsonOptions);
        progress!.Rows.Should().ContainSingle().Which.ProgressPercent.Should().Be(50);
        var card = (await student.GetFromJsonAsync<List<CourseCardDto>>("/api/v1/my-courses", JsonOptions))!.Single(c => c.ClassGroupId == classId);
        (card.ProgressPercent, card.NextItemId).Should().Be((50, second));
    }

    [Fact]
    public async Task LockedAssignment_CannotBeOpenedThroughTheAssignmentPagesEither()
    {
        var classId = await CreateClassAsync();
        var assignmentId = await WithDbAsync(classId, (db, teacherId) =>
        {
            var a = Assignment.Create(classId, "Khóa " + classId, DateTimeOffset.UtcNow.AddDays(5), 10, true, teacherId);
            db.Assignments.Add(a);
            return a.Id;
        });
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        var section = await AddSectionAsync(teacher, classId, "Mở đầu");
        var gate = await AddPageAsync(teacher, classId, section, "Cổng", "<p>x</p>");
        (await UpdateItemAsync(teacher, classId, gate, "Manual", [])).EnsureSuccessStatusCode();
        var item = (await GetPageAsync(teacher, classId)).Sections.SelectMany(s => s.Items).Single(i => i.ReferenceId == assignmentId);
        (await UpdateItemAsync(teacher, classId, item.Id, "Submit", [gate])).EnsureSuccessStatusCode();

        using var blocked = await student.PostAsJsonAsync(
            $"/api/v1/assignments/{assignmentId}/submissions", new { textContent = "bài làm", fileUrl = (string?)null });
        blocked.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await student.PutAsJsonAsync($"/api/v1/classes/{classId}/content/items/{gate}/progress", new { isCompleted = true });
        using var accepted = await student.PostAsJsonAsync(
            $"/api/v1/assignments/{assignmentId}/submissions", new { textContent = "bài làm", fileUrl = (string?)null });
        accepted.IsSuccessStatusCode.Should().BeTrue(await accepted.Content.ReadAsStringAsync());
        (await GetPageAsync(student, classId)).ProgressPercent.Should().Be(100, "submitting completes the item by itself");
    }

    [Fact]
    public async Task RemoveAndRestore_KeepStudentWork_AndDeletingAsksForTheRealNumbers()
    {
        var classId = await CreateClassAsync();
        var assignmentId = await WithDbAsync(classId, (db, teacherId) =>
        {
            var a = Assignment.Create(classId, "Có bài nộp " + classId, DateTimeOffset.UtcNow.AddDays(5), 10, true, teacherId);
            db.Assignments.Add(a);
            return a.Id;
        });
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        using var admin = await SignInAsync("admin@vinaexam.vn", "Admin@123");
        (await student.PostAsJsonAsync($"/api/v1/assignments/{assignmentId}/submissions", new { textContent = "bài làm" })).EnsureSuccessStatusCode();
        var page = await GetPageAsync(teacher, classId);
        var section = page.Sections.Single(s => s.Items.Any(i => i.ReferenceId == assignmentId));
        var item = section.Items.Single();

        await ChangeAsync(teacher, HttpMethod.Post, $"classes/{classId}/content/bulk",
            new { version = page.Version, action = "Remove", sectionIds = new[] { section.Id } });
        (await student.GetStringAsync("/api/v1/students/me/assignments"))
            .Should().Contain("Có bài nộp " + classId, "work already handed in stays with the student (V3 5.4)");
        (await GetPageAsync(student, classId)).Sections.SelectMany(s => s.Items).Should().BeEmpty();
        var removed = await GetPageAsync(teacher, classId);
        removed.Sections.SelectMany(s => s.Items).Should().BeEmpty("removed content must not be put back automatically");
        await ChangeAsync(teacher, HttpMethod.Post, $"classes/{classId}/content/bulk",
            new { version = removed.Version, action = "Restore", sectionIds = new[] { section.Id } });
        var restored = await GetPageAsync(teacher, classId);
        restored.Sections.SelectMany(s => s.Items).Should().ContainSingle(i => i.Id == item.Id);
        (await student.GetStringAsync("/api/v1/students/me/assignments")).Should().Contain("Có bài nộp " + classId);

        var impact = await teacher.GetFromJsonAsync<ContentDeleteImpactDto>(
            $"/api/v1/classes/{classId}/content/items/{item.Id}/delete-impact", JsonOptions);
        impact!.Submissions.Should().Be(1);
        var url = $"/api/v1/classes/{classId}/content/items/{item.Id}?contentVersion={restored.Version}&confirmedStudentWork=";
        (await teacher.DeleteAsync(url + "0")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await teacher.DeleteAsync(url + "1")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.GetStringAsync("/api/v1/admin/deleted-records?entityType=assignments")).Should().Contain("Có bài nộp " + classId);
        (await WithDbAsync(classId, (db, _) => db.AssignmentSubmissions.Count(s => s.AssignmentId == assignmentId))).Should().Be(1);
    }

    [Fact]
    public async Task CopyingAClass_KeepsScheduleDistance_FilesAndRules()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var sourceId = await CreateClassAsync(today);
        var targetId = await CreateClassAsync(today.AddDays(30));
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        var fileId = (await UploadAsync(teacher, "de-cuong.pdf", PdfBytes)).Id;
        var unlockAt = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(10), TimeSpan.Zero);
        await WithDbAsync(sourceId, (db, teacherId) =>
        {
            var m = LearningMaterial.Create(
                sourceId, "C1", "Tuần 2", MaterialType.File, FileAssetUrls.ContentUrl(fileId), teacherId, unlockAt: unlockAt);
            db.LearningMaterials.Add(m);
            db.FileAssetUsages.Add(FileAssetUsage.Create(fileId, FileOwnerType.Material, m.Id, 0));
            return 0;
        });
        await GetPageAsync(teacher, sourceId);
        var gate = await AddPageAsync(teacher, sourceId, await AddSectionAsync(teacher, sourceId, "Mở đầu"), "Đọc trước", "<p>x</p>");
        (await UpdateItemAsync(teacher, sourceId, gate, "Manual", [])).EnsureSuccessStatusCode();
        var material = (await GetPageAsync(teacher, sourceId)).Sections.SelectMany(s => s.Items).Single(i => i.Type == ContentItemType.Material);
        material.AvailableFrom.Should().Be(unlockAt);
        (await UpdateItemAsync(teacher, sourceId, material.Id, "View", [gate], availableFrom: unlockAt)).EnsureSuccessStatusCode();

        var target = await GetPageAsync(teacher, targetId);
        await ChangeAsync(teacher, HttpMethod.Post, $"classes/{targetId}/content/copy", new { version = target.Version, sourceClassGroupId = sourceId });

        var copy = (await GetPageAsync(teacher, targetId)).Sections.SelectMany(s => s.Items).Single(i => i.Type == ContentItemType.Material);
        copy.ReferenceId.Should().NotBe(material.ReferenceId!.Value);
        copy.Prerequisites.Should().ContainSingle(p => p.RequiredItemId != null && p.RequiredItemId != gate);
        copy.Files.Should().ContainSingle(f => f.Id == fileId);
        copy.AvailableFrom.Should().Be(unlockAt.AddDays(30));

        // The older clone button must not open scheduled content early either (B9).
        var legacyId = await CreateClassAsync(today.AddDays(7));
        using var cloned = await teacher.PostAsJsonAsync(
            $"/api/v1/classes/{legacyId}/clone-content", new { sourceClassGroupId = sourceId, includeAnnouncements = false, includeMaterials = true, includeAssignments = true, includeLessonPlan = false });
        cloned.IsSuccessStatusCode.Should().BeTrue(cloned.StatusCode + await cloned.Content.ReadAsStringAsync());
        (await WithDbAsync(legacyId, (db, _) => db.LearningMaterials.Single(m => m.ClassGroupId == legacyId).UnlockAt))
            .Should().Be(unlockAt.AddDays(7));
    }

    [Fact]
    public async Task Template_PreviewsFirst_UpdatesUntouchedItems_AndKeepsTeacherEdits()
    {
        var courseId = await CreateCourseAsync();
        var sourceId = await CreateClassAsync(courseId: courseId);
        var targetId = await CreateClassAsync(courseId: courseId);
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        var section = await AddSectionAsync(teacher, sourceId, "Chương");
        var one = await AddPageAsync(teacher, sourceId, section, "Một", "<p>1</p>");
        var two = await AddPageAsync(teacher, sourceId, section, "Hai", "<p>2</p>");
        var templateId = await SaveTemplateAsync();

        var version = (await GetPageAsync(teacher, targetId)).Version;
        var preview = await ApplyAsync(version, apply: false);
        preview.Changes.Should().HaveCount(2).And.OnlyContain(c => c.Change == TemplateChangeKind.Add);
        (await GetPageAsync(teacher, targetId)).Sections.Should().BeEmpty("a preview changes nothing");
        version = (await ApplyAsync(version, apply: true)).Version;

        // The teacher edits "Một" in the class; the centre then improves both pages in the template.
        var mine = (await GetPageAsync(teacher, targetId)).Sections[0].Items.Single(i => i.Title == "Một");
        (await UpdateItemAsync(teacher, targetId, mine.Id, "None", [], "<p>của tôi</p>")).EnsureSuccessStatusCode();
        (await UpdateItemAsync(teacher, sourceId, one, "None", [], "<p>1 mới</p>")).EnsureSuccessStatusCode();
        (await UpdateItemAsync(teacher, sourceId, two, "None", [], "<p>2 mới</p>")).EnsureSuccessStatusCode();
        (await SaveTemplateAsync()).Should().Be(templateId);

        version = (await GetPageAsync(teacher, targetId)).Version;
        var result = await ApplyAsync(version, apply: true);
        result.Changes.Single(c => c.ItemTitle == "Một").Change.Should().Be(TemplateChangeKind.KeepTeacherVersion);
        result.Changes.Single(c => c.ItemTitle == "Hai").Change.Should().Be(TemplateChangeKind.Update);
        var bodies = await WithDbAsync(targetId, (db, _) =>
            db.ClassContentItems.Where(i => i.ClassGroupId == targetId).Select(i => i.Body).ToList());
        bodies.Should().BeEquivalentTo("<p>của tôi</p>", "<p>2 mới</p>");

        async Task<Guid> SaveTemplateAsync()
        {
            using var response = await teacher.PostAsJsonAsync($"/api/v1/classes/{sourceId}/content/template", new { name = "Chuẩn" });
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<Guid>();
        }

        async Task<ApplyCourseTemplateResultDto> ApplyAsync(int v, bool apply)
        {
            using var response = await teacher.PostAsJsonAsync(
                $"/api/v1/classes/{targetId}/content/apply-template", new { version = v, templateId, apply });
            response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<ApplyCourseTemplateResultDto>(JsonOptions))!;
        }
    }

    [Fact]
    public async Task Files_FollowThePermissionOfTheirItem()
    {
        var classId = await CreateClassAsync();
        using var teacher = await SignInAsync("teacher@vinaexam.vn", "Teacher@123");
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        using var otherStudent = await CreateAndSignInAsync(UserRole.Student);
        using var otherTenant = await SignInAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var fake = UploadBody("virus.pdf", Encoding.ASCII.GetBytes("MZ not a pdf"));
        (await teacher.PostAsync("/api/v1/files", fake)).IsSuccessStatusCode.Should().BeFalse("the content must match the extension");

        var file = await UploadAsync(teacher, "bài giảng.pdf", PdfBytes);
        (await student.GetAsync(file.Url)).StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
        var section = await AddSectionAsync(teacher, classId, "Tài liệu");
        var version = (await GetPageAsync(teacher, classId)).Version;
        var added = await ChangeAsync(teacher, HttpMethod.Post, $"classes/{classId}/content/items", new
        {
            version,
            sectionId = section,
            type = "Material",
            material = new { title = "Bài giảng", type = "File", fileIds = new[] { file.Id } },
        });

        using var download = await student.GetAsync(file.Url);
        download.StatusCode.Should().Be(HttpStatusCode.OK);
        (await download.Content.ReadAsByteArrayAsync()).Should().Equal(PdfBytes);
        (await otherStudent.GetAsync(file.Url)).StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
        (await otherTenant.GetAsync(file.Url)).StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
        (await teacher.DeleteAsync($"/api/v1/files/{file.Id}")).StatusCode.Should().Be(HttpStatusCode.Conflict, "the file is still in use");

        await ChangeAsync(teacher, HttpMethod.Post, $"classes/{classId}/content/bulk",
            new { version = added.Version, action = "Hide", itemIds = new[] { added.Id } });
        (await student.GetAsync(file.Url)).StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PageLoad_UsesTheSameNumberOfQueries_HoweverMuchContentThereIs()
    {
        var small = await CreateClassAsync();
        var large = await CreateClassAsync();
        await WithDbAsync(small, (db, teacherId) => Fill(db, small, teacherId, 2));
        await WithDbAsync(large, (db, teacherId) => Fill(db, large, teacherId, 100));
        using var student = await SignInAsync("student@vinaexam.vn", "Student@123");
        await GetPageAsync(student, small);
        await GetPageAsync(student, large);

        var few = await CountAsync(small);
        var many = await CountAsync(large);
        many.Should().Be(few);
        many.Should().BeLessThanOrEqualTo(30);

        async Task<int> CountAsync(Guid classId)
        {
            using var capture = factory.BeginSqlCapture();
            await GetPageAsync(student, classId);
            return capture.CommandCount;
        }

        static int Fill(AppDbContext db, Guid classId, Guid teacherId, int count)
        {
            for (var i = 0; i < count; i++)
            {
                db.LearningMaterials.Add(LearningMaterial.Create(classId, $"C{i % 19}", $"M{i}", MaterialType.Link, "https://example.com", teacherId));
                db.Assignments.Add(Assignment.Create(classId, $"A{i}", DateTimeOffset.UtcNow.AddDays(3), 10, true, teacherId));
            }

            return 0;
        }
    }

    // --- Helpers ---

    private static async Task<ClassContentDto> GetPageAsync(HttpClient client, Guid classId)
    {
        using var response = await client.GetAsync($"/api/v1/classes/{classId}/content");
        response.IsSuccessStatusCode.Should().BeTrue(response.StatusCode + await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ClassContentDto>(JsonOptions))!;
    }

    private static async Task<ContentChangeDto> ChangeAsync(HttpClient client, HttpMethod method, string path, object body)
    {
        using var request = new HttpRequestMessage(method, "/api/v1/" + path) { Content = JsonContent.Create(body) };
        using var response = await client.SendAsync(request);
        response.IsSuccessStatusCode.Should().BeTrue(response.StatusCode + await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ContentChangeDto>(JsonOptions))!;
    }

    private static async Task<Guid> AddSectionAsync(HttpClient client, Guid classId, string title)
    {
        var version = (await GetPageAsync(client, classId)).Version;
        return (await ChangeAsync(client, HttpMethod.Post, $"classes/{classId}/content/sections", new { version, title })).Id!.Value;
    }

    private static Task<Guid> AddLabelAsync(HttpClient client, Guid classId, Guid sectionId, string title) =>
        AddOwnedAsync(client, classId, sectionId, "Label", title, null);

    private static Task<Guid> AddPageAsync(HttpClient client, Guid classId, Guid sectionId, string title, string body) =>
        AddOwnedAsync(client, classId, sectionId, "Page", title, body);

    private static async Task<Guid> AddOwnedAsync(
        HttpClient client, Guid classId, Guid sectionId, string type, string title, string? body)
    {
        var version = (await GetPageAsync(client, classId)).Version;
        return (await ChangeAsync(client, HttpMethod.Post, $"classes/{classId}/content/items", new { version, sectionId, type, title, body })).Id!.Value;
    }

    private static async Task<HttpResponseMessage> UpdateItemAsync(
        HttpClient client, Guid classId, Guid itemId, string rule, Guid[] requires, string? body = null, DateTimeOffset? availableFrom = null)
    {
        var version = (await GetPageAsync(client, classId)).Version;
        return await client.PutAsJsonAsync($"/api/v1/classes/{classId}/content/items/{itemId}", new
        {
            version,
            visibility = "Visible",
            availableFrom,
            completionRule = rule,
            prerequisites = requires.Select(id => new { requiredItemId = id }).ToArray(),
            body,
        });
    }

    private static MultipartFormDataContent UploadBody(string name, byte[] bytes)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new MultipartFormDataContent { { content, "file", name } };
    }

    private static async Task<FileAssetDto> UploadAsync(HttpClient client, string name, byte[] bytes)
    {
        using var body = UploadBody(name, bytes);
        using var response = await client.PostAsync("/api/v1/files", body);
        response.IsSuccessStatusCode.Should().BeTrue(response.StatusCode + await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<FileAssetDto>(JsonOptions))!;
    }

    private async Task<Guid> CreateCourseAsync() => await WithDbAsync(Guid.Empty, (db, _) =>
    {
        var course = Course.Create("CC-" + Guid.NewGuid().ToString("N")[..8], "Khóa kiểm thử", 1_000_000m, 20);
        db.Courses.Add(course);
        return course.Id;
    });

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
