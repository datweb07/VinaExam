namespace VinaExam.Domain.Lms;

public enum AttendanceStatus
{
    Present = 1,
    Absent = 2,
    Late = 3,
    Excused = 4,
}

public enum EnrollmentStatus
{
    Active = 1,
    Dropped = 2,
    Completed = 3,
    Waitlisted = 4,
    OnHold = 5,
}

public enum ScheduleConflictType
{
    Classroom = 1,
    Teacher = 2,
    Student = 3,
}

public enum MaterialType
{
    File = 1,
    Link = 2,
    Video = 3,
}

public enum AssignmentSubmissionStatus
{
    NotSubmitted = 0,
    Submitted = 1,
    Late = 2,
    Graded = 3,
}
