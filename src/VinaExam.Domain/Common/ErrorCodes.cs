namespace VinaExam.Domain.Common;

/// <summary>
/// Stable, machine-readable error codes returned in RFC 7807 <c>ProblemDetails.extensions["errorCode"]</c>.
/// Documented in <c>docs/ERROR-CODES.md</c>. Clients should switch on these codes rather than localized text.
/// </summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string AuthUnauthorized = "AUTH_UNAUTHORIZED";
    public const string AuthForbidden = "AUTH_FORBIDDEN";
    public const string ResourceNotFound = "RESOURCE_NOT_FOUND";
    public const string ResourceConflict = "RESOURCE_CONFLICT";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string BusinessRuleViolation = "BUSINESS_RULE_VIOLATION";
    public const string TenantLocked = "TENANT_LOCKED";
    public const string TenantSuspended = "TENANT_SUSPENDED";
    public const string TenantContextMismatch = "TENANT_CONTEXT_MISMATCH";
    public const string RateLimitExceeded = "RATE_LIMIT_EXCEEDED";
    public const string ExamResultHidden = "EXAM_RESULT_HIDDEN";
    public const string ExamLockedByAttempts = "EXAM_LOCKED_BY_ATTEMPTS";
    public const string ExamLateEntryClosed = "EXAM_LATE_ENTRY_CLOSED";
    public const string ExamRetakeCooldown = "EXAM_RETAKE_COOLDOWN";
    public const string TwoFactorRequired = "TWO_FACTOR_REQUIRED";
    public const string InternalServerError = "INTERNAL_SERVER_ERROR";
}
