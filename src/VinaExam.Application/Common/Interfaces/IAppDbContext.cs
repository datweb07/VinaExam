using Microsoft.EntityFrameworkCore;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Onboarding;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Practice;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Common.Interfaces;

/// <summary>
/// Application-level database abstraction backed directly by EF Core's DbContext.
/// Avoids redundant generic repositories while keeping Application independent of the database provider (PostgreSQL/Npgsql).
/// </summary>
public interface IAppDbContext
{
    DbSet<Plan> Plans { get; }

    DbSet<TenantEntitlementOverride> TenantEntitlementOverrides { get; }

    DbSet<PlatformCoupon> PlatformCoupons { get; }

    DbSet<PlatformCouponRedemption> PlatformCouponRedemptions { get; }

    DbSet<PlatformSubscriptionInvoice> PlatformSubscriptionInvoices { get; }

    DbSet<PlatformInvoiceAdjustment> PlatformInvoiceAdjustments { get; }

    DbSet<PlatformWebhookEvent> PlatformWebhookEvents { get; }

    DbSet<PlatformSetting> PlatformSettings { get; }

    DbSet<PlatformAnnouncement> PlatformAnnouncements { get; }

    DbSet<PlatformMaintenanceWindow> PlatformMaintenanceWindows { get; }

    DbSet<SupportAccessSession> SupportAccessSessions { get; }

    DbSet<PlatformSecurityResolution> PlatformSecurityResolutions { get; }

    DbSet<LegalDocumentVersion> LegalDocumentVersions { get; }

    DbSet<TenantLegalConsent> TenantLegalConsents { get; }

    DbSet<PlatformAuditChainEntry> PlatformAuditChainEntries { get; }

    DbSet<PlatformPartner> PlatformPartners { get; }

    DbSet<PartnerReferralCommission> PartnerReferralCommissions { get; }

    DbSet<PlatformSupportTicket> PlatformSupportTickets { get; }

    DbSet<PlatformSupportTicketMessage> PlatformSupportTicketMessages { get; }

    DbSet<TenantCustomDomain> TenantCustomDomains { get; }

    DbSet<PlatformBackupRecord> PlatformBackupRecords { get; }

    DbSet<PlatformRestoreDrillLog> PlatformRestoreDrillLogs { get; }

    DbSet<PlatformStatusIncident> PlatformStatusIncidents { get; }

    DbSet<TenantAiUsage> TenantAiUsages { get; }

    DbSet<Tenant> Tenants { get; }

    DbSet<TenantInternalNote> TenantInternalNotes { get; }

    DbSet<TenantSignupRequest> TenantSignupRequests { get; }

    DbSet<TenantSignupStatusHistory> TenantSignupStatusHistories { get; }

    DbSet<User> Users { get; }

    DbSet<UserAccessibilityPreference> UserAccessibilityPreferences { get; }

    DbSet<UserExternalLogin> UserExternalLogins { get; }

    DbSet<GoogleLoginNonce> GoogleLoginNonces { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<PasswordResetToken> PasswordResetTokens { get; }

    DbSet<AuditLog> AuditLogs { get; }

    DbSet<Notification> Notifications { get; }

    DbSet<NotificationPreference> NotificationPreferences { get; }

    DbSet<UserNotificationSetting> UserNotificationSettings { get; }

    DbSet<OutboxMessage> OutboxMessages { get; }

    DbSet<Subject> Subjects { get; }

    DbSet<Topic> Topics { get; }

    DbSet<Question> Questions { get; }

    DbSet<QuestionOption> QuestionOptions { get; }

    DbSet<QuestionVersion> QuestionVersions { get; }

    DbSet<QuestionPassage> QuestionPassages { get; }

    DbSet<QuestionIssueReport> QuestionIssueReports { get; }

    DbSet<Exam> Exams { get; }

    DbSet<ExamMatrixRule> ExamMatrixRules { get; }

    DbSet<ExamAccommodation> ExamAccommodations { get; }

    DbSet<ExamAssignment> ExamAssignments { get; }

    DbSet<ExamReminderDispatch> ExamReminderDispatches { get; }

    DbSet<RegradeRun> RegradeRuns { get; }

    DbSet<ExamAttempt> ExamAttempts { get; }

    DbSet<AttemptQuestion> AttemptQuestions { get; }

    DbSet<AttemptAnswer> AttemptAnswers { get; }

    DbSet<SuspiciousActivityLog> SuspiciousActivityLogs { get; }

    DbSet<AttemptIntervention> AttemptInterventions { get; }

    DbSet<GradeAppeal> GradeAppeals { get; }

    DbSet<Course> Courses { get; }

    DbSet<Classroom> Classrooms { get; }

    DbSet<ClassGroup> ClassGroups { get; }

    DbSet<ClassSession> ClassSessions { get; }

    DbSet<Enrollment> Enrollments { get; }

    DbSet<AttendanceRecord> AttendanceRecords { get; }

    DbSet<ProgressGrade> ProgressGrades { get; }

    DbSet<ParentStudentLink> ParentStudentLinks { get; }

    DbSet<TenantHoliday> TenantHolidays { get; }

    DbSet<ContactBookEntry> ContactBookEntries { get; }

    DbSet<ClassAnnouncement> ClassAnnouncements { get; }

    DbSet<LearningMaterial> LearningMaterials { get; }

    DbSet<Assignment> Assignments { get; }

    DbSet<AssignmentSubmission> AssignmentSubmissions { get; }

    DbSet<AssignmentSubmissionAttachment> AssignmentSubmissionAttachments { get; }

    DbSet<GradebookWeightConfig> GradebookWeightConfigs { get; }

    DbSet<Invoice> Invoices { get; }

    DbSet<LedgerEntry> LedgerEntries { get; }

    DbSet<InvoiceInstallment> InvoiceInstallments { get; }

    DbSet<RefundApprovalRequest> RefundApprovalRequests { get; }

    DbSet<DiscountCoupon> DiscountCoupons { get; }

    DbSet<TeacherPayRate> TeacherPayRates { get; }

    DbSet<PayrollAdjustment> PayrollAdjustments { get; }

    DbSet<PayrollPeriod> PayrollPeriods { get; }

    DbSet<TenantInvitation> TenantInvitations { get; }

    DbSet<ClassJoinCode> ClassJoinCodes { get; }

    DbSet<ParentLinkCode> ParentLinkCodes { get; }

    DbSet<AccountStatusHistory> AccountStatusHistories { get; }

    DbSet<EmailVerificationToken> EmailVerificationTokens { get; }

    DbSet<Branch> Branches { get; }

    DbSet<AdmissionLead> AdmissionLeads { get; }

    DbSet<StaffPermissionSet> StaffPermissionSets { get; }

    DbSet<UserPermissionGrant> UserPermissionGrants { get; }

    DbSet<RecurringBillingSchedule> RecurringBillingSchedules { get; }

    DbSet<PracticeSession> PracticeSessions { get; }

    DbSet<StudentMistakeNote> StudentMistakeNotes { get; }

    DbSet<StudentMaterialProgress> StudentMaterialProgresses { get; }

    DbSet<ClassDiscussionPost> ClassDiscussionPosts { get; }

    DbSet<StudentLeaveRequest> StudentLeaveRequests { get; }

    DbSet<StudentEnrollmentRequest> StudentEnrollmentRequests { get; }

    DbSet<ClassFeedbackSurvey> ClassFeedbackSurveys { get; }

    DbSet<GradingRubric> GradingRubrics { get; }

    DbSet<CommentBankEntry> CommentBankEntries { get; }

    DbSet<GradeChangeLog> GradeChangeLogs { get; }

    DbSet<SessionLogbook> SessionLogbooks { get; }

    DbSet<LessonPlanItem> LessonPlanItems { get; }

    DbSet<TeacherScheduleRequest> TeacherScheduleRequests { get; }

    DbSet<QuestionFolder> QuestionFolders { get; }

    DbSet<TeacherPrivateNote> TeacherPrivateNotes { get; }

    DbSet<StudentReportCard> StudentReportCards { get; }

    DbSet<ClassTeachingAssistant> ClassTeachingAssistants { get; }

    DbSet<ConferenceSlot> ConferenceSlots { get; }

    DbSet<ParentTeacherThread> ParentTeacherThreads { get; }

    DbSet<ParentTeacherMessage> ParentTeacherMessages { get; }

    DbSet<ClassStudyGroup> ClassStudyGroups { get; }

    DbSet<ClassStudyGroupMember> ClassStudyGroupMembers { get; }

    DbSet<LearningOutcome> LearningOutcomes { get; }

    DbSet<LearningOutcomeMapping> LearningOutcomeMappings { get; }

    DbSet<AssignmentExtensionRequest> AssignmentExtensionRequests { get; }

    DbSet<StudentSessionNote> StudentSessionNotes { get; }

    DbSet<UserCalendarConnection> UserCalendarConnections { get; }

    DbSet<StudentOutcomeGoal> StudentOutcomeGoals { get; }

    DbSet<StudentSelfStudyGroup> StudentSelfStudyGroups { get; }

    DbSet<StudentSelfStudyGroupMember> StudentSelfStudyGroupMembers { get; }

    DbSet<ClassContentLayout> ClassContentLayouts { get; }

    DbSet<ClassContentSection> ClassContentSections { get; }

    DbSet<ClassContentItem> ClassContentItems { get; }

    DbSet<ContentItemPrerequisite> ContentItemPrerequisites { get; }

    DbSet<CourseContentTemplate> CourseContentTemplates { get; }

    DbSet<StudentCoursePreference> StudentCoursePreferences { get; }

    DbSet<FileAsset> FileAssets { get; }

    DbSet<FileAssetUsage> FileAssetUsages { get; }

    DbSet<AssignmentSubmissionVersion> AssignmentSubmissionVersions { get; }

    DbSet<AssignmentOverride> AssignmentOverrides { get; }

    DbSet<AdmissionPage> AdmissionPages { get; }

    DbSet<StudentRecord> StudentRecords { get; }

    DbSet<LeadActivity> LeadActivities { get; }

    DbSet<CashVoucher> CashVouchers { get; }

    DbSet<ConsentForm> ConsentForms { get; }

    DbSet<ConsentFormResponse> ConsentFormResponses { get; }

    DbSet<CenterFeedback> CenterFeedbacks { get; }

    DbSet<CenterFeedbackMessage> CenterFeedbackMessages { get; }

    DbSet<ChildAlertRule> ChildAlertRules { get; }

    DbSet<ChildAlertLog> ChildAlertLogs { get; }

    DbSet<CourseCertificateRule> CourseCertificateRules { get; }

    DbSet<CourseCertificate> CourseCertificates { get; }

    DbSet<ReleaseNote> ReleaseNotes { get; }

    DbSet<SubmissionComment> SubmissionComments { get; }

    DbSet<AcademicTerm> AcademicTerms { get; }

    DbSet<GradeCategory> GradeCategories { get; }

    DbSet<ExamSection> ExamSections { get; }

    DbSet<ExamFixedQuestion> ExamFixedQuestions { get; }

    DbSet<PlacementTest> PlacementTests { get; }

    DbSet<PlacementBand> PlacementBands { get; }

    DbSet<DemoDataItem> DemoDataItems { get; }

    void ClearChangeTracker();

    void RestoreSoftDeleted(ISoftDeletable entity);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
