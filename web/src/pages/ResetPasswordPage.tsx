import { AlertCircle, ArrowLeft, CheckCircle2, KeyRound } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router-dom';
import { Button, Card, Input } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';

export function ResetPasswordPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const [searchParams] = useSearchParams();
  const token = searchParams.get('token') ?? '';

  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [loading, setLoading] = useState(false);
  const [done, setDone] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (loading) return;
    if (newPassword.length < 8) {
      setError(t('profile.passwordTooShort'));
      return;
    }
    if (newPassword !== confirmPassword) {
      setError(t('profile.passwordMismatch'));
      return;
    }

    setLoading(true);
    setError(null);
    try {
      await api.post('/auth/reset-password', { token, newPassword });
      setDone(true);
    } catch (err) {
      setError(extractErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="min-h-screen flex items-center justify-center bg-surface/50 p-4 text-fg">
      <Card padding="lg" className="w-full max-w-[420px]">
        <div className="flex flex-col items-center text-center">
          <span className="flex h-11 w-11 items-center justify-center rounded-xl bg-primary text-primary-fg">
            <KeyRound className="h-5 w-5" aria-hidden="true" />
          </span>
          <h1 className="mt-4 text-ds-xl font-semibold text-fg">{t('auth.resetTitle')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('auth.resetSubtitle')}</p>
        </div>

        {!token ? (
          <div className="mt-6 space-y-4">
            <div className="flex items-start gap-2.5 rounded-control bg-danger-bg p-3.5 text-ds-sm text-danger">
              <AlertCircle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
              <span>{t('auth.invalidResetLink')}</span>
            </div>
            <Link to={to('/login')} className="block">
              <Button variant="secondary" className="w-full" leftIcon={<ArrowLeft className="h-4 w-4" />}>
                {t('auth.backToLogin')}
              </Button>
            </Link>
          </div>
        ) : done ? (
          <div className="mt-6 space-y-4">
            <div className="flex items-start gap-2.5 rounded-control bg-success-bg p-3.5 text-ds-sm text-success">
              <CheckCircle2 className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
              <span>{t('auth.resetSuccess')}</span>
            </div>
            <Link to={to('/login')} className="block">
              <Button className="w-full">{t('auth.signInButton')}</Button>
            </Link>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className="mt-6 space-y-4">
            <Input
              label={t('profile.newPassword')}
              type="password"
              required
              hint={t('profile.passwordHint')}
              value={newPassword}
              onChange={(e) => setNewPassword(e.target.value)}
            />
            <Input
              label={t('profile.confirmPassword')}
              type="password"
              required
              value={confirmPassword}
              onChange={(e) => setConfirmPassword(e.target.value)}
            />
            {error && (
              <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">
                {error}
              </div>
            )}
            <Button type="submit" loading={loading} className="w-full">
              {t('auth.resetButton')}
            </Button>
          </form>
        )}
      </Card>
    </div>
  );
}
