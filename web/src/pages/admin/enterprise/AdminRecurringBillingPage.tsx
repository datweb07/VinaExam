import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarSync, Play, Plus, Trash2 } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Checkbox,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Select,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassGroupDto } from '../../../lib/types';

interface RecurringBillingScheduleDto {
  id: string;
  classGroupId: string;
  classCode: string;
  className: string;
  title: string;
  amountVnd: number;
  billingDayOfMonth: number;
  dueDaysAfterIssue: number;
  nextRunDate: string;
  lastRunAt?: string | null;
  autoSendReminder: boolean;
  isActive: boolean;
}

export function AdminRecurringBillingPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (n: number) => `${n.toLocaleString(intlLocale)} ₫`;

  const [createOpen, setCreateOpen] = useState(false);
  const [classGroupId, setClassGroupId] = useState('');
  const [title, setTitle] = useState('');
  const [amountVnd, setAmountVnd] = useState(1500000);
  const [billingDay, setBillingDay] = useState(1);
  const [dueDays, setDueDays] = useState(10);
  const [nextRunDate, setNextRunDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [autoReminder, setAutoReminder] = useState(true);

  const [runTarget, setRunTarget] = useState<RecurringBillingScheduleDto | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<RecurringBillingScheduleDto | null>(null);

  const schedulesQuery = useQuery({
    queryKey: ['admin-recurring-billing'],
    queryFn: async () => (await api.get<RecurringBillingScheduleDto[]>('/recurring-billing')).data,
  });

  const classesQuery = useQuery({
    queryKey: ['recurring-billing-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];

  const createMutation = useMutation({
    mutationFn: async () => {
      const cid = classGroupId || classes[0]?.id;
      if (!cid) throw new Error('Class is required.');
      await api.post('/recurring-billing', {
        classGroupId: cid,
        title: title.trim(),
        amountVnd,
        billingDayOfMonth: billingDay,
        dueDaysAfterIssue: dueDays,
        nextRunDate,
        autoSendReminder: autoReminder,
      });
    },
    onSuccess: () => {
      setCreateOpen(false);
      setTitle('');
      toast({ tone: 'success', title: t('phase3.recurring.created') });
      void queryClient.invalidateQueries({ queryKey: ['admin-recurring-billing'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const runNowMutation = useMutation({
    mutationFn: async (id: string) =>
      (
        await api.post<{ billingPeriod: string; createdInvoicesCount: number; skippedCount: number }>(
          `/recurring-billing/${id}/run-now`
        )
      ).data,
    onSuccess: (res) => {
      setRunTarget(null);
      toast({
        tone: 'success',
        title: t('phase3.recurring.runSuccess', {
          period: res.billingPeriod,
          created: res.createdInvoicesCount,
          skipped: res.skippedCount,
        }),
      });
      void queryClient.invalidateQueries({ queryKey: ['admin-recurring-billing'] });
      void queryClient.invalidateQueries({ queryKey: ['invoices'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/recurring-billing/${id}`);
    },
    onSuccess: () => {
      setDeleteTarget(null);
      toast({ tone: 'info', title: t('phase3.recurring.deleted') });
      void queryClient.invalidateQueries({ queryKey: ['admin-recurring-billing'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.recurringBilling') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.recurringBilling')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('phase3.recurring.subtitle')}</p>
        </div>

        <Button
          variant="accent"
          size="sm"
          leftIcon={<Plus className="h-4 w-4" />}
          onClick={() => setCreateOpen(true)}
          disabled={classes.length === 0}
        >
          {t('phase3.recurring.createSchedule')}
        </Button>
      </div>

      {schedulesQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(schedulesQuery.error)}
          onRetry={() => void schedulesQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : schedulesQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : (schedulesQuery.data?.length ?? 0) === 0 ? (
        <Card>
          <EmptyState icon={<CalendarSync className="h-5 w-5" />} title={t('common.noData')} />
        </Card>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {schedulesQuery.data!.map((s) => (
            <Card key={s.id} padding="md" className="space-y-3">
              <div className="flex items-start justify-between gap-2">
                <div>
                  <span className="font-mono text-ds-xs text-fg-secondary">{s.classCode} · {s.className}</span>
                  <h3 className="text-ds-base font-semibold text-fg">{s.title}</h3>
                </div>
                <Badge tone={s.isActive ? 'success' : 'neutral'}>
                  {s.isActive ? t('finance.active') : t('finance.inactive')}
                </Badge>
              </div>
              <div className="grid grid-cols-2 gap-2 text-ds-xs text-fg-secondary">
                <div>
                  {t('finance.amount')}: <strong className="text-fg tabular-nums">{formatVnd(s.amountVnd)}</strong>
                </div>
                <div>
                  {t('phase3.recurring.billingDay')}: <strong className="text-fg">{s.billingDayOfMonth}</strong>
                </div>
                <div>
                  {t('phase3.recurring.nextRun')}: <strong className="font-mono text-fg">{s.nextRunDate}</strong>
                </div>
                <div>
                  {t('phase3.recurring.dueDays')}: <strong className="text-fg">{s.dueDaysAfterIssue}d</strong>
                </div>
              </div>
              <div className="flex items-center gap-2 pt-2 border-t border-border-subtle">
                <Button
                  size="sm"
                  variant="primary"
                  leftIcon={<Play className="h-3.5 w-3.5" />}
                  onClick={() => setRunTarget(s)}
                >
                  {t('phase3.recurring.runNowBtn')}
                </Button>
                <Button
                  size="sm"
                  variant="text"
                  className="ml-auto text-danger hover:bg-danger-bg"
                  leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                  onClick={() => setDeleteTarget(s)}
                >
                  {t('common.delete')}
                </Button>
              </div>
            </Card>
          ))}
        </div>
      )}

      {/* Create Schedule Dialog */}
      <Dialog open={createOpen} onOpenChange={setCreateOpen} title={t('phase3.recurring.createSchedule')} size="md">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createMutation.mutate();
          }}
          className="space-y-3"
        >
          <Select
            label={t('lms.classLabel')}
            value={classGroupId || classes[0]?.id || ''}
            onValueChange={setClassGroupId}
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
          <Input label={t('comms.titleLabel')} required placeholder="Học phí định kỳ hàng tháng" value={title} onChange={(e) => setTitle(e.target.value)} />
          <div className="grid gap-3 sm:grid-cols-3">
            <Input
              label={t('finance.amount')}
              type="number"
              min={10000}
              step={50000}
              required
              value={amountVnd}
              onChange={(e) => setAmountVnd(Number(e.target.value))}
            />
            <Input
              label={t('phase3.recurring.billingDay')}
              type="number"
              min={1}
              max={28}
              required
              value={billingDay}
              onChange={(e) => setBillingDay(Number(e.target.value))}
            />
            <Input
              label={t('phase3.recurring.dueDays')}
              type="number"
              min={1}
              max={60}
              required
              value={dueDays}
              onChange={(e) => setDueDays(Number(e.target.value))}
            />
          </div>
          <Input
            label={t('phase3.recurring.nextRun')}
            type="date"
            required
            value={nextRunDate}
            onChange={(e) => setNextRunDate(e.target.value)}
          />
          <Checkbox
            checked={autoReminder}
            onCheckedChange={(v) => setAutoReminder(Boolean(v))}
            label={t('phase3.recurring.autoReminder')}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCreateOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      <ConfirmDialog
        open={Boolean(runTarget)}
        onOpenChange={(open) => !open && setRunTarget(null)}
        title={t('phase3.recurring.runNowBtn')}
        description={t('phase3.recurring.runConfirm', { title: runTarget?.title ?? '' })}
        confirmLabel={t('phase3.recurring.runNowBtn')}
        cancelLabel={t('common.cancel')}
        loading={runNowMutation.isPending}
        onConfirm={() => {
          if (runTarget) runNowMutation.mutate(runTarget.id);
        }}
      />

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onOpenChange={(open) => !open && setDeleteTarget(null)}
        title={t('common.delete')}
        description={deleteTarget?.title ?? ''}
        confirmLabel={t('common.delete')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={deleteMutation.isPending}
        onConfirm={() => {
          if (deleteTarget) deleteMutation.mutate(deleteTarget.id);
        }}
      />
    </div>
  );
}
