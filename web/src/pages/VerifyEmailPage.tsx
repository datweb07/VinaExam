import { AlertCircle, CheckCircle2, Clock } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router-dom';
import { Button, Card } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';

export function VerifyEmailPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const [searchParams] = useSearchParams();
  const token = searchParams.get('token') ?? '';

  const [status, setStatus] = useState<'loading' | 'active' | 'pending' | 'error'>('loading');
  const [message, setMessage] = useState('');

  useEffect(() => {
    if (!token) {
      setStatus('error');
      setMessage(isEn ? 'Verification token is missing.' : 'Thiếu mã xác thực trong đường dẫn.');
      return;
    }

    let cancelled = false;
    api
      .post<{ resultingStatus: string; message: string }>('/registration/verify-email', {
        token,
        publicBaseUrl: window.location.origin,
      })
      .then(({ data }) => {
        if (cancelled) return;
        setMessage(data.message);
        setStatus(data.resultingStatus === 'Active' ? 'active' : 'pending');
      })
      .catch((err) => {
        if (cancelled) return;
        setStatus('error');
        setMessage(extractErrorMessage(err));
      });

    return () => {
      cancelled = true;
    };
  }, [token, isEn]);

  return (
    <div className="min-h-screen flex items-center justify-center bg-surface/50 p-4 text-fg">
      <Card padding="lg" className="w-full max-w-[440px] text-center space-y-4">
        {status === 'loading' && (
          <p className="text-ds-sm text-fg-secondary">
            {isEn ? 'Verifying your email address...' : 'Đang xác thực địa chỉ email...'}
          </p>
        )}
        {status === 'active' && (
          <>
            <CheckCircle2 className="h-10 w-10 text-success mx-auto" />
            <h1 className="text-ds-xl font-semibold">{isEn ? 'Email Verified!' : 'Xác thực thành công!'}</h1>
            <p className="text-ds-sm text-fg-secondary">{message}</p>
          </>
        )}
        {status === 'pending' && (
          <>
            <Clock className="h-10 w-10 text-warning mx-auto" />
            <h1 className="text-ds-xl font-semibold">
              {isEn ? 'Awaiting Approval' : 'Đang chờ quản trị viên duyệt'}
            </h1>
            <p className="text-ds-sm text-fg-secondary">{message}</p>
          </>
        )}
        {status === 'error' && (
          <>
            <AlertCircle className="h-10 w-10 text-danger mx-auto" />
            <h1 className="text-ds-xl font-semibold">{isEn ? 'Verification Failed' : 'Xác thực thất bại'}</h1>
            <p className="text-ds-sm text-danger">{message}</p>
          </>
        )}

        <div className="pt-2">
          <Link to={to('/login')}>
            <Button className="w-full">{isEn ? 'Go to Sign In' : 'Đi tới Đăng nhập'}</Button>
          </Link>
        </div>
      </Card>
    </div>
  );
}
