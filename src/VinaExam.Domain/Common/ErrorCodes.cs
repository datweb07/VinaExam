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
    public const string GoogleDisabled = "auth.google_disabled";
    public const string GoogleAdminNotAllowed = "auth.google_admin_not_allowed";
    public const string GoogleEmailUnverified = "auth.google_email_unverified";
    public const string GoogleNotProvisioned = "auth.google_not_provisioned";
    public const string GoogleAlreadyLinked = "auth.google_already_linked";
    public const string GoogleInvalidToken = "auth.google_invalid_token";
    public const string PasswordNotSet = "auth.password_not_set";
    public const string PublicChatDisabled = "PUBLIC_CHAT_DISABLED";
    public const string PublicChatDailyLimitReached = "PUBLIC_CHAT_DAILY_LIMIT_REACHED";
    public const string PublicChatUnavailable = "PUBLIC_CHAT_UNAVAILABLE";
    public const string LastAdminCannotBeModified = "LAST_ADMIN_CANNOT_BE_MODIFIED";
    public const string UserHasUnsettledAccounting = "USER_HAS_UNSETTLED_ACCOUNTING";
    public const string PlatformMaintenanceActive = "PLATFORM_MAINTENANCE_ACTIVE";
    public const string SupportAccessNotEnabled = "SUPPORT_ACCESS_NOT_ENABLED";
    public const string SupportAccessReadOnlyViolation = "SUPPORT_ACCESS_READONLY_VIOLATION";
    public const string SupportAccessForbiddenAction = "SUPPORT_ACCESS_FORBIDDEN_ACTION";
    public const string SuperAdminTwoFactorRequired = "SUPERADMIN_2FA_REQUIRED";
    public const string LastSuperAdminCannotBeModified = "LAST_SUPERADMIN_CANNOT_BE_MODIFIED";
    public const string AttendanceEditLocked = "ATTENDANCE_EDIT_LOCKED";
    public const string FileTypeNotAllowed = "FILE_TYPE_NOT_ALLOWED";
    public const string FileTooLarge = "FILE_TOO_LARGE";
    public const string AssignmentAttachmentLimitExceeded = "ASSIGNMENT_ATTACHMENT_LIMIT_EXCEEDED";
    public const string AssignmentClosed = "ASSIGNMENT_CLOSED";
    public const string SubmissionLimitReached = "SUBMISSION_LIMIT_REACHED";
    public const string FileInUse = "FILE_IN_USE";
    public const string PrerequisiteCycle = "PREREQUISITE_CYCLE";
    public const string ContentLocked = "CONTENT_LOCKED";
    public const string StorageQuotaExceeded = "STORAGE_QUOTA_EXCEEDED";
    public const string InternalServerError = "INTERNAL_SERVER_ERROR";
}
