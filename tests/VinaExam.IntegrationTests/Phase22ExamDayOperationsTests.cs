using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Attempts;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Exams;
using VinaExam.Application.Features.Subjects;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

/// <summary>
/// End-to-end integration tests for Phase 22 (A3 Exam Day Operations + B4 Reliability):
/// Live Monitor with weak ETag/304, heartbeat concurrent-session detection,
/// idempotent proctor interventions (extend time, force submit, reopen, incident, score adjustment),
/// evidence timeline + flag review, controlled result publishing, QuestPDF certificate generation,
/// and anonymous public verification at <c>/api/v1/verify/{code}</c>.
/// </summary>
[Collection(nameof(ApiCollection))]
public sealed class Phase22ExamDayOperationsTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public async Task LiveMonitor_Heartbeat_Interventions_Evidence_PublishResults_AndPdfVerification_WorkEndToEnd()
    {
        using var teacherClient = await CreateAuthenticatedClientAsync("teacher@sunshine.edu.vn", "Teacher@123", "sunshine");
        using var studentClient = await CreateAuthenticatedClientAsync("student@vinaexam.vn", "Student@123", "sunshine");
        using var anonClient = factory.CreateClient();

        var subjects = await teacherClient.GetFromJsonAsync<List<SubjectDto>>("/api/v1/subjects", JsonOptions);
        var subject = subjects!.First(s => s.Topics.Count > 0);
        var topic = subject.Topics[0];

        // 1. Create a Hidden-result exam so we can verify controlled result publishing.
        var createRes = await teacherClient.PostAsJsonAsync("/api/v1/exams", new
        {
            subjectId = subject.Id,
            title = $"Exam Day Ops {Guid.NewGuid():N}"[..28],
            durationMinutes = 30,
            passScore = 2m,
            shuffleQuestions = false,
            shuffleOptions = false,
            resultPolicy = ResultVisibilityPolicy.Hidden,
            matrixRules = new[] { new { topicId = topic.Id, difficulty = Difficulty.Easy, questionCount = 1, pointsPerQuestion = 2m } },
        });
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var exam = (await createRes.Content.ReadFromJsonAsync<ExamDetailDto>(JsonOptions))!;
        (await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/publish", null)).EnsureSuccessStatusCode();

        // 2. Student starts attempt & sends two heartbeats with different session tokens -> triggers ConcurrentSession flag.
        var startRes = await studentClient.PostAsync($"/api/v1/exams/{exam.Id}/attempts/start", null);
        startRes.EnsureSuccessStatusCode();
        var paper = (await startRes.Content.ReadFromJsonAsync<AttemptPaperDto>(JsonOptions))!;

        var hb1 = await studentClient.PostAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/heartbeat", new { sessionToken = "device-A" });
        hb1.EnsureSuccessStatusCode();
        var hb1Dto = (await hb1.Content.ReadFromJsonAsync<HeartbeatAttemptResponse>(JsonOptions))!;
        hb1Dto.FlaggedForReview.Should().BeFalse();

        var hb2 = await studentClient.PostAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/heartbeat", new { sessionToken = "device-B" });
        hb2.EnsureSuccessStatusCode();
        var hb2Dto = (await hb2.Content.ReadFromJsonAsync<HeartbeatAttemptResponse>(JsonOptions))!;
        hb2Dto.FlaggedForReview.Should().BeTrue();
        hb2Dto.SuspiciousEventCount.Should().BeGreaterThanOrEqualTo(1);

        // 3. Live Monitor returns InProgress + Flagged status and supports weak ETag.
        var monitorRes1 = await teacherClient.GetAsync($"/api/v1/exams/{exam.Id}/live-monitor");
        monitorRes1.StatusCode.Should().Be(HttpStatusCode.OK);
        monitorRes1.Headers.ETag.Should().NotBeNull();
        var monitor = (await monitorRes1.Content.ReadFromJsonAsync<ExamLiveMonitorDto>(JsonOptions))!;
        monitor.InProgressCount.Should().Be(1);
        monitor.FlaggedCount.Should().Be(1);

        // 4. Idempotent ExtendTime (+10m): calling twice with the same IdempotencyKey only extends once.
        var extKey = $"ext-{Guid.NewGuid():N}";
        var ext1 = await teacherClient.PostAsJsonAsync($"/api/v1/exams/{exam.Id}/interventions/extend-time", new
        {
            attemptId = paper.AttemptId,
            extraMinutes = 10,
            reason = "Power flicker in lab",
            idempotencyKey = extKey,
        });
        ext1.EnsureSuccessStatusCode();
        var extDto1 = (await ext1.Content.ReadFromJsonAsync<AttemptInterventionDto>(JsonOptions))!;

        var ext2 = await teacherClient.PostAsJsonAsync($"/api/v1/exams/{exam.Id}/interventions/extend-time", new
        {
            attemptId = paper.AttemptId,
            extraMinutes = 10,
            reason = "Duplicate retry",
            idempotencyKey = extKey,
        });
        ext2.EnsureSuccessStatusCode();
        var extDto2 = (await ext2.Content.ReadFromJsonAsync<AttemptInterventionDto>(JsonOptions))!;
        extDto2.Id.Should().Be(extDto1.Id);

        // 5. Record incident note + Force Submit + Reopen (+15m) + Force Submit again.
        (await teacherClient.PostAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/interventions/incident", new
        {
            note = "Student briefly lost Wi-Fi for 2 minutes",
        })).EnsureSuccessStatusCode();

        (await teacherClient.PostAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/interventions/force-submit", new
        {
            reason = "End of session",
        })).EnsureSuccessStatusCode();

        (await teacherClient.PostAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/interventions/reopen", new
        {
            extraMinutes = 15,
            reason = "Reopened after accidental submit",
        })).EnsureSuccessStatusCode();

        (await studentClient.PostAsync($"/api/v1/attempts/{paper.AttemptId}/submit", null)).EnsureSuccessStatusCode();

        // 6. Adjust score (+2 -> Passed) and verify Evidence Timeline + Flag Review.
        (await teacherClient.PostAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/interventions/adjust-score", new
        {
            scoreDelta = 2m,
            reason = "Compensated for lab disruption",
        })).EnsureSuccessStatusCode();

        (await teacherClient.PostAsJsonAsync($"/api/v1/attempts/{paper.AttemptId}/review-flag", new
        {
            notes = "Verified legitimate device switch after lab PC crash",
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var evidence = await teacherClient.GetFromJsonAsync<AttemptEvidenceTimelineDto>($"/api/v1/attempts/{paper.AttemptId}/evidence", JsonOptions);
        evidence.Should().NotBeNull();
        evidence!.SuspiciousEvents.Should().NotBeEmpty();
        evidence.Interventions.Count.Should().BeGreaterThanOrEqualTo(4);
        evidence.ReviewNotes.Should().Contain("legitimate device switch");

        // 7. Hidden policy blocks student certificate PDF until teacher publishes results.
        var blockedPdfRes = await studentClient.GetAsync($"/api/v1/attempts/{paper.AttemptId}/certificate.pdf");
        blockedPdfRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await blockedPdfRes.Content.ReadAsStringAsync()).Should().Contain(ErrorCodes.ExamResultHidden);

        var pubRes = await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/publish-results", null);
        pubRes.EnsureSuccessStatusCode();
        var pubDto = (await pubRes.Content.ReadFromJsonAsync<PublishExamResultsResponse>(JsonOptions))!;
        pubDto.AlreadyPublished.Should().BeFalse();
        pubDto.NotifiedCount.Should().BeGreaterThanOrEqualTo(1);

        // Idempotent second publish returns AlreadyPublished = true.
        var pubRes2 = await teacherClient.PostAsync($"/api/v1/exams/{exam.Id}/publish-results", null);
        var pubDto2 = (await pubRes2.Content.ReadFromJsonAsync<PublishExamResultsResponse>(JsonOptions))!;
        pubDto2.AlreadyPublished.Should().BeTrue();

        // 8. Student downloads PDF certificate (QuestPDF) -> valid %PDF- bytes + public /api/v1/verify/{code} works anonymously!
        var pdfRes = await studentClient.GetAsync($"/api/v1/attempts/{paper.AttemptId}/certificate.pdf");
        pdfRes.StatusCode.Should().Be(HttpStatusCode.OK);
        pdfRes.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        var pdfBytes = await pdfRes.Content.ReadAsByteArrayAsync();
        pdfBytes.Length.Should().BeGreaterThan(1000);
        Encoding.ASCII.GetString(pdfBytes, 0, 5).Should().Be("%PDF-");

        var fileName = pdfRes.Content.Headers.ContentDisposition?.FileNameStar
            ?? pdfRes.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? string.Empty;
        var code = fileName.Replace("score-report-", "", StringComparison.OrdinalIgnoreCase)
            .Replace(".pdf", "", StringComparison.OrdinalIgnoreCase);
        code.Should().StartWith("VE-");

        var verifyRes = await anonClient.GetAsync($"/api/v1/verify/{code}");
        verifyRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var verified = (await verifyRes.Content.ReadFromJsonAsync<PublicCertificateVerificationDto>(JsonOptions))!;
        verified.IsValid.Should().BeTrue();
        verified.VerificationCode.Should().Be(code);
        verified.IsPassed.Should().BeTrue();
        verified.ExamTitle.Should().Be(exam.Title);

        (await anonClient.GetAsync("/api/v1/verify/VE-DOES-NOTEXIST")).StatusCode.Should().Be(HttpStatusCode.NotFound);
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
