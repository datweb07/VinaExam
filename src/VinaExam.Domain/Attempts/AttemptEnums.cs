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
    RightClick = 5,
    WindowResize = 6,
    ConcurrentSession = 7,
    DeviceOrIpChanged = 8,
}

public enum AppealStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
}
