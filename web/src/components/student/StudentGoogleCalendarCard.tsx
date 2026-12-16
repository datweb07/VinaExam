import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarSync, CheckCircle2, ExternalLink, RefreshCw, Unlink } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { Badge, Button, Card, useToast } from '../ui';
import { api, extractErrorMessage } from '../../lib/api';
import type {
  ExternalCalendarEventDto,
  StudentGoogleCalendarStatusDto,
  StudentGoogleCalendarSyncResultDto,
} from '../../lib/types';

export function StudentGoogleCalendarCard() {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const [searchParams, setSearchParams] = useSearchParams();
  const [externalEvents, setExternalEvents] = useState<ExternalCalendarEventDto[]>([]);

  const statusQuery = useQuery({
    queryKey: ['student-google-calendar-status'],
    queryFn: async () => (await api.get<StudentGoogleCalendarStatusDto>('/students/me/google-calendar/status')).data,
  });

  const connectMutation = useMutation({
    mutationFn: async (code: string) =>
      (await api.post<StudentGoogleCalendarStatusDto>('/students/me/google-calendar/connect', { code })).data,
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['student-google-calendar-status'] });
      toast({ tone: 'success', title: t('studentPhase9.gcalConnectedToast') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  // Handle Google OAuth 2.0 callback (?code=...&state=...) on return to /student/schedule
  useEffect(() => {
    const code = searchParams.get('code');
    const state = searchParams.get('state');
    if (code && state && !connectMutation.isPending) {
      const next = new URLSearchParams(searchParams);
      next.delete('code');
      next.delete('state');
      next.delete('scope');
      setSearchParams(next, { replace: true });
      connectMutation.mutate(code);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const startAuthMutation = useMutation({
    mutationFn: async () =>
      (await api.get<{ authorizationUrl: string; state: string }>('/students/me/google-calendar/auth-url')).data,
    onSuccess: (data) => {
      window.location.assign(data.authorizationUrl);
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const syncMutation = useMutation({
    mutationFn: async () =>
      (await api.post<StudentGoogleCalendarSyncResultDto>('/students/me/google-calendar/sync')).data,
    onSuccess: (res) => {
      setExternalEvents(res.externalEvents);
      void queryClient.invalidateQueries({ queryKey: ['student-google-calendar-status'] });
      toast({
        tone: 'success',
        title: t('studentPhase9.gcalSyncedToast', {
          pushed: res.pushedEventsCount,
          pulled: res.externalEvents.length,
        }),
      });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const disconnectMutation = useMutation({
    mutationFn: async () => {
      await api.delete('/students/me/google-calendar');
    },
    onSuccess: () => {
      setExternalEvents([]);
      void queryClient.invalidateQueries({ queryKey: ['student-google-calendar-status'] });
      toast({ tone: 'success', title: t('studentPhase9.gcalDisconnectedToast') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const status = statusQuery.data;
  if (statusQuery.isLoading || !status) return null;

  return (
    <Card className="space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-start gap-2.5">
          <CalendarSync className="mt-0.5 h-5 w-5 text-accent-fg shrink-0" aria-hidden="true" />
          <div>
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="font-semibold text-ds-sm text-fg-primary">
                {t('studentPhase9.gcalTitle')}
              </h2>
              {status.isConnected ? (
                <Badge tone="success">
                  <CheckCircle2 className="mr-1 h-3 w-3" aria-hidden="true" />
                  {status.externalAccountEmail ?? t('studentPhase9.gcalConnected')}
                </Badge>
              ) : (
                <Badge tone="neutral">{t('studentPhase9.gcalNotConnected')}</Badge>
              )}
            </div>
            <p className="text-ds-xs text-fg-secondary mt-0.5">
              {status.isServerConfigured
                ? t('studentPhase9.gcalDesc')
                : t('studentPhase9.gcalUnconfiguredFallback')}
            </p>
            {status.lastSyncedAt && (
              <p className="text-ds-xs text-fg-tertiary mt-1">
                {t('studentPhase9.gcalLastSync', {
                  date: new Date(status.lastSyncedAt).toLocaleString(),
                })}
                {status.lastSyncSummary ? ` · ${status.lastSyncSummary}` : ''}
              </p>
            )}
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          {status.isServerConfigured && !status.isConnected && (
            <Button
              size="sm"
              variant="secondary"
              loading={startAuthMutation.isPending || connectMutation.isPending}
              onClick={() => startAuthMutation.mutate()}
            >
              {t('studentPhase9.gcalConnectBtn')}
            </Button>
          )}
          {status.isConnected && (
            <>
              <Button
                size="sm"
                variant="secondary"
                leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
                loading={syncMutation.isPending}
                onClick={() => syncMutation.mutate()}
              >
                {t('studentPhase9.gcalSyncNowBtn')}
              </Button>
              <Button
                size="sm"
                variant="text"
                leftIcon={<Unlink className="h-3.5 w-3.5" />}
                loading={disconnectMutation.isPending}
                onClick={() => disconnectMutation.mutate()}
              >
                {t('studentPhase9.gcalDisconnectBtn')}
              </Button>
            </>
          )}
        </div>
      </div>

      {externalEvents.length > 0 && (
        <div className="border-t border-border-subtle pt-3 space-y-2">
          <p className="text-ds-xs font-medium text-fg-secondary">
            {t('studentPhase9.gcalExternalEventsTitle', { count: externalEvents.length })}
          </p>
          <ul className="grid grid-cols-1 gap-2 sm:grid-cols-2">
            {externalEvents.slice(0, 6).map((ev) => (
              <li
                key={ev.externalEventId}
                className="flex items-center justify-between gap-2 rounded-ds-sm border border-border-subtle bg-surface-subtle px-3 py-2 text-ds-xs"
              >
                <div className="min-w-0">
                  <p className="truncate font-medium text-fg-primary">{ev.summary}</p>
                  <p className="text-fg-tertiary">
                    {new Date(ev.startsAt).toLocaleString()}
                  </p>
                </div>
                {ev.htmlLink && (
                  <a
                    href={ev.htmlLink}
                    target="_blank"
                    rel="noreferrer"
                    className="text-accent-fg hover:underline shrink-0"
                    aria-label={t('studentPhase9.gcalOpenEvent')}
                  >
                    <ExternalLink className="h-3.5 w-3.5" />
                  </a>
                )}
              </li>
            ))}
          </ul>
        </div>
      )}
    </Card>
  );
}
