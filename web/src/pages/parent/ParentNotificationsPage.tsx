import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell, CheckCheck, ExternalLink, Settings } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  EmptyState,
  ErrorState,
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { NotificationFeedResponse } from '../../lib/types';

export function ParentNotificationsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const [typeFilter, setTypeFilter] = useState<string>('all');
  const [unreadOnly, setUnreadOnly] = useState<boolean>(false);

  const notifQuery = useQuery({
    queryKey: ['parent', user?.id, 'notifications-page'],
    queryFn: async () => (await api.get<NotificationFeedResponse>('/notifications?page=1&pageSize=100')).data,
    enabled: !!user?.id,
  });

  const markReadMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/notifications/${id}/read`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'notifications-page'] });
      void queryClient.invalidateQueries({ queryKey: ['notifications'] });
      void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.errorLoading'), description: extractErrorMessage(err) });
    },
  });

  const markAllMutation = useMutation({
    mutationFn: async () => {
      await api.post('/notifications/read-all');
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('parent.notifications.markAllSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'notifications-page'] });
      void queryClient.invalidateQueries({ queryKey: ['notifications'] });
      void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.errorLoading'), description: extractErrorMessage(err) });
    },
  });

  const items = notifQuery.data?.page.items ?? [];
  const types = useMemo(() => Array.from(new Set(items.map((i) => i.type))), [items]);

  const filtered = useMemo(() => {
    return items.filter((n) => {
      if (unreadOnly && n.isRead) return false;
      if (typeFilter !== 'all' && n.type !== typeFilter) return false;
      return true;
    });
  }, [items, typeFilter, unreadOnly]);

  const unreadCount = notifQuery.data?.unreadCount ?? 0;
  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  function handleOpenNotification(id: string, isRead: boolean, linkUrl?: string | null) {
    if (!isRead) {
      markReadMutation.mutate(id);
    }
    if (linkUrl && linkUrl.startsWith('/')) {
      navigate(to(linkUrl));
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.notifications.title')}</h1>
          <p className="mt-1 text-sm text-fg-secondary">{t('parent.notifications.subtitle')}</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {unreadCount > 0 && (
            <Button
              variant="secondary"
              size="sm"
              loading={markAllMutation.isPending}
              onClick={() => markAllMutation.mutate()}
            >
              <CheckCheck className="mr-1.5 h-4 w-4" />
              {t('parent.notifications.markAllRead')} ({unreadCount})
            </Button>
          )}
          <Link to={to('/profile')}>
            <Button variant="secondary" size="sm">
              <Settings className="mr-1.5 h-4 w-4" />
              {t('parent.notifications.preferences')}
            </Button>
          </Link>
        </div>
      </div>

      {/* Filters */}
      <div className="flex flex-wrap items-center gap-3">
        <select
          aria-label={t('parent.notifications.filterType')}
          value={typeFilter}
          onChange={(e) => setTypeFilter(e.target.value)}
          className="h-9 rounded-lg border border-border bg-surface px-3 text-sm text-fg"
        >
          <option value="all">{t('common.all')}</option>
          {types.map((tp) => (
            <option key={tp} value={tp}>
              {tp}
            </option>
          ))}
        </select>

        <label className="inline-flex cursor-pointer items-center gap-2 text-sm text-fg-secondary">
          <input
            type="checkbox"
            checked={unreadOnly}
            onChange={(e) => setUnreadOnly(e.target.checked)}
            className="h-4 w-4 rounded border-border"
          />
          {t('parent.notifications.unreadOnly')}
        </label>
      </div>

      {notifQuery.isLoading ? (
        <CardSkeleton />
      ) : notifQuery.isError ? (
        <ErrorState title={t('common.errorLoading')} onRetry={() => void notifQuery.refetch()} />
      ) : filtered.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Bell className="h-10 w-10 text-fg-muted" />}
            title={t('parent.notifications.emptyTitle')}
            description={t('parent.notifications.emptyDescription')}
          />
        </Card>
      ) : (
        <Card className="divide-y divide-border-subtle">
          {filtered.map((n) => (
            <div
              key={n.id}
              className={`flex flex-col gap-2 py-3.5 sm:flex-row sm:items-start sm:justify-between ${
                !n.isRead ? 'bg-accent-soft/15 -mx-4 px-4 rounded-lg' : ''
              }`}
            >
              <div className="space-y-1">
                <div className="flex flex-wrap items-center gap-2">
                  {!n.isRead && <span className="h-2 w-2 rounded-full bg-accent" />}
                  <span className="font-semibold text-fg">{n.title}</span>
                  <Badge tone="neutral">{n.type}</Badge>
                </div>
                <p className="text-sm text-fg-secondary">{n.message}</p>
                <div className="text-xs text-fg-muted">
                  {new Date(n.createdAt).toLocaleString(dateLocale, {
                    year: 'numeric',
                    month: 'short',
                    day: 'numeric',
                    hour: '2-digit',
                    minute: '2-digit',
                  })}
                </div>
              </div>
              <div className="flex shrink-0 items-center gap-2">
                {!n.isRead && (
                  <Button size="sm" variant="secondary" onClick={() => markReadMutation.mutate(n.id)}>
                    {t('parent.notifications.markRead')}
                  </Button>
                )}
                {n.linkUrl && (
                  <Button
                    size="sm"
                    variant="secondary"
                    onClick={() => handleOpenNotification(n.id, n.isRead, n.linkUrl)}
                  >
                    <ExternalLink className="mr-1 h-3.5 w-3.5" />
                    {t('parent.notifications.open')}
                  </Button>
                )}
              </div>
            </div>
          ))}
        </Card>
      )}
    </div>
  );
}
