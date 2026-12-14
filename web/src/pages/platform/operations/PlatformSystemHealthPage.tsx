import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Activity, AlertTriangle, CheckCircle2, Mail, RefreshCw, RotateCcw, Server } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, EmptyState, Select, Skeleton, useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime } from '../shared/types';

interface WorkerSnapshot {
  workerName: string;
  expectedInterval: string;
  lastBeatAtUtc?: string | null;
  successCount: number;
  errorCount: number;
  lastError?: string | null;
  isStale: boolean;
}

interface SystemHealthResponse {
  checkedAtUtc: string;
  databaseHealthy: boolean;
  emailProvider: string;
  outboxPendingCount: number;
  outboxFailedCount: number;
  outboxSentLast24Hours: number;
  unmatchedWebhooksCount: number;
  nearStorageLimitTenantsCount: number;
  runtimeMetrics: {
    uptimeSeconds?: number;
    workers?: WorkerSnapshot[];
    [key: string]: unknown;
  };
  alerts: Array<{
    code: string;
    severity: string;
    title: string;
    detail: string;
  }>;
}

interface OutboxEmailItem {
  id: string;
  tenantId?: string | null;
  tenantName?: string | null;
  maskedRecipient: string;
  subject: string;
  status: 'Sent' | 'Pending' | 'Failed' | string;
  attempts: number;
  lastError?: string | null;
  occurredAt: string;
  processedAt?: string | null;
}

export function PlatformSystemHealthPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();
  const [outboxStatus, setOutboxStatus] = useState('ALL');

  const healthQuery = useQuery({
    queryKey: ['platform-system-health'],
    queryFn: async () => (await api.get<SystemHealthResponse>('/platform/operations/system-health')).data,
    refetchInterval: 30_000,
  });

  const outboxQuery = useQuery({
    queryKey: ['platform-outbox-emails', outboxStatus],
    queryFn: async () => {
      const qs = outboxStatus !== 'ALL' ? `?status=${outboxStatus}` : '';
      return (await api.get<OutboxEmailItem[]>(`/platform/operations/outbox${qs}`)).data;
    },
  });

  const retryMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/platform/operations/outbox/${id}/retry`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-outbox-emails'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-system-health'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      toast({ tone: 'success', title: isEn ? 'Email queued for retry.' : 'Đã đưa email vào hàng đợi gửi lại.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const data = healthQuery.data;
  const workers = (data?.runtimeMetrics?.workers ?? []) as WorkerSnapshot[];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {isEn ? 'System Health & Operations Monitor' : 'Trung tâm Sức khỏe Hệ thống'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Live API/Database status, background worker heartbeats, operational alerts, and platform email outbox queue.'
              : 'Theo dõi trạng thái API/DB, heartbeat các worker nền, cảnh báo ngưỡng và hàng đợi email toàn nền tảng.'}
          </p>
        </div>
        <Button
          size="sm"
          variant="secondary"
          leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
          loading={healthQuery.isFetching}
          onClick={() => {
            void healthQuery.refetch();
            void outboxQuery.refetch();
          }}
        >
          {isEn ? 'Refresh' : 'Làm mới'}
        </Button>
      </div>

      {healthQuery.isLoading ? (
        <Skeleton className="h-44 w-full" />
      ) : !data ? (
        <Card className="p-6 text-center text-ds-sm text-danger">{extractErrorMessage(healthQuery.error)}</Card>
      ) : (
        <>
          {/* Infrastructure Status Cards */}
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Card className="space-y-1">
              <div className="text-ds-xs text-fg-secondary flex items-center gap-1.5">
                <Server className="h-3.5 w-3.5" aria-hidden="true" /> PostgreSQL DB
              </div>
              <div className="flex items-center gap-2">
                <Badge tone={data.databaseHealthy ? 'success' : 'danger'}>
                  {data.databaseHealthy ? 'Healthy' : 'Unreachable'}
                </Badge>
              </div>
              <p className="text-ds-xs text-fg-secondary">Email: {data.emailProvider}</p>
            </Card>
            <Card className="space-y-1">
              <div className="text-ds-xs text-fg-secondary">{isEn ? 'Outbox Sent (24h)' : 'Email đã gửi (24h)'}</div>
              <div className="text-ds-xl font-semibold text-fg">{data.outboxSentLast24Hours}</div>
              <p className="text-ds-xs text-fg-secondary">
                {isEn ? 'Pending:' : 'Đang chờ:'} {data.outboxPendingCount} · {isEn ? 'Failed:' : 'Lỗi:'} {data.outboxFailedCount}
              </p>
            </Card>
            <Card className="space-y-1">
              <div className="text-ds-xs text-fg-secondary">{isEn ? 'Unmatched Webhooks' : 'Webhook chưa khớp'}</div>
              <div className="text-ds-xl font-semibold text-fg">{data.unmatchedWebhooksCount}</div>
              <p className="text-ds-xs text-fg-secondary">
                {isEn ? 'Tenants ≥90% storage:' : 'Tenant ≥90% dung lượng:'} {data.nearStorageLimitTenantsCount}
              </p>
            </Card>
            <Card className="space-y-1">
              <div className="text-ds-xs text-fg-secondary">{isEn ? 'Active Alerts' : 'Cảnh báo đang mở'}</div>
              <div className={`text-ds-xl font-semibold ${data.alerts.length > 0 ? 'text-danger' : 'text-success'}`}>
                {data.alerts.length}
              </div>
              <p className="text-ds-xs text-fg-secondary">{formatDateTime(data.checkedAtUtc, i18n.language)}</p>
            </Card>
          </div>

          {/* Threshold Alerts */}
          <Card className="space-y-3">
            <h2 className="text-ds-base font-semibold text-fg flex items-center gap-2">
              {data.alerts.length > 0 ? (
                <AlertTriangle className="h-4 w-4 text-warning" aria-hidden="true" />
              ) : (
                <CheckCircle2 className="h-4 w-4 text-success" aria-hidden="true" />
              )}
              {isEn ? 'Operational Alerts' : 'Cảnh báo vận hành theo ngưỡng'}
            </h2>
            {data.alerts.length === 0 ? (
              <p className="text-ds-xs text-fg-secondary">
                {isEn ? 'All systems and workers are operating within normal thresholds.' : 'Mọi dịch vụ và worker đang hoạt động trong ngưỡng bình thường.'}
              </p>
            ) : (
              <div className="space-y-2">
                {data.alerts.map((a, idx) => (
                  <div key={`${a.code}-${idx}`} className="rounded-control border border-warning/40 bg-warning/10 p-3 text-ds-xs flex items-start justify-between gap-2">
                    <div>
                      <p className="font-semibold text-fg">{a.title}</p>
                      <p className="text-fg-secondary">{a.detail}</p>
                    </div>
                    <Badge tone={a.severity === 'Critical' ? 'danger' : 'warning'}>{a.severity}</Badge>
                  </div>
                ))}
              </div>
            )}
          </Card>

          {/* Background Workers Heartbeats */}
          <Card className="space-y-3">
            <h2 className="text-ds-base font-semibold text-fg flex items-center gap-2">
              <Activity className="h-4 w-4 text-accent" aria-hidden="true" />
              {isEn ? 'Background Workers Heartbeat' : 'Heartbeat các Worker nền'}
            </h2>
            {workers.length === 0 ? (
              <p className="text-ds-xs text-fg-secondary">{isEn ? 'No workers registered yet.' : 'Chưa có worker nào báo heartbeat.'}</p>
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full min-w-[680px] text-left text-ds-xs">
                  <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
                    <tr>
                      <th className="px-3 py-2.5">Worker</th>
                      <th className="px-3 py-2.5">{isEn ? 'Status' : 'Trạng thái'}</th>
                      <th className="px-3 py-2.5">{isEn ? 'Last Beat' : 'Lần chạy cuối'}</th>
                      <th className="px-3 py-2.5 text-right">{isEn ? 'Success / Error' : 'Thành công / Lỗi'}</th>
                      <th className="px-3 py-2.5">{isEn ? 'Last Error' : 'Lỗi gần nhất'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {workers.map((w) => (
                      <tr key={w.workerName}>
                        <td className="px-3 py-2 font-mono font-semibold text-fg">{w.workerName}</td>
                        <td className="px-3 py-2">
                          <Badge tone={w.isStale ? 'danger' : w.lastError ? 'warning' : 'success'}>
                            {w.isStale ? 'Stale' : w.lastError ? 'Error' : 'Healthy'}
                          </Badge>
                        </td>
                        <td className="px-3 py-2 text-fg-secondary whitespace-nowrap">
                          {formatDateTime(w.lastBeatAtUtc, i18n.language)}
                        </td>
                        <td className="px-3 py-2 text-right font-mono">
                          {w.successCount} / {w.errorCount}
                        </td>
                        <td className="px-3 py-2 text-danger max-w-[240px] truncate" title={w.lastError ?? ''}>
                          {w.lastError ?? '-'}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>

          {/* Platform-wide Outbox Email Queue */}
          <Card className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-ds-base font-semibold text-fg flex items-center gap-2">
                <Mail className="h-4 w-4 text-accent" aria-hidden="true" />
                {isEn ? 'Platform Email Outbox Queue' : 'Hàng đợi Email toàn nền tảng'}
              </h2>
              <div className="w-44">
                <Select
                  value={outboxStatus}
                  onValueChange={setOutboxStatus}
                  options={[
                    { value: 'ALL', label: isEn ? 'All statuses' : 'Tất cả' },
                    { value: 'Failed', label: 'Failed (Dead-letter)' },
                    { value: 'Pending', label: 'Pending' },
                    { value: 'Sent', label: 'Sent' },
                  ]}
                />
              </div>
            </div>

            {outboxQuery.isLoading ? (
              <Skeleton className="h-32 w-full" />
            ) : !outboxQuery.data?.length ? (
              <EmptyState title={isEn ? 'No email messages in queue' : 'Không có email nào trong danh sách'} />
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full min-w-[740px] text-left text-ds-xs">
                  <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
                    <tr>
                      <th className="px-3 py-2.5">{isEn ? 'Time' : 'Thời gian'}</th>
                      <th className="px-3 py-2.5">{isEn ? 'Tenant' : 'Trung tâm'}</th>
                      <th className="px-3 py-2.5">{isEn ? 'Recipient (Masked)' : 'Người nhận (đã che)'}</th>
                      <th className="px-3 py-2.5">{isEn ? 'Subject' : 'Tiêu đề'}</th>
                      <th className="px-3 py-2.5">{isEn ? 'Status' : 'Trạng thái'}</th>
                      <th className="px-3 py-2.5 text-right">{isEn ? 'Action' : 'Thao tác'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {outboxQuery.data.map((m) => (
                      <tr key={m.id}>
                        <td className="px-3 py-2 text-fg-secondary whitespace-nowrap">
                          {formatDateTime(m.occurredAt, i18n.language)}
                        </td>
                        <td className="px-3 py-2 font-medium">{m.tenantName ?? 'Platform'}</td>
                        <td className="px-3 py-2 font-mono">{m.maskedRecipient}</td>
                        <td className="px-3 py-2 max-w-[220px] truncate" title={m.lastError ?? m.subject}>
                          <div>{m.subject}</div>
                          {m.lastError && <div className="text-danger truncate">{m.lastError}</div>}
                        </td>
                        <td className="px-3 py-2 whitespace-nowrap">
                          <Badge tone={m.status === 'Sent' ? 'success' : m.status === 'Failed' ? 'danger' : 'warning'}>
                            {m.status} ({m.attempts})
                          </Badge>
                        </td>
                        <td className="px-3 py-2 text-right">
                          {m.status !== 'Sent' && (
                            <Button
                              size="sm"
                              variant="secondary"
                              leftIcon={<RotateCcw className="h-3.5 w-3.5" />}
                              loading={retryMutation.isPending}
                              onClick={() => retryMutation.mutate(m.id)}
                            >
                              {isEn ? 'Retry' : 'Gửi lại'}
                            </Button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>
        </>
      )}
    </div>
  );
}
