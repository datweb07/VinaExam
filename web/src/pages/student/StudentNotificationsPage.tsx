import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell, Check, CheckCheck, Clock, ExternalLink } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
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
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { cn } from '../../lib/cn';
import type { NotificationDto, NotificationFeedResponse } from '../../lib/types';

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

  const feedQuery = useQuery({
    queryKey: ['student-notifications-page', page, unreadOnly],
    queryFn: async () => {
      const params = new URLSearchParams({
        page: String(page),
        pageSize: '20',
      });
      if (unreadOnly) params.set('unreadOnly', 'true');
      return (await api.get<NotificationFeedResponse>(`/notifications?${params}`)).data;
    },
  });

  const markReadMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/notifications/${id}/read`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['student-notifications-page'] });
      void queryClient.invalidateQueries({ queryKey: ['my-notifications'] });
      void queryClient.invalidateQueries({ queryKey: ['student-nav-badges'] });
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
      void queryClient.invalidateQueries({ queryKey: ['student-notifications-page'] });
      void queryClient.invalidateQueries({ queryKey: ['my-notifications'] });
      void queryClient.invalidateQueries({ queryKey: ['student-nav-badges'] });
      toast({ tone: 'success', title: t('notifications.markAllRead') });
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

      {/* Filters */}
      <div className="flex flex-col gap-3">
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

      {/* List */}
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
          <Card padding="none" className="divide-y divide-border-subtle overflow-hidden">
            {filteredItems.map((item) => (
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
            ))}
          </Card>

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
