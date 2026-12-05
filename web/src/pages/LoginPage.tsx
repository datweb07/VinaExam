import { FormEvent, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { UserRole } from '../lib/types';

const DEMO_ACCOUNTS: Array<{ label: string; role: UserRole; email: string; password: string }> = [
  { label: 'Học sinh', role: 'Student', email: 'student@vinaexam.vn', password: 'Student@123' },
  { label: 'Giáo viên', role: 'Teacher', email: 'teacher@vinaexam.vn', password: 'Teacher@123' },
  { label: 'Admin', role: 'Admin', email: 'admin@vinaexam.vn', password: 'Admin@123' },
  { label: 'Phụ huynh', role: 'Parent', email: 'parent@vinaexam.vn', password: 'Parent@123' },
];

export function defaultRouteForRole(role: UserRole): string {
  switch (role) {
    case 'Student':
      return '/student/exams';
    case 'Teacher':
      return '/teacher/exams';
    case 'Admin':
      return '/admin/classes';
    case 'Parent':
      return '/parent';
  }
}

export function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const [email, setEmail] = useState('student@vinaexam.vn');
  const [password, setPassword] = useState('Student@123');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      const user = await login(email, password);
      navigate(defaultRouteForRole(user.role), { replace: true });
    } catch (err) {
      setError(extractErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="min-h-screen flex items-center justify-center p-4 bg-slate-100">
      <div className="w-full max-w-md bg-white rounded-xl shadow-sm border border-slate-200 p-6">
        <h1 className="text-2xl font-bold text-indigo-700">VinaExam</h1>
        <p className="text-sm text-slate-500 mt-1">Hệ thống thi trắc nghiệm online &amp; Mini LMS</p>

        <form onSubmit={handleSubmit} className="mt-6 space-y-4">
          <div>
            <label className="block text-sm font-medium text-slate-700">Email</label>
            <input
              type="email"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className="mt-1 w-full rounded-md border border-slate-300 px-3 py-2 text-sm focus:border-indigo-500 focus:outline-none"
            />
          </div>
          <div>
            <label className="block text-sm font-medium text-slate-700">Mật khẩu</label>
            <input
              type="password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="mt-1 w-full rounded-md border border-slate-300 px-3 py-2 text-sm focus:border-indigo-500 focus:outline-none"
            />
          </div>

          {error && (
            <div className="rounded-md bg-red-50 border border-red-200 p-3 text-sm text-red-700">{error}</div>
          )}

          <button
            type="submit"
            disabled={loading}
            className="w-full rounded-md bg-indigo-600 text-white py-2 text-sm font-medium hover:bg-indigo-700 disabled:opacity-50"
          >
            {loading ? 'Đang đăng nhập...' : 'Đăng nhập'}
          </button>
        </form>

        <div className="mt-6 pt-4 border-t border-slate-200">
          <div className="text-xs font-medium text-slate-500 uppercase mb-2">Điền nhanh tài khoản demo</div>
          <div className="grid grid-cols-2 gap-2">
            {DEMO_ACCOUNTS.map((acc) => (
              <button
                key={acc.role}
                type="button"
                onClick={() => {
                  setEmail(acc.email);
                  setPassword(acc.password);
                }}
                className="text-left px-3 py-2 rounded-md border border-slate-200 hover:bg-indigo-50 hover:border-indigo-300 text-xs"
              >
                <div className="font-semibold text-slate-800">{acc.label}</div>
                <div className="text-slate-500 truncate">{acc.email}</div>
              </button>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
