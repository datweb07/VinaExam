using System.Linq.Expressions;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using VinaExam.Application.Common.Interfaces;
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
using VinaExam.Infrastructure.Tenancy;

namespace VinaExam.Infrastructure.Persistence;

/// <summary>
/// The single EF Core unit of work for the application. Entity mappings live in
/// <c>Persistence/Configurations</c> as <see cref="IEntityTypeConfiguration{TEntity}"/> classes (Fluent API).
/// </summary>
public sealed class AppDbContext : DbContext, IAppDbContext, IDataProtectionKeyContext
{
    private readonly ITenantContext _tenantContext;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext? tenantContext = null)
        : base(options)
    {
        _tenantContext = tenantContext ?? DesignTimeTenantContext.Instance;
    }

    internal Guid? CurrentTenantId => _tenantContext.CurrentTenantId;

    internal bool BypassTenantFilter => _tenantContext.IsBypassed;

    public DbSet<Plan> Plans => Set<Plan>();

    public DbSet<TenantEntitlementOverride> TenantEntitlementOverrides => Set<TenantEntitlementOverride>();

    public DbSet<PlatformCoupon> PlatformCoupons => Set<PlatformCoupon>();

    public DbSet<PlatformCouponRedemption> PlatformCouponRedemptions => Set<PlatformCouponRedemption>();

    public DbSet<PlatformSubscriptionInvoice> PlatformSubscriptionInvoices => Set<PlatformSubscriptionInvoice>();

    public DbSet<PlatformInvoiceAdjustment> PlatformInvoiceAdjustments => Set<PlatformInvoiceAdjustment>();

    public DbSet<PlatformWebhookEvent> PlatformWebhookEvents => Set<PlatformWebhookEvent>();

    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

    public DbSet<PlatformAnnouncement> PlatformAnnouncements => Set<PlatformAnnouncement>();

    public DbSet<PlatformMaintenanceWindow> PlatformMaintenanceWindows => Set<PlatformMaintenanceWindow>();

    public DbSet<SupportAccessSession> SupportAccessSessions => Set<SupportAccessSession>();

    public DbSet<PlatformSecurityResolution> PlatformSecurityResolutions => Set<PlatformSecurityResolution>();

    public DbSet<LegalDocumentVersion> LegalDocumentVersions => Set<LegalDocumentVersion>();

    public DbSet<TenantLegalConsent> TenantLegalConsents => Set<TenantLegalConsent>();

    public DbSet<PlatformAuditChainEntry> PlatformAuditChainEntries => Set<PlatformAuditChainEntry>();

    public DbSet<PlatformPartner> PlatformPartners => Set<PlatformPartner>();

    public DbSet<PartnerReferralCommission> PartnerReferralCommissions => Set<PartnerReferralCommission>();

    public DbSet<PlatformSupportTicket> PlatformSupportTickets => Set<PlatformSupportTicket>();

    public DbSet<PlatformSupportTicketMessage> PlatformSupportTicketMessages => Set<PlatformSupportTicketMessage>();

    public DbSet<TenantCustomDomain> TenantCustomDomains => Set<TenantCustomDomain>();

    public DbSet<PlatformBackupRecord> PlatformBackupRecords => Set<PlatformBackupRecord>();

    public DbSet<PlatformRestoreDrillLog> PlatformRestoreDrillLogs => Set<PlatformRestoreDrillLog>();

    public DbSet<PlatformStatusIncident> PlatformStatusIncidents => Set<PlatformStatusIncident>();

    public DbSet<TenantAiUsage> TenantAiUsages => Set<TenantAiUsage>();

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<TenantInternalNote> TenantInternalNotes => Set<TenantInternalNote>();

    public DbSet<TenantSignupRequest> TenantSignupRequests => Set<TenantSignupRequest>();

    public DbSet<TenantSignupStatusHistory> TenantSignupStatusHistories => Set<TenantSignupStatusHistory>();

    public DbSet<User> Users => Set<User>();

    public DbSet<UserAccessibilityPreference> UserAccessibilityPreferences => Set<UserAccessibilityPreference>();

    public DbSet<UserExternalLogin> UserExternalLogins => Set<UserExternalLogin>();

    public DbSet<GoogleLoginNonce> GoogleLoginNonces => Set<GoogleLoginNonce>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    public DbSet<UserNotificationSetting> UserNotificationSettings => Set<UserNotificationSetting>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<Subject> Subjects => Set<Subject>();

    public DbSet<Topic> Topics => Set<Topic>();

    public DbSet<Question> Questions => Set<Question>();

    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();

    public DbSet<QuestionVersion> QuestionVersions => Set<QuestionVersion>();

    public DbSet<QuestionPassage> QuestionPassages => Set<QuestionPassage>();

    public DbSet<QuestionIssueReport> QuestionIssueReports => Set<QuestionIssueReport>();

    public DbSet<Exam> Exams => Set<Exam>();

    public DbSet<ExamMatrixRule> ExamMatrixRules => Set<ExamMatrixRule>();

    public DbSet<ExamAccommodation> ExamAccommodations => Set<ExamAccommodation>();

    public DbSet<ExamAssignment> ExamAssignments => Set<ExamAssignment>();

    public DbSet<ExamReminderDispatch> ExamReminderDispatches => Set<ExamReminderDispatch>();

    public DbSet<RegradeRun> RegradeRuns => Set<RegradeRun>();

    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();

    public DbSet<AttemptQuestion> AttemptQuestions => Set<AttemptQuestion>();

    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();

    public DbSet<SuspiciousActivityLog> SuspiciousActivityLogs => Set<SuspiciousActivityLog>();

    public DbSet<AttemptIntervention> AttemptInterventions => Set<AttemptIntervention>();

    public DbSet<GradeAppeal> GradeAppeals => Set<GradeAppeal>();

    public DbSet<Course> Courses => Set<Course>();

    public DbSet<Classroom> Classrooms => Set<Classroom>();

    public DbSet<ClassGroup> ClassGroups => Set<ClassGroup>();

    public DbSet<ClassSession> ClassSessions => Set<ClassSession>();

    public DbSet<Enrollment> Enrollments => Set<Enrollment>();

    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();

    public DbSet<ProgressGrade> ProgressGrades => Set<ProgressGrade>();

    public DbSet<ParentStudentLink> ParentStudentLinks => Set<ParentStudentLink>();

    public DbSet<TenantHoliday> TenantHolidays => Set<TenantHoliday>();

    public DbSet<ContactBookEntry> ContactBookEntries => Set<ContactBookEntry>();

    public DbSet<ClassAnnouncement> ClassAnnouncements => Set<ClassAnnouncement>();

    public DbSet<LearningMaterial> LearningMaterials => Set<LearningMaterial>();

    public DbSet<Assignment> Assignments => Set<Assignment>();

    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();

    public DbSet<AssignmentSubmissionAttachment> AssignmentSubmissionAttachments => Set<AssignmentSubmissionAttachment>();

    public DbSet<GradebookWeightConfig> GradebookWeightConfigs => Set<GradebookWeightConfig>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    public DbSet<InvoiceInstallment> InvoiceInstallments => Set<InvoiceInstallment>();

    public DbSet<RefundApprovalRequest> RefundApprovalRequests => Set<RefundApprovalRequest>();

    public DbSet<DiscountCoupon> DiscountCoupons => Set<DiscountCoupon>();

    public DbSet<TeacherPayRate> TeacherPayRates => Set<TeacherPayRate>();

    public DbSet<PayrollAdjustment> PayrollAdjustments => Set<PayrollAdjustment>();

    public DbSet<PayrollPeriod> PayrollPeriods => Set<PayrollPeriod>();

    public DbSet<TenantInvitation> TenantInvitations => Set<TenantInvitation>();

    public DbSet<ClassJoinCode> ClassJoinCodes => Set<ClassJoinCode>();

    public DbSet<ParentLinkCode> ParentLinkCodes => Set<ParentLinkCode>();

    public DbSet<AccountStatusHistory> AccountStatusHistories => Set<AccountStatusHistory>();

    public DbSet<EmailVerificationToken> EmailVerificationTokens => Set<EmailVerificationToken>();

    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<AdmissionLead> AdmissionLeads => Set<AdmissionLead>();

    public DbSet<StaffPermissionSet> StaffPermissionSets => Set<StaffPermissionSet>();

    public DbSet<UserPermissionGrant> UserPermissionGrants => Set<UserPermissionGrant>();

    public DbSet<RecurringBillingSchedule> RecurringBillingSchedules => Set<RecurringBillingSchedule>();

    public DbSet<PracticeSession> PracticeSessions => Set<PracticeSession>();

    public DbSet<StudentMistakeNote> StudentMistakeNotes => Set<StudentMistakeNote>();

    public DbSet<StudentMaterialProgress> StudentMaterialProgresses => Set<StudentMaterialProgress>();

    public DbSet<ClassDiscussionPost> ClassDiscussionPosts => Set<ClassDiscussionPost>();

    public DbSet<StudentLeaveRequest> StudentLeaveRequests => Set<StudentLeaveRequest>();

    public DbSet<StudentEnrollmentRequest> StudentEnrollmentRequests => Set<StudentEnrollmentRequest>();

    public DbSet<ClassFeedbackSurvey> ClassFeedbackSurveys => Set<ClassFeedbackSurvey>();

    public DbSet<GradingRubric> GradingRubrics => Set<GradingRubric>();

    public DbSet<CommentBankEntry> CommentBankEntries => Set<CommentBankEntry>();

    public DbSet<GradeChangeLog> GradeChangeLogs => Set<GradeChangeLog>();

    public DbSet<SessionLogbook> SessionLogbooks => Set<SessionLogbook>();

    public DbSet<LessonPlanItem> LessonPlanItems => Set<LessonPlanItem>();

    public DbSet<TeacherScheduleRequest> TeacherScheduleRequests => Set<TeacherScheduleRequest>();

    public DbSet<QuestionFolder> QuestionFolders => Set<QuestionFolder>();

    public DbSet<TeacherPrivateNote> TeacherPrivateNotes => Set<TeacherPrivateNote>();

    public DbSet<StudentReportCard> StudentReportCards => Set<StudentReportCard>();

    public DbSet<ClassTeachingAssistant> ClassTeachingAssistants => Set<ClassTeachingAssistant>();

    public DbSet<ConferenceSlot> ConferenceSlots => Set<ConferenceSlot>();

    public DbSet<ParentTeacherThread> ParentTeacherThreads => Set<ParentTeacherThread>();

    public DbSet<ParentTeacherMessage> ParentTeacherMessages => Set<ParentTeacherMessage>();

    public DbSet<ClassStudyGroup> ClassStudyGroups => Set<ClassStudyGroup>();

    public DbSet<ClassStudyGroupMember> ClassStudyGroupMembers => Set<ClassStudyGroupMember>();

    public DbSet<LearningOutcome> LearningOutcomes => Set<LearningOutcome>();

    public DbSet<LearningOutcomeMapping> LearningOutcomeMappings => Set<LearningOutcomeMapping>();

    public DbSet<AssignmentExtensionRequest> AssignmentExtensionRequests => Set<AssignmentExtensionRequest>();

    public DbSet<StudentSessionNote> StudentSessionNotes => Set<StudentSessionNote>();

    public DbSet<UserCalendarConnection> UserCalendarConnections => Set<UserCalendarConnection>();

    public DbSet<StudentOutcomeGoal> StudentOutcomeGoals => Set<StudentOutcomeGoal>();

    public DbSet<StudentSelfStudyGroup> StudentSelfStudyGroups => Set<StudentSelfStudyGroup>();

    public DbSet<StudentSelfStudyGroupMember> StudentSelfStudyGroupMembers => Set<StudentSelfStudyGroupMember>();

    public DbSet<ClassContentLayout> ClassContentLayouts => Set<ClassContentLayout>();

    public DbSet<ClassContentSection> ClassContentSections => Set<ClassContentSection>();

    public DbSet<ClassContentItem> ClassContentItems => Set<ClassContentItem>();

    public DbSet<ContentItemPrerequisite> ContentItemPrerequisites => Set<ContentItemPrerequisite>();

    public DbSet<CourseContentTemplate> CourseContentTemplates => Set<CourseContentTemplate>();

    public DbSet<StudentCoursePreference> StudentCoursePreferences => Set<StudentCoursePreference>();

    public DbSet<FileAsset> FileAssets => Set<FileAsset>();

    public DbSet<FileAssetUsage> FileAssetUsages => Set<FileAssetUsage>();

    public DbSet<AssignmentSubmissionVersion> AssignmentSubmissionVersions => Set<AssignmentSubmissionVersion>();

    public DbSet<AssignmentOverride> AssignmentOverrides => Set<AssignmentOverride>();

    public DbSet<AdmissionPage> AdmissionPages => Set<AdmissionPage>();

    public DbSet<StudentRecord> StudentRecords => Set<StudentRecord>();

    public DbSet<LeadActivity> LeadActivities => Set<LeadActivity>();

    public DbSet<CashVoucher> CashVouchers => Set<CashVoucher>();

    public DbSet<ConsentForm> ConsentForms => Set<ConsentForm>();

    public DbSet<ConsentFormResponse> ConsentFormResponses => Set<ConsentFormResponse>();

    public DbSet<CenterFeedback> CenterFeedbacks => Set<CenterFeedback>();

    public DbSet<CenterFeedbackMessage> CenterFeedbackMessages => Set<CenterFeedbackMessage>();

    public DbSet<ChildAlertRule> ChildAlertRules => Set<ChildAlertRule>();

    public DbSet<ChildAlertLog> ChildAlertLogs => Set<ChildAlertLog>();

    public DbSet<CourseCertificateRule> CourseCertificateRules => Set<CourseCertificateRule>();

    public DbSet<CourseCertificate> CourseCertificates => Set<CourseCertificate>();

    public DbSet<ReleaseNote> ReleaseNotes => Set<ReleaseNote>();

    public DbSet<SubmissionComment> SubmissionComments => Set<SubmissionComment>();

    public DbSet<AcademicTerm> AcademicTerms => Set<AcademicTerm>();

    public DbSet<GradeCategory> GradeCategories => Set<GradeCategory>();

    public DbSet<ExamSection> ExamSections => Set<ExamSection>();

    public DbSet<ExamFixedQuestion> ExamFixedQuestions => Set<ExamFixedQuestion>();

    public DbSet<PlacementTest> PlacementTests => Set<PlacementTest>();

    public DbSet<PlacementBand> PlacementBands => Set<PlacementBand>();

    public DbSet<DemoDataItem> DemoDataItems => Set<DemoDataItem>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public void ClearChangeTracker() => ChangeTracker.Clear();

    public void RestoreSoftDeleted(ISoftDeletable entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var entry = Entry(entity);
        entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue = false;
        entry.Property(nameof(ISoftDeletable.DeletedAt)).CurrentValue = null;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Npgsql 8 strictly requires Offset == 0 (UTC) when writing DateTimeOffset to PostgreSQL timestamptz.
        configurationBuilder.Properties<DateTimeOffset>()
            .HaveConversion<UtcDateTimeOffsetConverter>();

        base.ConfigureConventions(configurationBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        ApplyGlobalQueryFilters(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// Combines soft-delete (<see cref="ISoftDeletable"/>) and multi-tenant (<see cref="ITenantEntity"/> /
    /// <see cref="IOptionalTenantEntity"/>) predicates into a single EF Core global query filter per entity.
    /// </summary>
    private void ApplyGlobalQueryFilters(ModelBuilder modelBuilder)
    {
        var dbContextExpr = Expression.Constant(this);
        var currentTenantIdExpr = Expression.Property(dbContextExpr, nameof(CurrentTenantId));
        var bypassFilterExpr = Expression.Property(dbContextExpr, nameof(BypassTenantFilter));

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            var isSoftDeletable = typeof(ISoftDeletable).IsAssignableFrom(clrType);
            var isTenantEntity = typeof(ITenantEntity).IsAssignableFrom(clrType);
            var isOptionalTenantEntity = typeof(IOptionalTenantEntity).IsAssignableFrom(clrType);

            if (!isSoftDeletable && !isTenantEntity && !isOptionalTenantEntity)
            {
                continue;
            }

            var parameter = Expression.Parameter(clrType, "e");
            Expression? combined = null;

            if (isSoftDeletable)
            {
                var isDeletedProp = Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted));
                combined = Expression.Not(isDeletedProp);
            }

            if (isTenantEntity)
            {
                var tenantIdProp = Expression.Convert(
                    Expression.Property(parameter, nameof(ITenantEntity.TenantId)),
                    typeof(Guid?));
                var matchesTenant = Expression.Equal(tenantIdProp, currentTenantIdExpr);
                var tenantFilter = Expression.OrElse(bypassFilterExpr, matchesTenant);
                combined = combined is null ? tenantFilter : Expression.AndAlso(combined, tenantFilter);
            }
            else if (isOptionalTenantEntity)
            {
                var tenantIdProp = Expression.Property(parameter, nameof(IOptionalTenantEntity.TenantId));
                var hasTenant = Expression.NotEqual(currentTenantIdExpr, Expression.Constant(null, typeof(Guid?)));
                var matchesTenant = Expression.AndAlso(hasTenant, Expression.Equal(tenantIdProp, currentTenantIdExpr));
                var tenantFilter = Expression.OrElse(bypassFilterExpr, matchesTenant);
                combined = combined is null ? tenantFilter : Expression.AndAlso(combined, tenantFilter);
            }

            if (combined is not null)
            {
                var lambda = Expression.Lambda(combined, parameter);
                modelBuilder.Entity(clrType).HasQueryFilter(lambda);
            }
        }
    }

    private sealed class UtcDateTimeOffsetConverter()
        : ValueConverter<DateTimeOffset, DateTimeOffset>(
            v => v.ToUniversalTime(),
            v => v.ToUniversalTime());
}
