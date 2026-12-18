import { ArrowLeft, CheckCircle2, Mail } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { MaintenanceAuthGate, MaintenanceBanner, useActiveMaintenance } from '../components/MaintenanceBanner';
import { Button, Card, Input } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';

export function ForgotPasswordPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();

  const [email, setEmail] = useState('');
  const [loading, setLoading] = useState(false);
  const [sent, setSent] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [bypassMaintenanceGate, setBypassMaintenanceGate] = useState(false);
  const activeMaintenance = useActiveMaintenance();

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (loading || !email.trim()) return;
    setLoading(true);
    setError(null);
    try {
      const resetBaseUrl = `${window.location.origin}/${locale}/reset-password`;
      await api.post('/auth/forgot-password', { email: email.trim(), resetBaseUrl });
      setSent(true);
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
          <img src="/logo/logo-2-icon.png" alt="VinaExam" width="44" height="44" className="h-11 w-11 rounded-xl object-contain p-1" />
          <h1 className="mt-4 text-ds-xl font-semibold text-fg">{t('auth.forgotTitle')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('auth.forgotSubtitle')}</p>
        </div>

        {activeMaintenance && !bypassMaintenanceGate ? (
          <MaintenanceAuthGate
            maintenance={activeMaintenance}
            continueLabel={locale === 'en' ? 'Continue' : 'Tiếp tục'}
            noteVi="Chức năng đặt lại mật khẩu có thể tạm gián đoạn trong lúc hệ thống bảo trì."
            noteEn="Password reset may be temporarily unavailable while maintenance is in progress."
            onContinue={() => setBypassMaintenanceGate(true)}
          />
        ) : sent ? (
          <div className="mt-6 space-y-4">
            <div className="flex items-start gap-2.5 rounded-control border border-success/30 bg-success-bg p-3.5 text-ds-sm text-success">
              <CheckCircle2 className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
              <span>{t('auth.resetLinkSent')}</span>
            </div>
            <Link to={to('/login')} className="block">
              <Button variant="secondary" className="w-full" leftIcon={<ArrowLeft className="h-4 w-4" />}>
                {t('auth.backToLogin')}
              </Button>
            </Link>
          </div>
        ) : (
          <>
            <div className="mt-4">
              <MaintenanceBanner variant="card" />
            </div>
            <form onSubmit={handleSubmit} className="mt-4 space-y-4">
            <Input
              label={t('auth.email')}
              type="email"
              required
              autoComplete="email"
              placeholder={t('auth.emailPlaceholder')}
              leftIcon={<Mail className="h-4 w-4" />}
              value={email}
              onChange={(e) => setEmail(e.target.value)}
            />
            {error && (
              <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">
                {error}
              </div>
            )}
            <Button type="submit" loading={loading} className="w-full">
              {t('auth.sendResetLink')}
            </Button>
            <div className="text-center pt-1">
              <Link to={to('/login')} className="text-ds-xs font-medium text-info hover:underline">
                {t('auth.backToLogin')}
              </Link>
            </div>
          </form>
          </>
        )}
      </Card>
    </div>
  );
}
