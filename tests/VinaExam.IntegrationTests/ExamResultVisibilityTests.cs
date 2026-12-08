using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Subjects;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;
using VinaExam.Infrastructure.Persistence;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end verification that <see cref="Exam.ResultPolicy"/> and <see cref="Exam.ShowCorrectAnswers"/>
/// are enforced on both <c>POST /attempts/{id}/submit</c> and <c>GET /attempts/{id}/result</c> for students,
/// while Teachers and Admins always retain full access.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class ExamResultVisibilityTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task HiddenPolicy_RedactsStudentSubmit_BlocksStudentGetResult_AndAllowsTeacherAndAdmin()
    {
        using var teacher = await CreateClientForAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var admin = await CreateClientForAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");
        using var student = await CreateClientForAsync("student@vinaexam.vn", "Student@123", "sunshine");

        var examId = await CreateAndPublishExamAsync(
            teacher,
            "Hidden Results Policy Exam",
            ResultVisibilityPolicy.Hidden,
            showCorrectAnswers: true,
            endsAt: DateTimeOffset.UtcNow.AddHours(2));

        var (attemptId, submitResult) = await TakeAndSubmitPerfectlyAsync(student, examId);

        // 1. Student submit succeeds (200) without leaking score, answers, or explanations.
        submitResult.ResultsVisible.Should().BeFalse();
        submitResult.CorrectAnswersVisible.Should().BeFalse();
        submitResult.Score.Should().Be(0m);
        submitResult.IsPassed.Should().BeFalse();
        submitResult.Questions.Should().BeEmpty();

        // 2. Student GET /result is rejected with 403 Forbidden.
        var studentGetRes = await student.GetAsync($"/api/v1/attempts/{attemptId}/result");
        studentGetRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await studentGetRes.Content.ReadAsStringAsync()).Should().Contain("hidden");

        // 3. Teacher and Admin still see full graded result, correct options, and explanations.
        var teacherResult = await teacher.GetFromJsonAsync<AttemptResultDto>($"/api/v1/attempts/{attemptId}/result", JsonOptions);
        teacherResult!.ResultsVisible.Should().BeTrue();
        teacherResult.CorrectAnswersVisible.Should().BeTrue();
        teacherResult.Score.Should().BeGreaterThan(0m);
        teacherResult.Questions.Should().NotBeEmpty();
        teacherResult.Questions.Should().OnlyContain(q => q.CorrectOptionIds.Count > 0 && !string.IsNullOrWhiteSpace(q.Explanation));

        var adminResult = await admin.GetFromJsonAsync<AttemptResultDto>($"/api/v1/attempts/{attemptId}/result", JsonOptions);
        adminResult!.Score.Should().Be(teacherResult.Score);
        adminResult.Questions.Should().OnlyContain(q => q.CorrectOptionIds.Count > 0);
    }

    [Fact]
    public async Task AfterExamClosesPolicy_BlocksStudentBeforeClose_AndRevealsAfterClose()
    {
        using var teacher = await CreateClientForAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var student = await CreateClientForAsync("student@vinaexam.vn", "Student@123", "sunshine");

        var examId = await CreateAndPublishExamAsync(
            teacher,
            "After Close Policy Exam",
            ResultVisibilityPolicy.AfterExamCloses,
            showCorrectAnswers: true,
            endsAt: DateTimeOffset.UtcNow.AddHours(2));

        var (attemptId, submitResult) = await TakeAndSubmitPerfectlyAsync(student, examId);

        // 1. Before EndsAt: submit is redacted and GET /result returns 403.
        submitResult.ResultsVisible.Should().BeFalse();
        submitResult.Score.Should().Be(0m);
        submitResult.Questions.Should().BeEmpty();

        var beforeCloseRes = await student.GetAsync($"/api/v1/attempts/{attemptId}/result");
        beforeCloseRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await beforeCloseRes.Content.ReadAsStringAsync()).Should().Contain("after the exam closes");

        // 2. Teacher can view immediately before close.
        var teacherResult = await teacher.GetFromJsonAsync<AttemptResultDto>($"/api/v1/attempts/{attemptId}/result", JsonOptions);
        teacherResult!.Score.Should().BeGreaterThan(0m);

        // 3. Simulate exam closing (set EndsAt in the past) -> Student can now view full result.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
            var sunshineId = await db.Tenants.Where(t => t.Slug == "sunshine").Select(t => t.Id).SingleAsync();
            tenantContext.SetTenant(sunshineId, "sunshine");

            var exam = await db.Exams.SingleAsync(e => e.Id == examId);
            db.Entry(exam).Property(nameof(Exam.EndsAt)).CurrentValue = DateTimeOffset.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();
        }

        var afterCloseResult = await student.GetFromJsonAsync<AttemptResultDto>($"/api/v1/attempts/{attemptId}/result", JsonOptions);
        afterCloseResult!.ResultsVisible.Should().BeTrue();
        afterCloseResult.CorrectAnswersVisible.Should().BeTrue();
        afterCloseResult.Score.Should().Be(teacherResult.Score);
        afterCloseResult.Questions.Should().OnlyContain(q => q.CorrectOptionIds.Count > 0 && !string.IsNullOrWhiteSpace(q.Explanation));
    }

    [Fact]
    public async Task ImmediatePolicy_WithShowCorrectAnswersFalse_HidesAnswerKeyFromStudent_ButNotTeacher()
    {
        using var teacher = await CreateClientForAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var student = await CreateClientForAsync("student@vinaexam.vn", "Student@123", "sunshine");

        var examId = await CreateAndPublishExamAsync(
            teacher,
            "No Correct Answers Exam",
            ResultVisibilityPolicy.Immediate,
            showCorrectAnswers: false,
            endsAt: DateTimeOffset.UtcNow.AddHours(2));

        var (attemptId, submitResult) = await TakeAndSubmitPerfectlyAsync(student, examId);

        // 1. Submit response shows real score, hides CorrectOptionIds & Explanation.
        submitResult.ResultsVisible.Should().BeTrue();
        submitResult.CorrectAnswersVisible.Should().BeFalse();
        submitResult.Score.Should().BeGreaterThan(0m);
        submitResult.Questions.Should().NotBeEmpty();
        submitResult.Questions.Should().OnlyContain(q => q.CorrectOptionIds.Count == 0 && q.Explanation == null);

        // 2. GET /result for Student also hides CorrectOptionIds & Explanation.
        var studentResult = await student.GetFromJsonAsync<AttemptResultDto>($"/api/v1/attempts/{attemptId}/result", JsonOptions);
        studentResult!.ResultsVisible.Should().BeTrue();
        studentResult.CorrectAnswersVisible.Should().BeFalse();
        studentResult.Score.Should().Be(submitResult.Score);
        studentResult.Questions.Should().OnlyContain(q => q.CorrectOptionIds.Count == 0 && q.Explanation == null);

        // 3. GET /result for Teacher still exposes CorrectOptionIds & Explanation.
        var teacherResult = await teacher.GetFromJsonAsync<AttemptResultDto>($"/api/v1/attempts/{attemptId}/result", JsonOptions);
        teacherResult!.ResultsVisible.Should().BeTrue();
        teacherResult.CorrectAnswersVisible.Should().BeTrue();
        teacherResult.Questions.Should().OnlyContain(q => q.CorrectOptionIds.Count > 0 && !string.IsNullOrWhiteSpace(q.Explanation));
    }

    [Fact]
    public async Task ImmediatePolicy_WithShowCorrectAnswersTrue_ExposesFullBreakdownToStudent()
    {
        using var teacher = await CreateClientForAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var student = await CreateClientForAsync("student@vinaexam.vn", "Student@123", "sunshine");

        var examId = await CreateAndPublishExamAsync(
            teacher,
            "Immediate Full Visibility Exam",
            ResultVisibilityPolicy.Immediate,
            showCorrectAnswers: true,
            endsAt: DateTimeOffset.UtcNow.AddHours(2));

        var (attemptId, _) = await TakeAndSubmitPerfectlyAsync(student, examId);

        var studentResult = await student.GetFromJsonAsync<AttemptResultDto>($"/api/v1/attempts/{attemptId}/result", JsonOptions);
        studentResult!.ResultsVisible.Should().BeTrue();
        studentResult.CorrectAnswersVisible.Should().BeTrue();
        studentResult.Score.Should().BeGreaterThan(0m);
        studentResult.Questions.Should().OnlyContain(q => q.CorrectOptionIds.Count > 0 && !string.IsNullOrWhiteSpace(q.Explanation));
    }

    private async Task<HttpClient> CreateClientForAsync(string email, string password, string tenantSlug)
    {
        var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password, tenantSlug }),
        };
        req.Headers.Add("X-Tenant-Slug", tenantSlug);
        var resp = await client.SendAsync(req);
        resp.StatusCode.Should().Be(HttpStatusCode.OK, await resp.Content.ReadAsStringAsync());
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    private static async Task<Guid> CreateAndPublishExamAsync(
        HttpClient teacher,
        string title,
        ResultVisibilityPolicy policy,
        bool showCorrectAnswers,
        DateTimeOffset? endsAt)
    {
        var subjects = await teacher.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        var subject = subjects![0];
        var topic = subject.Topics[0];

        var createRes = await teacher.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId = subject.Id,
            title,
            description = "Result visibility integration test",
            durationMinutes = 15,
            startsAt = DateTimeOffset.UtcNow.AddMinutes(-10),
            endsAt,
            passScore = 1m,
            shuffleQuestions = false,
            shuffleOptions = false,
            matrixRules = new[]
            {
                new { topicId = topic.Id, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m },
            },
            maxAttempts = 1,
            wrongAnswerPenaltyRatio = 0m,
            resultPolicy = policy,
            showCorrectAnswers,
        }, JsonOptions);
        createRes.StatusCode.Should().Be(HttpStatusCode.Created, await createRes.Content.ReadAsStringAsync());
        var created = (await createRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;

        var publishRes = await teacher.PostAsync($"/api/v1/exams/{created.Id}/publish", null);
        publishRes.StatusCode.Should().Be(HttpStatusCode.NoContent, await publishRes.Content.ReadAsStringAsync());
        return created.Id;
    }

    private static async Task<(Guid AttemptId, AttemptResultDto SubmitResult)> TakeAndSubmitPerfectlyAsync(
        HttpClient student,
        Guid examId)
    {
        var startRes = await student.PostAsync($"/api/v1/exams/{examId}/attempts/start", null);
        startRes.StatusCode.Should().Be(HttpStatusCode.OK, await startRes.Content.ReadAsStringAsync());
        var paper = (await startRes.Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions))!;

        // Sunshine Easy question's correct option is "was submitted".
        var answers = paper.Questions.Select(q =>
        {
            var chosen = q.Options.FirstOrDefault(o => o.Content == "was submitted") ?? q.Options[0];
            return new AnswerItemInput(q.QuestionId, [chosen.OptionId]);
        }).ToList();

        var saveRes = await student.PutAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/answers", new { Answers = answers });
        saveRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var submitRes = await student.PostAsync($"/api/v1/attempts/{paper.AttemptId}/submit", null);
        submitRes.StatusCode.Should().Be(HttpStatusCode.OK, await submitRes.Content.ReadAsStringAsync());
        var submitResult = (await submitRes.Content.ReadFromJsonAsync<AttemptResultDto>(JsonOptions))!;

        return (paper.AttemptId, submitResult);
    }
}
