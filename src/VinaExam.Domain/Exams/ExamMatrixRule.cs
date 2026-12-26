using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.Domain.Exams;

public sealed class ExamMatrixRule : Entity, ITenantEntity
{
    private ExamMatrixRule()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public Guid TopicId { get; private set; }

    public Topic Topic { get; private set; } = null!;

    public Difficulty Difficulty { get; private set; }

    public int QuestionCount { get; private set; }

    public decimal PointsPerQuestion { get; private set; }

    public int? SectionOrder { get; private set; }

    public static ExamMatrixRule Create(
        Guid examId,
        Guid topicId,
        Difficulty difficulty,
        int questionCount,
        decimal pointsPerQuestion,
        int? sectionOrder = null)
    {
        if (questionCount <= 0)
        {
            throw new DomainException("Question count in a matrix rule must be greater than zero.");
        }

        if (pointsPerQuestion <= 0)
        {
            throw new DomainException("Points per question must be greater than zero.");
        }

        return new ExamMatrixRule
        {
            ExamId = examId,
            TopicId = topicId,
            Difficulty = difficulty,
            QuestionCount = questionCount,
            PointsPerQuestion = pointsPerQuestion,
            SectionOrder = sectionOrder,
        };
    }
}
