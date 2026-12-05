using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Analytics;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Questions;
using VinaExam.Application.Features.Subjects;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class ExamAnalyticsTests(ApiFactory factory)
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
    public async Task ExamStatistics_AndQuestionAnalytics_ComputeAccurateMetrics()
    {
        using var admin = await LoginAsAsync("admin@vinaexam.vn", "Admin@123");
        using var teacher = await LoginAsAsync("teacher@vinaexam.vn", "Teacher@123");

        // 1. Create a dedicated subject, topic, 2 questions (1 easy, 1 hard), and a 2-question exam
        var subject = await (await teacher.PostAsJsonAsync(
            new Uri("/api/v1/subjects", UriKind.Relative),
            new CreateSubjectCommand("STAT-01", "Statistics Test Subject", null)))
            .Content.ReadFromJsonAsync<SubjectDto>(JsonOptions);

        var topic = await (await teacher.PostAsJsonAsync(
            new Uri($"/api/v1/subjects/{subject!.Id}/topics", UriKind.Relative),
            new { Name = "Core", Description = (string?)null }))
            .Content.ReadFromJsonAsync<TopicDto>(JsonOptions);

        var qEasy = await (await teacher.PostAsJsonAsync(
            new Uri("/api/v1/questions", UriKind.Relative),
            new CreateQuestionCommand(
                subject.Id,
                topic!.Id,
                Difficulty.Easy,
                QuestionType.SingleChoice,
                "Easy Q: 1+1=?",
                null,
                null,
                [new("2", true), new("3", false)])))
            .Content.ReadFromJsonAsync<QuestionDto>(JsonOptions);

        var qHard = await (await teacher.PostAsJsonAsync(
            new Uri("/api/v1/questions", UriKind.Relative),
            new CreateQuestionCommand(
                subject.Id,
                topic.Id,
                Difficulty.Hard,
                QuestionType.SingleChoice,
                "Hard Q: Capital of X?",
                null,
                null,
                [new("Right", true), new("Wrong", false)])))
            .Content.ReadFromJsonAsync<QuestionDto>(JsonOptions);

        var exam = await (await teacher.PostAsJsonAsync(
            new Uri("/api/v1/exams", UriKind.Relative),
            new CreateExamCommand(
                subject.Id,
                "Analytics Verification Exam",
                null,
                15,
                null,
                null,
                1.0m,
                false,
                false,
                [
                    new ExamMatrixRuleInput(topic.Id, Difficulty.Easy, 1, 1.0m),
                    new ExamMatrixRuleInput(topic.Id, Difficulty.Hard, 1, 1.0m),
                ])))
            .Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions);

        (await teacher.PostAsync(new Uri($"/api/v1/exams/{exam!.Id}/publish", UriKind.Relative), null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var easyCorrectId = qEasy!.Options.Single(o => o.IsCorrect).Id;
        var hardCorrectId = qHard!.Options.Single(o => o.IsCorrect).Id;
        var hardWrongId = qHard.Options.Single(o => !o.IsCorrect).Id;

        // 2. Create 3 students: S1 gets 2/2, S2 gets 1/2 (easy right, hard wrong), S3 gets 1/2 (easy right, hard wrong)
        //    -> Easy Q: 3/3 = 100% (TooEasy), Hard Q: 1/3 = 33.33% (Balanced)
        //    -> Scores: [2, 1, 1] -> Mean = 1.33, Median = 1, PassRate = 100% (passScore = 1)
        var studentSpecs = new[]
        {
            ("stat.s1@vinaexam.vn", "Student One", new[] { (qEasy.Id, easyCorrectId), (qHard.Id, hardCorrectId) }),
            ("stat.s2@vinaexam.vn", "Student Two", new[] { (qEasy.Id, easyCorrectId), (qHard.Id, hardWrongId) }),
            ("stat.s3@vinaexam.vn", "Student Three", new[] { (qEasy.Id, easyCorrectId), (qHard.Id, hardWrongId) }),
        };

        foreach (var (email, name, picks) in studentSpecs)
        {
            var createResp = await admin.PostAsJsonAsync(
                new Uri("/api/v1/users", UriKind.Relative),
                new CreateUserCommand(email, name, "Student@123", UserRole.Student));
            createResp.StatusCode.Should().Be(HttpStatusCode.Created);

            using var studentClient = await LoginAsAsync(email, "Student@123");
            var paper = await (await studentClient.PostAsync(
                new Uri($"/api/v1/exams/{exam.Id}/attempts/start", UriKind.Relative),
                null))
                .Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions);

            var answers = picks.Select(p => new AnswerItemInput(p.Item1, [p.Item2])).ToList();
            (await studentClient.PutAsJsonAsync(
                new Uri($"/api/v1/attempts/{paper!.AttemptId}/answers", UriKind.Relative),
                new { Answers = answers }))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            (await studentClient.PostAsync(
                new Uri($"/api/v1/attempts/{paper.AttemptId}/submit", UriKind.Relative),
                null))
                .StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // 3. Verify GET /statistics
        var stats = await teacher.GetFromJsonAsync<ExamStatisticsDto>(
            new Uri($"/api/v1/exams/{exam.Id}/statistics", UriKind.Relative),
            JsonOptions);

        stats!.TotalSubmittedAttempts.Should().Be(3);
        stats.PassedCount.Should().Be(3);
        stats.PassRatePercent.Should().Be(100m);
        stats.MeanScore.Should().Be(1.33m);
        stats.MedianScore.Should().Be(1.0m);
        stats.MinScore.Should().Be(1.0m);
        stats.MaxScore.Should().Be(2.0m);
        stats.Histogram.Should().HaveCount(10);
        stats.Histogram.Sum(b => b.Count).Should().Be(3);
        stats.Leaderboard.Should().HaveCount(3);
        stats.Leaderboard[0].StudentEmail.Should().Be("stat.s1@vinaexam.vn");
        stats.Leaderboard[0].Rank.Should().Be(1);

        // 4. Verify GET /question-analytics
        var analytics = await teacher.GetFromJsonAsync<ExamQuestionAnalyticsDto>(
            new Uri($"/api/v1/exams/{exam.Id}/question-analytics", UriKind.Relative),
            JsonOptions);

        analytics!.TotalSubmittedAttempts.Should().Be(3);
        analytics.Questions.Should().HaveCount(2);

        var easyItem = analytics.Questions.Single(q => q.QuestionId == qEasy.Id);
        easyItem.CorrectRatePercent.Should().Be(100m);
        easyItem.Assessment.Should().Be(QuestionDifficultyAssessment.TooEasy);

        var hardItem = analytics.Questions.Single(q => q.QuestionId == qHard.Id);
        hardItem.CorrectRatePercent.Should().Be(33.33m);
        hardItem.Assessment.Should().Be(QuestionDifficultyAssessment.Balanced);
    }
}
