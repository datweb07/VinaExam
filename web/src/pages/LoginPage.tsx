import { useQuery } from '@tanstack/react-query';
import { AlertCircle, Eye, EyeOff, Moon, Sun, Wrench } from 'lucide-react';
import { FormEvent, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { MaintenanceBanner, useActiveMaintenance } from '../components/MaintenanceBanner';
import { defaultRouteForRole } from '../components/RoleGuard';
import { Button, Card, IconButton, Input } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage, extractFieldErrors, resolveTenantSlugFromLocation } from '../lib/api';
import { useAuth } from '../lib/auth';
import { cn } from '../lib/cn';
import { GIS_SCRIPT_ID, GIS_SCRIPT_SRC, mapGoogleAuthError, shouldShowGoogleLogin } from '../lib/googleAuth';
import { applyTenantAccentColor } from '../lib/tenantBranding';
import { useTheme } from '../lib/theme';

declare global {
  interface Window { google?: { accounts: { id: { initialize: (options: Record<string, unknown>) => void; renderButton: (element: HTMLElement, options: Record<string, unknown>) => void } } } }
}

export function LoginPage() {
  const { login, loginWithGoogle } = useAuth();
  const { t } = useTranslation();
  const { locale, to, switchLocale } = useLocale();
  const { resolvedTheme, toggleTheme } = useTheme();
  const navigate = useNavigate();
  const { tenantSlug: routeTenantSlug } = useParams<{ tenantSlug?: string }>();

  const [tenantSlug, setTenantSlug] = useState(
    () => routeTenantSlug?.toLowerCase() || resolveTenantSlugFromLocation()
  );
  const [debouncedTenantSlug, setDebouncedTenantSlug] = useState(tenantSlug);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setDebouncedTenantSlug(tenantSlug.trim().toLowerCase());
    }, 350);
    return () => window.clearTimeout(timer);
  }, [tenantSlug]);

  const brandQuery = useQuery({
    queryKey: ['public-tenant', debouncedTenantSlug],
    queryFn: async () =>
      (await api.get<{ name: string; logoUrl?: string | null; accentColor?: string | null; allowSelfRegistration: boolean; googleLoginEnabled: boolean }>(
        `/tenants/public/${debouncedTenantSlug}`
      )).data,
    enabled: Boolean(debouncedTenantSlug.length >= 2 && debouncedTenantSlug !== 'platform'),
    retry: false,
  });

  useEffect(() => {
    applyTenantAccentColor(brandQuery.data?.accentColor);
  }, [brandQuery.data?.accentColor]);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [loading, setLoading] = useState(false);
  const [desiredRole, setDesiredRole] = useState('Student');
  const [acceptedTerms, setAcceptedTerms] = useState(false);
  const [googleNonceRetry, setGoogleNonceRetry] = useState(0);
  const [bypassMaintenanceGate, setBypassMaintenanceGate] = useState(false);
  const activeMaintenance = useActiveMaintenance();
  const googleUiRef = useRef({ desiredRole, acceptedTerms, tenantSlug, locale, resolvedTheme, loginWithGoogle, navigate, to });
  googleUiRef.current = { desiredRole, acceptedTerms, tenantSlug, locale, resolvedTheme, loginWithGoogle, navigate, to };
  const googleEnabled = shouldShowGoogleLogin({
    clientId: import.meta.env.VITE_GOOGLE_CLIENT_ID,
    tenantAllowsGoogle: brandQuery.data?.googleLoginEnabled,
    debouncedTenantSlug,
    currentTenantSlug: tenantSlug,
  });

  useEffect(() => {
    if (!googleEnabled) return;
    let cancelled = false;
    const tenantForGoogle = debouncedTenantSlug;
    let script = document.getElementById(GIS_SCRIPT_ID) as HTMLScriptElement | null;
    const initialize = () => {
      const target = document.getElementById('google-signin-button');
      if (cancelled || !target || !window.google) return;
      void api.post<{ nonce: string }>('/auth/google/nonce', { tenantSlug: tenantForGoogle })
        .then(({ data }) => {
          if (cancelled) return;
          window.google?.accounts.id.initialize({
            client_id: import.meta.env.VITE_GOOGLE_CLIENT_ID,
            nonce: data.nonce,
            ux_mode: 'popup',
            callback: async (response: { credential: string }) => {
              setLoading(true); setFormError(null);
              try {
                const ui = googleUiRef.current;
                const user = await ui.loginWithGoogle(response.credential, tenantForGoogle || 'default', ui.desiredRole, ui.acceptedTerms);
                ui.navigate(ui.to(defaultRouteForRole(user.role)), { replace: true });
              } catch (err) {
                const ui = googleUiRef.current;
                const responseData = (err as { response?: { data?: { errorCode?: string } } }).response?.data;
                const detail = extractErrorMessage(err);
                setFormError(mapGoogleAuthError(responseData?.errorCode, detail, ui.locale));
                // Re-issue a fresh one-time nonce so the user can retry immediately.
                setGoogleNonceRetry((n) => n + 1);
              } finally { setLoading(false); }
            },
          });
          target.replaceChildren();
          const ui = googleUiRef.current;
          window.google?.accounts.id.renderButton(target, { type: 'standard', theme: ui.resolvedTheme === 'dark' ? 'filled_black' : 'outline', size: 'large', text: 'signin_with', shape: 'rectangular', width: 340, locale: ui.locale });
        })
        .catch((err) => {
          if (!cancelled) setFormError(extractErrorMessage(err));
        });
    };
    if (window.google) initialize();
    else if (script) script.addEventListener('load', initialize, { once: true });
    else {
      script = document.createElement('script'); script.id = GIS_SCRIPT_ID;
      script.src = GIS_SCRIPT_SRC; script.async = true; script.defer = true;
      script.addEventListener('load', initialize, { once: true }); document.head.appendChild(script);
    }
    return () => { cancelled = true; script?.removeEventListener('load', initialize); };
  }, [googleEnabled, debouncedTenantSlug, resolvedTheme, locale, googleNonceRetry]);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (loading) return;

    const nextFieldErrors: Record<string, string> = {};
    if (!email.trim() || !email.includes('@')) {
      nextFieldErrors.email = t('auth.emailRequired');
    }
    if (!password) {
      nextFieldErrors.password = t('auth.passwordRequired');
    }
    if (Object.keys(nextFieldErrors).length > 0) {
      setFieldErrors(nextFieldErrors);
      return;
    }

    setFormError(null);
    setFieldErrors({});
    setLoading(true);
    try {
      const user = await login(email.trim(), password, tenantSlug.trim() || 'default');
      navigate(to(defaultRouteForRole(user.role)), { replace: true });
    } catch (err) {
      const mapped = extractFieldErrors(err);
      if (Object.keys(mapped).length > 0) {
        setFieldErrors(mapped);
      }
      setFormError(extractErrorMessage(err));
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="min-h-screen flex flex-col bg-surface/50 text-fg">
      {/* Minimal utility bar */}
      <header className="flex items-center justify-end gap-2 px-4 py-3 sm:px-6">
        <div
          role="group"
          aria-label={t('common.language')}
          className="inline-flex items-center rounded-pill border border-border bg-bg p-0.5 text-ds-xs"
        >
          {(['vi', 'en'] as const).map((code) => (
            <button
              key={code}
              type="button"
              onClick={() => switchLocale(code)}
              className={cn(
                'rounded-pill px-2.5 py-1 font-medium uppercase transition-colors',
                locale === code ? 'bg-primary text-primary-fg' : 'text-fg-secondary hover:text-fg'
              )}
            >
              {code}
            </button>
          ))}
        </div>
        <IconButton
          aria-label={resolvedTheme === 'dark' ? t('common.lightMode') : t('common.darkMode')}
          variant="bordered"
          onClick={toggleTheme}
        >
          {resolvedTheme === 'dark' ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
        </IconButton>
      </header>

      <main className="flex-1 flex items-center justify-center p-4">
        <Card padding="lg" className="w-full max-w-[420px]">
          <div className="flex flex-col items-center text-center">
            {brandQuery.data?.logoUrl ? (
              <img
                src={brandQuery.data.logoUrl}
                alt={brandQuery.data.name}
                className="h-12 max-w-[180px] object-contain"
              />
            ) : (
              <img src="/logo/logo-2-icon.png" alt="VinaExam" width="44" height="44" className="h-11 w-11 rounded-xl object-contain p-1" />
            )}
            <h1 className="mt-4 text-ds-xl font-semibold text-fg">
              {brandQuery.data?.name || t('auth.signInTitle')}
            </h1>
            <p className="mt-1 text-ds-sm text-fg-secondary">{t('auth.signInSubtitle')}</p>
          </div>

          {activeMaintenance && !bypassMaintenanceGate ? (
            <div className="mt-6 space-y-4">
              <div className="rounded-xl border border-amber-300 bg-amber-50 p-4 text-ds-sm text-amber-950 dark:border-amber-700/70 dark:bg-amber-950/50 dark:text-amber-100">
                <div className="flex items-start gap-2.5">
                  <Wrench className="mt-0.5 h-5 w-5 shrink-0 text-amber-700 dark:text-amber-300" aria-hidden="true" />
                  <div className="space-y-1.5">
                    <p className="font-semibold">
                      {locale === 'en' ? 'System maintenance in progress' : 'Hệ thống đang bảo trì'}
                    </p>
                    <p className="text-ds-xs leading-relaxed opacity-90">{activeMaintenance.message}</p>
                    {activeMaintenance.estimatedEndsAtUtc && (
                      <p className="text-ds-xs opacity-80">
                        {locale === 'en' ? 'Estimated completion:' : 'Dự kiến hoàn tất:'}{' '}
                        {new Date(activeMaintenance.estimatedEndsAtUtc).toLocaleString(locale === 'en' ? 'en-US' : 'vi-VN', {
                          hour: '2-digit',
                          minute: '2-digit',
                          day: '2-digit',
                          month: '2-digit',
                        })}
                      </p>
                    )}
                    <p className="text-ds-xs opacity-80">
                      {locale === 'en'
                        ? 'Sign-in is temporarily paused for centers, teachers, students, and parents. Only SuperAdmin can sign in during maintenance.'
                        : 'Tạm khóa đăng nhập đối với trung tâm, giáo viên, học viên và phụ huynh. Chỉ SuperAdmin mới có thể đăng nhập trong lúc bảo trì.'}
                    </p>
                  </div>
                </div>
              </div>

              <div className="flex flex-col-reverse sm:flex-row gap-2.5">
                <Link to={to('/')} className="flex-1">
                  <Button type="button" variant="secondary" className="w-full">
                    {locale === 'en' ? 'Back to Home' : 'Quay về trang chủ'}
                  </Button>
                </Link>
                <Button
                  type="button"
                  variant="primary"
                  className="flex-1"
                  onClick={() => setBypassMaintenanceGate(true)}
                >
                  {locale === 'en' ? 'Continue to Sign In' : 'Tiếp tục đăng nhập'}
                </Button>
              </div>
            </div>
          ) : (
            <>
              <div className="mt-4">
                <MaintenanceBanner variant="card" />
              </div>

              <form onSubmit={handleSubmit} noValidate className="mt-4 space-y-4">
            <Input
              label={locale === 'en' ? 'Center / Organization code' : 'Mã trung tâm'}
              type="text"
              placeholder="default"
              value={tenantSlug}
              onChange={(e) => setTenantSlug(e.target.value.toLowerCase())}
            />

            <Input
              label={t('auth.email')}
              type="email"
              autoComplete="email"
              placeholder={t('auth.emailPlaceholder')}
              required
              value={email}
              error={fieldErrors.email}
              onChange={(e) => {
                setEmail(e.target.value);
                if (fieldErrors.email) setFieldErrors((prev) => ({ ...prev, email: '' }));
              }}
            />

            <Input
              label={t('auth.password')}
              type={showPassword ? 'text' : 'password'}
              autoComplete="current-password"
              placeholder={t('auth.passwordPlaceholder')}
              required
              value={password}
              error={fieldErrors.password}
              onChange={(e) => {
                setPassword(e.target.value);
                if (fieldErrors.password) setFieldErrors((prev) => ({ ...prev, password: '' }));
              }}
              rightSlot={
                <IconButton
                  aria-label={showPassword ? 'Hide password' : 'Show password'}
                  size="sm"
                  onClick={() => setShowPassword((v) => !v)}
                >
                  {showPassword ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
                </IconButton>
              }
            />

            {formError && (
              <div
                role="alert"
                className="flex items-start gap-2.5 rounded-control border border-danger/30 bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger"
              >
                <AlertCircle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
                <span>{formError}</span>
              </div>
            )}

            <Button type="submit" loading={loading} className="w-full mt-2">
              {loading ? t('auth.signingIn') : t('auth.signInButton')}
            </Button>

            <div className="flex items-center justify-between pt-1 text-ds-xs font-medium">
              <Link to={to('/forgot-password')} className="text-info hover:underline">
                {t('auth.forgotPassword')}
              </Link>
              <Link to={to('/signup')} className="text-info hover:underline">
                {locale === 'en' ? 'Register a new center?' : 'Đăng ký trung tâm mới?'}
              </Link>
            </div>

            <div className="flex items-center justify-center gap-3 pt-2 border-t border-border text-[11px] text-fg-secondary">
              <Link to={to('/terms')} className="hover:text-fg">
                {locale === 'en' ? 'Terms' : 'Điều khoản'}
              </Link>
              <span>·</span>
              <Link to={to('/privacy')} className="hover:text-fg">
                {locale === 'en' ? 'Privacy' : 'Bảo mật'}
              </Link>
              <span>·</span>
              <Link to={to('/')} className="hover:text-fg">
                {locale === 'en' ? 'Home' : 'Trang chủ'}
              </Link>
            </div>
          </form>
          {googleEnabled && <div className="mt-4 space-y-3">
            <div className="flex items-center gap-3 text-ds-xs text-fg-secondary"><span className="h-px flex-1 bg-border" />{locale === 'en' ? 'or' : 'hoặc'}<span className="h-px flex-1 bg-border" /></div>
            <label className="block text-ds-xs text-fg-secondary">{locale === 'en' ? 'If you are new, choose a requested role' : 'Nếu là người dùng mới, chọn vai trò cần đăng ký'}
              <select className="mt-1 w-full rounded-control border border-border bg-bg px-3 py-2 text-fg" value={desiredRole} onChange={(e) => setDesiredRole(e.target.value)}>
                <option value="Student">{locale === 'en' ? 'Student' : 'Học sinh'}</option><option value="Parent">{locale === 'en' ? 'Parent' : 'Phụ huynh'}</option><option value="Teacher">{locale === 'en' ? 'Teacher' : 'Giáo viên'}</option>
              </select>
            </label>
            <label className="flex items-start gap-2 text-ds-xs text-fg-secondary"><input type="checkbox" checked={acceptedTerms} onChange={(e) => setAcceptedTerms(e.target.checked)} />
              {locale === 'en' ? 'I agree to the Terms and Privacy Policy.' : 'Tôi đồng ý với Điều khoản và Chính sách bảo mật.'}
            </label>
            <div id="google-signin-button" className="flex justify-center" aria-label={locale === 'en' ? 'Sign in with Google' : 'Đăng nhập bằng Google'} />
          </div>}
            </>
          )}
        </Card>
      </main>
    </div>
  );
}
