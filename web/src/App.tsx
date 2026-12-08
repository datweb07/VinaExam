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
const AiAssistantPage = lazy(() => import('./pages/AiAssistantPage').then((m) => ({ default: m.AiAssistantPage })));
const AttemptResultPage = lazy(() => import('./pages/AttemptResultPage').then((m) => ({ default: m.AttemptResultPage })));
const ClassWorkspacePage = lazy(() => import('./pages/ClassWorkspacePage').then((m) => ({ default: m.ClassWorkspacePage })));
const DesignSystemPage = lazy(() => import('./pages/DesignSystemPage').then((m) => ({ default: m.DesignSystemPage })));
const ForgotPasswordPage = lazy(() => import('./pages/ForgotPasswordPage').then((m) => ({ default: m.ForgotPasswordPage })));
const LandingPage = lazy(() => import('./pages/LandingPage').then((m) => ({ default: m.LandingPage })));
const LegalPage = lazy(() => import('./pages/LegalPage').then((m) => ({ default: m.LegalPage })));
const LoginPage = lazy(() => import('./pages/LoginPage').then((m) => ({ default: m.LoginPage })));
const ParentDashboardPage = lazy(() => import('./pages/ParentDashboardPage').then((m) => ({ default: m.ParentDashboardPage })));
const PlatformTenantsPage = lazy(() => import('./pages/PlatformTenantsPage').then((m) => ({ default: m.PlatformTenantsPage })));
const ProfilePage = lazy(() => import('./pages/ProfilePage').then((m) => ({ default: m.ProfilePage })));
const RegisterPage = lazy(() => import('./pages/RegisterPage').then((m) => ({ default: m.RegisterPage })));
const ResetPasswordPage = lazy(() => import('./pages/ResetPasswordPage').then((m) => ({ default: m.ResetPasswordPage })));
const VerifyEmailPage = lazy(() => import('./pages/VerifyEmailPage').then((m) => ({ default: m.VerifyEmailPage })));
const VerifyCertificatePage = lazy(() => import('./pages/VerifyCertificatePage').then((m) => ({ default: m.VerifyCertificatePage })));
const StudentDashboardPage = lazy(() => import('./pages/StudentDashboardPage').then((m) => ({ default: m.StudentDashboardPage })));
const StudentExamsPage = lazy(() => import('./pages/StudentExamsPage').then((m) => ({ default: m.StudentExamsPage })));
const TakeExamPage = lazy(() => import('./pages/TakeExamPage').then((m) => ({ default: m.TakeExamPage })));
const TeacherDashboardPage = lazy(() => import('./pages/TeacherDashboardPage').then((m) => ({ default: m.TeacherDashboardPage })));
const TeacherExamsPage = lazy(() => import('./pages/TeacherExamsPage').then((m) => ({ default: m.TeacherExamsPage })));
const TeacherGradingPage = lazy(() => import('./pages/TeacherGradingPage').then((m) => ({ default: m.TeacherGradingPage })));
const TeacherQuestionsPage = lazy(() => import('./pages/TeacherQuestionsPage').then((m) => ({ default: m.TeacherQuestionsPage })));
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
          <Route path="register" element={<RegisterPage />} />
          <Route path="verify-email" element={<VerifyEmailPage />} />
          <Route path="accept-invite" element={<AcceptInvitePage />} />
          <Route path="forgot-password" element={<ForgotPasswordPage />} />
          <Route path="reset-password" element={<ResetPasswordPage />} />
          <Route path="verify/:code" element={<VerifyCertificatePage />} />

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
              path="student/invoices"
              element={
                <RoleGuard allowedRoles={['Student']}>
                  <AdminInvoicesPage />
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

            {/* SuperAdmin Platform */}
            <Route
              path="platform/tenants"
              element={
                <RoleGuard allowedRoles={['SuperAdmin']}>
                  <PlatformTenantsPage />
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
              path="parent/invoices"
              element={
                <RoleGuard allowedRoles={['Parent']}>
                  <AdminInvoicesPage />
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
                  <ClassWorkspacePage />
                </RoleGuard>
              }
            />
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
