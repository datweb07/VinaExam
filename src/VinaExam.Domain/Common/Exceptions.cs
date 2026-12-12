namespace VinaExam.Domain.Common;

/// <summary>Requested entity or resource does not exist. Mapped to HTTP 404.</summary>
public sealed class NotFoundException : DomainException
{
    public NotFoundException()
    {
    }

    public NotFoundException(string message)
        : base(message)
    {
    }

    public NotFoundException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public static NotFoundException For<TEntity>(object id) =>
        new($"{typeof(TEntity).Name} with id '{id}' was not found.");
}

/// <summary>Caller is not authenticated or credentials/token are invalid. Mapped to HTTP 401.</summary>
public sealed class UnauthorizedException : DomainException
{
    public UnauthorizedException()
    {
    }

    public UnauthorizedException(string message)
        : base(message)
    {
    }

    public UnauthorizedException(string message, string? errorCode)
        : base(message, errorCode)
    {
    }

    public UnauthorizedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Caller is authenticated but lacks permission for the resource/action. Mapped to HTTP 403.</summary>
public sealed class ForbiddenException : DomainException
{
    public ForbiddenException()
    {
    }

    public ForbiddenException(string message)
        : base(message)
    {
    }

    public ForbiddenException(string message, string? errorCode)
        : base(message, errorCode)
    {
    }

    public ForbiddenException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Operation conflicts with current state (e.g. duplicate email, schedule overlap). Mapped to HTTP 409.</summary>
public sealed class ConflictException : DomainException
{
    public ConflictException()
    {
    }

    public ConflictException(string message)
        : base(message)
    {
    }

    public ConflictException(string message, string? errorCode)
        : base(message, errorCode)
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Feature or upstream dependency is temporarily unavailable or disabled. Mapped to HTTP 503.</summary>
public sealed class ServiceUnavailableException : DomainException
{
    public ServiceUnavailableException()
    {
    }

    public ServiceUnavailableException(string message)
        : base(message)
    {
    }

    public ServiceUnavailableException(string message, string? errorCode)
        : base(message, errorCode)
    {
    }

    public ServiceUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
