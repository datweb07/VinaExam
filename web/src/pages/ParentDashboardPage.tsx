import { useQuery } from '@tanstack/react-query';
import {
  ArrowRight,
  Award,
  Bell,
  BookOpen,
  CalendarCheck,
  CalendarClock,
  CalendarDays,
  ClipboardList,
  Link2,
  Receipt,
  ShieldAlert,
  TrendingUp,
  UserCheck,
  Users,
} from 'lucide-react';
import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { ParentChildSelector } from '../components/parent/ParentChildSelector';
import { useParentChild } from '../components/parent/ParentChildContext';
import {
  Avatar,
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Progress,
  StatCard,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { ParentDashboardDto } from '../lib/types';

function formatVnd(amount: number, locale: string) {
  return new Intl.NumberFormat(locale === 'en' ? 'en-US' : 'vi-VN', {
    style: 'currency',
    currency: 'VND',
    maximumFractionDigits: 0,
  }).format(amount);
}

export function ParentDashboardPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { user } = useAuth();
  const { selectedChildId, setSelectedChildId } = useParentChild();

  const dashboardQuery = useQuery({
    queryKey: ['parent', user?.id, 'dashboard'],
    queryFn: async () => (await api.get<ParentDashboardDto>('/parents/me/dashboard')).data,
    enabled: !!user?.id,
  });

  const data = dashboardQuery.data;

  const visibleChildren = useMemo(() => {
    const all = data?.children ?? [];
    if (selectedChildId === 'all') return all;
    return all.filter((c) => c.studentId === selectedChildId);
  }, [data?.children, selectedChildId]);

  const visibleSessions = useMemo(() => {
    const all = data?.upcomingSessions ?? [];
    if (selectedChildId === 'all') return all;
    return all.filter((s) => s.studentIds.includes(selectedChildId));
  }, [data?.upcomingSessions, selectedChildId]);

  const visibleContactBook = useMemo(() => {
    const all = data?.recentContactBook ?? [];
    if (selectedChildId === 'all') return all;
    return all.filter((c) => c.studentId === selectedChildId);
  }, [data?.recentContactBook, selectedChildId]);

  const visibleConferences = useMemo(() => {
    const all = data?.upcomingConferences ?? [];
    if (selectedChildId === 'all') return all;
    return all.filter((c) => !c.studentId || c.studentId === selectedChildId);
  }, [data?.upcomingConferences, selectedChildId]);

  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  if (dashboardQuery.isLoading) {
    return (
      <div className="space-y-6">
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <CardSkeleton />
          <CardSkeleton />
          <CardSkeleton />
          <CardSkeleton />
        </div>
        <CardSkeleton />
      </div>
    );
  }

  if (dashboardQuery.isError || !data) {
    return (
      <ErrorState
        title={t('common.errorLoading')}
        onRetry={() => void dashboardQuery.refetch()}
      />
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.dashboard.title')}</h1>
          <p className="mt-1 text-sm text-fg-secondary">{t('parent.dashboard.subtitle')}</p>
        </div>
        <Link to={to('/parent/children')}>
          <Button variant="secondary" size="sm">
            <Link2 className="mr-1.5 h-4 w-4" />
            {t('parent.dashboard.manageChildren')}
          </Button>
        </Link>
      </div>

      <ParentChildSelector allowAll />

      {/* Family KPI Strip */}
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard
          label={t('parent.dashboard.kpi.linkedChildren')}
          value={data.children.length}
          icon={<Users className="h-5 w-5" />}
        />
        <StatCard
          label={t('parent.dashboard.kpi.unreadNotifications')}
          value={data.unreadNotificationsCount}
          icon={<Bell className="h-5 w-5" />}
          tone={data.unreadNotificationsCount > 0 ? 'info' : 'default'}
        />
        <StatCard
          label={t('parent.dashboard.kpi.unpaidInvoices')}
          value={data.unpaidInvoicesCount}
          hint={data.unpaidInvoicesTotal > 0 ? formatVnd(data.unpaidInvoicesTotal, locale) : undefined}
          icon={<Receipt className="h-5 w-5" />}
          tone={data.unpaidInvoicesCount > 0 ? 'danger' : 'default'}
        />
        <StatCard
          label={t('parent.dashboard.kpi.pendingLeaveAndConferences')}
          value={data.pendingLeaveRequestsCount + data.upcomingConferences.length}
          hint={t('parent.dashboard.kpi.pendingLeaveHint', {
            leave: data.pendingLeaveRequestsCount,
            conferences: data.upcomingConferences.length,
          })}
          icon={<CalendarClock className="h-5 w-5" />}
        />
      </div>

      {/* Children Overview */}
      {data.children.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Users className="h-10 w-10 text-fg-muted" />}
            title={t('parent.dashboard.noChildrenTitle')}
            description={t('parent.dashboard.noChildrenDescription')}
            action={
              <Link to={to('/parent/children')}>
                <Button>{t('parent.dashboard.linkChildCta')}</Button>
              </Link>
            }
          />
        </Card>
      ) : (
        <div className="space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="text-lg font-semibold text-fg">{t('parent.dashboard.childrenSection')}</h2>
            {selectedChildId !== 'all' && data.children.length > 1 && (
              <Button variant="secondary" size="sm" onClick={() => setSelectedChildId('all')}>
                {t('parent.dashboard.viewAllChildren')}
              </Button>
            )}
          </div>

          <div className="grid gap-4 lg:grid-cols-2">
            {visibleChildren.map((child) => {
              const totalAtt = child.presentCount + child.lateCount + child.absentCount;
              const attRate = totalAtt === 0 ? 100 : Math.round(((child.presentCount + child.lateCount) / totalAtt) * 100);
              const shareGrades = child.shareGradesConsent !== false;
              const shareAttendance = child.shareAttendanceConsent !== false;
              const shareSchedule = child.shareScheduleConsent !== false;

              return (
                <Card key={child.studentId} className="space-y-4">
                  <div className="flex items-start justify-between gap-3">
                    <div className="flex items-center gap-3">
                      <Avatar name={child.studentName} size="md" />
                      <div>
                        <h3 className="font-semibold text-fg">{child.studentName}</h3>
                        <p className="text-xs text-fg-secondary">{child.studentEmail}</p>
                      </div>
                    </div>
                    <Badge tone="neutral">{child.relationship}</Badge>
                  </div>

                  {/* Enrolled classes */}
                  <div>
                    <div className="mb-1.5 text-xs font-medium text-fg-secondary">
                      {t('parent.dashboard.enrolledClasses')}
                    </div>
                    {!shareSchedule ? (
                      <div className="flex items-center gap-1.5 text-xs text-warning">
                        <ShieldAlert className="h-3.5 w-3.5" />
                        {t('parent.consent.scheduleHidden')}
                      </div>
                    ) : child.enrolledClasses.length === 0 ? (
                      <span className="text-xs text-fg-muted">{t('parent.dashboard.noClasses')}</span>
                    ) : (
                      <div className="flex flex-wrap gap-1.5">
                        {child.enrolledClasses.map((cls) => (
                          <Badge key={cls} tone="accent">
                            {cls}
                          </Badge>
                        ))}
                      </div>
                    )}
                  </div>

                  {/* Attendance summary */}
                  <div className="space-y-1.5">
                    <div className="flex items-center justify-between text-xs">
                      <span className="font-medium text-fg-secondary">{t('parent.dashboard.attendanceRate')}</span>
                      {shareAttendance ? (
                        <span className="font-semibold tabular-nums text-fg">{attRate}%</span>
                      ) : (
                        <span className="text-warning">{t('parent.consent.hiddenShort')}</span>
                      )}
                    </div>
                    {shareAttendance ? (
                      <>
                        <Progress value={attRate} />
                        <div className="flex flex-wrap gap-2 text-xs text-fg-secondary">
                          <span>
                            {t('parent.attendance.present')}: <strong>{child.presentCount}</strong>
                          </span>
                          <span>
                            {t('parent.attendance.late')}: <strong>{child.lateCount}</strong>
                          </span>
                          <span>
                            {t('parent.attendance.absent')}: <strong>{child.absentCount}</strong>
                          </span>
                        </div>
                      </>
                    ) : (
                      <div className="flex items-center gap-1.5 text-xs text-warning">
                        <ShieldAlert className="h-3.5 w-3.5" />
                        {t('parent.consent.attendanceHidden')}
                      </div>
                    )}
                  </div>

                  {/* Recent published exam results */}
                  <div className="space-y-1.5">
                    <div className="text-xs font-medium text-fg-secondary">
                      {t('parent.dashboard.recentExams')}
                    </div>
                    {!shareGrades ? (
                      <div className="flex items-center gap-1.5 text-xs text-warning">
                        <ShieldAlert className="h-3.5 w-3.5" />
                        {t('parent.consent.gradesHidden')}
                      </div>
                    ) : child.recentExams.length === 0 ? (
                      <span className="text-xs text-fg-muted">{t('parent.dashboard.noExams')}</span>
                    ) : (
                      <ul className="divide-y divide-border-subtle text-xs">
                        {child.recentExams.slice(0, 3).map((exam) => (
                          <li key={exam.attemptId} className="flex items-center justify-between py-1.5">
                            <span className="truncate pr-2 text-fg">{exam.examTitle}</span>
                            <Badge tone={exam.isPassed ? 'success' : 'danger'}>
                              {exam.score}/{exam.maxScore}
                            </Badge>
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>

                  {/* Quick module links scoped to this child */}
                  <div className="flex flex-wrap gap-2 border-t border-border-subtle pt-3">
                    <Link
                      to={to('/parent/schedule')}
                      onClick={() => setSelectedChildId(child.studentId)}
                      className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline"
                    >
                      <CalendarDays className="h-3.5 w-3.5" />
                      {t('nav.parent.schedule')}
                    </Link>
                    <Link
                      to={to('/parent/attendance')}
                      onClick={() => setSelectedChildId(child.studentId)}
                      className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline"
                    >
                      <UserCheck className="h-3.5 w-3.5" />
                      {t('nav.parent.attendance')}
                    </Link>
                    <Link
                      to={to('/parent/learning')}
                      onClick={() => setSelectedChildId(child.studentId)}
                      className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline"
                    >
                      <BookOpen className="h-3.5 w-3.5" />
                      {t('nav.parent.learning')}
                    </Link>
                    <Link
                      to={to('/parent/results')}
                      onClick={() => setSelectedChildId(child.studentId)}
                      className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline"
                    >
                      <TrendingUp className="h-3.5 w-3.5" />
                      {t('nav.parent.results')}
                    </Link>
                    <Link
                      to={to('/parent/report-cards')}
                      onClick={() => setSelectedChildId(child.studentId)}
                      className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline"
                    >
                      <Award className="h-3.5 w-3.5" />
                      {t('nav.parent.reportCards')}
                    </Link>
                  </div>
                </Card>
              );
            })}
          </div>
        </div>
      )}

      {/* Secondary Grid: Upcoming Sessions, Recent Contact Book, Conferences */}
      <div className="grid gap-6 lg:grid-cols-3">
        <Card className="space-y-3">
          <CardHeader
            title={t('parent.dashboard.upcomingSessions')}
            action={
              <Link to={to('/parent/schedule')} className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline">
                {t('common.viewAll')}
                <ArrowRight className="h-3.5 w-3.5" />
              </Link>
            }
          />
          {visibleSessions.length === 0 ? (
            <p className="text-sm text-fg-muted">{t('parent.dashboard.noUpcomingSessions')}</p>
          ) : (
            <ul className="divide-y divide-border-subtle text-sm">
              {visibleSessions.slice(0, 5).map((s) => (
                <li key={s.sessionId} className="py-2">
                  <div className="font-medium text-fg">{s.className}</div>
                  <div className="text-xs text-fg-secondary">
                    {new Date(s.startsAt).toLocaleString(dateLocale, {
                      weekday: 'short',
                      month: 'short',
                      day: 'numeric',
                      hour: '2-digit',
                      minute: '2-digit',
                    })}{' '}
                    · {s.classroomName}
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Card>

        <Card className="space-y-3">
          <CardHeader
            title={t('parent.dashboard.recentContactBook')}
            action={
              <Link to={to('/parent/contact-book')} className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline">
                {t('common.viewAll')}
                <ArrowRight className="h-3.5 w-3.5" />
              </Link>
            }
          />
          {visibleContactBook.length === 0 ? (
            <p className="text-sm text-fg-muted">{t('parent.dashboard.noContactBook')}</p>
          ) : (
            <ul className="divide-y divide-border-subtle text-sm">
              {visibleContactBook.slice(0, 5).map((entry) => (
                <li key={entry.id} className="py-2">
                  <div className="flex items-center justify-between gap-2">
                    <span className="font-medium text-fg">{entry.studentName}</span>
                    {!entry.parentAcknowledgedAt && (
                      <Badge tone="warning" className="text-[10px]">
                        {t('parent.contactBook.unread')}
                      </Badge>
                    )}
                  </div>
                  <p className="mt-0.5 line-clamp-2 text-xs text-fg-secondary">{entry.content}</p>
                </li>
              ))}
            </ul>
          )}
        </Card>

        <Card className="space-y-3">
          <CardHeader
            title={t('parent.dashboard.upcomingConferences')}
            action={
              <Link to={to('/parent/conferences')} className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline">
                {t('common.viewAll')}
                <ArrowRight className="h-3.5 w-3.5" />
              </Link>
            }
          />
          {visibleConferences.length === 0 ? (
            <p className="text-sm text-fg-muted">{t('parent.dashboard.noConferences')}</p>
          ) : (
            <ul className="divide-y divide-border-subtle text-sm">
              {visibleConferences.slice(0, 5).map((conf) => (
                <li key={conf.slotId} className="py-2">
                  <div className="flex items-center justify-between gap-2">
                    <span className="font-medium text-fg">{conf.teacherName}</span>
                    <CalendarCheck className="h-4 w-4 text-accent" />
                  </div>
                  <div className="text-xs text-fg-secondary">
                    {new Date(conf.startsAt).toLocaleString(dateLocale, {
                      weekday: 'short',
                      month: 'short',
                      day: 'numeric',
                      hour: '2-digit',
                      minute: '2-digit',
                    })}
                    {conf.studentName ? ` · ${conf.studentName}` : ''}
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </div>

      {/* Quick Actions Strip */}
      <Card>
        <CardHeader title={t('parent.dashboard.quickLinks')} />
        <div className="mt-3 grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
          <Link to={to('/parent/leave-requests')}>
            <Button variant="secondary" className="w-full justify-start">
              <CalendarClock className="mr-2 h-4 w-4" />
              {t('nav.parent.leaveRequests')}
            </Button>
          </Link>
          <Link to={to('/parent/contact-book')}>
            <Button variant="secondary" className="w-full justify-start">
              <ClipboardList className="mr-2 h-4 w-4" />
              {t('nav.parent.contactBook')}
            </Button>
          </Link>
          <Link to={to('/parent/conferences')}>
            <Button variant="secondary" className="w-full justify-start">
              <CalendarCheck className="mr-2 h-4 w-4" />
              {t('nav.parent.conferences')}
            </Button>
          </Link>
          <Link to={to('/parent/invoices')}>
            <Button variant="secondary" className="w-full justify-start">
              <Receipt className="mr-2 h-4 w-4" />
              {t('nav.parent.invoices')}
            </Button>
          </Link>
        </div>
      </Card>
    </div>
  );
}
