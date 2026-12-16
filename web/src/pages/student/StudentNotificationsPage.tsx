import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Bell,
  Check,
  CheckCheck,
  ChevronDown,
  Clock,
  ExternalLink,
  Layers,
  Moon,
  Save,
  Settings,
} from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate } from 'react-router-dom';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Chip,
  EmptyState,
  ErrorState,
  Pagination,
  Switch,
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { cn } from '../../lib/cn';
import type { NotificationDto, NotificationFeedResponse } from '../../lib/types';

interface NotificationQuietHoursDto {
  quietHoursEnabled: boolean;
  quietHoursStart: string;
  quietHoursEnd: string;
  updatedAt?: string | null;
}

const NOTIFICATION_TYPES = [
  '',
  'ExamUpcoming',
  'GradePublished',
  'AssignmentDue',
  'InvoiceIssued',
  'InvoiceOverdue',
  'PaymentSucceeded',
  'AppealResolved',
  'System',
] as const;

const SYNC_CHANNEL = 'vinaexam_notifications_sync';
const SYNC_STORAGE_KEY = 'vinaexam_notifications_sync_ts';

function broadcastReadSync() {
  try {
    if (typeof BroadcastChannel !== 'undefined') {
      const ch = new BroadcastChannel(SYNC_CHANNEL);
      ch.postMessage({ type: 'read-updated', ts: Date.now() });
      ch.close();
    }
    localStorage.setItem(SYNC_STORAGE_KEY, String(Date.now()));
  } catch {
    // Ignore cross-tab broadcast failures
  }
}

export function StudentNotificationsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const [page, setPage] = useState(1);
  const [unreadOnly, setUnreadOnly] = useState(false);
  const [typeFilter, setTypeFilter] = useState('');
  const [groupedMode, setGroupedMode] = useState(true);
  const [expandedGroups, setExpandedGroups] = useState<Record<string, boolean>>({});
  const [quietPanelOpen, setQuietPanelOpen] = useState(false);

  const [quietEnabled, setQuietEnabled] = useState(false);
  const [quietStart, setQuietStart] = useState('22:00');
  const [quietEnd, setQuietEnd] = useState('07:00');

  const feedQuery = useQuery({
    queryKey: ['student-notifications-page', page, unreadOnly],
    refetchOnWindowFocus: true,
    queryFn: async () => {
      const params = new URLSearchParams({
        page: String(page),
        pageSize: '20',
      });
      if (unreadOnly) params.set('unreadOnly', 'true');
      return (await api.get<NotificationFeedResponse>(`/notifications?${params}`)).data;
    },
  });

  const quietHoursQuery = useQuery({
    queryKey: ['my-notification-quiet-hours'],
    queryFn: async () => (await api.get<NotificationQuietHoursDto>('/notifications/quiet-hours')).data,
  });

  useEffect(() => {
    if (!quietHoursQuery.data) return;
    setQuietEnabled(quietHoursQuery.data.quietHoursEnabled);
    setQuietStart(quietHoursQuery.data.quietHoursStart);
    setQuietEnd(quietHoursQuery.data.quietHoursEnd);
  }, [quietHoursQuery.data]);

  // Cross-tab & cross-device read-state synchronization
  useEffect(() => {
    function invalidateAll() {
      void queryClient.invalidateQueries({ queryKey: ['student-notifications-page'] });
      void queryClient.invalidateQueries({ queryKey: ['my-notifications'] });
      void queryClient.invalidateQueries({ queryKey: ['student-nav-badges'] });
    }

    function onVisibilityChange() {
      if (document.visibilityState === 'visible') {
        invalidateAll();
      }
    }

    function onStorage(e: StorageEvent) {
      if (e.key === SYNC_STORAGE_KEY) {
        invalidateAll();
      }
    }

    let channel: BroadcastChannel | null = null;
    if (typeof BroadcastChannel !== 'undefined') {
      try {
        channel = new BroadcastChannel(SYNC_CHANNEL);
        channel.onmessage = () => invalidateAll();
      } catch {
        channel = null;
      }
    }

    document.addEventListener('visibilitychange', onVisibilityChange);
    window.addEventListener('storage', onStorage);
    return () => {
      document.removeEventListener('visibilitychange', onVisibilityChange);
      window.removeEventListener('storage', onStorage);
      channel?.close();
    };
  }, [queryClient]);

  function onReadSynced() {
    broadcastReadSync();
    void queryClient.invalidateQueries({ queryKey: ['student-notifications-page'] });
    void queryClient.invalidateQueries({ queryKey: ['my-notifications'] });
    void queryClient.invalidateQueries({ queryKey: ['student-nav-badges'] });
  }

  const markReadMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/notifications/${id}/read`);
    },
    onSuccess: onReadSynced,
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const markTypeReadMutation = useMutation({
    mutationFn: async (typeKey: string) => {
      await api.post(`/notifications/read-by-type/${encodeURIComponent(typeKey)}`);
    },
    onSuccess: () => {
      onReadSynced();
      toast({ tone: 'success', title: t('studentNotifications.groupMarkedRead') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const markAllReadMutation = useMutation({
    mutationFn: async () => {
      await api.post('/notifications/read-all');
    },
    onSuccess: () => {
      onReadSynced();
      toast({ tone: 'success', title: t('notifications.markAllRead') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const saveQuietHoursMutation = useMutation({
    mutationFn: async () =>
      (
        await api.put<NotificationQuietHoursDto>('/notifications/quiet-hours', {
          quietHoursEnabled: quietEnabled,
          quietHoursStart: quietStart,
          quietHoursEnd: quietEnd,
        })
      ).data,
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['my-notification-quiet-hours'] });
      toast({ tone: 'success', title: t('studentNotifications.quietHoursSaved') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const items = feedQuery.data?.page.items ?? [];
  const unreadCount = feedQuery.data?.unreadCount ?? 0;

  const filteredItems = useMemo(() => {
    if (!typeFilter) return items;
    return items.filter((n) => n.type === typeFilter);
  }, [items, typeFilter]);

  const groupedItems = useMemo(() => {
    const map = new Map<string, NotificationDto[]>();
    for (const item of filteredItems) {
      const list = map.get(item.type) ?? [];
      list.push(item);
      map.set(item.type, list);
    }
    return Array.from(map.entries()).map(([typeKey, groupList]) => ({
      typeKey,
      items: groupList,
      unreadCount: groupList.filter((i) => !i.isRead).length,
      latestAt: groupList[0]?.createdAt ?? '',
    }));
  }, [filteredItems]);

  function handleOpenRelated(item: NotificationDto) {
    if (!item.isRead) {
      markReadMutation.mutate(item.id);
    }
    if (!item.linkUrl) return;
    if (/^https?:\/\//i.test(item.linkUrl)) {
      window.open(item.linkUrl, '_blank', 'noopener,noreferrer');
      return;
    }
    const normalized =
      item.linkUrl.startsWith('/vi/') || item.linkUrl.startsWith('/en/')
        ? item.linkUrl
        : to(item.linkUrl.startsWith('/') ? item.linkUrl : `/${item.linkUrl}`);
    navigate(normalized);
  }

  function renderNotificationRow(item: NotificationDto) {
    return (
      <div
        key={item.id}
        className={cn(
          'flex flex-col sm:flex-row sm:items-start justify-between gap-3 p-4 transition-colors',
          item.isRead ? 'bg-bg' : 'bg-accent-bg/35'
        )}
      >
        <div className="min-w-0 flex-1 space-y-1.5">
          <div className="flex flex-wrap items-center gap-2">
            {!item.isRead && (
              <span
                className="h-2 w-2 rounded-full bg-accent shrink-0"
                aria-label={t('studentNotifications.unreadOnly')}
              />
            )}
            <Badge tone={item.isRead ? 'neutral' : 'info'}>
              {t(`notifications.types.${item.type}`, { defaultValue: item.type })}
            </Badge>
            <span className="inline-flex items-center gap-1 text-ds-xs text-fg-secondary tabular-nums">
              <Clock className="h-3 w-3" aria-hidden="true" />
              {new Date(item.createdAt).toLocaleString(intlLocale)}
            </span>
          </div>
          <h2 className={cn('text-ds-sm text-fg', !item.isRead && 'font-semibold')}>
            {item.title}
          </h2>
          <p className="text-ds-xs text-fg-secondary whitespace-pre-line break-words">
            {item.message}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2 shrink-0">
          {!item.isRead && (
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Check className="h-3.5 w-3.5" />}
              onClick={() => markReadMutation.mutate(item.id)}
            >
              {t('studentNotifications.markRead')}
            </Button>
          )}
          {item.linkUrl && (
            <Button
              variant="secondary"
              size="sm"
              rightIcon={<ExternalLink className="h-3.5 w-3.5" />}
              onClick={() => handleOpenRelated(item)}
            >
              {t('studentNotifications.openLink')}
            </Button>
          )}
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[
              { label: t('nav.dashboard'), to: to('/student') },
              { label: t('nav.student.notifications') },
            ]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">
            {t('studentPortal.modules.notifications.title')}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {t('studentPortal.modules.notifications.description')}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Moon className="h-4 w-4" />}
            onClick={() => setQuietPanelOpen((v) => !v)}
          >
            {t('studentNotifications.quietHoursBtn')}
            {quietEnabled && ` (${quietStart}–${quietEnd})`}
          </Button>
          {unreadCount > 0 && (
            <Button
              variant="secondary"
              size="sm"
              loading={markAllReadMutation.isPending}
              leftIcon={<CheckCheck className="h-4 w-4" />}
              onClick={() => markAllReadMutation.mutate()}
            >
              {t('notifications.markAllRead')} ({unreadCount})
            </Button>
          )}
        </div>
      </div>

      {/* Account-level Quiet Hours Panel */}
      {quietPanelOpen && (
        <Card padding="md" className="space-y-3 border-accent/25 bg-surface/40">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="space-y-0.5">
              <div className="flex items-center gap-2 text-ds-sm font-semibold text-fg">
                <Moon className="h-4 w-4 text-accent" aria-hidden="true" />
                <span>{t('studentNotifications.quietHoursTitle')}</span>
              </div>
              <p className="text-ds-xs text-fg-secondary">
                {t('studentNotifications.quietHoursDesc')}
              </p>
            </div>
            <Switch
              checked={quietEnabled}
              onCheckedChange={setQuietEnabled}
              aria-label={t('studentNotifications.quietHoursTitle')}
            />
          </div>

          <div className="flex flex-wrap items-end gap-3">
            <label className="space-y-1 text-ds-xs">
              <span className="block font-medium text-fg-secondary">
                {t('studentNotifications.quietStartLabel')}
              </span>
              <input
                type="time"
                value={quietStart}
                onChange={(e) => setQuietStart(e.target.value)}
                disabled={!quietEnabled}
                className="h-9 rounded-control border border-border bg-bg px-2.5 text-ds-sm text-fg disabled:opacity-50"
              />
            </label>
            <label className="space-y-1 text-ds-xs">
              <span className="block font-medium text-fg-secondary">
                {t('studentNotifications.quietEndLabel')}
              </span>
              <input
                type="time"
                value={quietEnd}
                onChange={(e) => setQuietEnd(e.target.value)}
                disabled={!quietEnabled}
                className="h-9 rounded-control border border-border bg-bg px-2.5 text-ds-sm text-fg disabled:opacity-50"
              />
            </label>
            <Button
              variant="accent"
              size="sm"
              loading={saveQuietHoursMutation.isPending}
              leftIcon={<Save className="h-3.5 w-3.5" />}
              onClick={() => saveQuietHoursMutation.mutate()}
            >
              {t('common.save')}
            </Button>
            <Link
              to={to('/profile')}
              className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:underline ml-auto"
            >
              <Settings className="h-3.5 w-3.5" aria-hidden="true" />
              {t('studentNotifications.managePerTypeLink')}
            </Link>
          </div>
        </Card>
      )}

      {/* Filters & Grouping Toggle */}
      <div className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex flex-wrap items-center gap-2">
            <Chip
              label={t('common.all')}
              selected={!unreadOnly}
              onClick={() => {
                setUnreadOnly(false);
                setPage(1);
              }}
            />
            <Chip
              label={`${t('studentNotifications.unreadOnly')}${unreadCount > 0 ? ` (${unreadCount})` : ''}`}
              selected={unreadOnly}
              onClick={() => {
                setUnreadOnly(true);
                setPage(1);
              }}
            />
          </div>

          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Layers className="h-3.5 w-3.5" />}
            onClick={() => setGroupedMode((v) => !v)}
          >
            {groupedMode
              ? t('studentNotifications.switchToListBtn')
              : t('studentNotifications.switchToGroupedBtn')}
          </Button>
        </div>

        <div className="flex flex-wrap gap-1.5">
          {NOTIFICATION_TYPES.map((typeKey) => (
            <Chip
              key={typeKey || 'all-types'}
              label={
                typeKey
                  ? t(`notifications.types.${typeKey}`, { defaultValue: typeKey })
                  : t('studentNotifications.allTypes')
              }
              selected={typeFilter === typeKey}
              onClick={() => setTypeFilter(typeKey)}
            />
          ))}
        </div>
      </div>

      {/* Feed */}
      {feedQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(feedQuery.error)}
          onRetry={() => void feedQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : feedQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : filteredItems.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Bell className="h-5 w-5" />}
            title={
              unreadOnly
                ? t('studentNotifications.noUnreadTitle')
                : t('common.noNotifications')
            }
            description={t('studentNotifications.emptyDescription')}
          />
        </Card>
      ) : (
        <>
          {groupedMode ? (
            <div className="space-y-3">
              {groupedItems.map((grp) => {
                const isOpen = expandedGroups[grp.typeKey] ?? true;
                return (
                  <Card key={grp.typeKey} padding="none" className="overflow-hidden">
                    <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border-subtle bg-surface/50 px-4 py-3">
                      <button
                        type="button"
                        aria-expanded={isOpen}
                        onClick={() =>
                          setExpandedGroups((prev) => ({ ...prev, [grp.typeKey]: !isOpen }))
                        }
                        className="flex items-center gap-2 text-left text-ds-sm font-semibold text-fg"
                      >
                        <ChevronDown
                          className={cn(
                            'h-4 w-4 text-fg-secondary transition-transform',
                            !isOpen && '-rotate-90'
                          )}
                          aria-hidden="true"
                        />
                        <span>{t(`notifications.types.${grp.typeKey}`, { defaultValue: grp.typeKey })}</span>
                        <Badge tone="neutral">{grp.items.length}</Badge>
                        {grp.unreadCount > 0 && (
                          <Badge tone="info">
                            {t('studentNotifications.groupUnreadBadge', { count: grp.unreadCount })}
                          </Badge>
                        )}
                      </button>

                      {grp.unreadCount > 0 && (
                        <Button
                          variant="secondary"
                          size="sm"
                          loading={markTypeReadMutation.isPending && markTypeReadMutation.variables === grp.typeKey}
                          leftIcon={<CheckCheck className="h-3.5 w-3.5" />}
                          onClick={() => markTypeReadMutation.mutate(grp.typeKey)}
                        >
                          {t('studentNotifications.markGroupReadBtn')}
                        </Button>
                      )}
                    </div>

                    {isOpen && (
                      <div className="divide-y divide-border-subtle">
                        {grp.items.map(renderNotificationRow)}
                      </div>
                    )}
                  </Card>
                );
              })}
            </div>
          ) : (
            <Card padding="none" className="divide-y divide-border-subtle overflow-hidden">
              {filteredItems.map(renderNotificationRow)}
            </Card>
          )}

          {feedQuery.data && feedQuery.data.page.totalPages > 1 && (
            <Pagination
              page={page}
              totalPages={feedQuery.data.page.totalPages}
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
  );
}
