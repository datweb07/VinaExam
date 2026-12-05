import { Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { Layout } from './components/Layout';
import { LocaleWrapper } from './components/LocaleWrapper';
import { defaultRouteForRole, RoleGuard } from './components/RoleGuard';
import { buildLocalePath, getStoredLocale } from './i18n';
import { useLocale } from './i18n/useLocale';
import { useAuth } from './lib/auth';
import { AdminAuditLogsPage } from './pages/AdminAuditLogsPage';
import { AdminClassesPage } from './pages/AdminClassesPage';
import { AdminDashboardPage } from './pages/AdminDashboardPage';
import { AdminInvoicesPage } from './pages/AdminInvoicesPage';
import { AdminUsersPage } from './pages/AdminUsersPage';
import { AttemptResultPage } from './pages/AttemptResultPage';
import { ClassWorkspacePage } from './pages/ClassWorkspacePage';
import { DesignSystemPage } from './pages/DesignSystemPage';
import { ForgotPasswordPage } from './pages/ForgotPasswordPage';
import { LoginPage } from './pages/LoginPage';
import { ParentDashboardPage } from './pages/ParentDashboardPage';
import { ProfilePage } from './pages/ProfilePage';
import { ResetPasswordPage } from './pages/ResetPasswordPage';
import { StudentDashboardPage } from './pages/StudentDashboardPage';
import { StudentExamsPage } from './pages/StudentExamsPage';
import { TakeExamPage } from './pages/TakeExamPage';
import { TeacherDashboardPage } from './pages/TeacherDashboardPage';
import { TeacherExamsPage } from './pages/TeacherExamsPage';
import { TeacherGradingPage } from './pages/TeacherGradingPage';
import { TeacherQuestionsPage } from './pages/TeacherQuestionsPage';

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

function RoleIndexRedirect() {
  const { user } = useAuth();
  const { to } = useLocale();
  return <Navigate to={to(user ? defaultRouteForRole(user.role) : '/login')} replace />;
}

export function App() {
  return (
    <Routes>
      <Route path="/" element={<RootLocaleRedirect />} />

      <Route path="/:lang" element={<LocaleWrapper />}>
        <Route path="login" element={<LoginRoute />} />
        <Route path="forgot-password" element={<ForgotPasswordPage />} />
        <Route path="reset-password" element={<ResetPasswordPage />} />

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
          <Route index element={<RoleIndexRedirect />} />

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
  );
}
