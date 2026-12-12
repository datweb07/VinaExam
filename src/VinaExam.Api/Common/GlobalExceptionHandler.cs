using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaExam.Domain.Common;

namespace VinaExam.Api.Common;

/// <summary>
/// Converts exceptions into RFC 7807 ProblemDetails responses with stable machine-readable <c>errorCode</c>
/// values (see <c>docs/ERROR-CODES.md</c>). Internal details (stack traces, SQL errors) are logged but never exposed.
/// </summary>
internal sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (problem, errorCode) = exception switch
        {
            ValidationException validation => (
                (ProblemDetails)new ValidationProblemDetails(
                    validation.Errors
                        .GroupBy(e => e.PropertyName)
                        .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()))
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "One or more validation errors occurred.",
                },
                ErrorCodes.ValidationFailed),
            NotFoundException notFound => (
                new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Resource not found.",
                    Detail = notFound.Message,
                },
                notFound.ErrorCode ?? ErrorCodes.ResourceNotFound),
            UnauthorizedException unauthorized => (
                new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Unauthorized.",
                    Detail = unauthorized.Message,
                },
                unauthorized.ErrorCode ?? ErrorCodes.AuthUnauthorized),
            ForbiddenException forbidden => (
                new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Forbidden.",
                    Detail = forbidden.Message,
                },
                forbidden.ErrorCode ?? ErrorCodes.AuthForbidden),
            ConflictException conflict => (
                new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Conflict.",
                    Detail = conflict.Message,
                },
                conflict.ErrorCode ?? ErrorCodes.ResourceConflict),
            DbUpdateConcurrencyException => (
                new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Concurrency conflict.",
                    Detail = "The resource was modified by another request. Please refresh and try again.",
                },
                ErrorCodes.ConcurrencyConflict),
            ServiceUnavailableException unavailable => (
                new ProblemDetails
                {
                    Status = StatusCodes.Status503ServiceUnavailable,
                    Title = "Service unavailable.",
                    Detail = unavailable.Message,
                },
                unavailable.ErrorCode ?? ErrorCodes.PublicChatUnavailable),
            DomainException domain => (
                new ProblemDetails
                {
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Title = "Business rule violation.",
                    Detail = domain.Message,
                },
                domain.ErrorCode ?? ErrorCodes.BusinessRuleViolation),
            _ => (
                new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "An unexpected error occurred.",
                },
                ErrorCodes.InternalServerError),
        };

        problem.Extensions["errorCode"] = errorCode;

        var status = problem.Status ?? StatusCodes.Status500InternalServerError;
        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandledException(logger, exception);
        }
        else
        {
            LogHandledException(logger, exception.GetType().Name, errorCode, exception.Message);
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Request rejected: {ExceptionType} ({ErrorCode}) - {Reason}")]
    private static partial void LogHandledException(ILogger logger, string exceptionType, string errorCode, string reason);
}
