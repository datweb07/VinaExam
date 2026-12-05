namespace VinaExam.Domain.Attempts;

public enum AttemptStatus
{
    InProgress = 1,
    Submitted = 2,
    AutoSubmitted = 3,
}

public enum SuspiciousEventType
{
    TabSwitch = 1,
    FullscreenExit = 2,
    WindowBlur = 3,
    CopyPasteAttempt = 4,
}
