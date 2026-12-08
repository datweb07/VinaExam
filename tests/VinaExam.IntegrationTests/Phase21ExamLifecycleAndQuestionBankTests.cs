using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Questions;
using VinaExam.Application.Features.Subjects;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;
using VinaExam.Infrastructure.BackgroundServices;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end integration tests for Phase 21 (A1 Exam Lifecycle + A2 Question Bank Pro):
/// edit lock after attempts, archive/unpublish/duplicate/delete, multi-target assignments + cross-tenant isolation,
/// late-entry cutoff &amp; retake cooldown &amp; scoring method, immutable question versioning &amp; approval gating,
/// passages &amp; bulk actions, student issue reporting, idempotent batch regrading, and idempotent ExamReminderWorker.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class Phase21ExamLifecycleAndQuestionBankTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task ExamLifecycle_EditLock_Archive_Duplicate_Delete_EnforcesAttemptRules()
    {
        using var teacherClient = await CreateAuthenticatedClientAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var studentClient = await CreateAuthenticatedClientAsync("student@vinaexam.vn", "Student@123", "sunshine");

        var (subjectId, topicId) = await GetFirstSubjectAndTopicAsync(teacherClient);

        // 1. Create draft exam -> full edit (matrix + duration) succeeds.
        var createRes = await teacherClient.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId,
            title = $"Lifecycle Exam {Guid.NewGuid():N}"[..32],
            durationMinutes = 20,
            passScore = 1m,
            shuffleQuestions = true,
            shuffleOptions = true,
            maxAttempts = 2,
            matrixRules = new[] { new { topicId, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m } },
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var exam = (await createRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;

        var editBeforeRes = await teacherClient.PutAsJsonAsync($"/api/v1/exams/{exam.Id}", new
        {
            title = $"{exam.Title} Edited",
            description = "Updated before attempts",
            durationMinutes = 25,
            passScore = 1m,
            shuffleQuestions = true,
            shuffleOptions = true,
            matrixRules = new[] { new { topicId, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m } },
            maxAttempts = 2,
            scoringMethod = AttemptScoringMethod.Latest,
        });
        editBeforeRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var editedExam = (await editBeforeRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;
        editedExam.DurationMinutes.Should().Be(25);
        editedExam.ScoringMethod.Should().Be(AttemptScoringMethod.Latest);

        // 2. Publish -> Unpublish succeeds while attemptCount == 0 -> Publish again.
        (await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/publish", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/unpublish", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/publish", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 3. Duplicate creates an unpublished template draft that can be deleted cleanly (0 attempts).
        var dupRes = await teacherClient.PostAsJsonAsync($"/api/v1/exams/{exam.Id}/duplicate", new
        {
            newTitle = "Duplicated Template",
            asTemplate = true,
        });
        dupRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var duplicated = (await dupRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;
        duplicated.IsPublished.Should().BeFalse();
        duplicated.IsTemplate.Should().BeTrue();
        (await teacherClient.DeleteAsync($"/api/v1/exams/{duplicated.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 4. Student starts and submits an attempt.
        var startRes = await studentClient.PostAsync($"/api/v1/exams/{exam.Id}/attempts/start", null);
        startRes.EnsureSuccessStatusCode();
        var paper = (await startRes.Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions))!;
        (await studentClient.PostAsync($"/api/v1/attempts/{paper.AttemptId}/submit", null)).EnsureSuccessStatusCode();

        // 5. After attempts exist: modifying duration/matrix, unpublishing, or deleting MUST fail with 422 EXAM_LOCKED_BY_ATTEMPTS.
        var lockedEditRes = await teacherClient.PutAsJsonAsync($"/api/v1/exams/{exam.Id}", new
        {
            title = "Attempted Duration Change",
            durationMinutes = 99,
            passScore = 1m,
            shuffleQuestions = true,
            shuffleOptions = true,
            matrixRules = new[] { new { topicId, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m } },
        });
        lockedEditRes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await lockedEditRes.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.ExamLockedByAttempts);

        (await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/unpublish", null)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await teacherClient.DeleteAsync($"/api/v1/exams/{exam.Id}")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 6. Safe metadata edit (keeping duration/passScore/matrix unchanged) succeeds, and Archive hides exam from student.
        var safeEditRes = await teacherClient.PutAsJsonAsync($"/api/v1/exams/{exam.Id}", new
        {
            title = "Safe Title After Attempts",
            description = "Safe description update",
            durationMinutes = 25,
            passScore = 1m,
            shuffleQuestions = true,
            shuffleOptions = true,
            maxAttempts = 3,
        });
        safeEditRes.StatusCode.Should().Be(HttpStatusCode.OK);

        (await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/archive", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var studentList = await studentClient.GetFromJsonAsync<PagedResult<ExamSummaryDto>>("/api/v1/exams?page=1&pageSize=100", JsonOptions);
        studentList!.Items.Select(x => x.Id).Should().NotContain(exam.Id);
    }

    [Fact]
    public async Task ExamAssignments_RetakeCooldown_LateEntryCutoff_AndCrossTenantIsolation_WorkEndToEnd()
    {
        using var teacherClient = await CreateAuthenticatedClientAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var studentClient = await CreateAuthenticatedClientAsync("student@vinaexam.vn", "Student@123", "sunshine");
        using var otherTenantClient = await CreateAuthenticatedClientAsync("admin@vinaexam.vn", "Admin@123", "default");

        var (subjectId, topicId) = await GetFirstSubjectAndTopicAsync(teacherClient);
        var now = DateTimeOffset.UtcNow;

        // 1. Late-entry exam: started 20 minutes ago, lateEntryMinutes = 10 -> student blocked with EXAM_LATE_ENTRY_CLOSED.
        var lateExamRes = await teacherClient.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId,
            title = $"Late Cutoff {Guid.NewGuid():N}"[..28],
            durationMinutes = 30,
            startsAt = now.AddMinutes(-20),
            endsAt = now.AddHours(1),
            passScore = 1m,
            shuffleQuestions = false,
            shuffleOptions = false,
            lateEntryMinutes = 10,
            matrixRules = new[] { new { topicId, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m } },
        });
        lateExamRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var lateExam = (await lateExamRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;
        (await teacherClient.PostAsync($"/api/v1/exams/{lateExam.Id}/publish", null)).EnsureSuccessStatusCode();

        var lateStartRes = await studentClient.PostAsync($"/api/v1/exams/{lateExam.Id}/attempts/start", null);
        lateStartRes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await lateStartRes.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.ExamLateEntryClosed);

        // 2. Retake cooldown + min(ExpiresAt, EndsAt) clamping + cross-tenant isolation.
        var clampedEndsAt = now.AddMinutes(10);
        var cooldownExamRes = await teacherClient.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId,
            title = $"Cooldown Exam {Guid.NewGuid():N}"[..28],
            durationMinutes = 60, // longer than remaining 10m window -> ExpiresAt must clamp to EndsAt
            startsAt = now.AddMinutes(-5),
            endsAt = clampedEndsAt,
            passScore = 1m,
            shuffleQuestions = false,
            shuffleOptions = false,
            maxAttempts = 3,
            cooldownMinutes = 30,
            scoringMethod = AttemptScoringMethod.Highest,
            matrixRules = new[] { new { topicId, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m } },
        });
        cooldownExamRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var cooldownExam = (await cooldownExamRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;
        (await teacherClient.PostAsync($"/api/v1/exams/{cooldownExam.Id}/publish", null)).EnsureSuccessStatusCode();

        // Cross-tenant isolation: default tenant cannot access sunshine exam assignments or regrade runs.
        (await otherTenantClient.GetAsync($"/api/v1/exams/{cooldownExam.Id}/assignments")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var start1 = await studentClient.PostAsync($"/api/v1/exams/{cooldownExam.Id}/attempts/start", null);
        start1.EnsureSuccessStatusCode();
        var paper1 = (await start1.Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions))!;
        paper1.ExpiresAt.Should().BeCloseTo(clampedEndsAt, TimeSpan.FromSeconds(2));

        (await studentClient.PostAsync($"/api/v1/attempts/{paper1.AttemptId}/submit", null)).EnsureSuccessStatusCode();

        // Immediate retake must be blocked by 30-minute cooldown.
        var start2 = await studentClient.PostAsync($"/api/v1/exams/{cooldownExam.Id}/attempts/start", null);
        start2.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await start2.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.ExamRetakeCooldown);

        // Student summary reports official score and NextRetakeAvailableAt.
        var summary = await studentClient.GetFromJsonAsync<StudentExamSummaryDto>($"/api/v1/exams/{cooldownExam.Id}/my-summary", JsonOptions);
        summary.Should().NotBeNull();
        summary!.CompletedAttempts.Should().Be(1);
        summary.NextRetakeAvailableAt.Should().NotBeNull();
    }

    [Fact]
    public async Task QuestionVersioning_ApprovalGating_Passages_IssueReport_AndIdempotentRegrade_WorkEndToEnd()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin@sunshine.edu.vn", "Admin@123", "sunshine");
        using var teacherClient = await CreateAuthenticatedClientAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var studentClient = await CreateAuthenticatedClientAsync("student@vinaexam.vn", "Student@123", "sunshine");

        // Create isolated subject & topic (prefixed ZZZ so existing alphabetical tests stay untouched).
        var subRes = await teacherClient.PostAsJsonAsync("/api/v1/subjects", new
        {
            code = $"ZZP21-{Random.Shared.Next(100, 999)}",
            name = $"ZZZ Phase21 Subject {Guid.NewGuid():N}"[..36],
            description = "Isolated Phase 21 test subject",
        });
        subRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var subject = (await subRes.Content.ReadFromJsonAsync<SubjectDto>(JsonOptions))!;

        var topicRes = await teacherClient.PostAsJsonAsync($"/api/v1/subjects/{subject.Id}/topics", new
        {
            name = "ZZZ Passage Topic",
            description = "Test topic",
        });
        topicRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var topic = (await topicRes.Content.ReadFromJsonAsync<TopicDto>(JsonOptions))!;

        // 1. Create a reading passage.
        var passageRes = await teacherClient.PostAsJsonAsync("/api/v1/passages", new
        {
            subjectId = subject.Id,
            topicId = topic.Id,
            title = "Climate Passage",
            content = "Solar energy adoption grew by 40% in 2026.",
        });
        passageRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var passage = (await passageRes.Content.ReadFromJsonAsync<QuestionPassageDto>(JsonOptions))!;

        // 2. Create a Draft question linked to the passage -> exam publish MUST reject because 0 Approved questions exist.
        var qCreateRes = await teacherClient.PostAsJsonAsync("/api/v1/questions", new
        {
            subjectId = subject.Id,
            topicId = topic.Id,
            difficulty = Difficulty.Easy,
            type = QuestionType.SingleChoice,
            content = "Original v1 question wording?",
            explanation = "v1 explanation",
            options = new[]
            {
                new { content = "Wrong Option A", isCorrect = false },
                new { content = "Correct Option B", isCorrect = true },
            },
            submitAsDraft = true,
            passageId = passage.Id,
        });
        qCreateRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var question = (await qCreateRes.Content.ReadFromJsonAsync<QuestionDto>(JsonOptions))!;
        question.ApprovalStatus.Should().Be(QuestionApprovalStatus.Draft);
        question.CurrentVersion.Should().Be(1);

        var examCreateRes = await teacherClient.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId = subject.Id,
            title = "Approval & Regrade Exam",
            durationMinutes = 15,
            passScore = 2m,
            shuffleQuestions = false,
            shuffleOptions = false,
            matrixRules = new[] { new { topicId = topic.Id, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m } },
        });
        examCreateRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var exam = (await examCreateRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;

        // Publish fails while question is Draft.
        (await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/publish", null)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // 3. Admin approves question -> Publish now succeeds!
        (await adminClient.PostAsJsonAsync($"/api/v1/questions/{question.Id}/approve", new { notes = "Verified" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/publish", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 4. Student starts, selects WRONG option A (score 0 / 2), submits.
        var startRes = await studentClient.PostAsync($"/api/v1/exams/{exam.Id}/attempts/start", null);
        startRes.EnsureSuccessStatusCode();
        var paper = (await startRes.Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions))!;
        var wrongOptId = paper.Questions[0].Options.Single(o => o.Content == "Wrong Option A").OptionId;

        (await studentClient.PutAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/answers", new
        {
            answers = new[] { new { questionId = question.Id, selectedOptionIds = new[] { wrongOptId } } },
        })).EnsureSuccessStatusCode();

        var submitRes = await studentClient.PostAsync($"/api/v1/attempts/{paper.AttemptId}/submit", null);
        submitRes.EnsureSuccessStatusCode();
        var submitted = (await submitRes.Content.ReadFromJsonAsync<AttemptResultDto>(JsonOptions))!;
        submitted.Score.Should().Be(0m);
        submitted.IsPassed.Should().BeFalse();

        // 5. Teacher edits question to v2 -> historical attempt result MUST still show v1 wording!
        var updateQRes = await teacherClient.PutAsJsonAsync($"/api/v1/questions/{question.Id}", new
        {
            topicId = topic.Id,
            difficulty = Difficulty.Easy,
            type = QuestionType.SingleChoice,
            content = "Edited v2 question wording?",
            explanation = "v2 explanation",
            options = new[]
            {
                new { content = "New Option X", isCorrect = true },
                new { content = "New Option Y", isCorrect = false },
            },
            passageId = passage.Id,
        });
        updateQRes.EnsureSuccessStatusCode();
        var updatedQ = (await updateQRes.Content.ReadFromJsonAsync<QuestionDto>(JsonOptions))!;
        updatedQ.CurrentVersion.Should().Be(2);

        var versions = await teacherClient.GetFromJsonAsync<List<QuestionVersionDto>>($"/api/v1/questions/{question.Id}/versions", JsonOptions);
        versions!.Select(v => v.VersionNumber).Should().ContainInOrder(2, 1);

        var historicalResult = await studentClient.GetFromJsonAsync<AttemptResultDto>($"/api/v1/attempts/{paper.AttemptId}/result", JsonOptions);
        historicalResult!.Questions[0].Content.Should().Be("Original v1 question wording?");

        // 6. Student reports an issue on the question (duplicate returns 409 Conflict).
        var issueRes = await studentClient.PostAsJsonAsync(
            $"/api/v1/attempts/{paper.AttemptId}/questions/{question.Id}/report-issue",
            new { reason = "Option A was also valid." });
        issueRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var issue = (await issueRes.Content.ReadFromJsonAsync<QuestionIssueReportDto>(JsonOptions))!;

        var dupIssueRes = await studentClient.PostAsJsonAsync(
            $"/api/v1/attempts/{paper.AttemptId}/questions/{question.Id}/report-issue",
            new { reason = "Duplicate report" });
        dupIssueRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 7. Teacher runs idempotent batch regrade (VoidQuestionAwardAll) -> student score becomes 2 / 2 (Passed!).
        var idempKey = $"regrade-{Guid.NewGuid():N}";
        var regradeRes = await teacherClient.PostAsJsonAsync($"/api/v1/exams/{exam.Id}/regrade", new
        {
            questionId = question.Id,
            action = RegradeAction.VoidQuestionAwardAll,
            reason = "Question had ambiguous wording; full credit awarded.",
            idempotencyKey = idempKey,
        });
        regradeRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var run1 = (await regradeRes.Content.ReadFromJsonAsync<RegradeRunDto>(JsonOptions))!;
        run1.AffectedAttemptCount.Should().Be(1);
        run1.ScoreChangedCount.Should().Be(1);

        // Re-running with same IdempotencyKey returns the exact same RegradeRun idempotently.
        var regradeRes2 = await teacherClient.PostAsJsonAsync($"/api/v1/exams/{exam.Id}/regrade", new
        {
            questionId = question.Id,
            action = RegradeAction.VoidQuestionAwardAll,
            reason = "Duplicate call",
            idempotencyKey = idempKey,
        });
        var run2 = (await regradeRes2.Content.ReadFromJsonAsync<RegradeRunDto>(JsonOptions))!;
        run2.Id.Should().Be(run1.Id);

        var regradedResult = await studentClient.GetFromJsonAsync<AttemptResultDto>($"/api/v1/attempts/{paper.AttemptId}/result", JsonOptions);
        regradedResult!.Score.Should().Be(2m);
        regradedResult.IsPassed.Should().BeTrue();

        // Teacher resolves the issue report & runs bulk-action.
        (await teacherClient.PatchAsJsonAsync($"/api/v1/questions/issue-reports/{issue.Id}", new
        {
            status = QuestionIssueStatus.Resolved,
            resolutionNotes = "Voided and regraded.",
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var bulkRes = await adminClient.PostAsJsonAsync("/api/v1/questions/bulk-action", new
        {
            questionIds = new[] { question.Id },
            difficulty = Difficulty.Medium,
        });
        bulkRes.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ExamReminderWorker_IsIdempotentAcrossRepeatedSweeps()
    {
        using var teacherClient = await CreateAuthenticatedClientAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        var (subjectId, topicId) = await GetFirstSubjectAndTopicAsync(teacherClient);

        var upcomingStartsAt = DateTimeOffset.UtcNow.AddMinutes(40); // Inside 1-hour reminder window.
        var createRes = await teacherClient.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId,
            title = $"Reminder Exam {Guid.NewGuid():N}"[..28],
            durationMinutes = 30,
            startsAt = upcomingStartsAt,
            endsAt = upcomingStartsAt.AddHours(1),
            passScore = 1m,
            shuffleQuestions = false,
            shuffleOptions = false,
            matrixRules = new[] { new { topicId, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m } },
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var exam = (await createRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;
        (await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/publish", null)).EnsureSuccessStatusCode();

        var worker = factory.Services.GetServices<IHostedService>()
            .OfType<ExamReminderWorker>()
            .Single();

        var firstCount = await worker.SweepUpcomingExamsAsync(CancellationToken.None);
        firstCount.Should().BeGreaterThan(0, "at least one assigned student must receive the 1h reminder");

        var secondCount = await worker.SweepUpcomingExamsAsync(CancellationToken.None);
        secondCount.Should().Be(0, "repeated sweeps must be idempotent and never send duplicate reminders");

        // Clean up by archiving the exam so it doesn't interfere with later sweeps.
        await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/archive", null);
    }

    private static async Task<(Guid SubjectId, Guid TopicId)> GetFirstSubjectAndTopicAsync(HttpClient client)
    {
        var subjects = await client.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        var subject = subjects!.First(s => s.Topics.Count > 0);
        return (subject.Id, subject.Topics[0].Id);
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
