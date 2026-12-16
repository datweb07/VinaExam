using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests.Application.TeacherPortal;

public sealed class TeacherPortalPhase5Tests
{
    [Fact]
    public void NewQuestion_DefaultsToPrivateShareScopeAndTwoAudioPlays_PerAdr054AndAdr055()
    {
        var options = new[]
        {
            new QuestionOptionInput("A", true),
            new QuestionOptionInput("B", false),
        };

        var q = Question.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Difficulty.Medium,
            QuestionType.SingleChoice,
            "Listen and choose the correct answer.",
            Guid.NewGuid(),
            options,
            audioUrl: "https://cdn.example/audio1.mp3");

        q.ShareScope.Should().Be(QuestionShareScope.Private);
        q.AudioUrl.Should().Be("https://cdn.example/audio1.mp3");
        q.MaxAudioPlays.Should().Be(2);

        q.SetShareScope(QuestionShareScope.Subject);
        q.ShareScope.Should().Be(QuestionShareScope.Subject);

        q.SetAudio("https://cdn.example/audio2.mp3", 99);
        q.MaxAudioPlays.Should().Be(10); // clamped safely
    }

    [Fact]
    public void QuestionFolder_CreateAndUpdate_WorksCleanly()
    {
        var owner = Guid.NewGuid();
        var subject = Guid.NewGuid();
        var folder = QuestionFolder.Create("Midterm Pool", owner, subject);

        folder.Name.Should().Be("Midterm Pool");
        folder.ShareScope.Should().Be(QuestionShareScope.Private);

        folder.Update("Shared Midterm Pool", subject, QuestionShareScope.Tenant);
        folder.Name.Should().Be("Shared Midterm Pool");
        folder.ShareScope.Should().Be(QuestionShareScope.Tenant);
    }
}
