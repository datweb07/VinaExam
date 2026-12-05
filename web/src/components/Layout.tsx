import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../lib/auth';

export function Layout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  async function handleLogout() {
    await logout();
    navigate('/login');
  }

  const navLinkClass = ({ isActive }: { isActive: boolean }) =>
    `px-3 py-1.5 rounded-md text-sm font-medium transition ${
      isActive ? 'bg-indigo-600 text-white' : 'text-slate-600 hover:bg-slate-100'
    }`;

  return (
    <div className="min-h-screen flex flex-col">
      <header className="bg-white border-b border-slate-200 sticky top-0 z-10">
        <div className="max-w-6xl mx-auto px-4 h-14 flex items-center justify-between gap-4">
          <div className="flex items-center gap-6">
            <Link to="/" className="font-bold text-indigo-700 text-lg tracking-tight">
              VinaExam
            </Link>
            <nav className="flex items-center gap-1">
              {user?.role === 'Student' && (
                <NavLink to="/student/exams" className={navLinkClass}>
                  Kỳ thi
                </NavLink>
              )}
              {(user?.role === 'Teacher' || user?.role === 'Admin') && (
                <>
                  <NavLink to="/teacher/questions" className={navLinkClass}>
                    Ngân hàng câu hỏi
                  </NavLink>
                  <NavLink to="/teacher/exams" className={navLinkClass}>
                    Kỳ thi &amp; Thống kê
                  </NavLink>
                </>
              )}
              {user?.role === 'Admin' && (
                <>
                  <NavLink to="/admin/classes" className={navLinkClass}>
                    Lớp &amp; Lịch học
                  </NavLink>
                  <NavLink to="/admin/invoices" className={navLinkClass}>
                    Học phí &amp; VietQR
                  </NavLink>
                </>
              )}
              {user?.role === 'Parent' && (
                <NavLink to="/parent" className={navLinkClass}>
                  Theo dõi con
                </NavLink>
              )}
            </nav>
          </div>
          {user && (
            <div className="flex items-center gap-3 text-sm">
              <div className="hidden sm:block text-right">
                <div className="font-medium text-slate-800">{user.fullName}</div>
                <div className="text-xs text-slate-500">{user.role}</div>
              </div>
              <button
                onClick={handleLogout}
                className="px-3 py-1.5 rounded-md border border-slate-300 text-slate-700 hover:bg-slate-100"
              >
                Đăng xuất
              </button>
            </div>
          )}
        </div>
      </header>
      <main className="flex-1 max-w-6xl w-full mx-auto px-4 py-6">
        <Outlet />
      </main>
    </div>
  );
}
