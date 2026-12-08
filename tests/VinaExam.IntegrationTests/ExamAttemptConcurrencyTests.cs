using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Exams;
using VinaExam.Domain.Attempts;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class ExamAttemptConcurrencyTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private async Task<HttpClient> CreateClientForAsync(string email, string password)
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
    public async Task ConcurrentStart_AndConcurrentSubmit_AreIdempotentAndSafe()
    {
        using var student = await CreateClientForAsync("student@vinaexam.vn", "Student@123");
        using var teacher = await CreateClientForAsync("teacher@vinaexam.vn", "Teacher@123");

        // 1. Find the seeded published exam
        var exams = await student.GetFromJsonAsync<PagedResult<ExamSummaryDto>>(
            new Uri("/api/v1/exams?page=1&pageSize=10", UriKind.Relative),
            JsonOptions);
        exams!.Items.Should().NotBeEmpty();
        var examId = exams.Items[0].Id;

        // 2. Fire 6 parallel Start requests -> unique constraint + race handling must return the SAME AttemptId
        var startTasks = Enumerable.Range(0, 6)
            .Select(_ => student.PostAsync(new Uri($"/api/v1/exams/{examId}/attempts/start", UriKind.Relative), null))
            .ToArray();
        var startResponses = await Task.WhenAll(startTasks);

        startResponses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        var papers = await Task.WhenAll(
            startResponses.Select(r => r.Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions)));
        var attemptIds = papers.Select(p => p!.AttemptId).Distinct().ToList();
        attemptIds.Should().ContainSingle("concurrent starts must converge on a single InProgress attempt");

        var paper = papers[0]!;
        paper.RemainingSeconds.Should().BeGreaterThan(0);
        paper.Questions.Should().NotBeEmpty();

        // 3. Autosave answers for all questions (pick first option of each)
        var answerInputs = paper.Questions
            .Select(q => new AnswerItemInput(q.QuestionId, [q.Options[0].OptionId]))
            .ToList();
        var saveResp = await student.PutAsJsonAsync(
            new Uri($"/api/v1/attempts/{paper.AttemptId}/answers", UriKind.Relative),
            new { Answers = answerInputs });
        saveResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Report 3 suspicious events -> attempt becomes FlaggedForReview
        for (var i = 0; i < 3; i++)
        {
            var flagResp = await student.PostAsJsonAsync(
                new Uri($"/api/v1/attempts/{paper.AttemptId}/suspicious-events", UriKind.Relative),
                new { EventType = SuspiciousEventType.TabSwitch, Details = $"Switch #{i + 1}" });
            flagResp.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // 5. Fire 10 parallel Submit requests -> PostgreSQL xmin optimistic concurrency + idempotency:
        //    every request succeeds with HTTP 200 and identical score, zero 500s.
        var submitTasks = Enumerable.Range(0, 10)
            .Select(_ => student.PostAsync(new Uri($"/api/v1/attempts/{paper.AttemptId}/submit", UriKind.Relative), null))
            .ToArray();
        var submitResponses = await Task.WhenAll(submitTasks);

        submitResponses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        var results = await Task.WhenAll(
            submitResponses.Select(r => r.Content.ReadFromJsonAsync<AttemptResultDto>(JsonOptions)));
        results.Select(r => r!.Score).Distinct().Should().ContainSingle();
        results[0]!.Status.Should().Be(AttemptStatus.Submitted);
        results[0]!.FlaggedForReview.Should().BeTrue();
        results[0]!.SuspiciousEventCount.Should().Be(3);

        // 6. Teacher can inspect the graded result and suspicious activity logs
        var teacherView = await teacher.GetFromJsonAsync<AttemptResultDto>(
            new Uri($"/api/v1/attempts/{paper.AttemptId}/result", UriKind.Relative),
            JsonOptions);
        teacherView!.AttemptId.Should().Be(paper.AttemptId);
        teacherView.SuspiciousActivities.Should().HaveCount(3);
    }
}
