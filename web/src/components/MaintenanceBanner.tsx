import { useQuery } from '@tanstack/react-query';
import { Wrench } from 'lucide-react';
import { Link } from 'react-router-dom';
import { useLocale } from '../i18n/useLocale';
import { api } from '../lib/api';
import { Button } from './ui';

export interface PublicStatusMaintenanceWindow {
  id: string;
  message: string;
  startsAtUtc: string;
  estimatedEndsAtUtc?: string | null;
}

interface PublicSystemStatusSummary {
  overallStatus: 'Operational' | 'Degraded' | 'Maintenance' | 'Outage' | string;
  activeMaintenanceWindows: PublicStatusMaintenanceWindow[];
}

export function useActiveMaintenance() {
  const statusQuery = useQuery({
    queryKey: ['public-system-status'],
    queryFn: async () => (await api.get<PublicSystemStatusSummary>('/public/status')).data,
    staleTime: 20_000,
    refetchInterval: 30_000,
    retry: 0,
  });

  return statusQuery.data?.activeMaintenanceWindows?.[0] ?? null;
}

function formatEta(iso?: string | null, isEn?: boolean): string | null {
  if (!iso) return null;
  return new Date(iso).toLocaleString(isEn ? 'en-US' : 'vi-VN', {
    hour: '2-digit',
    minute: '2-digit',
    day: '2-digit',
    month: '2-digit',
  });
}

interface MaintenanceAuthGateProps {
  maintenance: PublicStatusMaintenanceWindow;
  continueLabel: string;
  noteVi?: string;
  noteEn?: string;
  onContinue: () => void;
}

export function MaintenanceAuthGate({
  maintenance,
  continueLabel,
  noteVi = 'Tạm khóa đăng nhập đối với trung tâm, giáo viên, học viên và phụ huynh. Chỉ SuperAdmin mới có thể đăng nhập trong lúc bảo trì.',
  noteEn = 'Sign-in is temporarily paused for centers, teachers, students, and parents. Only SuperAdmin can sign in during maintenance.',
  onContinue,
}: MaintenanceAuthGateProps) {
  const { locale, to } = useLocale();
  const isEn = locale === 'en';
  const etaText = formatEta(maintenance.estimatedEndsAtUtc, isEn);

  return (
    <div className="mt-6 space-y-4">
      <div
        role="status"
        className="rounded-xl border border-border bg-surface/60 p-4 text-ds-sm text-fg"
      >
        <div className="flex items-start gap-2.5">
          <Wrench className="mt-0.5 h-4 w-4 shrink-0 text-warning" aria-hidden="true" />
          <div className="space-y-1.5 min-w-0">
            <p className="font-semibold text-fg">
              {isEn ? 'System maintenance in progress' : 'Hệ thống đang bảo trì'}
            </p>
            <p className="text-ds-xs leading-relaxed text-fg-secondary">{maintenance.message}</p>
            {etaText && (
              <p className="text-ds-xs text-fg-secondary">
                {isEn ? 'Estimated completion:' : 'Dự kiến hoàn tất:'} {etaText}
              </p>
            )}
            <p className="text-ds-xs text-fg-secondary">{isEn ? noteEn : noteVi}</p>
            <Link
              to={to('/status')}
              className="inline-block text-ds-xs font-medium text-accent hover:underline"
            >
              {isEn ? 'View system status' : 'Xem trạng thái hệ thống'}
            </Link>
          </div>
        </div>
      </div>

      <div className="flex flex-col-reverse sm:flex-row gap-2.5">
        <Link to={to('/')} className="flex-1">
          <Button type="button" variant="secondary" className="w-full whitespace-nowrap">
            {isEn ? 'Back to Home' : 'Quay về trang chủ'}
          </Button>
        </Link>
        <Button
          type="button"
          variant="primary"
          className="flex-1 whitespace-nowrap"
          onClick={onContinue}
        >
          {continueLabel}
        </Button>
      </div>
    </div>
  );
}

interface MaintenanceBannerProps {
  variant?: 'bar' | 'card';
  userRole?: string | null;
}

export function MaintenanceBanner({ variant = 'bar', userRole }: MaintenanceBannerProps) {
  const { locale, to } = useLocale();
  const isEn = locale === 'en';
  const activeWindow = useActiveMaintenance();
  if (!activeWindow) {
    return null;
  }

  const etaText = formatEta(activeWindow.estimatedEndsAtUtc, isEn);
  const isSuperAdmin = userRole === 'SuperAdmin';

  if (variant === 'card') {
    return (
      <div
        role="status"
        className="mb-4 rounded-xl border border-border bg-surface/60 p-3.5 text-ds-xs text-fg"
      >
        <div className="flex items-start gap-2.5">
          <Wrench className="mt-0.5 h-4 w-4 shrink-0 text-warning" aria-hidden="true" />
          <div className="min-w-0 space-y-1">
            <p className="font-semibold text-fg">
              {isEn ? 'System maintenance in progress' : 'Hệ thống đang bảo trì'}
            </p>
            <p className="leading-relaxed text-fg-secondary">{activeWindow.message}</p>
            {etaText && (
              <p className="text-fg-secondary">
                {isEn ? 'ETA:' : 'Dự kiến xong:'} {etaText}
              </p>
            )}
            <Link
              to={to('/status')}
              className="inline-block font-medium text-accent hover:underline"
            >
              {isEn ? 'View system status' : 'Xem trạng thái hệ thống'}
            </Link>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div
      role="status"
      className="border-b border-border bg-surface px-4 py-2.5 text-ds-sm text-fg"
    >
      <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-2 sm:px-2 lg:px-4">
        <div className="flex items-start gap-2.5 min-w-0">
          <Wrench className="mt-0.5 h-4 w-4 shrink-0 text-warning" aria-hidden="true" />
          <div className="min-w-0">
            <p className="font-semibold text-fg">
              {isEn ? 'Scheduled / Active Maintenance' : 'Hệ thống đang trong thời gian bảo trì'}
              {etaText ? ` • ${isEn ? 'ETA' : 'Dự kiến xong'}: ${etaText}` : ''}
            </p>
            <p className="text-ds-xs text-fg-secondary">
              {activeWindow.message}
              {isSuperAdmin
                ? isEn
                  ? ' (SuperAdmin mode: full access enabled.)'
                  : ' (Tài khoản SuperAdmin vẫn thao tác bình thường.)'
                : isEn
                  ? ' (Write operations & new logins are paused; active exams continue uninterrupted.)'
                  : ' (Tạm khóa đăng nhập mới & thao tác ghi; bài thi đang diễn ra vẫn lưu và nộp bình thường.)'}
            </p>
          </div>
        </div>
        <Link
          to={to('/status')}
          className="inline-flex shrink-0 items-center rounded-pill border border-border bg-bg px-3 py-1 text-ds-xs font-medium text-fg hover:bg-surface-hover transition-colors"
        >
          {isEn ? 'System Status' : 'Trạng thái hệ thống'}
        </Link>
      </div>
    </div>
  );
}
