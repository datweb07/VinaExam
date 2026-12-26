import { lazy, Suspense } from 'react';
import { Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { Layout } from './components/Layout';
import { LocaleWrapper } from './components/LocaleWrapper';
import { defaultRouteForRole, RoleGuard } from './components/RoleGuard';
import { CardSkeleton } from './components/ui';
import { buildLocalePath, getStoredLocale } from './i18n';
import { useLocale } from './i18n/useLocale';
import { useAuth } from './lib/auth';

const AcceptInvitePage = lazy(() => import('./pages/AcceptInvitePage').then((m) => ({ default: m.AcceptInvitePage })));
const AdminApprovalsPage = lazy(() => import('./pages/AdminApprovalsPage').then((m) => ({ default: m.AdminApprovalsPage })));
const AdminAuditLogsPage = lazy(() => import('./pages/AdminAuditLogsPage').then((m) => ({ default: m.AdminAuditLogsPage })));
const AdminBillingPage = lazy(() => import('./pages/AdminBillingPage').then((m) => ({ default: m.AdminBillingPage })));
const AdminClassesPage = lazy(() => import('./pages/AdminClassesPage').then((m) => ({ default: m.AdminClassesPage })));
const AdminDashboardPage = lazy(() => import('./pages/AdminDashboardPage').then((m) => ({ default: m.AdminDashboardPage })));
const AdminInvoicesPage = lazy(() => import('./pages/AdminInvoicesPage').then((m) => ({ default: m.AdminInvoicesPage })));
const AdminTenantSettingsPage = lazy(() => import('./pages/AdminTenantSettingsPage').then((m) => ({ default: m.AdminTenantSettingsPage })));
const AdminUsersPage = lazy(() => import('./pages/AdminUsersPage').then((m) => ({ default: m.AdminUsersPage })));
const AdminSchedulePage = lazy(() =>
  import('./pages/admin/classes/AdminSchedulePage').then((m) => ({ default: m.AdminSchedulePage }))
);
const AdminCatalogPage = lazy(() =>
  import('./pages/admin/classes/AdminCatalogPage').then((m) => ({ default: m.AdminCatalogPage }))
);
const AdminCouponsPage = lazy(() =>
  import('./pages/admin/finance/AdminCouponsPage').then((m) => ({ default: m.AdminCouponsPage }))
);
const AdminAgingPage = lazy(() =>
  import('./pages/admin/finance/AdminAgingPage').then((m) => ({ default: m.AdminAgingPage }))
);
const AdminPayrollPage = lazy(() =>
  import('./pages/admin/finance/AdminPayrollPage').then((m) => ({ default: m.AdminPayrollPage }))
);
const AdminLedgerPage = lazy(() =>
  import('./pages/admin/finance/AdminLedgerPage').then((m) => ({ default: m.AdminLedgerPage }))
);
const AdminInvitationsPage = lazy(() =>
  import('./pages/admin/users/AdminInvitationsPage').then((m) => ({ default: m.AdminInvitationsPage }))
);
const AdminDataExportPage = lazy(() =>
  import('./pages/admin/system/AdminDataExportPage').then((m) => ({ default: m.AdminDataExportPage }))
);
const AdminReportsPage = lazy(() =>
  import('./pages/admin/reports/AdminReportsPage').then((m) => ({ default: m.AdminReportsPage }))
);
const AdminAnnouncementsPage = lazy(() =>
  import('./pages/admin/comms/AdminAnnouncementsPage').then((m) => ({ default: m.AdminAnnouncementsPage }))
);
const AdminLeadsPage = lazy(() =>
  import('./pages/admin/enterprise/AdminLeadsPage').then((m) => ({ default: m.AdminLeadsPage }))
);
const AdminStaffPermissionsPage = lazy(() =>
  import('./pages/admin/enterprise/AdminStaffPermissionsPage').then((m) => ({ default: m.AdminStaffPermissionsPage }))
);
const AdminBranchesPage = lazy(() =>
  import('./pages/admin/enterprise/AdminBranchesPage').then((m) => ({ default: m.AdminBranchesPage }))
);
const AdminRecurringBillingPage = lazy(() =>
  import('./pages/admin/enterprise/AdminRecurringBillingPage').then((m) => ({ default: m.AdminRecurringBillingPage }))
);
const AdminEnrollmentRequestsPage = lazy(() => import('./pages/admin/classes/AdminEnrollmentRequestsPage').then((m) => ({ default: m.AdminEnrollmentRequestsPage })));
const AdminCashBookPage = lazy(() => import('./pages/admin/finance/AdminCashBookPage').then((m) => ({ default: m.AdminCashBookPage })));
const AdminQualityPage = lazy(() => import('./pages/admin/reports/AdminQualityPage').then((m) => ({ default: m.AdminQualityPage })));
const AdminSupportPage = lazy(() => import('./pages/admin/system/AdminSupportPage').then((m) => ({ default: m.AdminSupportPage })));
const AdminParentCarePage = lazy(() => import('./pages/admin/care/AdminParentCarePage').then((m) => ({ default: m.AdminParentCarePage })));
const ParentEnrollmentPage = lazy(() => import('./pages/parent/ParentEnrollmentPage').then((m) => ({ default: m.ParentEnrollmentPage })));
const ParentCenterPage = lazy(() => import('./pages/parent/ParentCenterPage').then((m) => ({ default: m.ParentCenterPage })));
const PlacementPage = lazy(() => import('./pages/public/PlacementPage').then((m) => ({ default: m.PlacementPage })));
const AdmissionPage = lazy(() => import('./pages/public/AdmissionPage').then((m) => ({ default: m.AdmissionPage })));
const UnsubscribePage = lazy(() => import('./pages/public/UnsubscribePage').then((m) => ({ default: m.UnsubscribePage })));
const ReleaseNotesPage = lazy(() => import('./pages/ReleaseNotesPage').then((m) => ({ default: m.ReleaseNotesPage })));
const AiAssistantPage = lazy(() => import('./pages/AiAssistantPage').then((m) => ({ default: m.AiAssistantPage })));
const AttemptResultPage = lazy(() => import('./pages/AttemptResultPage').then((m) => ({ default: m.AttemptResultPage })));
const ClassWorkspacePage = lazy(() => import('./pages/ClassWorkspacePage').then((m) => ({ default: m.ClassWorkspacePage })));
const ClassWorkspaceRedirect = lazy(() => import('./pages/ClassWorkspacePage').then((m) => ({ default: m.ClassWorkspaceRedirect })));
const StudentCoursesPage = lazy(() => import('./pages/student/StudentCoursesPage').then((m) => ({ default: m.StudentCoursesPage })));
const StudentTodoPage = lazy(() => import('./pages/student/StudentTodoPage').then((m) => ({ default: m.StudentTodoPage })));
const ParentCoursePage = lazy(() => import('./pages/parent/ParentCoursePage').then((m) => ({ default: m.ParentCoursePage })));
const DesignSystemPage = lazy(() => import('./pages/DesignSystemPage').then((m) => ({ default: m.DesignSystemPage })));
const ForgotPasswordPage = lazy(() => import('./pages/ForgotPasswordPage').then((m) => ({ default: m.ForgotPasswordPage })));
const LandingPage = lazy(() => import('./pages/LandingPage').then((m) => ({ default: m.LandingPage })));
const LegalPage = lazy(() => import('./pages/LegalPage').then((m) => ({ default: m.LegalPage })));
const LoginPage = lazy(() => import('./pages/LoginPage').then((m) => ({ default: m.LoginPage })));
const ParentDashboardPage = lazy(() => import('./pages/ParentDashboardPage').then((m) => ({ default: m.ParentDashboardPage })));
const PlatformTenantsPage = lazy(() => import('./pages/PlatformTenantsPage').then((m) => ({ default: m.PlatformTenantsPage })));
const PlatformDashboardPage = lazy(() =>
  import('./pages/platform/dashboard/PlatformDashboardPage').then((m) => ({ default: m.PlatformDashboardPage }))
);
const PlatformTenantDetailPage = lazy(() =>
  import('./pages/platform/tenants/PlatformTenantDetailPage').then((m) => ({ default: m.PlatformTenantDetailPage }))
);
const PlatformPlansPage = lazy(() =>
  import('./pages/platform/plans/PlatformPlansPage').then((m) => ({ default: m.PlatformPlansPage }))
);
const PlatformCouponsPage = lazy(() =>
  import('./pages/platform/billing/PlatformCouponsPage').then((m) => ({ default: m.PlatformCouponsPage }))
);
const PlatformSystemHealthPage = lazy(() =>
  import('./pages/platform/operations/PlatformSystemHealthPage').then((m) => ({ default: m.PlatformSystemHealthPage }))
);
const PlatformAiMonitoringPage = lazy(() =>
  import('./pages/platform/operations/PlatformAiMonitoringPage').then((m) => ({ default: m.PlatformAiMonitoringPage }))
);
const PlatformAnnouncementsMaintenancePage = lazy(() =>
  import('./pages/platform/operations/PlatformAnnouncementsMaintenancePage').then((m) => ({
    default: m.PlatformAnnouncementsMaintenancePage,
  }))
);
const PlatformSettingsPage = lazy(() =>
  import('./pages/platform/operations/PlatformSettingsPage').then((m) => ({ default: m.PlatformSettingsPage }))
);
const PlatformAdminsPage = lazy(() =>
  import('./pages/platform/security/PlatformAdminsPage').then((m) => ({ default: m.PlatformAdminsPage }))
);
const PlatformSecurityCenterPage = lazy(() =>
  import('./pages/platform/security/PlatformSecurityCenterPage').then((m) => ({
    default: m.PlatformSecurityCenterPage,
  }))
);
const PlatformDataQueuePage = lazy(() =>
  import('./pages/platform/security/PlatformDataQueuePage').then((m) => ({ default: m.PlatformDataQueuePage }))
);
const PlatformLegalConsentPage = lazy(() =>
  import('./pages/platform/security/PlatformLegalConsentPage').then((m) => ({
    default: m.PlatformLegalConsentPage,
  }))
);
const PlatformPartnersAndCohortsPage = lazy(() =>
  import('./pages/platform/growth/PlatformPartnersAndCohortsPage').then((m) => ({
    default: m.PlatformPartnersAndCohortsPage,
  }))
);
const PlatformSupportInboxPage = lazy(() =>
  import('./pages/platform/growth/PlatformSupportInboxPage').then((m) => ({
    default: m.PlatformSupportInboxPage,
  }))
);
const PlatformDomainsAndBackupsPage = lazy(() =>
  import('./pages/platform/growth/PlatformDomainsAndBackupsPage').then((m) => ({
    default: m.PlatformDomainsAndBackupsPage,
  }))
);
const PublicStatusPage = lazy(() =>
  import('./pages/PublicStatusPage').then((m) => ({ default: m.PublicStatusPage }))
);
const ParentChildrenPage = lazy(() =>
  import('./pages/parent/ParentChildrenPage').then((m) => ({ default: m.ParentChildrenPage }))
);
const ParentSchedulePage = lazy(() =>
  import('./pages/parent/ParentSchedulePage').then((m) => ({ default: m.ParentSchedulePage }))
);
const ParentAttendancePage = lazy(() =>
  import('./pages/parent/ParentAttendancePage').then((m) => ({ default: m.ParentAttendancePage }))
);
const ParentLeaveRequestsPage = lazy(() =>
  import('./pages/parent/ParentLeaveRequestsPage').then((m) => ({ default: m.ParentLeaveRequestsPage }))
);
const ParentLearningPage = lazy(() =>
  import('./pages/parent/ParentLearningPage').then((m) => ({ default: m.ParentLearningPage }))
);
const ParentResultsPage = lazy(() =>
  import('./pages/parent/ParentResultsPage').then((m) => ({ default: m.ParentResultsPage }))
);
const ParentReportCardsPage = lazy(() =>
  import('./pages/parent/ParentReportCardsPage').then((m) => ({ default: m.ParentReportCardsPage }))
);
const ParentContactBookPage = lazy(() =>
  import('./pages/parent/ParentContactBookPage').then((m) => ({ default: m.ParentContactBookPage }))
);
const ParentNotificationsPage = lazy(() =>
  import('./pages/parent/ParentNotificationsPage').then((m) => ({ default: m.ParentNotificationsPage }))
);
const ParentMessagesPage = lazy(() =>
  import('./pages/parent/ParentMessagesPage').then((m) => ({ default: m.ParentMessagesPage }))
);
const ParentConferencesPage = lazy(() =>
  import('./pages/parent/ParentConferencesPage').then((m) => ({ default: m.ParentConferencesPage }))
);
const ParentInvoicesPage = lazy(() =>
  import('./pages/parent/ParentInvoicesPage').then((m) => ({ default: m.ParentInvoicesPage }))
);
const ProfilePage = lazy(() => import('./pages/ProfilePage').then((m) => ({ default: m.ProfilePage })));
const RegisterPage = lazy(() => import('./pages/RegisterPage').then((m) => ({ default: m.RegisterPage })));
const ResetPasswordPage = lazy(() => import('./pages/ResetPasswordPage').then((m) => ({ default: m.ResetPasswordPage })));
const VerifyEmailPage = lazy(() => import('./pages/VerifyEmailPage').then((m) => ({ default: m.VerifyEmailPage })));
const VerifyCertificatePage = lazy(() => import('./pages/VerifyCertificatePage').then((m) => ({ default: m.VerifyCertificatePage })));
const StudentDashboardPage = lazy(() => import('./pages/StudentDashboardPage').then((m) => ({ default: m.StudentDashboardPage })));
const StudentExamsPage = lazy(() => import('./pages/StudentExamsPage').then((m) => ({ default: m.StudentExamsPage })));
const StudentInvoicesPage = lazy(() =>
  import('./pages/student/StudentInvoicesPage').then((m) => ({ default: m.StudentInvoicesPage }))
);
const StudentSchedulePage = lazy(() =>
  import('./pages/student/StudentSchedulePage').then((m) => ({ default: m.StudentSchedulePage }))
);
const StudentNotificationsPage = lazy(() =>
  import('./pages/student/StudentNotificationsPage').then((m) => ({ default: m.StudentNotificationsPage }))
);
const StudentHelpPage = lazy(() =>
  import('./pages/student/StudentHelpPage').then((m) => ({ default: m.StudentHelpPage }))
);
const StudentResultsPage = lazy(() =>
  import('./pages/student/StudentResultsPage').then((m) => ({ default: m.StudentResultsPage }))
);
const StudentCertificatesPage = lazy(() =>
  import('./pages/student/StudentCertificatesPage').then((m) => ({ default: m.StudentCertificatesPage }))
);
const StudentExamLobbyPage = lazy(() =>
  import('./pages/student/StudentExamLobbyPage').then((m) => ({ default: m.StudentExamLobbyPage }))
);
const StudentPracticePage = lazy(() =>
  import('./pages/student/StudentPracticePage').then((m) => ({ default: m.StudentPracticePage }))
);
const StudentAssignmentsPage = lazy(() =>
  import('./pages/student/StudentAssignmentsPage').then((m) => ({ default: m.StudentAssignmentsPage }))
);
const StudentMaterialsPage = lazy(() =>
  import('./pages/student/StudentMaterialsPage').then((m) => ({ default: m.StudentMaterialsPage }))
);
const TakeExamPage = lazy(() => import('./pages/TakeExamPage').then((m) => ({ default: m.TakeExamPage })));
const TeacherDashboardPage = lazy(() => import('./pages/TeacherDashboardPage').then((m) => ({ default: m.TeacherDashboardPage })));
const TeacherExamsPage = lazy(() => import('./pages/TeacherExamsPage').then((m) => ({ default: m.TeacherExamsPage })));
const TeacherGradingPage = lazy(() => import('./pages/TeacherGradingPage').then((m) => ({ default: m.TeacherGradingPage })));
const TeacherQuestionsPage = lazy(() => import('./pages/TeacherQuestionsPage').then((m) => ({ default: m.TeacherQuestionsPage })));
const TeacherSchedulePage = lazy(() =>
  import('./pages/teacher/schedule/TeacherSchedulePage').then((m) => ({ default: m.TeacherSchedulePage }))
);
const TeacherAttendancePage = lazy(() =>
  import('./pages/teacher/attendance/TeacherAttendancePage').then((m) => ({ default: m.TeacherAttendancePage }))
);
const TeacherGradebookPage = lazy(() =>
  import('./pages/teacher/gradebook/TeacherGradebookPage').then((m) => ({ default: m.TeacherGradebookPage }))
);
const TeacherStudentsPage = lazy(() =>
  import('./pages/teacher/students/TeacherStudentsPage').then((m) => ({ default: m.TeacherStudentsPage }))
);
const TeacherCommunicationsPage = lazy(() =>
  import('./pages/teacher/communications/TeacherCommunicationsPage').then((m) => ({ default: m.TeacherCommunicationsPage }))
);
const TeacherAssignmentsPage = lazy(() =>
  import('./pages/teacher/assignments/TeacherAssignmentsPage').then((m) => ({ default: m.TeacherAssignmentsPage }))
);
const TeacherLogbookPage = lazy(() =>
  import('./pages/teacher/logbook/TeacherLogbookPage').then((m) => ({ default: m.TeacherLogbookPage }))
);
const TeacherAtRiskPage = lazy(() =>
  import('./pages/teacher/atRisk/TeacherAtRiskPage').then((m) => ({ default: m.TeacherAtRiskPage }))
);
const TeacherAnalyticsPage = lazy(() =>
  import('./pages/teacher/analytics/TeacherAnalyticsPage').then((m) => ({ default: m.TeacherAnalyticsPage }))
);
const TeacherAdvancedToolsPage = lazy(() =>
  import('./pages/teacher/advanced/TeacherAdvancedToolsPage').then((m) => ({ default: m.TeacherAdvancedToolsPage }))
);
const TenantSignupPage = lazy(() => import('./pages/TenantSignupPage').then((m) => ({ default: m.TenantSignupPage })));
const VerifySignupEmailPage = lazy(() => import('./pages/VerifySignupEmailPage').then((m) => ({ default: m.VerifySignupEmailPage })));

function PageLoader() {
  return (
    <div className="p-6 max-w-4xl mx-auto">
      <CardSkeleton rows={4} />
    </div>
  );
}

function RootLocaleRedirect() {
  const location = useLocation();
  const locale = getStoredLocale();
  const suffix = location.pathname === '/' ? '' : location.pathname;
  return <Navigate to={`/${locale}${suffix}${location.search}`} replace />;
}

function LoginRoute() {
  const { user } = useAuth();
  const { to } = useLocale();
  return user ? <Navigate to={to(defaultRouteForRole(user.role))} replace /> : <LoginPage />;
}

function AuthenticatedShell() {
  const { user } = useAuth();
  const { to } = useLocale();
  return user ? <Layout /> : <Navigate to={to('/login')} replace />;
}

export function App() {
  return (
    <Suspense fallback={<PageLoader />}>
      <Routes>
        <Route path="/" element={<RootLocaleRedirect />} />
        <Route path="/signup" element={<Navigate to={buildLocalePath(getStoredLocale(), '/signup')} replace />} />
        <Route path="/terms" element={<Navigate to={buildLocalePath(getStoredLocale(), '/terms')} replace />} />
        <Route path="/privacy" element={<Navigate to={buildLocalePath(getStoredLocale(), '/privacy')} replace />} />
        <Route path="/billing-terms" element={<Navigate to={buildLocalePath(getStoredLocale(), '/billing-terms')} replace />} />
        <Route path="/dpa" element={<Navigate to={buildLocalePath(getStoredLocale(), '/dpa')} replace />} />
        <Route path="/cookies" element={<Navigate to={buildLocalePath(getStoredLocale(), '/cookies')} replace />} />
        <Route path="/status" element={<Navigate to={buildLocalePath(getStoredLocale(), '/status')} replace />} />
        <Route path="/unsubscribe" element={<RootLocaleRedirect />} />
        <Route path="/verify/:code" element={<VerifyCertificatePage />} />
        <Route path="/t/:tenantSlug/:lang" element={<LocaleWrapper />}>
          <Route path="login" element={<LoginRoute />} />
          <Route path="register" element={<RegisterPage />} />
          <Route path="verify-email" element={<VerifyEmailPage />} />
          <Route path="accept-invite" element={<AcceptInvitePage />} />
          <Route path="forgot-password" element={<ForgotPasswordPage />} />
          <Route path="reset-password" element={<ResetPasswordPage />} />
          <Route path="verify/:code" element={<VerifyCertificatePage />} />
        </Route>

        <Route path="/:lang" element={<LocaleWrapper />}>
          <Route index element={<LandingPage />} />
          <Route path="login" element={<LoginRoute />} />
          <Route path="signup" element={<TenantSignupPage />} />
          <Route path="signup/verify-email" element={<VerifySignupEmailPage />} />
          <Route path="terms" element={<LegalPage docKey="terms" />} />
          <Route path="privacy" element={<LegalPage docKey="privacy" />} />
          <Route path="billing-terms" element={<LegalPage docKey="billing-terms" />} />
          <Route path="dpa" element={<LegalPage docKey="dpa" />} />
          <Route path="cookies" element={<LegalPage docKey="cookies" />} />
          <Route path="status" element={<PublicStatusPage />} />
          <Route path="register" element={<RegisterPage />} />
          <Route path="verify-email" element={<VerifyEmailPage />} />
          <Route path="accept-invite" element={<AcceptInvitePage />} />
          <Route path="forgot-password" element={<ForgotPasswordPage />} />
          <Route path="reset-password" element={<ResetPasswordPage />} />
          <Route path="verify/:code" element={<VerifyCertificatePage />} />
          <Route path="admission/:slug" element={<AdmissionPage />} />
          <Route path="placement/:slug" element={<PlacementPage />} />
          <Route path="unsubscribe" element={<UnsubscribePage />} />

          {/* Focused Exam Taking Mode (no distracting sidebar/top-nav) */}
          <Route
            path="student/attempts/:attemptId"
            element={
              <RoleGuard allowedRoles={['Student']}>
                <TakeExamPage />
              </RoleGuard>
            }
          />

          <Route element={<AuthenticatedShell />}>
            {/* Student */}
            <Route
              path="student"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentDashboardPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/exams"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentExamsPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/exams/:examId/prepare"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentExamLobbyPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/invoices"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentInvoicesPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/schedule"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentSchedulePage />
                </RoleGuard>
              }
            />
            <Route
              path="student/assignments"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentAssignmentsPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/materials"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentMaterialsPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/results"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentResultsPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/practice"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentPracticePage />
                </RoleGuard>
              }
            />
            <Route
              path="student/certificates"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentCertificatesPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/notifications"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentNotificationsPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/help"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentHelpPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/attempts/:attemptId/result"
              element={
                <RoleGuard allowedRoles={['Student', 'Teacher', 'Admin']}>
                  <AttemptResultPage />
                </RoleGuard>
              }
            />

            {/* Teacher */}
            <Route
              path="teacher"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherDashboardPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/questions"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherQuestionsPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/exams"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherExamsPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/grading"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherGradingPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/schedule"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherSchedulePage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/attendance"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherAttendancePage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/gradebook"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherGradebookPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/assignments"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherAssignmentsPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/logbook"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherLogbookPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/students"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherStudentsPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/at-risk"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherAtRiskPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/communications"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherCommunicationsPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/analytics"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherAnalyticsPage />
                </RoleGuard>
              }
            />
            <Route
              path="teacher/advanced"
              element={
                <RoleGuard allowedRoles={['Teacher', 'Admin']}>
                  <TeacherAdvancedToolsPage />
                </RoleGuard>
              }
            />

            {/* SuperAdmin Platform */}
            <Route
              path="platform"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformDashboardPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/tenants"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformTenantsPage initialTab="tenants" />
                </RoleGuard>
              }
            />
            <Route
              path="platform/tenants/:id"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformTenantDetailPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/signups"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformTenantsPage initialTab="signups" />
                </RoleGuard>
              }
            />
            <Route
              path="platform/billing"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformTenantsPage initialTab="billing" />
                </RoleGuard>
              }
            />
            <Route
              path="platform/plans"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformPlansPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/coupons"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformCouponsPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/system"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformSystemHealthPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/ai"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformAiMonitoringPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/announcements"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformAnnouncementsMaintenancePage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/data-queue"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformDataQueuePage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/admins"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformAdminsPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/security"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformSecurityCenterPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/legal"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformLegalConsentPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/audit-logs"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformTenantsPage initialTab="audit" />
                </RoleGuard>
              }
            />
            <Route
              path="platform/settings"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformSettingsPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/partners"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformPartnersAndCohortsPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/support"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformSupportInboxPage />
                </RoleGuard>
              }
            />
            <Route
              path="platform/domains"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformDomainsAndBackupsPage />
                </RoleGuard>
              }
            />

            {/* Admin */}
            <Route
              path="admin"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminDashboardPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/users"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminUsersPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/approvals"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminApprovalsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/classes"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminClassesPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/invoices"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminInvoicesPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/audit-logs"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminAuditLogsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/support"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminSupportPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/settings"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminTenantSettingsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/billing"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminBillingPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/recycle-bin"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminAuditLogsPage initialTab="recycle" />
                </RoleGuard>
              }
            />
            <Route
              path="admin/reports"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminReportsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/invitations"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminInvitationsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/catalog"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminCatalogPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/schedule"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminSchedulePage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/coupons"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminCouponsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/aging"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminAgingPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/payroll"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminPayrollPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/ledger"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminLedgerPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/announcements"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminAnnouncementsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/security"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminTenantSettingsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/data-export"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminDataExportPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/enrollment-requests"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminEnrollmentRequestsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/cash-book"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminCashBookPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/quality"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminQualityPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/parent-care"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminParentCarePage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/leads"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminLeadsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/staff-permissions"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminStaffPermissionsPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/branches"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminBranchesPage />
                </RoleGuard>
              }
            />
            <Route
              path="admin/recurring-billing"
              element={
                <RoleGuard allowedRoles={['Admin']}>
                  <AdminRecurringBillingPage />
                </RoleGuard>
              }
            />

            {/* Parent */}
            <Route
              path="parent"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentDashboardPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/children"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentChildrenPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/schedule"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentSchedulePage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/attendance"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentAttendancePage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/leave-requests"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentLeaveRequestsPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/learning"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentLearningPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/results"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentResultsPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/report-cards"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentReportCardsPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/contact-book"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentContactBookPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/notifications"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentNotificationsPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/messages"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentMessagesPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/conferences"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentConferencesPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/enrollment"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentEnrollmentPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/center"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentCenterPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/invoices"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentInvoicesPage />
                </RoleGuard>
              }
            />

            {/* Common */}
            <Route
              path="ai"
              element={
                <RoleGuard allowedRoles={['Admin', 'Teacher', 'Student']}>
                  <AiAssistantPage />
                </RoleGuard>
              }
            />
            <Route
              path="classes/workspace"
              element={
                <RoleGuard allowedRoles={['Admin', 'Teacher', 'Student']}>
                  <ClassWorkspaceRedirect />
                </RoleGuard>
              }
            />
            <Route
              path="classes/:classId"
              element={
                <RoleGuard allowedRoles={['Admin', 'Teacher', 'Student']}>
                  <ClassWorkspacePage />
                </RoleGuard>
              }
            />
            <Route
              path="student/todo"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentTodoPage />
                </RoleGuard>
              }
            />
            <Route
              path="student/courses"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <StudentCoursesPage />
                </RoleGuard>
              }
            />
            <Route
              path="parent/courses/:studentId/:classId"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <ParentCoursePage />
                </RoleGuard>
              }
            />
            <Route path="whats-new" element={<ReleaseNotesPage />} />
            <Route path="profile" element={<ProfilePage />} />

            {/* Dev-only Design System showcase */}
            {import.meta.env.DEV && <Route path="design-system" element={<DesignSystemPage />} />}
          </Route>

          <Route path="*" element={<Navigate to={buildLocalePath(getStoredLocale(), '/')} replace />} />
        </Route>

        {/* Legacy unprefixed URLs automatically redirect to /:lang/... */}
        <Route path="*" element={<RootLocaleRedirect />} />
      </Routes>
    </Suspense>
  );
}
