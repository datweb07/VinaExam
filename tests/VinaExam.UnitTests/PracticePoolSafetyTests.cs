using VinaExam.Application.Features.Practice;
using VinaExam.Domain.Practice;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests;

public sealed class PracticePoolSafetyTests
{
    private static Question MakeQuestion(
        Guid topicId,
        Difficulty difficulty,
        QuestionApprovalStatus approvalStatus,
        bool isPracticeEligible) =>
        Question.Create(
            Guid.NewGuid(),
            topicId,
            difficulty,
            QuestionType.SingleChoice,
            "Sample question?",
            Guid.NewGuid(),
            [
                new QuestionOptionInput("A", true),
                new QuestionOptionInput("B", false),
            ],
            approvalStatus: approvalStatus,
            isPracticeEligible: isPracticeEligible);

    [Fact]
    public void IsSafeForPractice_RejectsUneligibleOrDraftOrExamLockedQuestions()
    {
        var topicId = Guid.NewGuid();
        var eligible = MakeQuestion(topicId, Difficulty.Easy, QuestionApprovalStatus.Approved, isPracticeEligible: true);
        var notEligible = MakeQuestion(topicId, Difficulty.Easy, QuestionApprovalStatus.Approved, isPracticeEligible: false);
        var draft = MakeQuestion(topicId, Difficulty.Easy, QuestionApprovalStatus.Draft, isPracticeEligible: true);

        var emptyPairs = new HashSet<(Guid, Difficulty)>();
        var emptyIds = new HashSet<Guid>();

        PracticePoolSafetyHelper.IsSafeForPractice(eligible, emptyPairs, emptyIds).Should().BeTrue();
        PracticePoolSafetyHelper.IsSafeForPractice(notEligible, emptyPairs, emptyIds).Should().BeFalse();
        PracticePoolSafetyHelper.IsSafeForPractice(draft, emptyPairs, emptyIds).Should().BeFalse();

        // Locked by an active/upcoming exam matrix rule (TopicId, Difficulty).
        var lockedPairs = new HashSet<(Guid, Difficulty)> { (topicId, Difficulty.Easy) };
        PracticePoolSafetyHelper.IsSafeForPractice(eligible, lockedPairs, emptyIds).Should().BeFalse();

        // Locked directly by an active exam attempt question ID.
        var lockedIds = new HashSet<Guid> { eligible.Id };
        PracticePoolSafetyHelper.IsSafeForPractice(eligible, emptyPairs, lockedIds).Should().BeFalse();
    }

    [Fact]
    public void StudentMistakeNote_SpacedRepetitionAdvancesOnCorrectAndResetsOnMistake()
    {
        var t0 = new DateTimeOffset(2026, 12, 15, 8, 0, 0, TimeSpan.Zero);
        var note = StudentMistakeNote.Create(Guid.NewGuid(), Guid.NewGuid(), t0);

        note.ReviewStage.Should().Be(0);
        note.NextReviewAt.Should().Be(t0.AddDays(1));
        note.IsMastered.Should().BeFalse();

        note.RecordCorrectReview(t0.AddDays(1));
        note.ReviewStage.Should().Be(1);
        note.NextReviewAt.Should().Be(t0.AddDays(4)); // +3 days

        note.RecordMistake(t0.AddDays(5));
        note.WrongCount.Should().Be(2);
        note.ReviewStage.Should().Be(0);
        note.NextReviewAt.Should().Be(t0.AddDays(6)); // reset to +1 day
    }
}
