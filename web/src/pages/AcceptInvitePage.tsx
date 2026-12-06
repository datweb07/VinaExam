import { AlertCircle, CheckCircle2, GraduationCap } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { defaultRouteForRole } from '../components/RoleGuard';
import { Button, Card, Input } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage, setStoredAuth } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { AuthResponse } from '../lib/types';

export function AcceptInvitePage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const { updateUser } = useAuth();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const token = searchParams.get('token') ?? '';

  const [fullName, setFullName] = useState('');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (!token) {
      setError(isEn ? 'Invitation token is missing.' : 'Thiếu mã lời mời trong đường dẫn.');
      return;
    }
    if (password !== confirmPassword) {
      setError(isEn ? 'Passwords do not match.' : 'Mật khẩu xác nhận không khớp.');
      return;
    }

    setError(null);
    setLoading(true);
    try {
      const { data } = await api.post<AuthResponse>('/onboarding/invitations/accept', {
        token,
        fullName: fullName.trim() || null,
        password,
      });
      setStoredAuth(data);
      updateUser(data.user);
      navigate(to(defaultRouteForRole(data.user.role)), { replace: true });
    } catch (err) {
      setError(extractErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="min-h-screen flex items-center justify-center bg-surface/50 p-4 text-fg">
      <Card padding="lg" className="w-full max-w-[440px]">
        <div className="flex flex-col items-center text-center">
          <span className="flex h-11 w-11 items-center justify-center rounded-xl bg-primary text-primary-fg">
            <GraduationCap className="h-5 w-5" aria-hidden="true" />
          </span>
          <h1 className="mt-4 text-ds-xl font-semibold text-fg">
            {isEn ? 'Accept Invitation' : 'Chấp nhận lời mời'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Set your password to activate your account immediately.'
              : 'Đặt mật khẩu để kích hoạt tài khoản và vào hệ thống ngay.'}
          </p>
        </div>

        {!token ? (
          <div className="mt-6 rounded-control bg-danger-bg p-3.5 text-ds-sm text-danger flex items-start gap-2">
            <AlertCircle className="h-4 w-4 mt-0.5 shrink-0" />
            <span>{isEn ? 'Invalid or missing invitation link.' : 'Đường dẫn lời mời không hợp lệ hoặc bị thiếu token.'}</span>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className="mt-6 space-y-4">
            <Input
              label={isEn ? 'Full name (optional)' : 'Họ và tên (tùy chọn)'}
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              placeholder={isEn ? 'Leave blank to keep invited name' : 'Để trống để giữ tên trong thư mời'}
            />
            <Input
              label={isEn ? 'New password' : 'Mật khẩu mới'}
              type="password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              hint={isEn ? 'Min 8 chars, upper, lower & digit' : 'Tối thiểu 8 ký tự, gồm chữ hoa, chữ thường và số'}
            />
            <Input
              label={isEn ? 'Confirm password' : 'Xác nhận mật khẩu'}
              type="password"
              required
              value={confirmPassword}
              onChange={(e) => setConfirmPassword(e.target.value)}
            />

            {error && (
              <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger flex items-start gap-2">
                <AlertCircle className="h-4 w-4 mt-0.5 shrink-0" />
                <span>{error}</span>
              </div>
            )}

            <Button type="submit" className="w-full" loading={loading} leftIcon={<CheckCircle2 className="h-4 w-4" />}>
              {isEn ? 'Activate Account & Sign In' : 'Kích hoạt tài khoản & Đăng nhập'}
            </Button>
          </form>
        )}

        <div className="mt-4 text-center">
          <Link to={to('/login')} className="text-ds-sm text-info hover:underline">
            {isEn ? 'Back to Sign In' : 'Quay lại Đăng nhập'}
          </Link>
        </div>
      </Card>
    </div>
  );
}
