import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowRight,
  Bell,
  BookOpen,
  CalendarClock,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  GraduationCap,
  TrendingUp,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { StudentOnboardingChecklist } from '../components/student/StudentOnboardingChecklist';
import { StudentPwaInstallBanner } from '../components/student/StudentPwaInstallBanner';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Input,
  Progress,
  StatCard,
  useToast,
  type BadgeTone,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { StudentDashboardDto, StudentSessionHomeworkDto } from '../lib/types';

function todoTone(tone: string): BadgeTone {
  if (tone === 'danger') return 'danger';
  if (tone === 'warning') return 'warning';
  return 'info';
}

export function StudentDashboardPage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const [joinCode, setJoinCode] = useState('');

  const dashboardQuery = useQuery({
    queryKey: ['student-dashboard'],
    queryFn: async () => (await api.get<StudentDashboardDto>('/students/me/dashboard')).data,
  });

  const recentHomeworkQuery = useQuery({
    queryKey: ['student-dashboard-homework'],
    queryFn: async () => (await api.get<StudentSessionHomeworkDto[]>('/students/me/homework?limit=5')).data,
  });

  const joinClassMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<{ classCode: string; className: string; enrollmentStatus: string }>(
          '/onboarding/join-class',
          { code: joinCode.trim() }
        )
      ).data,
    onSuccess: (res) => {
      setJoinCode('');
      void queryClient.invalidateQueries({ queryKey: ['student-dashboard'] });
      void queryClient.invalidateQueries({ queryKey: ['student-nav-badges'] });
      toast({
        tone: 'success',
        title: `${res.className} (${res.classCode})`,
        description:
          res.enrollmentStatus === 'Waitlisted'
            ? t('studentDashboard.joinWaitlisted')
            : t('studentDashboard.joinSuccess'),
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    },
  });

  const data = dashboardQuery.data;

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {t('dashboard.welcome', { name: user?.fullName ?? '' })}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('dashboard.student.subtitle')}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Link to={to('/student/schedule')}>
            <Button variant="secondary" size="sm" leftIcon={<CalendarClock className="h-4 w-4" />}>
              {t('nav.student.schedule')}
            </Button>
          </Link>
          <Link to={to('/student/exams')}>
            <Button variant="accent" size="sm" rightIcon={<ArrowRight className="h-4 w-4" />}>
              {t('dashboard.student.openExamsList')}
            </Button>
          </Link>
        </div>
      </div>

      {/* Join Class By Code */}
      <Card padding="sm" className="flex flex-wrap items-end gap-3">
        <div className="flex-1 min-w-[200px]">
          <Input
            label={t('studentDashboard.joinClassLabel')}
            placeholder={t('studentDashboard.joinClassPlaceholder')}
            value={joinCode}
            onChange={(e) => setJoinCode(e.target.value.toUpperCase())}
          />
        </div>
        <Button
          size="md"
          disabled={!joinCode.trim()}
          loading={joinClassMutation.isPending}
          onClick={() => joinClassMutation.mutate()}
        >
          {t('studentDashboard.joinClassBtn')}
        </Button>
      </Card>

      {dashboardQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(dashboardQuery.error)}
          onRetry={() => void dashboardQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : dashboardQuery.isLoading || !data ? (
        <div className="space-y-4">
          <div className="grid gap-4 sm:grid-cols-3">
            <CardSkeleton rows={1} />
            <CardSkeleton rows={1} />
            <CardSkeleton rows={1} />
          </div>
          <CardSkeleton rows={4} />
        </div>
      ) : (
        <>
          <StudentPwaInstallBanner />
          <StudentOnboardingChecklist />

          {/* Student-centric Metrics (real data, honest empty states) */}
          <div className="grid gap-4 sm:grid-cols-3">
            <StatCard
              label={t('studentDashboard.metricAvgScore')}
              value={
                data.metrics.recentAverageScore10 !== null &&
                data.metrics.recentAverageScore10 !== undefined
                  ? `${data.metrics.recentAverageScore10}/10`
                  : '-'
              }
              icon={<TrendingUp className="h-4 w-4" />}
            />
            <StatCard
              label={t('studentDashboard.metricCompletedExams')}
              value={data.metrics.completedExamsCount}
              icon={<CheckCircle2 className="h-4 w-4" />}
            />
            <StatCard
              label={t('studentDashboard.metricAttendance')}
              value={
                data.metrics.attendanceRatePercent !== null &&
                data.metrics.attendanceRatePercent !== undefined
                  ? `${data.metrics.attendanceRatePercent}%`
                  : '-'
              }
              tone={
                typeof data.metrics.attendanceRatePercent === 'number' &&
                data.metrics.attendanceRatePercent < 80
                  ? 'warning'
                  : 'default'
              }
              icon={<GraduationCap className="h-4 w-4" />}
            />
          </div>

          <div className="grid gap-6 lg:grid-cols-[1.2fr_1fr]">
            {/* To-do Today & This Week */}
            <Card>
              <CardHeader
                title={t('studentDashboard.todosTitle')}
                description={t('studentDashboard.todosSubtitle')}
              />
              <div className="mt-4">
                {data.todos.length === 0 ? (
                  <EmptyState
                    icon={<Clock className="h-5 w-5" />}
                    title={t('studentDashboard.noTodosTitle')}
                    description={t('studentDashboard.noTodosDesc')}
                    action={
                      <Link to={to('/student/exams')}>
                        <Button variant="secondary" size="sm">
                          {t('nav.student.exams')}
                        </Button>
                      </Link>
                    }
                  />
                ) : (
                  <div className="divide-y divide-border-subtle">
                    {data.todos.map((item) => (
                      <Link
                        key={`${item.kind}-${item.id}`}
                        to={to(item.linkUrl)}
                        className="flex items-start justify-between gap-3 py-3 first:pt-0 last:pb-0 hover:bg-surface-hover/50 -mx-2 px-2 rounded-control transition-colors"
                      >
                        <div className="min-w-0 space-y-0.5">
                          <div className="flex flex-wrap items-center gap-1.5">
                            <Badge tone={todoTone(item.tone)}>
                              {t(`studentDashboard.todoKinds.${item.kind}`, { defaultValue: item.kind })}
                            </Badge>
                            <span className="text-ds-sm font-medium text-fg truncate">{item.title}</span>
                          </div>
                          {item.subtitle && (
                            <p className="text-ds-xs text-fg-secondary truncate">{item.subtitle}</p>
                          )}
                        </div>
                        {item.dueAt && (
                          <span className="shrink-0 text-ds-xs text-fg-secondary tabular-nums">
                            {new Date(item.dueAt).toLocaleDateString(intlLocale, {
                              day: '2-digit',
                              month: '2-digit',
                            })}
                          </span>
                        )}
                      </Link>
                    ))}
                  </div>
                )}
              </div>
            </Card>

            {/* Enrolled Classes & Progress */}
            <Card>
              <CardHeader
                title={t('studentDashboard.classesTitle')}
                action={
                  <Link
                    to={to('/classes/workspace')}
                    className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:underline"
                  >
                    {t('common.viewAll')}
                    <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                  </Link>
                }
              />
              <div className="mt-4">
                {data.classes.length === 0 ? (
                  <EmptyState
                    icon={<BookOpen className="h-5 w-5" />}
                    title={t('studentDashboard.noClassesTitle')}
                    description={t('studentDashboard.noClassesDesc')}
                  />
                ) : (
                  <div className="space-y-3.5">
                    {data.classes.map((cls) => {
                      const pct =
                        cls.plannedTotalSessions > 0
                          ? Math.min(100, Math.round((cls.completedSessions / cls.plannedTotalSessions) * 100))
                          : 0;
                      return (
                        <div key={cls.classGroupId} className="space-y-1.5">
                          <div className="flex items-center justify-between gap-2 text-ds-xs">
                            <span className="font-semibold text-fg truncate">
                              {cls.className}{' '}
                              <span className="font-normal text-fg-secondary">({cls.classCode})</span>
                            </span>
                            <span className="shrink-0 tabular-nums text-fg-secondary">
                              {cls.completedSessions}/{cls.plannedTotalSessions}
                            </span>
                          </div>
                          <Progress value={pct} />
                          <div className="text-[11px] text-fg-secondary">{cls.teacherName}</div>
                        </div>
                      );
                    })}
                  </div>
                )}
              </div>
            </Card>
          </div>

          {/* Recent Homework from Session Logbooks */}
          <Card>
            <CardHeader
              title={t('studentDashboard.recentHomeworkTitle')}
              action={
                <Link
                  to={to('/student/schedule')}
                  className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:underline"
                >
                  {t('common.viewAll')}
                  <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                </Link>
              }
            />
            <div className="mt-4">
              {recentHomeworkQuery.isLoading ? (
                <CardSkeleton rows={2} />
              ) : (recentHomeworkQuery.data ?? []).filter((h) => h.homeworkAssigned).length === 0 ? (
                <EmptyState
                  icon={<BookOpen className="h-5 w-5" />}
                  title={t('studentDashboard.noRecentHomeworkTitle')}
                  description={t('studentDashboard.noRecentHomeworkDesc')}
                />
              ) : (
                <div className="divide-y divide-border-subtle">
                  {(recentHomeworkQuery.data ?? [])
                    .filter((h) => h.homeworkAssigned)
                    .map((hw) => (
                      <div key={hw.sessionId} className="py-2.5 first:pt-0 last:pb-0 space-y-1">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <div className="flex items-center gap-2 min-w-0">
                            <Badge tone="info">{hw.className}</Badge>
                            <span className="text-ds-sm font-medium text-fg truncate">
                              {hw.topicTaught}
                            </span>
                          </div>
                          <span className="text-[11px] text-fg-secondary tabular-nums shrink-0">
                            {new Date(hw.startsAt).toLocaleDateString(intlLocale, {
                              day: '2-digit',
                              month: '2-digit',
                            })}
                          </span>
                        </div>
                        <p className="text-ds-xs text-fg-secondary whitespace-pre-wrap line-clamp-2">
                          {hw.homeworkAssigned}
                        </p>
                      </div>
                    ))}
                </div>
              )}
            </div>
          </Card>

          <div className="grid gap-6 lg:grid-cols-2">
            {/* Recent Results */}
            <Card>
              <CardHeader
                title={t('studentDashboard.recentResultsTitle')}
                action={
                  <Link
                    to={to('/student/results')}
                    className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:underline"
                  >
                    {t('common.viewAll')}
                    <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                  </Link>
                }
              />
              <div className="mt-4">
                {data.recentResults.length === 0 ? (
                  <EmptyState
                    icon={<ClipboardCheck className="h-5 w-5" />}
                    title={t('studentResults.noAttemptsTitle')}
                    description={t('studentResults.noAttemptsDesc')}
                  />
                ) : (
                  <div className="divide-y divide-border-subtle">
                    {data.recentResults.map((r) => (
                      <div
                        key={r.attemptId}
                        className="flex items-center justify-between gap-3 py-2.5 first:pt-0 last:pb-0"
                      >
                        <div className="min-w-0">
                          <div className="text-ds-sm font-medium text-fg truncate">{r.examTitle}</div>
                          <div className="text-ds-xs text-fg-secondary">{r.subjectName}</div>
                        </div>
                        <div className="flex items-center gap-2 shrink-0">
                          {r.resultsVisible ? (
                            <>
                              <span className="font-mono text-ds-xs font-semibold text-fg tabular-nums">
                                {r.score ?? 0}/{r.maxScore}
                              </span>
                              <Link
                                to={to(`/student/attempts/${r.attemptId}/result`)}
                                className="text-ds-xs font-medium text-accent hover:underline"
                              >
                                {t('studentExams.viewResult')}
                              </Link>
                            </>
                          ) : (
                            <Badge tone="neutral">{t('studentExams.pendingPublication')}</Badge>
                          )}
                        </div>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </Card>

            {/* Recent Notifications */}
            <Card>
              <CardHeader
                title={t('studentDashboard.recentNotificationsTitle')}
                action={
                  <Link
                    to={to('/student/notifications')}
                    className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:underline"
                  >
                    {t('common.viewAll')}
                    <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                  </Link>
                }
              />
              <div className="mt-4">
                {data.recentNotifications.length === 0 ? (
                  <EmptyState
                    icon={<Bell className="h-5 w-5" />}
                    title={t('common.noNotifications')}
                  />
                ) : (
                  <div className="divide-y divide-border-subtle">
                    {data.recentNotifications.map((n) => (
                      <div key={n.id} className="py-2.5 first:pt-0 last:pb-0 space-y-0.5">
                        <div className="flex items-center justify-between gap-2">
                          <span className="text-ds-sm font-medium text-fg truncate">{n.title}</span>
                          {!n.isRead && <Badge tone="info">{t('studentNotifications.unreadOnly')}</Badge>}
                        </div>
                        <p className="text-ds-xs text-fg-secondary line-clamp-1">{n.message}</p>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </Card>
          </div>
        </>
      )}
    </div>
  );
}
