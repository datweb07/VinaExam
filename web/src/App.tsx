import { Navigate, Route, Routes } from 'react-router-dom';
import { Layout } from './components/Layout';
import { useAuth } from './lib/auth';
import { AdminClassesPage } from './pages/AdminClassesPage';
import { AdminInvoicesPage } from './pages/AdminInvoicesPage';
import { AttemptResultPage } from './pages/AttemptResultPage';
import { defaultRouteForRole, LoginPage } from './pages/LoginPage';
import { ParentDashboardPage } from './pages/ParentDashboardPage';
import { StudentExamsPage } from './pages/StudentExamsPage';
import { TakeExamPage } from './pages/TakeExamPage';
import { TeacherExamsPage } from './pages/TeacherExamsPage';
import { TeacherQuestionsPage } from './pages/TeacherQuestionsPage';

export function App() {
  const { user } = useAuth();

  return (
    <Routes>
      <Route path="/login" element={user ? <Navigate to={defaultRouteForRole(user.role)} replace /> : <LoginPage />} />
      <Route element={user ? <Layout /> : <Navigate to="/login" replace />}>
        <Route path="/" element={<Navigate to={user ? defaultRouteForRole(user.role) : '/login'} replace />} />
        <Route path="/student/exams" element={<StudentExamsPage />} />
        <Route path="/student/attempts/:attemptId" element={<TakeExamPage />} />
        <Route path="/student/attempts/:attemptId/result" element={<AttemptResultPage />} />
        <Route path="/teacher/questions" element={<TeacherQuestionsPage />} />
        <Route path="/teacher/exams" element={<TeacherExamsPage />} />
        <Route path="/admin/classes" element={<AdminClassesPage />} />
        <Route path="/admin/invoices" element={<AdminInvoicesPage />} />
        <Route path="/parent" element={<ParentDashboardPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
