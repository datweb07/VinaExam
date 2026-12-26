import { useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowRight,
  CalendarDays,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  Flag,
  GraduationCap,
  MailWarning,
  MessageSquareWarning,
  Receipt,
  RotateCcw,
  UserCheck,
  Users,
  Wallet,
} from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  StatCard,
} from '../components/ui';
import { DemoDataCard } from '../features/center/DemoDataCard';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';

interface AdminDashboardDto {
  activeStudentsCount: number;
  activeClassesCount: number;
  revenueThisMonthVnd: number;
  overdueBalanceVnd: number;
  overdueInvoicesCount: number;
  todaySessionsCount: number;
  upcomingExamsCount: number;
  pendingApprovalsCount: number;
  pendingRefundsCount: number;
  openQuestionIssuesCount: number;
  pendingQuestionsCount: number;
  flaggedAttemptsCount: number;
  pendingGradeAppealsCount: number;
  failedEmailsCount: number;
  todaySessions: Array<{
    id: string;
    className: string;
    classroomName: string;
    startsAt: string;
    endsAt: string;
    topicTitle?: string | null;
  }>;
  upcomingExams: Array<{
    id: string;
    title: string;
    startsAt?: string | null;
    endsAt?: string | null;
    durationMinutes: number;
    isPublished: boolean;
  }>;
}

export function AdminDashboardPage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const numberLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (n: number) => `${n.toLocaleString(numberLocale)} ₫`;

  const dashboardQuery = useQuery({
    queryKey: ['admin-real-dashboard'],
    queryFn: async () => (await api.get<AdminDashboardDto>('/admin/dashboard')).data,
  });

  const d = dashboardQuery.data;

  const actionItems = d
    ? [
        {
          key: 'approvals',
          label: t('adminDash.queueApprovals'),
          count: d.pendingApprovalsCount,
          to: to('/admin/approvals'),
          icon: <UserCheck className="h-4 w-4" />,
        },
        {
          key: 'refunds',
          label: t('adminDash.queueRefunds'),
          count: d.pendingRefundsCount,
          to: to('/admin/invoices'),
          icon: <RotateCcw className="h-4 w-4" />,
        },
        {
          key: 'overdue',
          label: t('adminDash.queueOverdue'),
          count: d.overdueInvoicesCount,
          to: to('/admin/aging'),
          icon: <AlertTriangle className="h-4 w-4" />,
        },
        {
          key: 'flagged',
          label: t('adminDash.queueFlaggedAttempts'),
          count: d.flaggedAttemptsCount,
          to: to('/teacher/grading'),
          icon: <Flag className="h-4 w-4" />,
        },
        {
          key: 'appeals',
          label: t('adminDash.queueGradeAppeals'),
          count: d.pendingGradeAppealsCount,
          to: to('/teacher/grading'),
          icon: <ClipboardCheck className="h-4 w-4" />,
        },
        {
          key: 'issues',
          label: t('adminDash.queueQuestionIssues'),
          count: d.openQuestionIssuesCount,
          to: to('/teacher/questions'),
          icon: <MessageSquareWarning className="h-4 w-4" />,
        },
        {
          key: 'draftQ',
          label: t('adminDash.queueDraftQuestions'),
          count: d.pendingQuestionsCount,
          to: to('/teacher/questions'),
          icon: <CheckCircle2 className="h-4 w-4" />,
        },
        {
          key: 'emails',
          label: t('adminDash.queueFailedEmails'),
          count: d.failedEmailsCount,
          to: to('/admin/announcements'),
          icon: <MailWarning className="h-4 w-4" />,
        },
      ]
    : [];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {t('dashboard.welcome', { name: user?.fullName ?? '' })}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('dashboard.admin.subtitle')}</p>
        </div>

        <div className="flex flex-wrap gap-2">
          <Link to={to('/admin/reports')}>
            <Button variant="secondary" size="sm">
              {t('nav.admin.reports')}
            </Button>
          </Link>
          <Link to={to('/admin/users')}>
            <Button variant="secondary" size="sm" leftIcon={<Users className="h-4 w-4" />}>
              {t('nav.adminUsers')}
            </Button>
          </Link>
          <Link to={to('/admin/invoices')}>
            <Button variant="primary" size="sm" leftIcon={<Receipt className="h-4 w-4" />}>
              {t('nav.adminInvoices')}
            </Button>
          </Link>
        </div>
      </div>

      <DemoDataCard />

      {dashboardQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(dashboardQuery.error)}
          onRetry={() => void dashboardQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : dashboardQuery.isLoading || !d ? (
        <CardSkeleton rows={5} />
      ) : (
        <>
          {/* Core Operational KPIs */}
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <StatCard
              label={t('adminDash.activeStudents')}
              value={d.activeStudentsCount.toLocaleString(numberLocale)}
              icon={<Users className="h-4 w-4" />}
            />
            <StatCard
              label={t('adminDash.activeClasses')}
              value={d.activeClassesCount.toLocaleString(numberLocale)}
              icon={<GraduationCap className="h-4 w-4" />}
            />
            <StatCard
              label={t('adminDash.revenueThisMonth')}
              value={formatVnd(d.revenueThisMonthVnd)}
              tone="success"
              icon={<Wallet className="h-4 w-4" />}
            />
            <StatCard
              label={t('adminDash.overdueBalance')}
              value={formatVnd(d.overdueBalanceVnd)}
              hint={t('finance.invoiceCountHint', { count: d.overdueInvoicesCount })}
              tone={d.overdueBalanceVnd > 0 ? 'danger' : 'default'}
              icon={<AlertTriangle className="h-4 w-4" />}
            />
          </div>

          {/* Action Queue */}
          <Card>
            <CardHeader title={t('adminDash.actionQueueTitle')} description={t('adminDash.actionQueueDesc')} />
            <div className="mt-4 grid gap-2.5 sm:grid-cols-2 lg:grid-cols-4">
              {actionItems.map((item) => (
                <Link
                  key={item.key}
                  to={item.to}
                  className="flex items-center justify-between gap-2 rounded-control border border-border-subtle bg-surface/50 px-3 py-2.5 hover:border-accent hover:bg-surface-hover transition-colors"
                >
                  <div className="flex items-center gap-2 min-w-0 text-ds-xs font-medium text-fg">
                    <span className="text-fg-secondary shrink-0">{item.icon}</span>
                    <span className="truncate">{item.label}</span>
                  </div>
                  <Badge tone={item.count > 0 ? 'danger' : 'neutral'}>{item.count}</Badge>
                </Link>
              ))}
            </div>
          </Card>

          {/* Today's Sessions & Upcoming Exams */}
          <div className="grid gap-6 lg:grid-cols-2">
            <Card>
              <CardHeader
                title={`${t('adminDash.todaySessions')} (${d.todaySessionsCount})`}
                action={
                  <Link
                    to={to('/admin/schedule')}
                    className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:underline"
                  >
                    {t('common.viewAll')} <ArrowRight className="h-3.5 w-3.5" />
                  </Link>
                }
              />
              <div className="mt-4">
                {d.todaySessions.length === 0 ? (
                  <EmptyState icon={<CalendarDays className="h-5 w-5" />} title={t('adminDash.noSessionsToday')} />
                ) : (
                  <div className="divide-y divide-border-subtle">
                    {d.todaySessions.map((s) => (
                      <div key={s.id} className="flex items-center justify-between gap-3 py-2.5 first:pt-0 last:pb-0">
                        <div className="min-w-0">
                          <div className="text-ds-sm font-medium text-fg truncate">
                            {s.className}
                            {s.topicTitle ? ` · ${s.topicTitle}` : ''}
                          </div>
                          <div className="text-ds-xs text-fg-secondary">{s.classroomName}</div>
                        </div>
                        <span className="inline-flex items-center gap-1 text-ds-xs font-mono text-fg-secondary shrink-0">
                          <Clock className="h-3.5 w-3.5" />
                          {new Date(s.startsAt).toLocaleTimeString(numberLocale, { hour: '2-digit', minute: '2-digit' })}
                        </span>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </Card>

            <Card>
              <CardHeader
                title={`${t('adminDash.upcomingExams')} (${d.upcomingExamsCount})`}
                action={
                  <Link
                    to={to('/teacher/exams')}
                    className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:underline"
                  >
                    {t('common.viewAll')} <ArrowRight className="h-3.5 w-3.5" />
                  </Link>
                }
              />
              <div className="mt-4">
                {d.upcomingExams.length === 0 ? (
                  <EmptyState icon={<ClipboardCheck className="h-5 w-5" />} title={t('common.noData')} />
                ) : (
                  <div className="divide-y divide-border-subtle">
                    {d.upcomingExams.map((e) => (
                      <div key={e.id} className="flex items-center justify-between gap-3 py-2.5 first:pt-0 last:pb-0">
                        <div className="min-w-0">
                          <div className="text-ds-sm font-medium text-fg truncate">{e.title}</div>
                          <div className="text-ds-xs text-fg-secondary">
                            {e.durationMinutes} min
                            {e.startsAt ? ` · ${new Date(e.startsAt).toLocaleString(numberLocale)}` : ''}
                          </div>
                        </div>
                        <Badge tone="success">{t('exams.published')}</Badge>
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
