using VinaExam.Domain.Common;

namespace VinaExam.Domain.Exams;

public sealed record ExamSectionInput(string Title, string? Instructions = null);

public sealed record ExamFixedQuestionInput(Guid QuestionId, decimal Points, int? SectionOrder = null);

/// <summary>A titled part of an exam. Matrix rules, fixed questions and attempt questions point at <see cref="DisplayOrder"/>.</summary>
public sealed class ExamSection : Entity, ITenantEntity
{
    private ExamSection()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public int DisplayOrder { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Instructions { get; private set; }

    public static ExamSection Create(Guid examId, int displayOrder, string title, string? instructions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        return new ExamSection
        {
            ExamId = examId,
            DisplayOrder = displayOrder,
            Title = title.Trim(),
            Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim(),
        };
    }
}

/// <summary>A question the teacher picked by hand. Every student gets it, on top of what the matrix draws.</summary>
public sealed class ExamFixedQuestion : Entity, ITenantEntity
{
    private ExamFixedQuestion()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public Guid QuestionId { get; private set; }

    public decimal Points { get; private set; }

    public int DisplayOrder { get; private set; }

    public int? SectionOrder { get; private set; }

    public static ExamFixedQuestion Create(Guid examId, Guid questionId, decimal points, int displayOrder, int? sectionOrder = null)
    {
        if (points <= 0)
        {
            throw new DomainException("Points per question must be greater than zero.");
        }

        return new ExamFixedQuestion
        {
            ExamId = examId,
            QuestionId = questionId,
            Points = points,
            DisplayOrder = displayOrder,
            SectionOrder = sectionOrder,
        };
    }
}
