import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Bell, Camera, CheckCircle2, KeyRound, Link2, Mail, Save, Shield, Unlink } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { AccessibilitySettingsCard } from '../components/profile/AccessibilitySettingsCard';
import { ParentConsentSettingsCard } from '../components/profile/ParentConsentSettingsCard';
import { ParentLinkedChildrenCard } from '../components/profile/ParentLinkedChildrenCard';
import { PersonalPrivacyCard } from '../components/profile/PersonalPrivacyCard';
import {
  Avatar,
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  ErrorState,
  Input,
  Switch,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { useAction } from '../features/center/shared';
import { api, extractErrorMessage, extractFieldErrors } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { AuthUser, NotificationPreferenceDto } from '../lib/types';

declare global {
  interface Window { google?: { accounts: { id: { initialize: (options: Record<string, unknown>) => void; renderButton: (element: HTMLElement, options: Record<string, unknown>) => void } } } }
}

export function ProfilePage() {
  const { t, i18n } = useTranslation();
  const { to } = useLocale();
  const { user, updateUser } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [fullName, setFullName] = useState(user?.fullName ?? '');
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [savedSuccess, setSavedSuccess] = useState(false);

  // Phase 24: 2FA TOTP & Active Sessions
  const [setupSecret, setSetupSecret] = useState<{ secretBase32: string; otpAuthUri: string } | null>(null);
  const [totpCode, setTotpCode] = useState('');
  const [recoveryCodes, setRecoveryCodes] = useState<string[]>([]);
  const [startGoogleLink, setStartGoogleLink] = useState(false);
  const isEn = i18n.language === 'en';

  const googleLinkQuery = useQuery({
    queryKey: ['google-link-status'],
    queryFn: async () => (await api.get<{ isLinked: boolean; emailAtLink?: string | null }>('/auth/google/link')).data,
    enabled: user?.role !== 'Admin' && user?.role !== 'SuperAdmin',
  });

  useEffect(() => {
    if (!startGoogleLink) return;
    const target = document.getElementById('google-profile-link-button');
    if (!target || !import.meta.env.VITE_GOOGLE_CLIENT_ID) return;
    const initialize = () => {
      if (!window.google || !target) return;
      const slug = window.location.pathname.match(/\/t\/([^/]+)/)?.[1] || 'default';
      void api.post<{ nonce: string }>('/auth/google/nonce', { tenantSlug: slug }).then(({ data }) => {
        window.google?.accounts.id.initialize({
          client_id: import.meta.env.VITE_GOOGLE_CLIENT_ID, nonce: data.nonce,
          callback: async (response: { credential: string }) => {
            try {
              await api.post('/auth/google/link', { idToken: response.credential, nonce: data.nonce });
              setStartGoogleLink(false);
              void queryClient.invalidateQueries({ queryKey: ['google-link-status'] });
              toast({ tone: 'success', title: isEn ? 'Google account linked.' : 'Đã liên kết tài khoản Google.' });
            } catch (err) { toast({ tone: 'danger', title: extractErrorMessage(err) }); }
          },
        });
        window.google?.accounts.id.renderButton(target, { type: 'standard', theme: 'outline', size: 'large', text: 'continue_with', width: 300 });
      }).catch((err) => toast({ tone: 'danger', title: extractErrorMessage(err) }));
    };
    const existing = document.getElementById('google-identity-services') as HTMLScriptElement | null;
    if (window.google) initialize();
    else if (existing) existing.addEventListener('load', initialize, { once: true });
    else {
      const script = document.createElement('script'); script.id = 'google-identity-services';
      script.src = 'https://accounts.google.com/gsi/client'; script.async = true; script.defer = true;
      script.addEventListener('load', initialize, { once: true }); document.head.appendChild(script);
    }
  }, [startGoogleLink, queryClient, toast, isEn]);

  const unlinkGoogleMutation = useMutation({
    mutationFn: async () => api.delete('/auth/google'),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['google-link-status'] });
      toast({ tone: 'success', title: isEn ? 'Google account unlinked.' : 'Đã hủy liên kết Google.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const sessionsQuery = useQuery({
    queryKey: ['active-sessions'],
    queryFn: async () =>
      (await api.get<Array<{ familyId: string; createdAt: string; expiresAt: string; createdByIp?: string | null }>>('/auth/sessions')).data,
  });

  const setup2faMutation = useMutation({
    mutationFn: async () => (await api.post<{ secretBase32: string; otpAuthUri: string }>('/auth/2fa/setup')).data,
    onSuccess: (data) => setSetupSecret(data),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const enable2faMutation = useMutation({
    mutationFn: async () => (await api.post<{ recoveryCodes: string[] }>('/auth/2fa/enable', { code: totpCode.trim() })).data,
    onSuccess: (data) => {
      setRecoveryCodes(data.recoveryCodes);
      setSetupSecret(null);
      setTotpCode('');
      toast({ tone: 'success', title: t('phase24.enable2fa') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const [disableForm, setDisableForm] = useState({ password: '', code: '' });
  const disable2fa = useAction(() => api.post('/auth/2fa/disable', { password: disableForm.password, code: disableForm.code.trim() }), {
    success: t('center.twoFactorOff'),
    onDone: () => {
      setDisableForm({ password: '', code: '' });
      setRecoveryCodes([]);
    },
  });

  const revokeSessionMutation = useMutation({
    mutationFn: async (familyId: string) => {
      await api.delete(`/auth/sessions/${familyId}`);
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['active-sessions'] }),
  });

  const revokeAllSessionsMutation = useMutation({
    mutationFn: async () => {
      await api.post('/auth/sessions/revoke-all');
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['active-sessions'] }),
  });

  const isDirty = Boolean(currentPassword || newPassword || confirmPassword);

  useEffect(() => {
    if (!isDirty) return;
    const handler = (e: BeforeUnloadEvent) => {
      e.preventDefault();
      e.returnValue = '';
    };
    window.addEventListener('beforeunload', handler);
    return () => window.removeEventListener('beforeunload', handler);
  }, [isDirty]);

  const {
    data: profile,
    isLoading,
    isError,
    error,
    refetch,
  } = useQuery({
    queryKey: ['auth-me'],
    queryFn: async () => (await api.get<AuthUser>('/auth/me')).data,
  });

  useEffect(() => {
    if (profile?.fullName) setFullName(profile.fullName);
  }, [profile?.fullName]);

  const prefsQuery = useQuery({
    queryKey: ['notification-preferences'],
    queryFn: async () => (await api.get<NotificationPreferenceDto[]>('/notifications/preferences')).data,
  });

  const updateProfileMutation = useMutation({
    mutationFn: async () => (await api.put<AuthUser>('/auth/me', { fullName: fullName.trim() })).data,
    onSuccess: (updated) => {
      updateUser(updated);
      toast({ tone: 'success', title: t('profile.profileUpdated') });
      void queryClient.invalidateQueries({ queryKey: ['auth-me'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  async function handleAvatarUpload(file: File | undefined) {
    if (!file) return;
    const form = new FormData();
    form.append('file', file);
    try {
      const { data } = await api.post<AuthUser>('/auth/me/avatar', form, {
        headers: { 'Content-Type': 'multipart/form-data' },
      });
      updateUser(data);
      toast({ tone: 'success', title: t('profile.avatarUpdated') });
      void queryClient.invalidateQueries({ queryKey: ['auth-me'] });
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  const updatePrefsMutation = useMutation({
    mutationFn: async (next: NotificationPreferenceDto[]) =>
      (await api.put<NotificationPreferenceDto[]>('/notifications/preferences', { preferences: next })).data,
    onSuccess: () => {
      toast({ tone: 'success', title: t('profile.prefsSaved') });
      void queryClient.invalidateQueries({ queryKey: ['notification-preferences'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const changePasswordMutation = useMutation({
    mutationFn: async () => {
      await api.post('/auth/change-password', {
        currentPassword,
        newPassword,
      });
    },
    onSuccess: () => {
      setCurrentPassword('');
      setNewPassword('');
      setConfirmPassword('');
      setFieldErrors({});
      setFormError(null);
      setSavedSuccess(true);
      toast({ tone: 'success', title: t('profile.passwordChanged') });
    },
    onError: (err) => {
      setSavedSuccess(false);
      setFieldErrors(extractFieldErrors(err));
      setFormError(extractErrorMessage(err));
    },
  });

  function handlePasswordSubmit(e: FormEvent) {
    e.preventDefault();
    if (changePasswordMutation.isPending) return;

    const nextErrors: Record<string, string> = {};
    if (!currentPassword) nextErrors.currentPassword = t('auth.passwordRequired');
    if (newPassword.length < 8) nextErrors.newPassword = t('profile.passwordTooShort');
    if (newPassword !== confirmPassword) nextErrors.confirmPassword = t('profile.passwordMismatch');

    if (Object.keys(nextErrors).length > 0) {
      setFieldErrors(nextErrors);
      return;
    }

    setFieldErrors({});
    setFormError(null);
    setSavedSuccess(false);
    changePasswordMutation.mutate();
  }

  function togglePref(
    type: NotificationPreferenceDto['type'],
    channel: 'inAppEnabled' | 'emailEnabled',
    value: boolean
  ) {
    const current = prefsQuery.data ?? [];
    const next = current.map((p) => (p.type === type ? { ...p, [channel]: value } : p));
    updatePrefsMutation.mutate(next);
  }

  const displayUser = profile ?? user;

  return (
    <div className="space-y-6 max-w-3xl">
      <div>
        <Breadcrumb items={[{ label: t('nav.dashboard'), to: to('/') }, { label: t('profile.title') }]} />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('profile.title')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('profile.subtitle')}</p>
      </div>

      {isLoading ? (
        <CardSkeleton rows={3} />
      ) : isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(error)}
          onRetry={() => void refetch()}
          retryLabel={t('common.retry')}
        />
      ) : displayUser ? (
        <Card>
          <CardHeader title={t('profile.accountInfo')} />
          <div className="mt-5 flex flex-col sm:flex-row sm:items-center justify-between gap-4 pb-5 border-b border-border-subtle">
            <div className="flex items-center gap-4 min-w-0">
              <Avatar name={displayUser.fullName} src={displayUser.avatarUrl} size="lg" />
              <div className="min-w-0">
                <div className="text-ds-lg font-semibold text-fg truncate">{displayUser.fullName}</div>
                <div className="mt-1 flex flex-wrap items-center gap-2 text-ds-sm text-fg-secondary">
                  <span className="inline-flex items-center gap-1.5">
                    <Mail className="h-3.5 w-3.5" aria-hidden="true" />
                    {displayUser.email}
                  </span>
                  <Badge tone="info" icon={<Shield className="h-3 w-3" />}>
                    {t(`roles.${displayUser.role}`)}
                  </Badge>
                </div>
              </div>
            </div>

            <label className="inline-flex h-8 cursor-pointer items-center gap-1.5 rounded-pill border border-border bg-bg px-3.5 text-ds-xs font-medium text-fg hover:bg-surface-hover transition-colors shrink-0">
              <Camera className="h-3.5 w-3.5" aria-hidden="true" />
              <span>{t('profile.uploadAvatar')}</span>
              <input
                type="file"
                accept="image/png,image/jpeg,image/webp,image/gif"
                className="hidden"
                onChange={(e) => {
                  void handleAvatarUpload(e.target.files?.[0]);
                  e.target.value = '';
                }}
              />
            </label>
          </div>

          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (fullName.trim()) updateProfileMutation.mutate();
            }}
            className="mt-4 flex flex-col sm:flex-row sm:items-end gap-3 max-w-md"
          >
            <div className="flex-1">
              <Input
                label={t('profile.fullName')}
                required
                value={fullName}
                onChange={(e) => setFullName(e.target.value)}
              />
            </div>
            <Button
              type="submit"
              size="md"
              loading={updateProfileMutation.isPending}
              leftIcon={<Save className="h-4 w-4" />}
            >
              {t('common.save')}
            </Button>
          </form>
        </Card>
      ) : null}

      {/* Notification Preferences */}
      <Card>
        <CardHeader
          title={
            <span className="inline-flex items-center gap-2">
              <Bell className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
              {t('profile.notifPrefsTitle')}
            </span>
          }
          description={t('profile.notifPrefsSubtitle')}
        />
        {prefsQuery.isLoading ? (
          <div className="mt-4">
            <CardSkeleton rows={3} />
          </div>
        ) : (
          <div className="mt-4 divide-y divide-border-subtle">
            {(prefsQuery.data ?? []).map((pref) => (
              <div key={pref.type} className="flex flex-wrap items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                <span className="text-ds-sm font-medium text-fg">
                  {t(`notifications.types.${pref.type}`, { defaultValue: pref.type })}
                </span>
                <div className="flex items-center gap-5">
                  <Switch
                    label={t('profile.inApp')}
                    checked={pref.inAppEnabled}
                    disabled={updatePrefsMutation.isPending}
                    onCheckedChange={(v) => togglePref(pref.type, 'inAppEnabled', v)}
                  />
                  <Switch
                    label={t('profile.emailChannel')}
                    checked={pref.emailEnabled}
                    disabled={updatePrefsMutation.isPending}
                    onCheckedChange={(v) => togglePref(pref.type, 'emailEnabled', v)}
                  />
                </div>
              </div>
            ))}
          </div>
        )}
      </Card>

      {user?.role !== 'Admin' && user?.role !== 'SuperAdmin' && (
        <Card>
          <h2 className="text-ds-lg font-semibold text-fg flex items-center gap-2"><Link2 className="h-4 w-4" />{isEn ? 'Google account' : 'Tài khoản Google'}</h2>
          <p className="mt-2 text-ds-sm text-fg-secondary">
            {googleLinkQuery.data?.isLinked
              ? (isEn ? `Linked to ${googleLinkQuery.data.emailAtLink ?? 'Google account'}` : `Đã liên kết Google (${googleLinkQuery.data.emailAtLink ?? 'tài khoản Google'})`)
              : (isEn ? 'No Google account linked.' : 'Chưa liên kết tài khoản Google.')}
          </p>
          {googleLinkQuery.data?.isLinked ? (
            <div className="mt-4 space-y-2">
              {!profile?.hasPassword && <p className="text-ds-xs text-warning">{isEn ? 'Set a password with Forgot Password before unlinking Google.' : 'Hãy đặt mật khẩu bằng chức năng Quên mật khẩu trước khi hủy liên kết Google.'}</p>}
              <Button variant="secondary" disabled={!profile?.hasPassword || unlinkGoogleMutation.isPending} loading={unlinkGoogleMutation.isPending} leftIcon={<Unlink className="h-4 w-4" />} onClick={() => unlinkGoogleMutation.mutate()}>
                {isEn ? 'Unlink Google' : 'Hủy liên kết Google'}
              </Button>
            </div>
          ) : startGoogleLink ? (
          <div className="mt-4"><div id="google-profile-link-button" /><Button className="mt-2" variant="secondary" onClick={() => setStartGoogleLink(false)}>{t('common.cancel')}</Button></div>
          ) : (
            <Button className="mt-4" variant="secondary" onClick={() => setStartGoogleLink(true)}>{isEn ? 'Link Google account' : 'Liên kết Google'}</Button>
          )}
        </Card>
      )}

      {/* Change Password */}
      <Card>
        <CardHeader
          title={t('profile.securityTitle')}
          description={t('profile.securitySubtitle')}
        />

        <form onSubmit={handlePasswordSubmit} noValidate className="mt-5 space-y-4 max-w-md">
          <Input
            label={t('profile.currentPassword')}
            type="password"
            autoComplete="current-password"
            required
            value={currentPassword}
            error={fieldErrors.currentPassword}
            onChange={(e) => setCurrentPassword(e.target.value)}
          />
          <Input
            label={t('profile.newPassword')}
            type="password"
            autoComplete="new-password"
            required
            hint={t('profile.passwordHint')}
            value={newPassword}
            error={fieldErrors.newPassword}
            onChange={(e) => setNewPassword(e.target.value)}
          />
          <Input
            label={t('profile.confirmPassword')}
            type="password"
            autoComplete="new-password"
            required
            value={confirmPassword}
            error={fieldErrors.confirmPassword}
            onChange={(e) => setConfirmPassword(e.target.value)}
          />

          {formError && (
            <div
              role="alert"
              className="flex items-start gap-2 rounded-control border border-danger/30 bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger"
            >
              <AlertCircle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
              <span>{formError}</span>
            </div>
          )}

          {savedSuccess && (
            <div
              role="status"
              className="flex items-start gap-2 rounded-control border border-success/30 bg-success-bg px-3.5 py-2.5 text-ds-sm text-success"
            >
              <CheckCircle2 className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
              <span>{t('profile.passwordChanged')}</span>
            </div>
          )}

          <Button
            type="submit"
            loading={changePasswordMutation.isPending}
            leftIcon={<KeyRound className="h-4 w-4" />}
          >
            {changePasswordMutation.isPending ? t('common.saving') : t('profile.updatePassword')}
          </Button>
        </form>
      </Card>

      {/* 2FA TOTP & Active Sessions */}
      <Card>
        <CardHeader title={t('phase24.securityTitle')} />
        <div className="mt-4 space-y-5">
          <div className="space-y-3">
            {!setupSecret ? (
              <Button
                variant="secondary"
                size="sm"
                loading={setup2faMutation.isPending}
                onClick={() => setup2faMutation.mutate()}
              >
                {t('phase24.setup2fa')}
              </Button>
            ) : (
              <div className="rounded-control border border-border p-3.5 space-y-3 max-w-md">
                <div className="text-ds-xs text-fg-secondary break-all">
                  Secret: <code className="font-mono font-semibold text-fg">{setupSecret.secretBase32}</code>
                </div>
                <div className="flex items-end gap-2">
                  <div className="flex-1">
                    <Input
                      label={t('phase24.totpCode')}
                      value={totpCode}
                      onChange={(e) => setTotpCode(e.target.value)}
                      placeholder="123456"
                    />
                  </div>
                  <Button
                    size="md"
                    loading={enable2faMutation.isPending}
                    onClick={() => enable2faMutation.mutate()}
                  >
                    {t('phase24.enable2fa')}
                  </Button>
                </div>
              </div>
            )}

            <details className="max-w-md">
              <summary className="cursor-pointer text-ds-sm text-fg-secondary">{t('center.disableTwoFactor')}</summary>
              <form className="mt-3 space-y-3" onSubmit={(e) => { e.preventDefault(); disable2fa.mutate(); }}>
                <Input type="password" autoComplete="current-password" required label={t('center.currentPassword')} value={disableForm.password} onChange={(e) => setDisableForm({ ...disableForm, password: e.target.value })} />
                <Input required autoComplete="one-time-code" label={t('phase24.totpCode')} value={disableForm.code} onChange={(e) => setDisableForm({ ...disableForm, code: e.target.value })} />
                <Button type="submit" size="sm" variant="danger" loading={disable2fa.isPending}>{t('center.disableTwoFactor')}</Button>
              </form>
            </details>

            {recoveryCodes.length > 0 && (
              <div className="rounded-control border border-warning/40 bg-warning-bg/30 p-3.5 space-y-2 max-w-md">
                <div className="text-ds-xs font-semibold text-fg">{t('phase24.recoveryCodesTitle')}</div>
                <div className="grid grid-cols-2 gap-1.5 font-mono text-ds-xs text-fg">
                  {recoveryCodes.map((c) => (
                    <span key={c}>{c}</span>
                  ))}
                </div>
              </div>
            )}
          </div>

          <div className="border-t border-border-subtle pt-4 space-y-3">
            <div className="flex items-center justify-between gap-2">
              <h3 className="text-ds-sm font-semibold text-fg">{t('phase24.activeSessions')}</h3>
              <Button
                variant="text"
                size="sm"
                loading={revokeAllSessionsMutation.isPending}
                onClick={() => revokeAllSessionsMutation.mutate()}
              >
                {t('phase24.revokeAllSessions')}
              </Button>
            </div>
            <div className="space-y-2">
              {(sessionsQuery.data ?? []).map((s) => (
                <div
                  key={s.familyId}
                  className="rounded-control border border-border p-2.5 flex items-center justify-between gap-2 text-ds-xs"
                >
                  <div>
                    <span className="font-mono text-fg">{s.createdByIp || 'local'}</span> ·{' '}
                    <span className="text-fg-secondary">{new Date(s.createdAt).toLocaleString()}</span>
                  </div>
                  <Button
                    variant="text"
                    size="sm"
                    onClick={() => revokeSessionMutation.mutate(s.familyId)}
                  >
                    {t('phase24.revokeSession')}
                  </Button>
                </div>
              ))}
            </div>
          </div>
        </div>
      </Card>

      <AccessibilitySettingsCard />

      <ParentConsentSettingsCard />

      <ParentLinkedChildrenCard />

      <PersonalPrivacyCard />
    </div>
  );
}
