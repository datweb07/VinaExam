import { useMutation, useQuery } from '@tanstack/react-query';
import { AlertCircle, CheckCircle2, KeyRound, Mail, Shield } from 'lucide-react';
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
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage, extractFieldErrors } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { AuthUser } from '../lib/types';

export function ProfilePage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();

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
          <div className="mt-5 flex flex-col sm:flex-row sm:items-center gap-4 pb-5 border-b border-border-subtle">
            <Avatar name={displayUser.fullName} size="lg" />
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

          <dl className="mt-4 grid gap-4 sm:grid-cols-2 text-ds-sm">
            <div>
              <dt className="text-ds-xs text-fg-secondary">{t('profile.fullName')}</dt>
              <dd className="mt-0.5 font-medium text-fg">{displayUser.fullName}</dd>
            </div>
            <div>
              <dt className="text-ds-xs text-fg-secondary">{t('profile.role')}</dt>
              <dd className="mt-0.5 font-medium text-fg">{t(`roles.${displayUser.role}`)}</dd>
            </div>
            <div className="sm:col-span-2">
              <dt className="text-ds-xs text-fg-secondary">{t('profile.userId')}</dt>
              <dd className="mt-0.5 font-mono text-ds-xs text-fg-secondary break-all">{displayUser.id}</dd>
            </div>
          </dl>
        </Card>
      ) : null}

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
