import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertCircle, Bell, Camera, CheckCircle2, KeyRound, Mail, Save, Shield } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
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
import { api, extractErrorMessage, extractFieldErrors } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { AuthUser, NotificationPreferenceDto } from '../lib/types';

export function ProfilePage() {
  const { t } = useTranslation();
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
    </div>
  );
}
