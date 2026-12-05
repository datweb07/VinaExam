using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Questions;
using VinaExam.Application.Features.Subjects;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class QuestionBankAndExamTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private async Task<HttpClient> CreateTeacherClientAsync()
    {
        var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new LoginCommand("teacher@vinaexam.vn", "Teacher@123"));
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await loginResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    [Fact]
    public async Task EndToEnd_CreateSubject_ImportCsv_CreateExam_Publish_AndReproduciblePreview()
    {
        using var teacher = await CreateTeacherClientAsync();

        // 1. Create Subject & Topic
        var subjectResp = await teacher.PostAsJsonAsync(
            new Uri("/api/v1/subjects", UriKind.Relative),
            new CreateSubjectCommand("DOTNET-01", "ASP.NET Core 8", "Backend track"));
        subjectResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var subject = (await subjectResp.Content.ReadFromJsonAsync<SubjectDto>(JsonOptions))!;

        var topicResp = await teacher.PostAsJsonAsync(
            new Uri($"/api/v1/subjects/{subject.Id}/topics", UriKind.Relative),
            new { Name = "EF Core", Description = "ORM & LINQ" });
        topicResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var topic = (await topicResp.Content.ReadFromJsonAsync<TopicDto>(JsonOptions))!;

        // 2. Bulk import 4 questions via CSV
        const string csv = """
            Topic,Difficulty,Type,Content,OptionA,OptionB,OptionC,OptionD,CorrectAnswers,Explanation
            EF Core,Easy,SingleChoice,"Which method disables change tracking?","AsNoTracking","AsTracking","ToList","Find",A,"Faster read-only queries"
            EF Core,Easy,SingleChoice,"Which file stores schema changes?","Migration","Controller","Middleware","Program",A,
            EF Core,Medium,MultipleChoice,"Select valid EF Core concurrency mechanisms","RowVersion","ConcurrencyToken","NoLock","Sleep","A,B",
            EF Core,Hard,SingleChoice,"What prevents N+1 queries?","Projection/Include","Lazy loading in loop","Thread.Sleep","ToList early",A,
            """;
        using var form = new MultipartFormDataContent();
        using var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("text/csv");
        form.Add(fileContent, "file", "efcore.csv");

        var importResp = await teacher.PostAsync(
            new Uri($"/api/v1/questions/import?subjectId={subject.Id}", UriKind.Relative),
            form);
        importResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var importResult = (await importResp.Content.ReadFromJsonAsync<ImportQuestionsResult>(JsonOptions))!;
        importResult.ImportedCount.Should().Be(4);
        importResult.FailedCount.Should().Be(0);

        // 3. Create Exam whose matrix requires 3 Easy questions (only 2 exist) -> publish must fail with 422
        var badExamResp = await teacher.PostAsJsonAsync(
            new Uri("/api/v1/exams", UriKind.Relative),
            new CreateExamCommand(
                subject.Id,
                "Too Many Easy Questions",
                null,
                30,
                null,
                null,
                1.0m,
                true,
                true,
                [new ExamMatrixRuleInput(topic.Id, Difficulty.Easy, 3, 1.0m)]));
        badExamResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var badExam = (await badExamResp.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;

        var badPublish = await teacher.PostAsync(new Uri($"/api/v1/exams/{badExam.Id}/publish", UriKind.Relative), null);
        badPublish.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 4. Create valid Exam (2 Easy + 1 Medium + 1 Hard), publish, and verify reproducible seeded preview
        var examResp = await teacher.PostAsJsonAsync(
            new Uri("/api/v1/exams", UriKind.Relative),
            new CreateExamCommand(
                subject.Id,
                "EF Core Mid-term",
                "Generated from matrix",
                20,
                null,
                null,
                3.0m,
                true,
                true,
                [
                    new ExamMatrixRuleInput(topic.Id, Difficulty.Easy, 2, 1.0m),
                    new ExamMatrixRuleInput(topic.Id, Difficulty.Medium, 1, 2.0m),
                    new ExamMatrixRuleInput(topic.Id, Difficulty.Hard, 1, 2.0m),
                ]));
        examResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var exam = (await examResp.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;

        var publishResp = await teacher.PostAsync(new Uri($"/api/v1/exams/{exam.Id}/publish", UriKind.Relative), null);
        publishResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var preview1 = await teacher.GetFromJsonAsync<GeneratedExamPaper>(
            new Uri($"/api/v1/exams/{exam.Id}/preview?seed=12345", UriKind.Relative),
            JsonOptions);
        var preview2 = await teacher.GetFromJsonAsync<GeneratedExamPaper>(
            new Uri($"/api/v1/exams/{exam.Id}/preview?seed=12345", UriKind.Relative),
            JsonOptions);

        preview1!.Questions.Should().HaveCount(4);
        preview1.TotalPoints.Should().Be(6.0m);
        preview1.Questions.Select(q => q.QuestionId)
            .Should().Equal(preview2!.Questions.Select(q => q.QuestionId));
        for (var i = 0; i < preview1.Questions.Count; i++)
        {
            preview1.Questions[i].Options.Select(o => o.OptionId)
                .Should().Equal(preview2.Questions[i].Options.Select(o => o.OptionId));
        }
    }
}
