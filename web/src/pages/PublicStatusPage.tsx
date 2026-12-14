import { useQuery } from '@tanstack/react-query';
import { Activity, AlertTriangle, CheckCircle2, Wrench } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Card, Skeleton } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';

interface PublicStatusPageDto {
  overallStatus: 'Operational' | 'Degraded' | 'Maintenance' | 'Outage' | string;
  checkedAt: string;
  components: Array<{
    name: string;
    status: string;
    summary: string;
  }>;
  activeMaintenanceWindows: Array<{
    id: string;
    message: string;
    startsAtUtc: string;
    estimatedEndsAtUtc?: string | null;
  }>;
  activeIncidents: Array<{
    id: string;
    title: string;
    component: string;
    severity: string;
    state: string;
    message: string;
    updatedAt: string;
  }>;
  recentResolvedIncidents: Array<{
    id: string;
    title: string;
    component: string;
    severity: string;
    message: string;
    resolvedAt?: string | null;
  }>;
}

export function PublicStatusPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();

  const statusQuery = useQuery({
    queryKey: ['public-status-page'],
    queryFn: async () => (await api.get<PublicStatusPageDto>('/public/status')).data,
    refetchInterval: 60_000,
  });

  const data = statusQuery.data;

  const overallTone =
    data?.overallStatus === 'Operational'
      ? 'success'
      : data?.overallStatus === 'Maintenance'
        ? 'info'
        : data?.overallStatus === 'Outage'
          ? 'danger'
          : 'warning';

  return (
    <div className="min-h-screen bg-bg text-fg py-10 px-4">
      <div className="max-w-3xl mx-auto space-y-6">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <Link to={to('/')} className="text-ds-xs font-medium text-accent hover:underline">
              ← VinaExam
            </Link>
            <h1 className="text-ds-2xl font-bold text-fg mt-1 flex items-center gap-2">
              <Activity className="h-6 w-6 text-accent" aria-hidden="true" />
              {isEn ? 'VinaExam System Status' : 'Trạng thái hệ thống VinaExam'}
            </h1>
          </div>
          {data && (
            <Badge tone={overallTone}>
              {data.overallStatus === 'Operational'
                ? isEn ? 'All Systems Operational' : 'Mọi hệ thống hoạt động bình thường'
                : data.overallStatus}
            </Badge>
          )}
        </div>

        {statusQuery.isLoading ? (
          <div className="space-y-3">
            <Skeleton className="h-24 w-full" />
            <Skeleton className="h-48 w-full" />
          </div>
        ) : statusQuery.isError || !data ? (
          <Card className="p-6 text-center text-danger text-ds-sm">
            {extractErrorMessage(statusQuery.error)}
          </Card>
        ) : (
          <>
            {data.activeMaintenanceWindows.length > 0 && (
              <Card className="border-info/40 bg-info-bg/25 space-y-2">
                <div className="flex items-center gap-2 font-semibold text-ds-sm text-fg">
                  <Wrench className="h-4 w-4 text-info" aria-hidden="true" />
                  {isEn ? 'Scheduled / Active Maintenance' : 'Cửa sổ bảo trì đang/sắp diễn ra'}
                </div>
                {data.activeMaintenanceWindows.map((w) => (
                  <p key={w.id} className="text-ds-xs text-fg-secondary">
                    {w.message} ({new Date(w.startsAtUtc).toLocaleString()}
                    {w.estimatedEndsAtUtc ? ` → ${new Date(w.estimatedEndsAtUtc).toLocaleString()}` : ''})
                  </p>
                ))}
              </Card>
            )}

            {data.activeIncidents.length > 0 && (
              <Card className="border-warning/40 bg-warning-bg/25 space-y-3">
                <div className="flex items-center gap-2 font-semibold text-ds-sm text-fg">
                  <AlertTriangle className="h-4 w-4 text-warning" aria-hidden="true" />
                  {isEn ? 'Active Incidents' : 'Sự cố đang xử lý'}
                </div>
                {data.activeIncidents.map((inc) => (
                  <div key={inc.id} className="border-t border-border/60 pt-2 space-y-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="font-semibold text-ds-sm">{inc.title}</span>
                      <Badge tone="warning">{inc.state}</Badge>
                      <Badge tone="neutral">{inc.component}</Badge>
                    </div>
                    <p className="text-ds-xs text-fg-secondary">{inc.message}</p>
                  </div>
                ))}
              </Card>
            )}

            <Card className="divide-y divide-border">
              {data.components.map((comp) => (
                <div key={comp.name} className="py-3 flex items-center justify-between gap-3">
                  <div>
                    <p className="text-ds-sm font-medium text-fg">{comp.name}</p>
                    <p className="text-ds-xs text-fg-secondary">{comp.summary}</p>
                  </div>
                  <span
                    className={`inline-flex items-center gap-1.5 text-ds-xs font-medium ${
                      comp.status === 'Operational'
                        ? 'text-success'
                        : comp.status === 'Outage'
                          ? 'text-danger'
                          : 'text-warning'
                    }`}
                  >
                    <CheckCircle2 className="h-4 w-4" aria-hidden="true" />
                    {comp.status}
                  </span>
                </div>
              ))}
            </Card>

            {data.recentResolvedIncidents.length > 0 && (
              <Card className="space-y-3">
                <h2 className="text-ds-sm font-semibold text-fg">
                  {isEn ? 'Recent Resolved Incidents' : 'Sự cố đã khắc phục gần đây'}
                </h2>
                <div className="divide-y divide-border">
                  {data.recentResolvedIncidents.map((inc) => (
                    <div key={inc.id} className="py-2.5 space-y-0.5">
                      <div className="flex items-center justify-between gap-2">
                        <span className="text-ds-sm font-medium text-fg">{inc.title}</span>
                        <Badge tone="success">{isEn ? 'Resolved' : 'Đã khắc phục'}</Badge>
                      </div>
                      <p className="text-ds-xs text-fg-secondary">{inc.message}</p>
                    </div>
                  ))}
                </div>
              </Card>
            )}

            <p className="text-center text-ds-xs text-fg-tertiary">
              {isEn ? 'Last checked:' : 'Kiểm tra lúc:'} {new Date(data.checkedAt).toLocaleString()}
            </p>
          </>
        )}
      </div>
    </div>
  );
}
