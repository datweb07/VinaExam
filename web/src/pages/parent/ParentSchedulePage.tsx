import { useQuery } from '@tanstack/react-query';
import { CalendarDays, Clock, Download, MapPin, ShieldAlert, User } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import { ScheduleCalendar } from '../../components/ScheduleCalendar';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { ClassGroupDto, ClassSessionDto, TenantHolidayDto } from '../../lib/types';

export function ParentSchedulePage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const { children, selectedChildId, selectedChild } = useParentChild();

  const [classGroupId, setClassGroupId] = useState<string>('all');
  const [selectedSession, setSelectedSession] = useState<ClassSessionDto | null>(null);
  const [exportingIcal, setExportingIcal] = useState(false);

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

  const isScheduleRevoked = useMemo(() => {
    if (selectedChild) return selectedChild.shareScheduleConsent === false;
    return children.length > 0 && children.every((c) => c.shareScheduleConsent === false);
  }, [children, selectedChild]);

  const classesQuery = useQuery({
    queryKey: ['parent', user?.id, 'classes', studentParam ?? 'all'],
    queryFn: async () =>
      (await api.get<ClassGroupDto[]>('/classes', { params: studentParam ? { studentId: studentParam } : {} })).data,
    enabled: !!user?.id && !isScheduleRevoked,
  });

  const sessionsQuery = useQuery({
    queryKey: ['parent', user?.id, 'sessions', studentParam ?? 'all', classGroupId],
    queryFn: async () =>
      (
        await api.get<ClassSessionDto[]>('/sessions', {
          params: {
            ...(studentParam ? { studentId: studentParam } : {}),
            ...(classGroupId !== 'all' ? { classGroupId } : {}),
          },
        })
      ).data,
    enabled: !!user?.id && !isScheduleRevoked,
  });

  const holidaysQuery = useQuery({
    queryKey: ['tenant-holidays'],
    queryFn: async () => (await api.get<TenantHolidayDto[]>('/holidays')).data,
    enabled: !!user?.id,
  });

  async function handleExportIcal() {
    setExportingIcal(true);
    try {
      const res = await api.get<Blob>('/sessions/ical', {
        params: classGroupId !== 'all' ? { classGroupId } : {},
        responseType: 'blob',
      });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = 'vinaexam-schedule.ics';
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast({ tone: 'danger', title: t('common.errorLoading'), description: extractErrorMessage(err) });
    } finally {
      setExportingIcal(false);
    }
  }

  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.schedule.title')}</h1>
          <p className="mt-1 text-sm text-fg-secondary">{t('parent.schedule.subtitle')}</p>
        </div>
        {!isScheduleRevoked && (
          <Button variant="secondary" size="sm" loading={exportingIcal} onClick={() => void handleExportIcal()}>
            <Download className="mr-1.5 h-4 w-4" />
            {t('parent.schedule.exportIcal')}
          </Button>
        )}
      </div>

      <ParentChildSelector allowAll />

      {isScheduleRevoked ? (
        <Card>
          <EmptyState
            icon={<ShieldAlert className="h-10 w-10 text-warning" />}
            title={t('parent.consent.scheduleBlockedTitle')}
            description={t('parent.consent.scheduleBlockedDescription')}
          />
        </Card>
      ) : (
        <>
          {/* Class filter */}
          {(classesQuery.data?.length ?? 0) > 0 && (
            <div className="flex flex-wrap items-center gap-2">
              <label htmlFor="parent-schedule-class" className="text-xs font-medium text-fg-secondary">
                {t('parent.schedule.filterClass')}:
              </label>
              <select
                id="parent-schedule-class"
                value={classGroupId}
                onChange={(e) => setClassGroupId(e.target.value)}
                className="h-9 rounded-lg border border-border bg-surface px-3 text-sm text-fg"
              >
                <option value="all">{t('parent.schedule.allClasses')}</option>
                {(classesQuery.data ?? []).map((cls) => (
                  <option key={cls.id} value={cls.id}>
                    {cls.code} - {cls.name}
                  </option>
                ))}
              </select>
            </div>
          )}

          {sessionsQuery.isLoading ? (
            <CardSkeleton />
          ) : sessionsQuery.isError ? (
            <ErrorState title={t('common.errorLoading')} onRetry={() => void sessionsQuery.refetch()} />
          ) : (sessionsQuery.data?.length ?? 0) === 0 ? (
            <Card>
              <EmptyState
                icon={<CalendarDays className="h-10 w-10 text-fg-muted" />}
                title={t('parent.schedule.emptyTitle')}
                description={t('parent.schedule.emptyDescription')}
              />
            </Card>
          ) : (
            <ScheduleCalendar
              sessions={sessionsQuery.data ?? []}
              holidays={holidaysQuery.data}
              onSessionClick={(s) => setSelectedSession(s)}
            />
          )}
        </>
      )}

      {/* Session Detail Dialog */}
      <Dialog
        open={!!selectedSession}
        onOpenChange={(open) => {
          if (!open) setSelectedSession(null);
        }}
        title={selectedSession?.className ?? ''}
        description={selectedSession?.topicTitle ?? undefined}
      >
        {selectedSession && (
          <div className="space-y-3 text-sm">
            <div className="flex items-center gap-2 text-fg-secondary">
              <Clock className="h-4 w-4 shrink-0" />
              <span>
                {new Date(selectedSession.startsAt).toLocaleString(dateLocale, {
                  weekday: 'long',
                  year: 'numeric',
                  month: 'short',
                  day: 'numeric',
                  hour: '2-digit',
                  minute: '2-digit',
                })}{' '}
                –{' '}
                {new Date(selectedSession.endsAt).toLocaleTimeString(dateLocale, {
                  hour: '2-digit',
                  minute: '2-digit',
                })}
              </span>
            </div>
            <div className="flex items-center gap-2 text-fg-secondary">
              <MapPin className="h-4 w-4 shrink-0" />
              <span>{selectedSession.classroomName}</span>
            </div>
            {selectedSession.teacherName && (
              <div className="flex items-center gap-2 text-fg-secondary">
                <User className="h-4 w-4 shrink-0" />
                <span>{selectedSession.teacherName}</span>
              </div>
            )}
            <div className="flex flex-wrap gap-2 pt-1">
              <Badge
                tone={
                  selectedSession.status === 'Cancelled'
                    ? 'danger'
                    : selectedSession.status === 'Rescheduled'
                      ? 'warning'
                      : 'accent'
                }
              >
                {t(`status.${selectedSession.status}`, { defaultValue: selectedSession.status })}
              </Badge>
              {selectedSession.isMakeup && <Badge tone="warning">{t('parent.schedule.makeupBadge')}</Badge>}
            </div>
            {selectedSession.cancelReason && (
              <p className="rounded-lg bg-danger/10 p-2.5 text-xs text-danger">{selectedSession.cancelReason}</p>
            )}
          </div>
        )}
      </Dialog>
    </div>
  );
}
