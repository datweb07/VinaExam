import { AlertCircle, CheckCircle2, Clock } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router-dom';
import { Button, Card } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';

export function VerifySignupEmailPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const [searchParams] = useSearchParams();
  const token = searchParams.get('token') ?? '';

  const [status, setStatus] = useState<'loading' | 'pending' | 'approved' | 'error'>('loading');
  const [message, setMessage] = useState('');
  const [inviteLink, setInviteLink] = useState<string | null>(null);

  useEffect(() => {
    if (!token) {
      setStatus('error');
      setMessage(isEn ? 'Missing verification token.' : 'Thiếu mã xác thực trong đường dẫn.');
      return;
    }

    let cancelled = false;
    api
      .post<{ resultingStatus: string; message: string; adminInviteLink?: string | null }>('/signup/verify-email', {
        token,
        publicBaseUrl: window.location.origin,
      })
      .then(({ data }) => {
        if (cancelled) return;
        setMessage(data.message);
        if (data.adminInviteLink) setInviteLink(data.adminInviteLink);
        setStatus(data.resultingStatus === 'Approved' ? 'approved' : 'pending');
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
      <Card padding="lg" className="w-full max-w-[460px] text-center space-y-4">
        {status === 'loading' && (
          <p className="text-ds-sm text-fg-secondary">
            {isEn ? 'Verifying your application email...' : 'Đang xác thực email đăng ký trung tâm...'}
          </p>
        )}
        {status === 'pending' && (
          <>
            <Clock className="h-10 w-10 text-warning mx-auto" />
            <h1 className="text-ds-xl font-semibold">
              {isEn ? 'Application Received!' : 'Đã tiếp nhận yêu cầu!'}
            </h1>
            <p className="text-ds-sm text-fg-secondary">{message}</p>
          </>
        )}
        {status === 'approved' && (
          <>
            <CheckCircle2 className="h-10 w-10 text-success mx-auto" />
            <h1 className="text-ds-xl font-semibold">
              {isEn ? 'Organization Provisioned!' : 'Trung tâm đã được kích hoạt!'}
            </h1>
            <p className="text-ds-sm text-fg-secondary">{message}</p>
            {inviteLink && (
              <a href={inviteLink} className="block text-ds-xs font-mono text-info break-all hover:underline">
                {inviteLink}
              </a>
            )}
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
