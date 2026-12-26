import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Download, History, RotateCcw, Search, ShieldCheck, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Chip,
  ConfirmDialog,
  EmptyState,
  ErrorState,
  Input,
  Pagination,
  Select,
  Tabs,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import type { AuditLogDto, DeletedRecordDto, PagedResult } from '../lib/types';

const ENTITY_FILTER_OPTIONS = ['', 'User', 'Question', 'Exam', 'ClassGroup', 'Enrollment', 'Invoice', 'ProgressGrade'] as const;
const RECYCLE_TYPES = ['Questions', 'Exams', 'Users', 'Courses', 'Classes', 'Materials', 'Assignments'] as const;

export function AdminAuditLogsPage({ initialTab = 'logs' }: { initialTab?: 'logs' | 'recycle' } = {}) {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  // Audit logs state
  const [entityName, setEntityName] = useState('');
  const [actionFilter, setActionFilter] = useState('');
  const [actorEmail, setActorEmail] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [page, setPage] = useState(1);

  // Recycle bin state
  const [recycleType, setRecycleType] = useState<(typeof RECYCLE_TYPES)[number]>('Questions');
  const [restoreTarget, setRestoreTarget] = useState<DeletedRecordDto | null>(null);

  const logsQuery = useQuery({
    queryKey: ['audit-logs', page, entityName, actionFilter, actorEmail, fromDate, toDate],
    queryFn: async () => {
      const params = new URLSearchParams({ page: String(page), pageSize: '20' });
      if (entityName) params.set('entityName', entityName);
      if (actionFilter) params.set('action', actionFilter);
      if (actorEmail.trim()) params.set('actorEmail', actorEmail.trim());
      if (fromDate) params.set('fromUtc', new Date(`${fromDate}T00:00:00Z`).toISOString());
      if (toDate) params.set('toUtc', new Date(`${toDate}T23:59:59Z`).toISOString());
      return (await api.get<PagedResult<AuditLogDto>>(`/audit-logs?${params}`)).data;
    },
  });

  function exportAuditCsv() {
    const items = logsQuery.data?.items ?? [];
    if (items.length === 0) return;
    const esc = (v: string | null | undefined) => `"${String(v ?? '').replace(/"/g, '""')}"`;
    const headers = ['OccurredAt', 'UserEmail', 'Action', 'EntityName', 'EntityId', 'IpAddress', 'OldValues', 'NewValues'];
    const csv =
      '\uFEFF' +
      [
        headers.join(','),
        ...items.map((l) =>
          [l.occurredAt, l.userEmail, l.action, l.entityName, l.entityId, l.ipAddress, l.oldValues, l.newValues]
            .map(esc)
            .join(',')
        ),
      ].join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `vinaexam-audit-logs-${new Date().toISOString().slice(0, 10)}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }

  const deletedQuery = useQuery({
    queryKey: ['deleted-records', recycleType],
    queryFn: async () => (await api.get<DeletedRecordDto[]>(`/admin/deleted-records?entityType=${recycleType}`)).data,
  });

  const restoreMutation = useMutation({
    mutationFn: async (rec: DeletedRecordDto) => {
      await api.post(`/admin/deleted-records/${rec.entityType}/${rec.id}/restore`);
    },
    onSuccess: () => {
      setRestoreTarget(null);
      toast({ tone: 'success', title: t('audit.restoredSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['deleted-records', recycleType] });
      void queryClient.invalidateQueries({ queryKey: ['audit-logs'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('audit.title') }]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('audit.title')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('audit.subtitle')}</p>
      </div>

      <Tabs
        defaultValue={initialTab}
        items={[
          {
            value: 'logs',
            label: t('audit.logsTab'),
            icon: <ShieldCheck className="h-4 w-4" />,
            content: (
              <div className="space-y-4">
                <div className="space-y-3">
                  <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5 items-end">
                    <Select
                      label={t('common.filter')}
                      value={entityName || '__all__'}
                      onValueChange={(v) => {
                        setEntityName(v === '__all__' ? '' : v);
                        setPage(1);
                      }}
                      options={ENTITY_FILTER_OPTIONS.map((e) => ({
                        value: e || '__all__',
                        label: e || t('common.all'),
                      }))}
                    />
                    <Input
                      label={t('auth.email')}
                      placeholder="admin@..."
                      value={actorEmail}
                      onChange={(e) => {
                        setActorEmail(e.target.value);
                        setPage(1);
                      }}
                      leftIcon={<Search className="h-3.5 w-3.5" />}
                    />
                    <Input
                      label={t('finance.fromDate')}
                      type="date"
                      value={fromDate}
                      onChange={(e) => {
                        setFromDate(e.target.value);
                        setPage(1);
                      }}
                    />
                    <Input
                      label={t('finance.toDate')}
                      type="date"
                      value={toDate}
                      onChange={(e) => {
                        setToDate(e.target.value);
                        setPage(1);
                      }}
                    />
                    <div className="flex justify-end">
                      <Button
                        size="sm"
                        variant="secondary"
                        leftIcon={<Download className="h-3.5 w-3.5" />}
                        onClick={exportAuditCsv}
                        disabled={(logsQuery.data?.items.length ?? 0) === 0}
                      >
                        {t('finance.exportCsv')}
                      </Button>
                    </div>
                  </div>
                  <div className="flex flex-wrap gap-1.5">
                    {(
                      [
                        '',
                        'Create',
                        'Update',
                        'SoftDelete',
                        'Restore',
                        'UserRoleChanged',
                        'AdminDisabledTwoFactor',
                        'UserForceLoggedOut',
                        'TokenReuseDetected',
                      ] as const
                    ).map((act) => (
                      <Chip
                        key={act || 'all'}
                        label={act || t('common.all')}
                        selected={actionFilter === act}
                        onClick={() => {
                          setActionFilter(act);
                          setPage(1);
                        }}
                      />
                    ))}
                  </div>
                </div>

                {logsQuery.isError ? (
                  <ErrorState
                    title={t('common.somethingWentWrong')}
                    description={extractErrorMessage(logsQuery.error)}
                    onRetry={() => void logsQuery.refetch()}
                    retryLabel={t('common.retry')}
                  />
                ) : logsQuery.isLoading ? (
                  <CardSkeleton rows={5} />
                ) : (logsQuery.data?.items.length ?? 0) === 0 ? (
                  <EmptyState icon={<History className="h-5 w-5" />} title={t('audit.noLogs')} />
                ) : (
                  <>
                    <div className="space-y-2.5">
                      {logsQuery.data?.items.map((log) => (
                        <Card key={log.id} padding="sm" className="space-y-2">
                          <div className="flex flex-wrap items-center justify-between gap-2">
                            <div className="flex flex-wrap items-center gap-2">
                              <Badge
                                tone={
                                  log.action === 'SoftDelete'
                                    ? 'danger'
                                    : log.action === 'Restore' || log.action === 'Create'
                                      ? 'success'
                                      : 'info'
                                }
                              >
                                {log.action}
                              </Badge>
                              <span className="font-semibold text-ds-sm text-fg">{log.entityName}</span>
                              <span className="font-mono text-ds-xs text-fg-secondary">{log.entityId.slice(0, 8)}</span>
                            </div>
                            <span className="text-ds-xs text-fg-secondary tabular-nums">
                              {log.userEmail ?? 'system'} · {new Date(log.occurredAt).toLocaleString(intlLocale)}
                            </span>
                          </div>
                          {(log.oldValues || log.newValues) && (
                            <div className="grid gap-2 sm:grid-cols-2 text-[11px] font-mono">
                              {log.oldValues && (
                                <pre className="overflow-x-auto rounded bg-surface p-2 text-fg-secondary">
                                  - {log.oldValues}
                                </pre>
                              )}
                              {log.newValues && (
                                <pre className="overflow-x-auto rounded bg-surface p-2 text-fg">
                                  + {log.newValues}
                                </pre>
                              )}
                            </div>
                          )}
                        </Card>
                      ))}
                    </div>

                    {logsQuery.data && logsQuery.data.totalPages > 1 && (
                      <Pagination
                        page={page}
                        totalPages={logsQuery.data.totalPages}
                        onPageChange={setPage}
                        previousLabel={t('common.previous')}
                        nextLabel={t('common.next')}
                        pageLabel={t('common.page')}
                        ofLabel={t('common.of')}
                      />
                    )}
                  </>
                )}
              </div>
            ),
          },
          {
            value: 'recycle',
            label: t('audit.recycleTab'),
            icon: <Trash2 className="h-4 w-4" />,
            content: (
              <div className="space-y-4">
                <div className="flex flex-wrap gap-1.5">
                  {RECYCLE_TYPES.map((type) => (
                    <Chip
                      key={type}
                      label={t(`recycle.${type}`)}
                      selected={recycleType === type}
                      onClick={() => setRecycleType(type)}
                    />
                  ))}
                </div>

                {deletedQuery.isError ? (
                  <ErrorState
                    title={t('common.somethingWentWrong')}
                    description={extractErrorMessage(deletedQuery.error)}
                    onRetry={() => void deletedQuery.refetch()}
                    retryLabel={t('common.retry')}
                  />
                ) : deletedQuery.isLoading ? (
                  <CardSkeleton rows={3} />
                ) : (deletedQuery.data?.length ?? 0) === 0 ? (
                  <EmptyState icon={<Trash2 className="h-5 w-5" />} title={t('audit.noDeletedRecords')} />
                ) : (
                  <Card padding="none" className="divide-y divide-border-subtle overflow-hidden">
                    {deletedQuery.data?.map((rec) => (
                      <div key={rec.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
                        <div className="min-w-0">
                          <div className="text-ds-sm font-medium text-fg truncate">{rec.label}</div>
                          <div className="text-ds-xs text-fg-secondary">
                            {t('audit.deletedAt')}:{' '}
                            {rec.deletedAt ? new Date(rec.deletedAt).toLocaleString(intlLocale) : '-'}
                          </div>
                        </div>
                        <Button
                          variant="secondary"
                          size="sm"
                          leftIcon={<RotateCcw className="h-3.5 w-3.5" />}
                          onClick={() => setRestoreTarget(rec)}
                        >
                          {t('audit.restore')}
                        </Button>
                      </div>
                    ))}
                  </Card>
                )}
              </div>
            ),
          },
        ]}
      />

      <ConfirmDialog
        open={Boolean(restoreTarget)}
        onOpenChange={(open) => !open && setRestoreTarget(null)}
        title={t('audit.restoreConfirmTitle')}
        description={t('audit.restoreConfirmDesc')}
        confirmLabel={t('audit.restore')}
        cancelLabel={t('common.cancel')}
        loading={restoreMutation.isPending}
        onConfirm={() => {
          if (restoreTarget) restoreMutation.mutate(restoreTarget);
        }}
      />
    </div>
  );
}
