import { useQuery } from '@tanstack/react-query';
import { CheckCircle2, Clock, ShieldAlert, UserCheck, XCircle } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import {
  Badge,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Progress,
  StatCard,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { ClassGroupDto, ParentAttendanceOverviewDto } from '../../lib/types';

export function ParentAttendancePage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { selectedChildId } = useParentChild();

  const [classGroupId, setClassGroupId] = useState<string>('all');
  const [statusFilter, setStatusFilter] = useState<string>('all');
  const [fromDate, setFromDate] = useState<string>('');
  const [toDate, setToDate] = useState<string>('');

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

  const classesQuery = useQuery({
    queryKey: ['parent', user?.id, 'classes', studentParam ?? 'all'],
    queryFn: async () =>
      (await api.get<ClassGroupDto[]>('/classes', { params: studentParam ? { studentId: studentParam } : {} })).data,
    enabled: !!user?.id,
  });

  const attendanceQuery = useQuery({
    queryKey: ['parent', user?.id, 'attendance', studentParam ?? 'all', classGroupId, statusFilter, fromDate, toDate],
    queryFn: async () =>
      (
        await api.get<ParentAttendanceOverviewDto>('/parents/me/attendance', {
          params: {
            ...(studentParam ? { studentId: studentParam } : {}),
            ...(classGroupId !== 'all' ? { classGroupId } : {}),
            ...(statusFilter !== 'all' ? { status: statusFilter } : {}),
            ...(fromDate ? { fromUtc: new Date(`${fromDate}T00:00:00Z`).toISOString() } : {}),
            ...(toDate ? { toUtc: new Date(`${toDate}T23:59:59Z`).toISOString() } : {}),
          },
        })
      ).data,
    enabled: !!user?.id,
  });

  const data = attendanceQuery.data;
  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  function statusBadge(status: string) {
    switch (status) {
      case 'Present':
        return <Badge tone="success">{t('parent.attendance.present')}</Badge>;
      case 'Late':
        return <Badge tone="warning">{t('parent.attendance.late')}</Badge>;
      case 'Excused':
        return <Badge tone="accent">{t('parent.attendance.excused')}</Badge>;
      default:
        return <Badge tone="danger">{t('parent.attendance.absent')}</Badge>;
    }
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.attendance.title')}</h1>
        <p className="mt-1 text-sm text-fg-secondary">{t('parent.attendance.subtitle')}</p>
      </div>

      <ParentChildSelector allowAll />

      {/* Filters */}
      <Card>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <label htmlFor="att-class" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.attendance.filterClass')}
            </label>
            <select
              id="att-class"
              value={classGroupId}
              onChange={(e) => setClassGroupId(e.target.value)}
              className="h-9 w-full rounded-lg border border-border bg-surface px-3 text-sm text-fg"
            >
              <option value="all">{t('parent.schedule.allClasses')}</option>
              {(classesQuery.data ?? []).map((cls) => (
                <option key={cls.id} value={cls.id}>
                  {cls.name}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label htmlFor="att-status" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.attendance.filterStatus')}
            </label>
            <select
              id="att-status"
              value={statusFilter}
              onChange={(e) => setStatusFilter(e.target.value)}
              className="h-9 w-full rounded-lg border border-border bg-surface px-3 text-sm text-fg"
            >
              <option value="all">{t('common.all')}</option>
              <option value="Present">{t('parent.attendance.present')}</option>
              <option value="Late">{t('parent.attendance.late')}</option>
              <option value="Excused">{t('parent.attendance.excused')}</option>
              <option value="Absent">{t('parent.attendance.absent')}</option>
            </select>
          </div>
          <div>
            <label htmlFor="att-from" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.attendance.fromDate')}
            </label>
            <input
              id="att-from"
              type="date"
              value={fromDate}
              onChange={(e) => setFromDate(e.target.value)}
              className="h-9 w-full rounded-lg border border-border bg-surface px-3 text-sm text-fg"
            />
          </div>
          <div>
            <label htmlFor="att-to" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.attendance.toDate')}
            </label>
            <input
              id="att-to"
              type="date"
              value={toDate}
              onChange={(e) => setToDate(e.target.value)}
              className="h-9 w-full rounded-lg border border-border bg-surface px-3 text-sm text-fg"
            />
          </div>
        </div>
      </Card>

      {attendanceQuery.isLoading ? (
        <CardSkeleton />
      ) : attendanceQuery.isError || !data ? (
        <ErrorState title={t('common.errorLoading')} onRetry={() => void attendanceQuery.refetch()} />
      ) : data.consentRevoked ? (
        <Card>
          <EmptyState
            icon={<ShieldAlert className="h-10 w-10 text-warning" />}
            title={t('parent.consent.attendanceBlockedTitle')}
            description={t('parent.consent.attendanceBlockedDescription')}
          />
        </Card>
      ) : (
        <>
          {/* Summary stats */}
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
            <StatCard
              label={t('parent.attendance.rate')}
              value={`${data.attendanceRatePercent}%`}
              icon={<UserCheck className="h-5 w-5" />}
            />
            <StatCard
              label={t('parent.attendance.present')}
              value={data.presentCount}
              icon={<CheckCircle2 className="h-5 w-5" />}
            />
            <StatCard
              label={t('parent.attendance.late')}
              value={data.lateCount}
              icon={<Clock className="h-5 w-5" />}
            />
            <StatCard
              label={t('parent.attendance.excused')}
              value={data.excusedCount}
              icon={<UserCheck className="h-5 w-5" />}
            />
            <StatCard
              label={t('parent.attendance.absent')}
              value={data.absentCount}
              icon={<XCircle className="h-5 w-5" />}
              tone={data.absentCount > 0 ? 'danger' : 'default'}
            />
          </div>

          {/* Monthly breakdown */}
          {data.monthlyBreakdown.length > 0 && (
            <Card className="space-y-3">
              <CardHeader title={t('parent.attendance.monthlyBreakdown')} />
              <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                {data.monthlyBreakdown.map((m) => (
                  <div key={m.monthKey} className="rounded-lg border border-border-subtle p-3 space-y-2">
                    <div className="flex items-center justify-between text-sm">
                      <span className="font-semibold text-fg">{m.monthKey}</span>
                      <span className="font-semibold tabular-nums text-accent">{m.attendanceRatePercent}%</span>
                    </div>
                    <Progress value={m.attendanceRatePercent} />
                    <div className="flex flex-wrap gap-2 text-xs text-fg-secondary">
                      <span>{t('parent.attendance.present')}: {m.present}</span>
                      <span>{t('parent.attendance.late')}: {m.late}</span>
                      <span>{t('parent.attendance.absent')}: {m.absent}</span>
                    </div>
                  </div>
                ))}
              </div>
            </Card>
          )}

          {/* Records table */}
          <Card className="space-y-3">
            <CardHeader title={t('parent.attendance.historyTitle')} />
            {data.records.length === 0 ? (
              <EmptyState
                icon={<UserCheck className="h-10 w-10 text-fg-muted" />}
                title={t('parent.attendance.emptyTitle')}
                description={t('parent.attendance.emptyDescription')}
              />
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm">
                  <thead>
                    <tr className="border-b border-border-subtle text-xs text-fg-secondary">
                      <th className="py-2 pr-4 font-medium">{t('parent.attendance.colDate')}</th>
                      <th className="py-2 pr-4 font-medium">{t('parent.attendance.colStudent')}</th>
                      <th className="py-2 pr-4 font-medium">{t('parent.attendance.colClass')}</th>
                      <th className="py-2 pr-4 font-medium">{t('parent.attendance.colTeacher')}</th>
                      <th className="py-2 pr-4 font-medium">{t('parent.attendance.colStatus')}</th>
                      <th className="py-2 font-medium">{t('parent.attendance.colNote')}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border-subtle">
                    {data.records.map((rec) => (
                      <tr key={rec.id}>
                        <td className="py-2.5 pr-4 whitespace-nowrap text-fg">
                          {new Date(rec.sessionStartsAt).toLocaleString(dateLocale, {
                            year: 'numeric',
                            month: 'short',
                            day: 'numeric',
                            hour: '2-digit',
                            minute: '2-digit',
                          })}
                        </td>
                        <td className="py-2.5 pr-4 font-medium text-fg">{rec.studentName}</td>
                        <td className="py-2.5 pr-4 text-fg-secondary">
                          <div>{rec.className}</div>
                          {rec.topicTitle && <div className="text-xs text-fg-muted">{rec.topicTitle}</div>}
                        </td>
                        <td className="py-2.5 pr-4 text-fg-secondary">{rec.teacherName ?? '-'}</td>
                        <td className="py-2.5 pr-4">{statusBadge(rec.status)}</td>
                        <td className="py-2.5 text-xs text-fg-secondary">{rec.note ?? '-'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>
        </>
      )}
    </div>
  );
}
