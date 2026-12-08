namespace VinaExam.Domain.Questions;

public enum Difficulty
{
    Easy = 1,
    Medium = 2,
    Hard = 3,
}

public enum QuestionType
{
    SingleChoice = 1,
    MultipleChoice = 2,
    TrueFalse = 3,
    FillInTheBlank = 4,
    Essay = 5,
    Matching = 6,
    Ordering = 7,
}

public enum QuestionApprovalStatus
{
    Draft = 0,
    Approved = 1,
    Rejected = 2,
}

public enum QuestionIssueStatus
{
    Open = 0,
    Reviewed = 1,
    Resolved = 2,
    Dismissed = 3,
}
