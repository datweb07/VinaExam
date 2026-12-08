using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests.Domain;

public sealed class Phase21ExamLifecycleAndQuestionBankTests
{
    private static readonly Guid SubjectId = Guid.NewGuid();
    private static readonly Guid TopicId = Guid.NewGuid();
    private static readonly Guid TeacherId = Guid.NewGuid();

    private static Exam CreateSampleExam(
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        int durationMinutes = 45,
        int? lateEntryMinutes = null,
        int cooldownMinutes = 0,
        AttemptScoringMethod scoringMethod = AttemptScoringMethod.Highest) =>
        Exam.Create(
            SubjectId,
            "Midterm Listening & Reading",
            durationMinutes,
            passScore: 5m,
            TeacherId,
            [new ExamMatrixRuleInput(TopicId, Difficulty.Easy, 10, 1m)],
            startsAt: startsAt,
            endsAt: endsAt,
            lateEntryMinutes: lateEntryMinutes,
            cooldownMinutes: cooldownMinutes,
            scoringMethod: scoringMethod);

    [Fact]
    public void CalculateEffectiveExpiresAt_NoEndsAt_ReturnsStartedPlusDuration()
    {
        var startedAt = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
        var exam = CreateSampleExam(startsAt: startedAt, endsAt: null, durationMinutes: 45);

        exam.CalculateEffectiveExpiresAt(startedAt, 45).Should().Be(startedAt.AddMinutes(45));
    }

    [Fact]
    public void CalculateEffectiveExpiresAt_EndsAtEarlierThanDuration_ClampsToEndsAt()
    {
        var startsAt = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
        var endsAt = startsAt.AddMinutes(60); // 10:00
        var exam = CreateSampleExam(startsAt: startsAt, endsAt: endsAt, durationMinutes: 45);

        // Student enters late at 09:30 -> nominal expires 10:15, clamped to 10:00.
        var lateStart = startsAt.AddMinutes(30);
        exam.CalculateEffectiveExpiresAt(lateStart, 45).Should().Be(endsAt);
    }

    [Fact]
    public void CalculateEffectiveExpiresAt_EndsAtLaterThanDuration_ReturnsNominalExpiresAt()
    {
        var startsAt = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
        var endsAt = startsAt.AddHours(3);
        var exam = CreateSampleExam(startsAt: startsAt, endsAt: endsAt, durationMinutes: 45);

        var studentStart = startsAt.AddMinutes(10);
        exam.CalculateEffectiveExpiresAt(studentStart, 45).Should().Be(studentStart.AddMinutes(45));
    }

    [Fact]
    public void IsLateEntryClosed_RespectsExactBoundary()
    {
        var startsAt = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
        var exam = CreateSampleExam(startsAt: startsAt, endsAt: startsAt.AddHours(2), lateEntryMinutes: 15);

        exam.IsLateEntryClosed(startsAt.AddMinutes(14)).Should().BeFalse();
        exam.IsLateEntryClosed(startsAt.AddMinutes(15)).Should().BeFalse();
        exam.IsLateEntryClosed(startsAt.AddMinutes(15).AddSeconds(1)).Should().BeTrue();
    }

    [Fact]
    public void ExamDuplicate_CreatesUnpublishedDraftWithCopiedMatrixAndPolicies()
    {
        var exam = CreateSampleExam(lateEntryMinutes: 10, cooldownMinutes: 20, scoringMethod: AttemptScoringMethod.Average);
        exam.Publish();

        var newOwner = Guid.NewGuid();
        var copy = exam.Duplicate(newOwner, asTemplate: true);

        copy.Should().NotBeSameAs(exam);
        copy.Title.Should().Be("Midterm Listening & Reading (Copy)");
        copy.IsPublished.Should().BeFalse();
        copy.IsTemplate.Should().BeTrue();
        copy.CreatedByTeacherId.Should().Be(newOwner);
        copy.LateEntryMinutes.Should().Be(10);
        copy.CooldownMinutes.Should().Be(20);
        copy.ScoringMethod.Should().Be(AttemptScoringMethod.Average);
        copy.MatrixRules.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(AttemptScoringMethod.Highest, 8.5)]
    [InlineData(AttemptScoringMethod.Latest, 7.0)]
    [InlineData(AttemptScoringMethod.Average, 7.17)]
    public void ExamScoringCalculator_ComputesExpectedScore(AttemptScoringMethod method, double expected)
    {
        decimal[] scores = [6.0m, 8.5m, 7.0m];
        var result = ExamScoringCalculator.CalculateFinalScore(scores, method);
        result.Should().Be((decimal)expected);
    }

    [Fact]
    public void QuestionVersion_SnapshotsContentAndOptionsImmutably()
    {
        var q = Question.Create(
            SubjectId,
            TopicId,
            Difficulty.Easy,
            QuestionType.SingleChoice,
            "What is 2 + 2?",
            TeacherId,
            [new QuestionOptionInput("4", true), new QuestionOptionInput("5", false)],
            explanation: "Basic arithmetic");

        var now = DateTimeOffset.UtcNow;
        var v1 = QuestionVersion.CreateFromQuestion(q, 1, TeacherId, now);

        // Mutate question afterwards; v1 snapshot must stay unchanged.
        q.Update(
            TopicId,
            Difficulty.Medium,
            QuestionType.SingleChoice,
            "What is 3 + 3?",
            [new QuestionOptionInput("6", true), new QuestionOptionInput("7", false)],
            null,
            "Updated explanation");
        q.IncrementVersion();

        v1.VersionNumber.Should().Be(1);
        v1.Content.Should().Be("What is 2 + 2?");
        v1.GetOptions().Should().HaveCount(2);
        v1.GetOptions().Single(o => o.IsCorrect).Content.Should().Be("4");
        q.CurrentVersion.Should().Be(2);
    }

    [Fact]
    public void QuestionApprovalLifecycle_DraftApproveRejectTransitions()
    {
        var q = Question.Create(
            SubjectId,
            TopicId,
            Difficulty.Easy,
            QuestionType.SingleChoice,
            "Draft question",
            TeacherId,
            [new QuestionOptionInput("A", true), new QuestionOptionInput("B", false)],
            approvalStatus: QuestionApprovalStatus.Draft);

        q.ApprovalStatus.Should().Be(QuestionApprovalStatus.Draft);

        var reviewer = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        q.Reject(reviewer, now, "Unclear wording");
        q.ApprovalStatus.Should().Be(QuestionApprovalStatus.Rejected);
        q.ReviewNotes.Should().Be("Unclear wording");

        q.Approve(reviewer, now.AddMinutes(5), "Looks good");
        q.ApprovalStatus.Should().Be(QuestionApprovalStatus.Approved);
        q.ReviewedByUserId.Should().Be(reviewer);
    }

    [Fact]
    public void ExamPaperGenerator_KeepsPassageQuestionsContiguousWhenShuffled()
    {
        var passageId = Guid.NewGuid();
        var pool = new List<Question>();

        // 3 questions belonging to the same passage + 5 standalone questions
        for (var i = 0; i < 3; i++)
        {
            pool.Add(Question.Create(
                SubjectId,
                TopicId,
                Difficulty.Easy,
                QuestionType.SingleChoice,
                $"Passage Q{i + 1}",
                TeacherId,
                [new QuestionOptionInput("A", true), new QuestionOptionInput("B", false)],
                passageId: passageId));
        }

        for (var i = 0; i < 5; i++)
        {
            pool.Add(Question.Create(
                SubjectId,
                TopicId,
                Difficulty.Easy,
                QuestionType.SingleChoice,
                $"Standalone Q{i + 1}",
                TeacherId,
                [new QuestionOptionInput("A", true), new QuestionOptionInput("B", false)]));
        }

        var rules = new List<ExamMatrixRule>
        {
            ExamMatrixRule.Create(Guid.NewGuid(), TopicId, Difficulty.Easy, 8, 1m),
        };

        for (var seed = 1; seed <= 10; seed++)
        {
            var paper = ExamPaperGenerator.Generate(rules, pool, seed, shuffleQuestions: true, shuffleOptions: true);
            var passageOrders = paper.Questions
                .Where(q => q.PassageId == passageId)
                .Select(q => q.Order)
                .OrderBy(o => o)
                .ToList();

            passageOrders.Should().HaveCount(3);
            (passageOrders[^1] - passageOrders[0]).Should().Be(2, "all 3 passage questions must stay contiguous after shuffling");
        }
    }
}
