import { useQuery } from '@tanstack/react-query';
import { Wrench } from 'lucide-react';
import { Link } from 'react-router-dom';
import { useLocale } from '../i18n/useLocale';
import { api } from '../lib/api';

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

interface MaintenanceBannerProps {
  variant?: 'bar' | 'card' | 'landing';
  userRole?: string | null;
}

export function MaintenanceBanner({ variant = 'bar', userRole }: MaintenanceBannerProps) {
  const { locale, to } = useLocale();
  const isEn = locale === 'en';
  const activeWindow = useActiveMaintenance();
  if (!activeWindow) {
    return null;
  }

  const etaText = activeWindow.estimatedEndsAtUtc
    ? new Date(activeWindow.estimatedEndsAtUtc).toLocaleString(isEn ? 'en-US' : 'vi-VN', {
        hour: '2-digit',
        minute: '2-digit',
        day: '2-digit',
        month: '2-digit',
      })
    : null;

  const isSuperAdmin = userRole === 'SuperAdmin';

  if (variant === 'card') {
    return (
      <div
        role="status"
        className="mb-4 rounded-xl border border-amber-300 bg-amber-50 p-3.5 text-ds-xs text-amber-950 dark:border-amber-700/70 dark:bg-amber-950/50 dark:text-amber-100"
      >
        <div className="flex items-start gap-2.5">
          <Wrench className="mt-0.5 h-4 w-4 shrink-0 text-amber-700 dark:text-amber-300" aria-hidden="true" />
          <div className="min-w-0 space-y-1">
            <p className="font-semibold">
              {isEn ? 'System maintenance in progress' : 'Hệ thống đang bảo trì'}
            </p>
            <p className="leading-relaxed opacity-90">{activeWindow.message}</p>
            <p className="opacity-80">
              {isEn
                ? 'Sign-in is temporarily paused for centers, teachers, students, and parents (SuperAdmin access remains open).'
                : 'Tạm khóa đăng nhập đối với trung tâm, giáo viên, học viên và phụ huynh (chỉ SuperAdmin vẫn đăng nhập được).'}
              {etaText ? ` ${isEn ? 'ETA:' : 'Dự kiến xong:'} ${etaText}.` : ''}
            </p>
            <Link
              to={to('/status')}
              className="inline-block font-medium underline underline-offset-2 hover:opacity-80"
            >
              {isEn ? 'View system status' : 'Xem trạng thái hệ thống'}
            </Link>
          </div>
        </div>
      </div>
    );
  }

  const wrapperClass =
    variant === 'landing'
      ? 'border-b border-amber-300 bg-amber-50 px-4 pb-3 pt-20 sm:pt-24 text-ds-sm text-amber-950 dark:border-amber-700/70 dark:bg-amber-950/60 dark:text-amber-100'
      : 'border-b border-amber-300 bg-amber-50 px-4 py-2.5 text-ds-sm text-amber-950 dark:border-amber-700/70 dark:bg-amber-950/60 dark:text-amber-100';

  return (
    <div role="status" className={wrapperClass}>
      <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-2 sm:px-2 lg:px-4">
        <div className="flex items-start gap-2.5 min-w-0">
          <Wrench className="mt-0.5 h-4 w-4 shrink-0 text-amber-700 dark:text-amber-300" aria-hidden="true" />
          <div className="min-w-0">
            <p className="font-semibold">
              {isEn ? 'Scheduled / Active Maintenance' : 'Hệ thống đang trong thời gian bảo trì'}
              {etaText ? ` • ${isEn ? 'ETA' : 'Dự kiến xong'}: ${etaText}` : ''}
            </p>
            <p className="text-ds-xs opacity-90">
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
          className="inline-flex shrink-0 items-center rounded-pill border border-amber-400/70 bg-amber-100/80 px-3 py-1 text-ds-xs font-medium text-amber-950 hover:bg-amber-200/80 dark:border-amber-600 dark:bg-amber-900/60 dark:text-amber-100 dark:hover:bg-amber-800/60 transition-colors"
        >
          {isEn ? 'System Status' : 'Trạng thái hệ thống'}
        </Link>
      </div>
    </div>
  );
}
