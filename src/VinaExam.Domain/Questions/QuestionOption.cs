using VinaExam.Domain.Common;

namespace VinaExam.Domain.Questions;

public sealed class QuestionOption : Entity, ITenantEntity
{
    private QuestionOption()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid QuestionId { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public bool IsCorrect { get; private set; }

    public int DisplayOrder { get; private set; }

    public static QuestionOption Create(Guid questionId, string content, bool isCorrect, int displayOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        return new QuestionOption
        {
            QuestionId = questionId,
            Content = content.Trim(),
            IsCorrect = isCorrect,
            DisplayOrder = displayOrder,
        };
    }

    public void Update(string content, bool isCorrect, int displayOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        Content = content.Trim();
        IsCorrect = isCorrect;
        DisplayOrder = displayOrder;
    }
}
