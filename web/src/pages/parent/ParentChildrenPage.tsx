import { useMutation, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Info, Link2, ShieldAlert, ShieldCheck, Users } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useParentChild } from '../../components/parent/ParentChildContext';
import {
  Avatar,
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Input,
  useToast,
} from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';

export function ParentChildrenPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const { children, isLoading, isError, refetch } = useParentChild();

  const [linkCode, setLinkCode] = useState('');

  const redeemMutation = useMutation({
    mutationFn: async (code: string) =>
      (await api.post('/onboarding/parent-link', { code: code.trim().toUpperCase() })).data,
    onSuccess: () => {
      setLinkCode('');
      toast({ tone: 'success', title: t('parent.children.linkSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id] });
      void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: t('parent.children.linkError'),
        description: extractErrorMessage(err),
      });
    },
  });

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (!linkCode.trim()) return;
    redeemMutation.mutate(linkCode);
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.children.title')}</h1>
        <p className="mt-1 text-sm text-fg-secondary">{t('parent.children.subtitle')}</p>
      </div>

      {/* Link new child via code */}
      <Card className="space-y-4">
        <CardHeader
          title={t('parent.children.linkFormTitle')}
          description={t('parent.children.linkFormSubtitle')}
        />
        <form onSubmit={handleSubmit} className="flex flex-col gap-3 sm:flex-row sm:items-end">
          <div className="flex-1">
            <label htmlFor="parent-link-code" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.children.codeLabel')}
            </label>
            <Input
              id="parent-link-code"
              value={linkCode}
              onChange={(e) => setLinkCode(e.target.value)}
              placeholder={t('parent.children.codePlaceholder')}
              maxLength={32}
              required
            />
          </div>
          <Button type="submit" loading={redeemMutation.isPending} disabled={!linkCode.trim()}>
            <Link2 className="mr-1.5 h-4 w-4" />
            {t('parent.children.linkButton')}
          </Button>
        </form>
        <div className="flex items-start gap-2 rounded-lg bg-surface-sunken p-3 text-xs text-fg-secondary">
          <Info className="mt-0.5 h-4 w-4 shrink-0 text-accent" />
          <p>{t('parent.children.howToGetCode')}</p>
        </div>
      </Card>

      {/* Linked children list & consent status */}
      {isLoading ? (
        <div className="grid gap-4 md:grid-cols-2">
          <CardSkeleton />
          <CardSkeleton />
        </div>
      ) : isError ? (
        <ErrorState title={t('common.errorLoading')} onRetry={refetch} />
      ) : children.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Users className="h-10 w-10 text-fg-muted" />}
            title={t('parent.children.emptyTitle')}
            description={t('parent.children.emptyDescription')}
          />
        </Card>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {children.map((child) => {
            const consents = [
              {
                key: 'grades',
                label: t('parent.consent.gradesLabel'),
                allowed: child.shareGradesConsent !== false,
              },
              {
                key: 'attendance',
                label: t('parent.consent.attendanceLabel'),
                allowed: child.shareAttendanceConsent !== false,
              },
              {
                key: 'schedule',
                label: t('parent.consent.scheduleLabel'),
                allowed: child.shareScheduleConsent !== false,
              },
            ];

            return (
              <Card key={child.studentId} className="space-y-4">
                <div className="flex items-start justify-between gap-3">
                  <div className="flex items-center gap-3">
                    <Avatar name={child.studentName} size="md" />
                    <div>
                      <h2 className="font-semibold text-fg">{child.studentName}</h2>
                      <p className="text-xs text-fg-secondary">{child.studentEmail}</p>
                    </div>
                  </div>
                  <Badge tone="neutral">{child.relationship}</Badge>
                </div>

                <div>
                  <div className="mb-1.5 text-xs font-medium text-fg-secondary">
                    {t('parent.children.enrolledClasses')}
                  </div>
                  {child.shareScheduleConsent === false ? (
                    <span className="text-xs text-warning">{t('parent.consent.scheduleHidden')}</span>
                  ) : child.enrolledClasses.length === 0 ? (
                    <span className="text-xs text-fg-muted">{t('parent.dashboard.noClasses')}</span>
                  ) : (
                    <div className="flex flex-wrap gap-1.5">
                      {child.enrolledClasses.map((cls) => (
                        <Badge key={cls} tone="accent">
                          {cls}
                        </Badge>
                      ))}
                    </div>
                  )}
                </div>

                <div className="space-y-2 border-t border-border-subtle pt-3">
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-semibold text-fg">{t('parent.consent.title')}</span>
                    <span className="text-[11px] text-fg-muted">{t('parent.consent.managedByStudent')}</span>
                  </div>
                  <div className="grid gap-2">
                    {consents.map((item) => (
                      <div
                        key={item.key}
                        className="flex items-center justify-between rounded-lg bg-surface-sunken px-3 py-2 text-xs"
                      >
                        <span className="text-fg">{item.label}</span>
                        {item.allowed ? (
                          <span className="inline-flex items-center gap-1 font-medium text-success">
                            <ShieldCheck className="h-3.5 w-3.5" />
                            {t('parent.consent.shared')}
                          </span>
                        ) : (
                          <span className="inline-flex items-center gap-1 font-medium text-warning">
                            <ShieldAlert className="h-3.5 w-3.5" />
                            {t('parent.consent.notShared')}
                          </span>
                        )}
                      </div>
                    ))}
                  </div>
                </div>

                <div className="flex items-center gap-1.5 text-[11px] text-fg-muted">
                  <CheckCircle2 className="h-3.5 w-3.5 text-success" />
                  <span>{t('parent.children.activeLinkStatus')}</span>
                </div>
              </Card>
            );
          })}
        </div>
      )}
    </div>
  );
}
