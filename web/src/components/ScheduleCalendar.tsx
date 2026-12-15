import { CalendarDays, ChevronLeft, ChevronRight, Clock, List, MapPin } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useLocale } from '../i18n/useLocale';
import { cn } from '../lib/cn';
import type { ClassSessionDto, TenantHolidayDto } from '../lib/types';
import { Badge, Button, Card, EmptyState, IconButton } from './ui';

type CalendarMode = 'week' | 'month' | 'list';

function startOfWeek(date: Date): Date {
  const d = new Date(date);
  const day = d.getDay();
  const diff = (day === 0 ? -6 : 1) - day; // Monday-first
  d.setDate(d.getDate() + diff);
  d.setHours(0, 0, 0, 0);
  return d;
}

function isSameDay(a: Date, b: Date): boolean {
  return (
    a.getFullYear() === b.getFullYear() &&
    a.getMonth() === b.getMonth() &&
    a.getDate() === b.getDate()
  );
}

function matchHoliday(day: Date, holidays?: TenantHolidayDto[]): TenantHolidayDto | undefined {
  if (!holidays || holidays.length === 0) return undefined;
  const pad = (n: number) => String(n).padStart(2, '0');
  const iso = `${day.getFullYear()}-${pad(day.getMonth() + 1)}-${pad(day.getDate())}`;
  const md = `${pad(day.getMonth() + 1)}-${pad(day.getDate())}`;
  return holidays.find((h) => h.date === iso || (h.isRecurringAnnual && h.date.slice(5) === md));
}

export function ScheduleCalendar({
  sessions,
  holidays,
  onSessionClick,
}: {
  sessions: ClassSessionDto[];
  holidays?: TenantHolidayDto[];
  onSessionClick?: (session: ClassSessionDto) => void;
}) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [mode, setMode] = useState<CalendarMode>('week');
  const [anchor, setAnchor] = useState<Date>(() => new Date());

  const today = useMemo(() => new Date(), []);

  function shiftRange(delta: number) {
    setAnchor((prev) => {
      const next = new Date(prev);
      if (mode === 'week') next.setDate(next.getDate() + delta * 7);
      else next.setMonth(next.getMonth() + delta);
      return next;
    });
  }

  const weekDays = useMemo(() => {
    const start = startOfWeek(anchor);
    return Array.from({ length: 7 }, (_, i) => {
      const d = new Date(start);
      d.setDate(start.getDate() + i);
      return d;
    });
  }, [anchor]);

  const monthDays = useMemo(() => {
    const firstOfMonth = new Date(anchor.getFullYear(), anchor.getMonth(), 1);
    const gridStart = startOfWeek(firstOfMonth);
    return Array.from({ length: 42 }, (_, i) => {
      const d = new Date(gridStart);
      d.setDate(gridStart.getDate() + i);
      return d;
    });
  }, [anchor]);

  const rangeLabel = useMemo(() => {
    if (mode === 'week') {
      const first = weekDays[0];
      const last = weekDays[6];
      return `${first.toLocaleDateString(intlLocale, { day: '2-digit', month: 'short' })} - ${last.toLocaleDateString(intlLocale, { day: '2-digit', month: 'short', year: 'numeric' })}`;
    }
    return anchor.toLocaleDateString(intlLocale, { month: 'long', year: 'numeric' });
  }, [anchor, intlLocale, mode, weekDays]);

  function sessionsForDay(day: Date): ClassSessionDto[] {
    return sessions
      .filter((s) => isSameDay(new Date(s.startsAt), day))
      .sort((a, b) => new Date(a.startsAt).getTime() - new Date(b.startsAt).getTime());
  }

  return (
    <Card padding="none" className="overflow-hidden">
      {/* Toolbar */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-4 py-3 bg-bg">
        <div className="flex items-center gap-2">
          <Button variant="secondary" size="sm" onClick={() => setAnchor(new Date())}>
            {t('common.today')}
          </Button>
          {mode !== 'list' && (
            <div className="flex items-center gap-0.5">
              <IconButton aria-label={t('common.previous')} size="sm" onClick={() => shiftRange(-1)}>
                <ChevronLeft className="h-4 w-4" />
              </IconButton>
              <IconButton aria-label={t('common.next')} size="sm" onClick={() => shiftRange(1)}>
                <ChevronRight className="h-4 w-4" />
              </IconButton>
            </div>
          )}
          <span className="text-ds-sm font-semibold text-fg capitalize ml-1">{rangeLabel}</span>
        </div>

        <div className="inline-flex rounded-pill border border-border bg-surface p-0.5 text-ds-xs">
          {(
            [
              ['week', t('lms.weekView')],
              ['month', t('lms.monthView')],
              ['list', t('lms.listView')],
            ] as const
          ).map(([key, label]) => (
            <button
              key={key}
              type="button"
              onClick={() => setMode(key)}
              className={cn(
                'rounded-pill px-3 py-1 font-medium transition-colors',
                mode === key ? 'bg-bg text-fg shadow-sm' : 'text-fg-secondary hover:text-fg'
              )}
            >
              {label}
            </button>
          ))}
        </div>
      </div>

      {/* Week View */}
      {mode === 'week' && (
        <div className="grid grid-cols-1 md:grid-cols-7 divide-y md:divide-y-0 md:divide-x divide-border-subtle">
          {weekDays.map((day) => {
            const isToday = isSameDay(day, today);
            const daySessions = sessionsForDay(day);
            const holiday = matchHoliday(day, holidays);
            return (
              <div
                key={day.toISOString()}
                className={cn(
                  'min-h-[160px] md:min-h-[260px] p-2.5',
                  holiday ? 'bg-warning-bg/35' : 'bg-bg'
                )}
              >
                <div className="flex items-center justify-between md:flex-col md:items-center pb-2 mb-2 border-b border-border-subtle">
                  <span className="text-[11px] uppercase font-medium text-fg-secondary">
                    {day.toLocaleDateString(intlLocale, { weekday: 'short' })}
                  </span>
                  <span
                    className={cn(
                      'mt-0.5 flex h-7 w-7 items-center justify-center rounded-full text-ds-sm font-semibold tabular-nums',
                      isToday ? 'bg-primary text-primary-fg' : 'text-fg'
                    )}
                  >
                    {day.getDate()}
                  </span>
                </div>
                {holiday && (
                  <div
                    className="mb-1.5 truncate rounded bg-warning-bg px-1.5 py-0.5 text-[11px] font-medium text-warning"
                    title={holiday.name}
                  >
                    {holiday.name}
                  </div>
                )}
                <div className="space-y-1.5">
                  {daySessions.map((s) => (
                    <div
                      key={s.id}
                      role={onSessionClick ? 'button' : undefined}
                      tabIndex={onSessionClick ? 0 : undefined}
                      onClick={onSessionClick ? () => onSessionClick(s) : undefined}
                      onKeyDown={
                        onSessionClick
                          ? (e) => {
                            if (e.key === 'Enter' || e.key === ' ') {
                              e.preventDefault();
                              onSessionClick(s);
                            }
                          }
                          : undefined
                      }
                      className={cn(
                        'rounded-control border px-2 py-1.5 text-ds-xs text-left',
                        s.status === 'Cancelled'
                          ? 'border-danger/30 bg-danger-bg/50 opacity-80'
                          : s.status === 'Rescheduled'
                            ? 'border-warning/40 bg-warning-bg/50'
                            : 'border-info/30 bg-info-bg/70',
                        onSessionClick && 'cursor-pointer hover:border-accent hover:bg-accent-bg/80 transition-colors'
                      )}
                    >
                      <div className={cn('font-semibold text-fg truncate', s.status === 'Cancelled' && 'line-through')}>
                        {s.className}
                      </div>
                      <div className="text-[11px] text-fg-secondary tabular-nums">
                        {new Date(s.startsAt).toLocaleTimeString(intlLocale, { hour: '2-digit', minute: '2-digit' })}
                        {' - '}
                        {new Date(s.endsAt).toLocaleTimeString(intlLocale, { hour: '2-digit', minute: '2-digit' })}
                      </div>
                      <div className="text-[11px] text-fg-secondary truncate">
                        {s.classroomName}
                        {s.teacherName ? ` · ${s.teacherName}` : ''}
                      </div>
                      {(s.status === 'Cancelled' || s.status === 'Rescheduled' || s.isMakeup || s.hasSubstituteTeacher) && (
                        <div className="mt-1 flex flex-wrap gap-1">
                          {s.status === 'Cancelled' && (
                            <Badge tone="danger">{t('studentSchedule.statusCancelled')}</Badge>
                          )}
                          {s.status === 'Rescheduled' && (
                            <Badge tone="warning">{t('studentSchedule.statusRescheduled')}</Badge>
                          )}
                          {s.isMakeup && (
                            <Badge tone="info">{t('studentSchedule.makeupBadge')}</Badge>
                          )}
                          {s.hasSubstituteTeacher && (
                            <Badge tone="warning">{t('studentSchedule.substituteBadge')}</Badge>
                          )}
                        </div>
                      )}
                    </div>
                  ))}
                </div>
              </div>
            );
          })}
        </div>
      )}

      {/* Month View */}
      {mode === 'month' && (
        <div>
          <div className="grid grid-cols-7 border-b border-border-subtle bg-surface text-center text-[11px] font-medium uppercase text-fg-secondary">
            {weekDays.map((d) => (
              <div key={d.getDay()} className="py-2">
                {d.toLocaleDateString(intlLocale, { weekday: 'short' })}
              </div>
            ))}
          </div>
          <div className="grid grid-cols-7 divide-x divide-y divide-border-subtle">
            {monthDays.map((day) => {
              const inMonth = day.getMonth() === anchor.getMonth();
              const isToday = isSameDay(day, today);
              const daySessions = sessionsForDay(day);
              const holiday = matchHoliday(day, holidays);
              return (
                <div
                  key={day.toISOString()}
                  className={cn(
                    'min-h-[84px] sm:min-h-[100px] p-1.5',
                    holiday ? 'bg-warning-bg/35' : inMonth ? 'bg-bg' : 'bg-surface/40 text-fg-disabled'
                  )}
                >
                  <div className="flex items-center justify-between gap-1">
                    <span
                      className={cn(
                        'inline-flex h-6 w-6 items-center justify-center rounded-full text-ds-xs font-medium tabular-nums',
                        isToday && 'bg-primary text-primary-fg font-semibold'
                      )}
                    >
                      {day.getDate()}
                    </span>
                    {holiday && (
                      <span
                        className="truncate rounded bg-warning-bg px-1 py-0.5 text-[10px] font-medium text-warning max-w-[75%]"
                        title={holiday.name}
                      >
                        {holiday.name}
                      </span>
                    )}
                  </div>
                  <div className="mt-1 space-y-1">
                    {daySessions.slice(0, 2).map((s) => (
                      <div
                        key={s.id}
                        role={onSessionClick ? 'button' : undefined}
                        tabIndex={onSessionClick ? 0 : undefined}
                        onClick={onSessionClick ? () => onSessionClick(s) : undefined}
                        onKeyDown={
                          onSessionClick
                            ? (e) => {
                              if (e.key === 'Enter' || e.key === ' ') {
                                e.preventDefault();
                                onSessionClick(s);
                              }
                            }
                            : undefined
                        }
                        className={cn(
                          'truncate rounded px-1.5 py-0.5 text-[11px] font-medium',
                          s.status === 'Cancelled'
                            ? 'bg-danger-bg text-danger line-through'
                            : s.status === 'Rescheduled'
                              ? 'bg-warning-bg text-warning'
                              : 'bg-info-bg text-info',
                          onSessionClick && 'cursor-pointer hover:bg-accent-bg'
                        )}
                        title={`${s.className} (${s.classroomName})`}
                      >
                        {new Date(s.startsAt).toLocaleTimeString(intlLocale, { hour: '2-digit', minute: '2-digit' })}{' '}
                        {s.className}
                      </div>
                    ))}
                    {daySessions.length > 2 && (
                      <div className="text-[10px] font-medium text-fg-secondary px-1">
                        +{daySessions.length - 2}
                      </div>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      )}

      {/* List View */}
      {mode === 'list' && (
        <div className="p-4">
          {sessions.length === 0 ? (
            <EmptyState
              icon={<List className="h-5 w-5" />}
              title={t('lms.noSessionsInRange')}
            />
          ) : (
            <div className="divide-y divide-border-subtle">
              {[...sessions]
                .sort((a, b) => new Date(a.startsAt).getTime() - new Date(b.startsAt).getTime())
                .map((s) => (
                  <div
                    key={s.id}
                    role={onSessionClick ? 'button' : undefined}
                    tabIndex={onSessionClick ? 0 : undefined}
                    onClick={onSessionClick ? () => onSessionClick(s) : undefined}
                    onKeyDown={
                      onSessionClick
                        ? (e) => {
                          if (e.key === 'Enter' || e.key === ' ') {
                            e.preventDefault();
                            onSessionClick(s);
                          }
                        }
                        : undefined
                    }
                    className={cn(
                      'flex flex-wrap items-center justify-between gap-3 py-3 first:pt-0 last:pb-0',
                      onSessionClick && 'cursor-pointer hover:bg-surface-hover rounded-control px-2 -mx-2 transition-colors'
                    )}
                  >
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-center gap-1.5 text-ds-sm font-semibold text-fg">
                        <span className={cn(s.status === 'Cancelled' && 'line-through text-fg-secondary')}>
                          {s.className}
                        </span>
                        {s.topicTitle && <span className="font-normal text-fg-secondary">· {s.topicTitle}</span>}
                        {s.status === 'Cancelled' && (
                          <Badge tone="danger">{t('studentSchedule.statusCancelled')}</Badge>
                        )}
                        {s.status === 'Rescheduled' && (
                          <Badge tone="warning">{t('studentSchedule.statusRescheduled')}</Badge>
                        )}
                        {s.isMakeup && <Badge tone="info">{t('studentSchedule.makeupBadge')}</Badge>}
                        {s.hasSubstituteTeacher && (
                          <Badge tone="warning">{t('studentSchedule.substituteBadge')}</Badge>
                        )}
                      </div>
                      <div className="mt-0.5 inline-flex flex-wrap items-center gap-1.5 text-ds-xs text-fg-secondary">
                        <MapPin className="h-3.5 w-3.5" aria-hidden="true" />
                        <span>{s.classroomName}</span>
                        {s.teacherName && <span>· {s.teacherName}</span>}
                      </div>
                    </div>
                    <div className="inline-flex items-center gap-1.5 text-ds-xs font-mono text-fg-secondary tabular-nums">
                      <CalendarDays className="h-3.5 w-3.5" aria-hidden="true" />
                      <span>{new Date(s.startsAt).toLocaleDateString(intlLocale)}</span>
                      <Clock className="h-3.5 w-3.5 ml-1" aria-hidden="true" />
                      <span>
                        {new Date(s.startsAt).toLocaleTimeString(intlLocale, { hour: '2-digit', minute: '2-digit' })}
                        {' - '}
                        {new Date(s.endsAt).toLocaleTimeString(intlLocale, { hour: '2-digit', minute: '2-digit' })}
                      </span>
                    </div>
                  </div>
                ))}
            </div>
          )}
        </div>
      )}
    </Card>
  );
}
