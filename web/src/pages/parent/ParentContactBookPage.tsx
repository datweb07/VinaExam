import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCheck, ClipboardList } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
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
import type { ParentContactBookItemDto } from '../../lib/types';

export function ParentContactBookPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const { selectedChildId } = useParentChild();

  const [classFilter, setClassFilter] = useState<string>('all');
  const [unreadOnly, setUnreadOnly] = useState<boolean>(false);

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

  const contactBookQuery = useQuery({
    queryKey: ['parent', user?.id, 'contact-book', studentParam ?? 'all', unreadOnly],
    queryFn: async () =>
      (
        await api.get<ParentContactBookItemDto[]>('/parents/me/contact-book', {
          params: {
            ...(studentParam ? { studentId: studentParam } : {}),
            ...(unreadOnly ? { unacknowledgedOnly: true } : {}),
          },
        })
      ).data,
    enabled: !!user?.id,
  });

  const ackMutation = useMutation({
    mutationFn: async (entryId: string) => {
      await api.post(`/contact-book/${entryId}/acknowledge`);
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('parent.contactBook.ackSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'contact-book'] });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'dashboard'] });
      void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.errorLoading'), description: extractErrorMessage(err) });
    },
  });

  const entries = contactBookQuery.data ?? [];
  const classOptions = useMemo(
    () => Array.from(new Map(entries.map((e) => [e.classGroupId, e.className])).entries()),
    [entries]
  );

  const filtered = useMemo(
    () => (classFilter === 'all' ? entries : entries.filter((e) => e.classGroupId === classFilter)),
    [classFilter, entries]
  );

  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  function categoryTone(category: string): 'success' | 'warning' | 'danger' | 'accent' | 'neutral' {
    if (category === 'Praise') return 'success';
    if (category === 'Behavior' || category === 'Warning') return 'warning';
    if (category === 'Academic') return 'accent';
    return 'neutral';
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.contactBook.title')}</h1>
        <p className="mt-1 text-sm text-fg-secondary">{t('parent.contactBook.subtitle')}</p>
      </div>

      <ParentChildSelector allowAll />

      {/* Filters */}
      <div className="flex flex-wrap items-center gap-3">
        {classOptions.length > 0 && (
          <select
            aria-label={t('parent.schedule.filterClass')}
            value={classFilter}
            onChange={(e) => setClassFilter(e.target.value)}
            className="h-9 rounded-lg border border-border bg-surface px-3 text-sm text-fg"
          >
            <option value="all">{t('parent.schedule.allClasses')}</option>
            {classOptions.map(([id, name]) => (
              <option key={id} value={id}>
                {name}
              </option>
            ))}
          </select>
        )}

        <label className="inline-flex cursor-pointer items-center gap-2 text-sm text-fg-secondary">
          <input
            type="checkbox"
            checked={unreadOnly}
            onChange={(e) => setUnreadOnly(e.target.checked)}
            className="h-4 w-4 rounded border-border"
          />
          {t('parent.contactBook.unreadOnly')}
        </label>
      </div>

      {contactBookQuery.isLoading ? (
        <CardSkeleton />
      ) : contactBookQuery.isError ? (
        <ErrorState title={t('common.errorLoading')} onRetry={() => void contactBookQuery.refetch()} />
      ) : filtered.length === 0 ? (
        <Card>
          <EmptyState
            icon={<ClipboardList className="h-10 w-10 text-fg-muted" />}
            title={t('parent.contactBook.emptyTitle')}
            description={t('parent.contactBook.emptyDescription')}
          />
        </Card>
      ) : (
        <div className="space-y-3">
          {filtered.map((entry) => {
            const isUnread = !entry.parentAcknowledgedAt;
            return (
              <Card
                key={entry.id}
                className={isUnread ? 'border-accent/50 bg-accent-soft/20 space-y-2.5' : 'space-y-2.5'}
              >
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="font-semibold text-fg">{entry.studentName}</span>
                    <Badge tone="neutral">{entry.className}</Badge>
                    <Badge tone={categoryTone(entry.category)}>{entry.category}</Badge>
                    {isUnread ? (
                      <Badge tone="warning">{t('parent.contactBook.unread')}</Badge>
                    ) : (
                      <Badge tone="success">{t('parent.contactBook.read')}</Badge>
                    )}
                  </div>
                  <span className="text-xs text-fg-muted">
                    {new Date(entry.createdAt).toLocaleString(dateLocale, {
                      year: 'numeric',
                      month: 'short',
                      day: 'numeric',
                      hour: '2-digit',
                      minute: '2-digit',
                    })}
                  </span>
                </div>

                <p className="text-sm text-fg whitespace-pre-wrap">{entry.content}</p>

                <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border-subtle pt-2.5 text-xs text-fg-secondary">
                  <span>
                    {t('parent.contactBook.authorLabel')}: <strong className="text-fg">{entry.authorName}</strong>
                  </span>
                  {isUnread ? (
                    <Button
                      size="sm"
                      variant="secondary"
                      loading={ackMutation.isPending && ackMutation.variables === entry.id}
                      onClick={() => ackMutation.mutate(entry.id)}
                    >
                      <CheckCheck className="mr-1.5 h-3.5 w-3.5" />
                      {t('parent.contactBook.ackButton')}
                    </Button>
                  ) : (
                    <span className="text-success">
                      {t('parent.contactBook.acknowledgedAt', {
                        time: new Date(entry.parentAcknowledgedAt!).toLocaleString(dateLocale, {
                          month: 'short',
                          day: 'numeric',
                          hour: '2-digit',
                          minute: '2-digit',
                        }),
                      })}
                    </span>
                  )}
                </div>
              </Card>
            );
          })}
        </div>
      )}
    </div>
  );
}
