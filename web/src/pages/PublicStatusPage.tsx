import { useQuery } from '@tanstack/react-query';
import { Activity, AlertTriangle, CheckCircle2, Moon, Sun, Wrench } from 'lucide-react';
import { Link } from 'react-router-dom';
import { defaultRouteForRole } from '../components/RoleGuard';
import { Badge, Button, Card, IconButton, Skeleton } from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import { cn } from '../lib/cn';
import { useTheme } from '../lib/theme';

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

type ServiceStatus = 'Operational' | 'Maintenance' | 'Degraded' | 'Outage';

const STATUS_SEVERITY: Record<ServiceStatus, number> = {
  Operational: 0,
  Maintenance: 1,
  Degraded: 2,
  Outage: 3,
};

function normalizeStatus(raw?: string): ServiceStatus {
  if (raw === 'Outage' || raw === 'Degraded' || raw === 'Maintenance') return raw;
  return 'Operational';
}

function worstStatus(statuses: ServiceStatus[]): ServiceStatus {
  return statuses.reduce<ServiceStatus>(
    (acc, cur) => (STATUS_SEVERITY[cur] > STATUS_SEVERITY[acc] ? cur : acc),
    'Operational'
  );
}

export function PublicStatusPage() {
  const { locale, to, switchLocale } = useLocale();
  const { resolvedTheme, toggleTheme } = useTheme();
  const { user } = useAuth();
  const isEn = locale === 'en';
  const dateLocale = isEn ? 'en-US' : 'vi-VN';

  const statusQuery = useQuery({
    queryKey: ['public-status-page'],
    queryFn: async () => (await api.get<PublicStatusPageDto>('/public/status')).data,
    refetchInterval: 60_000,
  });

  const data = statusQuery.data;
  const hasActiveMaintenance = (data?.activeMaintenanceWindows.length ?? 0) > 0;
  const overallStatus = normalizeStatus(data?.overallStatus);

  const overallTone =
    overallStatus === 'Operational'
      ? 'success'
      : overallStatus === 'Maintenance'
        ? 'warning'
        : overallStatus === 'Outage'
          ? 'danger'
          : 'warning';

  const overallLabel =
    overallStatus === 'Operational'
      ? isEn
        ? 'All Systems Operational'
        : 'Hoạt động bình thường'
      : overallStatus === 'Maintenance'
        ? isEn
          ? 'Under Maintenance'
          : 'Đang bảo trì'
        : overallStatus === 'Outage'
          ? isEn
            ? 'Service Disruption'
            : 'Đang gián đoạn'
          : isEn
            ? 'Degraded Performance'
            : 'Chậm hơn bình thường';

  const statusLabel = (s: ServiceStatus) => {
    if (s === 'Operational') return isEn ? 'Operational' : 'Hoạt động bình thường';
    if (s === 'Maintenance') return isEn ? 'Maintenance' : 'Đang bảo trì';
    if (s === 'Outage') return isEn ? 'Disrupted' : 'Đang gián đoạn';
    return isEn ? 'Degraded' : 'Chậm hơn bình thường';
  };

  const componentMap = new Map(
    (data?.components ?? []).map((c) => [c.name.toLowerCase(), normalizeStatus(c.status)])
  );

  const customerServices: Array<{ id: string; title: string; subtitle: string; status: ServiceStatus }> = [
    {
      id: 'core',
      title: isEn ? 'Online Exams & Classroom' : 'Thi trực tuyến & Quản lý lớp học',
      subtitle: isEn
        ? 'Sign-in, exam taking, gradebook, and attendance'
        : 'Đăng nhập, làm bài thi, sổ điểm và điểm danh',
      status: worstStatus([
        componentMap.get('api') ?? 'Operational',
        componentMap.get('database') ?? 'Operational',
        hasActiveMaintenance ? 'Maintenance' : 'Operational',
      ]),
    },
    {
      id: 'storage',
      title: isEn ? 'Learning Materials & Files' : 'Tài liệu & Tệp đính kèm',
      subtitle: isEn
        ? 'Uploaded documents, images, and audio files'
        : 'Tài liệu học tập, hình ảnh và tệp âm thanh',
      status: componentMap.get('storage') ?? 'Operational',
    },
    {
      id: 'comms-ai',
      title: isEn ? 'Notifications & AI Assistant' : 'Thông báo & Trợ lý AI',
      subtitle: isEn
        ? 'Email notifications and AI study/grading support'
        : 'Gửi email thông báo và hỗ trợ AI',
      status: worstStatus([
        componentMap.get('email') ?? 'Operational',
        componentMap.get('backgroundworkers') ?? 'Operational',
        componentMap.get('aiassistant') ?? 'Operational',
      ]),
    },
  ];

  const formatTime = (iso: string) =>
    new Date(iso).toLocaleString(dateLocale, {
      hour: '2-digit',
      minute: '2-digit',
      day: '2-digit',
      month: '2-digit',
      year: 'numeric',
    });

  return (
    <div className="min-h-screen flex flex-col bg-surface/40 text-fg">
      {/* Clean Top Navigation Bar */}
      <header className="sticky top-0 z-20 border-b border-border bg-bg/90 backdrop-blur-md">
        <div className="mx-auto flex h-14 max-w-3xl items-center justify-between gap-3 px-4">
          <Link to={to('/')} className="flex items-center gap-2.5 font-semibold text-fg">
            <img src="/logo/logo-2-icon.png" alt="" aria-hidden="true" className="h-7 w-7 object-contain" />
            <span className="text-ds-base tracking-tight">VinaExam</span>
          </Link>

          <div className="flex items-center gap-2">
            <Link to={to('/')}>
              <Button size="sm" variant="text">
                {isEn ? 'Home' : 'Trang chủ'}
              </Button>
            </Link>
            {user ? (
              <Link to={to(defaultRouteForRole(user.role))}>
                <Button size="sm" variant="secondary">
                  {isEn ? 'Dashboard' : 'Vào ứng dụng'}
                </Button>
              </Link>
            ) : (
              <Link to={to('/login')}>
                <Button size="sm" variant="secondary">
                  {isEn ? 'Sign In' : 'Đăng nhập'}
                </Button>
              </Link>
            )}

            <div className="inline-flex items-center rounded-pill border border-border bg-bg p-0.5 text-ds-xs">
              {(['vi', 'en'] as const).map((code) => (
                <button
                  key={code}
                  type="button"
                  onClick={() => switchLocale(code)}
                  className={cn(
                    'rounded-pill px-2 py-0.5 font-medium uppercase transition-colors',
                    locale === code ? 'bg-primary text-primary-fg' : 'text-fg-secondary hover:text-fg'
                  )}
                >
                  {code}
                </button>
              ))}
            </div>

            <IconButton
              aria-label={resolvedTheme === 'dark' ? 'Light mode' : 'Dark mode'}
              variant="bordered"
              size="sm"
              onClick={toggleTheme}
            >
              {resolvedTheme === 'dark' ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
            </IconButton>
          </div>
        </div>
      </header>

      <main className="flex-1 py-8 px-4">
        <div className="mx-auto max-w-3xl space-y-5">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <h1 className="text-ds-2xl font-bold text-fg flex items-center gap-2">
                <Activity className="h-5 w-5 text-accent" aria-hidden="true" />
                {isEn ? 'System Status' : 'Trạng thái hệ thống'}
              </h1>
              <p className="mt-1 text-ds-sm text-fg-secondary">
                {isEn
                  ? 'Live operational status and maintenance announcements.'
                  : 'Cập nhật tình trạng hoạt động và thông báo bảo trì của VinaExam.'}
              </p>
            </div>
            {data && <Badge tone={overallTone}>{overallLabel}</Badge>}
          </div>

          {statusQuery.isLoading ? (
            <div className="space-y-3">
              <Skeleton className="h-24 w-full" />
              <Skeleton className="h-44 w-full" />
            </div>
          ) : statusQuery.isError || !data ? (
            <Card className="p-6 text-center text-danger text-ds-sm">
              {extractErrorMessage(statusQuery.error)}
            </Card>
          ) : (
            <>
              {data.activeMaintenanceWindows.length > 0 && (
                <Card className="space-y-2 border-border bg-bg">
                  <div className="flex items-center gap-2 font-semibold text-ds-sm text-fg">
                    <Wrench className="h-4 w-4 text-warning" aria-hidden="true" />
                    {isEn ? 'Active Maintenance' : 'Thông báo bảo trì'}
                  </div>
                  {data.activeMaintenanceWindows.map((w) => (
                    <div key={w.id} className="space-y-1 text-ds-sm text-fg-secondary">
                      <p className="text-fg">{w.message}</p>
                      <p className="text-ds-xs">
                        {isEn ? 'Started:' : 'Bắt đầu:'} {formatTime(w.startsAtUtc)}
                        {w.estimatedEndsAtUtc
                          ? ` · ${isEn ? 'Estimated completion:' : 'Dự kiến hoàn tất:'} ${formatTime(w.estimatedEndsAtUtc)}`
                          : ''}
                      </p>
                      <p className="text-ds-xs">
                        {isEn
                          ? 'In-progress exams continue saving and submitting normally.'
                          : 'Các bài thi đang làm dở vẫn tự động lưu và nộp bình thường.'}
                      </p>
                    </div>
                  ))}
                </Card>
              )}

              {data.activeIncidents.length > 0 && (
                <Card className="space-y-3 border-border bg-bg">
                  <div className="flex items-center gap-2 font-semibold text-ds-sm text-fg">
                    <AlertTriangle className="h-4 w-4 text-warning" aria-hidden="true" />
                    {isEn ? 'Active Incidents' : 'Sự cố đang xử lý'}
                  </div>
                  {data.activeIncidents.map((inc) => (
                    <div key={inc.id} className="border-t border-border/60 pt-2.5 space-y-1">
                      <p className="font-semibold text-ds-sm text-fg">{inc.title}</p>
                      <p className="text-ds-xs text-fg-secondary">{inc.message}</p>
                    </div>
                  ))}
                </Card>
              )}

              <Card className="divide-y divide-border bg-bg">
                {customerServices.map((svc) => (
                  <div key={svc.id} className="py-3.5 flex items-center justify-between gap-4">
                    <div className="min-w-0">
                      <p className="text-ds-sm font-medium text-fg">{svc.title}</p>
                      <p className="text-ds-xs text-fg-secondary">{svc.subtitle}</p>
                    </div>
                    <span
                      className={cn(
                        'inline-flex shrink-0 items-center gap-1.5 text-ds-xs font-medium',
                        svc.status === 'Operational'
                          ? 'text-success'
                          : svc.status === 'Outage'
                            ? 'text-danger'
                            : 'text-warning'
                      )}
                    >
                      {svc.status === 'Operational' ? (
                        <CheckCircle2 className="h-4 w-4" aria-hidden="true" />
                      ) : svc.status === 'Maintenance' ? (
                        <Wrench className="h-4 w-4" aria-hidden="true" />
                      ) : (
                        <AlertTriangle className="h-4 w-4" aria-hidden="true" />
                      )}
                      {statusLabel(svc.status)}
                    </span>
                  </div>
                ))}
              </Card>

              {data.recentResolvedIncidents.length > 0 && (
                <Card className="space-y-3 bg-bg">
                  <h2 className="text-ds-sm font-semibold text-fg">
                    {isEn ? 'Recent Resolved Updates' : 'Cập nhật đã khắc phục gần đây'}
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
                {isEn ? 'Last updated:' : 'Cập nhật lúc:'} {formatTime(data.checkedAt)}
              </p>
            </>
          )}
        </div>
      </main>
    </div>
  );
}
