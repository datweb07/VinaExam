import {
  AlertTriangle,
  ArrowLeft,
  Bell,
  CheckCheck,
  Clock,
  ExternalLink,
  Receipt,
  UserCheck,
} from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { useLocale } from '../i18n/useLocale';
import { cn } from '../lib/cn';
import type { NotificationDto } from '../lib/types';
import { Badge, Button, Drawer, EmptyState } from './ui';

export interface PlatformAlertSummary {
  pendingSignupsCount: number;
  pendingInvoicesCount: number;
  purgeQueueCount: number;
  systemAlertsCount: number;
  failedEmailsCount: number;
  staleWorkersCount: number;
}

interface NotificationDrawerProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  items: NotificationDto[];
  unreadCount: number;
  onMarkRead: (id: string) => void;
  onMarkAllRead: () => void;
  markingAllRead?: boolean;
  isSuperAdmin?: boolean;
  platformBadges?: PlatformAlertSummary;
}

function formatNotifTime(iso: string, lang: string): string {
  try {
    return new Date(iso).toLocaleString(lang === 'en' ? 'en-US' : 'vi-VN', {
      hour: '2-digit',
      minute: '2-digit',
      day: '2-digit',
      month: '2-digit',
      year: 'numeric',
    });
  } catch {
    return iso;
  }
}

function typeLabel(type: string, isEn: boolean): string {
  switch (type) {
    case 'ExamUpcoming':
      return isEn ? 'Exam' : 'Kỳ thi';
    case 'GradePublished':
      return isEn ? 'Grades' : 'Điểm số';
    case 'AssignmentDue':
      return isEn ? 'Assignment' : 'Bài tập';
    case 'InvoiceIssued':
    case 'InvoiceOverdue':
    case 'PaymentSucceeded':
      return isEn ? 'Billing' : 'Thanh toán';
    case 'AppealResolved':
      return isEn ? 'Appeal' : 'Phúc khảo';
    case 'PendingApprovalAlert':
      return isEn ? 'Approval' : 'Phê duyệt';
    default:
      return isEn ? 'System' : 'Hệ thống';
  }
}

export function NotificationDrawer({
  open,
  onOpenChange,
  items,
  unreadCount,
  onMarkRead,
  onMarkAllRead,
  markingAllRead,
  isSuperAdmin,
  platformBadges,
}: NotificationDrawerProps) {
  const { t, i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const navigate = useNavigate();

  const [filter, setFilter] = useState<'all' | 'unread'>('all');
  const [selected, setSelected] = useState<NotificationDto | null>(null);

  // Reset detail view when drawer closes
  useEffect(() => {
    if (!open) {
      setSelected(null);
    }
  }, [open]);

  const filteredItems = useMemo(
    () => (filter === 'unread' ? items.filter((n) => !n.isRead) : items),
    [items, filter]
  );

  function handleSelectItem(item: NotificationDto) {
    setSelected({ ...item, isRead: true });
    if (!item.isRead) {
      onMarkRead(item.id);
    }
  }

  function handleNavigateLink(linkUrl: string) {
    onOpenChange(false);
    if (/^https?:\/\//i.test(linkUrl)) {
      window.open(linkUrl, '_blank', 'noopener,noreferrer');
      return;
    }
    // Preserve locale prefix so SPA never flashes/redirects through RootLocaleRedirect
    const normalized = linkUrl.startsWith('/vi/') || linkUrl.startsWith('/en/')
      ? linkUrl
      : to(linkUrl.startsWith('/') ? linkUrl : `/${linkUrl}`);
    navigate(normalized);
  }

  const hasPlatformAlerts = Boolean(
    isSuperAdmin &&
      platformBadges &&
      (platformBadges.pendingSignupsCount > 0 ||
        platformBadges.pendingInvoicesCount > 0 ||
        platformBadges.systemAlertsCount > 0 ||
        platformBadges.failedEmailsCount > 0)
  );

  return (
    <Drawer
      open={open}
      onOpenChange={onOpenChange}
      side="right"
      title={
        selected
          ? isEn
            ? 'Notification Detail'
            : 'Chi tiết thông báo'
          : `${t('common.notifications')}${unreadCount > 0 ? ` (${unreadCount})` : ''}`
      }
      className="w-[420px] max-w-[92vw]"
    >
      {selected ? (
        <div className="space-y-4">
          <button
            type="button"
            onClick={() => setSelected(null)}
            className="inline-flex items-center gap-1.5 text-ds-xs font-medium text-fg-secondary hover:text-accent transition-colors"
          >
            <ArrowLeft className="h-3.5 w-3.5" aria-hidden="true" />
            {isEn ? 'Back to notifications' : 'Quay lại danh sách thông báo'}
          </button>

          <div className="rounded-ds-lg border border-border bg-surface p-4 space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <Badge tone="info">{typeLabel(selected.type, isEn)}</Badge>
              <span className="inline-flex items-center gap-1 text-ds-xs text-fg-secondary">
                <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                {formatNotifTime(selected.createdAt, i18n.language)}
              </span>
            </div>

            <h3 className="text-ds-base font-semibold text-fg leading-snug">{selected.title}</h3>

            <div className="border-t border-border pt-3 text-ds-sm text-fg leading-relaxed whitespace-pre-wrap break-words">
              {selected.message}
            </div>

            {selected.linkUrl && (
              <div className="pt-2">
                <Button
                  size="sm"
                  variant="secondary"
                  rightIcon={<ExternalLink className="h-3.5 w-3.5" />}
                  onClick={() => handleNavigateLink(selected.linkUrl!)}
                >
                  {isEn ? 'Open related page' : 'Mở trang liên quan'}
                </Button>
              </div>
            )}
          </div>
        </div>
      ) : (
        <div className="space-y-4">
          {/* SuperAdmin quick operational alerts */}
          {hasPlatformAlerts && platformBadges && (
            <div className="rounded-ds-lg border border-warning/40 bg-warning-bg/25 p-3 space-y-2">
              <div className="flex items-center gap-1.5 text-ds-xs font-semibold text-fg">
                <AlertTriangle className="h-3.5 w-3.5 text-warning" aria-hidden="true" />
                {isEn ? 'Platform Operational Alerts' : 'Cảnh báo vận hành nền tảng'}
              </div>
              <div className="space-y-1.5">
                {platformBadges.pendingSignupsCount > 0 && (
                  <button
                    type="button"
                    onClick={() => handleNavigateLink('/platform/signups')}
                    className="flex w-full items-center justify-between rounded-ds-sm bg-bg/80 px-2.5 py-2 text-left text-ds-xs hover:bg-surface-hover transition-colors"
                  >
                    <span className="inline-flex items-center gap-1.5 text-fg">
                      <UserCheck className="h-3.5 w-3.5 text-accent" aria-hidden="true" />
                      {isEn ? 'Pending tenant signups' : 'Yêu cầu đăng ký chờ duyệt'}
                    </span>
                    <Badge tone="danger">{platformBadges.pendingSignupsCount}</Badge>
                  </button>
                )}
                {platformBadges.pendingInvoicesCount > 0 && (
                  <button
                    type="button"
                    onClick={() => handleNavigateLink('/platform/billing')}
                    className="flex w-full items-center justify-between rounded-ds-sm bg-bg/80 px-2.5 py-2 text-left text-ds-xs hover:bg-surface-hover transition-colors"
                  >
                    <span className="inline-flex items-center gap-1.5 text-fg">
                      <Receipt className="h-3.5 w-3.5 text-accent" aria-hidden="true" />
                      {isEn ? 'SaaS invoices awaiting review' : 'Hóa đơn SaaS chờ xác nhận'}
                    </span>
                    <Badge tone="warning">{platformBadges.pendingInvoicesCount}</Badge>
                  </button>
                )}
                {(platformBadges.systemAlertsCount > 0 || platformBadges.failedEmailsCount > 0) && (
                  <button
                    type="button"
                    onClick={() => handleNavigateLink('/platform/system')}
                    className="flex w-full items-center justify-between rounded-ds-sm bg-bg/80 px-2.5 py-2 text-left text-ds-xs hover:bg-surface-hover transition-colors"
                  >
                    <span className="inline-flex items-center gap-1.5 text-fg">
                      <AlertTriangle className="h-3.5 w-3.5 text-danger" aria-hidden="true" />
                      {isEn ? 'System health / email alerts' : 'Cảnh báo hệ thống / email lỗi'}
                    </span>
                    <Badge tone="danger">
                      {platformBadges.systemAlertsCount || platformBadges.failedEmailsCount}
                    </Badge>
                  </button>
                )}
              </div>
            </div>
          )}

          {/* Filter & Mark All Read */}
          <div className="flex items-center justify-between gap-2">
            <div className="inline-flex rounded-ds-md border border-border bg-surface-muted p-0.5 text-ds-xs">
              <button
                type="button"
                onClick={() => setFilter('all')}
                className={cn(
                  'rounded px-2.5 py-1 font-medium transition-colors',
                  filter === 'all' ? 'bg-bg text-fg shadow-xs' : 'text-fg-secondary hover:text-fg'
                )}
              >
                {isEn ? 'All' : 'Tất cả'} ({items.length})
              </button>
              <button
                type="button"
                onClick={() => setFilter('unread')}
                className={cn(
                  'rounded px-2.5 py-1 font-medium transition-colors',
                  filter === 'unread' ? 'bg-bg text-fg shadow-xs' : 'text-fg-secondary hover:text-fg'
                )}
              >
                {isEn ? 'Unread' : 'Chưa đọc'} ({unreadCount})
              </button>
            </div>

            {unreadCount > 0 && (
              <button
                type="button"
                disabled={markingAllRead}
                onClick={onMarkAllRead}
                className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:text-accent-hover hover:underline disabled:opacity-50"
              >
                <CheckCheck className="h-3.5 w-3.5" aria-hidden="true" />
                {t('notifications.markAllRead')}
              </button>
            )}
          </div>

          {/* Notification List */}
          {filteredItems.length === 0 ? (
            <EmptyState
              icon={<Bell className="h-7 w-7 text-fg-tertiary" aria-hidden="true" />}
              title={
                filter === 'unread'
                  ? isEn
                    ? 'No unread notifications'
                    : 'Không có thông báo chưa đọc'
                  : t('common.noNotifications')
              }
              description={
                isEn
                  ? 'New announcements, exam updates, and system alerts will appear here.'
                  : 'Thông báo từ hệ thống, lịch thi, điểm số và cập nhật mới sẽ hiển thị tại đây.'
              }
            />
          ) : (
            <div className="space-y-2">
              {filteredItems.map((n) => (
                <button
                  key={n.id}
                  type="button"
                  onClick={() => handleSelectItem(n)}
                  className={cn(
                    'w-full text-left rounded-ds-md border p-3 transition-colors hover:border-accent/40 hover:bg-surface-hover',
                    n.isRead
                      ? 'border-border bg-bg'
                      : 'border-accent/30 bg-accent/5'
                  )}
                >
                  <div className="flex items-start justify-between gap-2">
                    <div className="flex items-center gap-1.5 min-w-0">
                      {!n.isRead && (
                        <span
                          className="h-2 w-2 rounded-full bg-accent shrink-0"
                          aria-label={isEn ? 'Unread' : 'Chưa đọc'}
                        />
                      )}
                      <Badge tone="neutral">{typeLabel(n.type, isEn)}</Badge>
                    </div>
                    <span className="text-[11px] text-fg-tertiary shrink-0">
                      {formatNotifTime(n.createdAt, i18n.language)}
                    </span>
                  </div>
                  <p
                    className={cn(
                      'mt-1.5 text-ds-sm text-fg line-clamp-1',
                      !n.isRead && 'font-semibold'
                    )}
                  >
                    {n.title}
                  </p>
                  <p className="mt-0.5 text-ds-xs text-fg-secondary line-clamp-2 whitespace-pre-line">
                    {n.message}
                  </p>
                </button>
              ))}
            </div>
          )}
        </div>
      )}
    </Drawer>
  );
}
