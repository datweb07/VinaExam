import { useMutation } from '@tanstack/react-query';
import { AlertTriangle, Download, ShieldAlert, Trash2 } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { AnonymizeMyAccountResult, PersonalDataExportDto } from '../../lib/types';
import { Button, Card, CardHeader, Dialog, Input, useToast } from '../ui';

export function PersonalPrivacyCard() {
  const { user, logout } = useAuth();
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const navigate = useNavigate();

  const [exportSnapshot, setExportSnapshot] = useState<PersonalDataExportDto | null>(null);
  const [anonymizeOpen, setAnonymizeOpen] = useState(false);
  const [confirmEmail, setConfirmEmail] = useState('');
  const [password, setPassword] = useState('');
  const [anonymizeError, setAnonymizeError] = useState<string | null>(null);

  const exportMutation = useMutation({
    mutationFn: async () => (await api.get<PersonalDataExportDto>('/privacy/my-data')).data,
    onSuccess: (data) => {
      setExportSnapshot(data);
      const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json;charset=utf-8' });
      const url = URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;
      link.download = `vinaexam-my-data-${new Date().toISOString().slice(0, 10)}.json`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(url);
      toast({ tone: 'success', title: t('privacy.exportSuccess') });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    },
  });

  const anonymizeMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<AnonymizeMyAccountResult>('/privacy/anonymize-me', {
          confirmEmail: confirmEmail.trim(),
          password,
        })
      ).data,
    onSuccess: async () => {
      setAnonymizeOpen(false);
      toast({ tone: 'info', title: t('privacy.anonymizeSuccess') });
      await logout();
      navigate(to('/login'), { replace: true });
    },
    onError: (err) => {
      setAnonymizeError(extractErrorMessage(err));
    },
  });

  function handleAnonymizeSubmit(e: FormEvent) {
    e.preventDefault();
    setAnonymizeError(null);
    if (!confirmEmail.trim() || !password) return;
    anonymizeMutation.mutate();
  }

  return (
    <Card>
      <CardHeader
        title={
          <span className="inline-flex items-center gap-2">
            <ShieldAlert className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
            {t('privacy.title')}
          </span>
        }
        description={t('privacy.subtitle')}
      />

      <div className="mt-4 space-y-4">
        {/* Export My Data */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 rounded-control border border-border bg-surface/50 p-4">
          <div className="space-y-1">
            <h3 className="text-ds-sm font-semibold text-fg">{t('privacy.exportTitle')}</h3>
            <p className="text-ds-xs text-fg-secondary">{t('privacy.exportDescription')}</p>
          </div>
          <Button
            variant="secondary"
            size="sm"
            loading={exportMutation.isPending}
            leftIcon={<Download className="h-4 w-4" />}
            onClick={() => exportMutation.mutate()}
            className="shrink-0"
          >
            {t('privacy.exportButton')}
          </Button>
        </div>

        {exportSnapshot && (
          <div className="rounded-control border border-border-subtle bg-bg p-3.5 text-ds-xs text-fg-secondary">
            <div className="font-semibold text-fg mb-2">{t('privacy.exportSummaryTitle')}</div>
            <div className="grid grid-cols-2 sm:grid-cols-3 gap-2 tabular-nums">
              <div>
                {t('privacy.countEnrollments')}: <strong className="text-fg">{exportSnapshot.enrollments.length}</strong>
              </div>
              <div>
                {t('privacy.countAttempts')}: <strong className="text-fg">{exportSnapshot.examAttempts.length}</strong>
              </div>
              <div>
                {t('privacy.countInvoices')}: <strong className="text-fg">{exportSnapshot.invoices.length}</strong>
              </div>
              <div>
                {t('privacy.countContactBook')}:{' '}
                <strong className="text-fg">{exportSnapshot.contactBookEntries.length}</strong>
              </div>
              <div>
                {t('privacy.countNotifications')}:{' '}
                <strong className="text-fg">{exportSnapshot.recentNotifications.length}</strong>
              </div>
              <div>
                {t('privacy.countSessions')}: <strong className="text-fg">{exportSnapshot.activeSessions.length}</strong>
              </div>
            </div>
          </div>
        )}

        {/* Anonymize Account */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 rounded-control border border-danger/30 bg-danger-bg/20 p-4">
          <div className="space-y-1">
            <h3 className="text-ds-sm font-semibold text-danger">{t('privacy.anonymizeTitle')}</h3>
            <p className="text-ds-xs text-fg-secondary">{t('privacy.anonymizeDescription')}</p>
            <p className="text-[11px] text-fg-secondary">{t('privacy.retentionNotice')}</p>
          </div>
          <Button
            variant="danger"
            size="sm"
            leftIcon={<Trash2 className="h-4 w-4" />}
            onClick={() => {
              setConfirmEmail('');
              setPassword('');
              setAnonymizeError(null);
              setAnonymizeOpen(true);
            }}
            className="shrink-0"
          >
            {t('privacy.anonymizeButton')}
          </Button>
        </div>
      </div>

      {/* Two-step Anonymize Confirmation Dialog */}
      <Dialog
        open={anonymizeOpen}
        onOpenChange={(open) => !anonymizeMutation.isPending && setAnonymizeOpen(open)}
        title={t('privacy.anonymizeDialogTitle')}
        description={t('privacy.anonymizeDialogSubtitle')}
        size="md"
      >
        <form onSubmit={handleAnonymizeSubmit} className="space-y-4">
          <div className="rounded-control border border-danger/40 bg-danger-bg/30 p-3.5 space-y-1.5 text-ds-xs text-fg">
            <div className="flex items-center gap-1.5 font-semibold text-danger">
              <AlertTriangle className="h-4 w-4 shrink-0" aria-hidden="true" />
              {t('privacy.irreversibleWarningTitle')}
            </div>
            <ul className="list-disc pl-5 space-y-1 text-fg-secondary">
              <li>{t('privacy.consequencePii')}</li>
              <li>{t('privacy.consequenceSessions')}</li>
              <li>{t('privacy.consequenceRetention')}</li>
            </ul>
          </div>

          <Input
            label={t('privacy.confirmEmailLabel')}
            type="email"
            required
            placeholder={user?.email ?? ''}
            value={confirmEmail}
            onChange={(e) => setConfirmEmail(e.target.value)}
          />

          <Input
            label={t('privacy.confirmPasswordLabel')}
            type="password"
            required
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />

          {anonymizeError && (
            <p role="alert" className="text-ds-xs text-danger">
              {anonymizeError}
            </p>
          )}

          <div className="flex justify-end gap-2 pt-2">
            <Button
              type="button"
              variant="secondary"
              onClick={() => setAnonymizeOpen(false)}
              disabled={anonymizeMutation.isPending}
            >
              {t('common.cancel')}
            </Button>
            <Button
              type="submit"
              variant="danger"
              loading={anonymizeMutation.isPending}
              disabled={
                !confirmEmail.trim() ||
                !password ||
                (Boolean(user?.email) && confirmEmail.trim().toLowerCase() !== user!.email.toLowerCase())
              }
            >
              {t('privacy.confirmAnonymizeButton')}
            </Button>
          </div>
        </form>
      </Dialog>
    </Card>
  );
}
