namespace VinaExam.Domain.Common;

/// <summary>
/// Thrown when a business rule is violated (e.g. "an exam cannot be submitted twice").
/// Mapped to HTTP 422 by the API layer.
/// </summary>
public class DomainException : Exception
{
    public DomainException()
    {
    }

    public DomainException(string message)
        : base(message)
    {
    }

    public DomainException(string message, string? errorCode)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public string? ErrorCode { get; }
}
