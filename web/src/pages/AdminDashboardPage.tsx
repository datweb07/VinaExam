import { useQuery } from '@tanstack/react-query';
import {
  ArrowRight,
  CalendarDays,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  GraduationCap,
  Receipt,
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
  type BadgeTone,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import type {
  ClassGroupDto,
  ClassSessionDto,
  ExamSummaryDto,
  InvoiceSummaryDto,
  PagedResult,
} from '../lib/types';

function invoiceTone(status: string): BadgeTone {
  switch (status) {
    case 'Paid':
      return 'success';
    case 'PartiallyPaid':
      return 'warning';
    case 'Overdue':
    case 'Cancelled':
      return 'danger';
    default:
      return 'neutral';
  }
}

export function AdminDashboardPage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const numberLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const usersQuery = useQuery({
    queryKey: ['admin-dashboard-users'],
    queryFn: async () => (await api.get<PagedResult<{ id: string }>>('/users?page=1&pageSize=1')).data,
  });

  const classesQuery = useQuery({
    queryKey: ['admin-dashboard-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const sessionsQuery = useQuery({
    queryKey: ['admin-dashboard-sessions'],
    queryFn: async () => (await api.get<ClassSessionDto[]>('/sessions')).data,
  });

  const invoicesQuery = useQuery({
    queryKey: ['admin-dashboard-invoices'],
    queryFn: async () => (await api.get<PagedResult<InvoiceSummaryDto>>('/invoices?page=1&pageSize=20')).data,
  });

  const examsQuery = useQuery({
    queryKey: ['admin-dashboard-exams'],
    queryFn: async () => (await api.get<PagedResult<ExamSummaryDto>>('/exams?page=1&pageSize=20')).data,
  });

  const isLoading =
    usersQuery.isLoading ||
    classesQuery.isLoading ||
    sessionsQuery.isLoading ||
    invoicesQuery.isLoading ||
    examsQuery.isLoading;

  const isError =
    usersQuery.isError ||
    classesQuery.isError ||
    sessionsQuery.isError ||
    invoicesQuery.isError ||
    examsQuery.isError;

  const firstError =
    usersQuery.error ?? classesQuery.error ?? sessionsQuery.error ?? invoicesQuery.error ?? examsQuery.error;

  const invoices = invoicesQuery.data?.items ?? [];
  const outstandingTotal = invoices.reduce((sum, inv) => sum + inv.balanceDue, 0);
  const publishedExams = (examsQuery.data?.items ?? []).filter((e) => e.isPublished).length;
  const sessions = sessionsQuery.data ?? [];

  function refetchAll() {
    void usersQuery.refetch();
    void classesQuery.refetch();
    void sessionsQuery.refetch();
    void invoicesQuery.refetch();
    void examsQuery.refetch();
  }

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
          <Link to={to('/admin/classes')}>
            <Button variant="secondary" size="sm" leftIcon={<CalendarDays className="h-4 w-4" />}>
              {t('dashboard.admin.manageClasses')}
            </Button>
          </Link>
          <Link to={to('/admin/invoices')}>
            <Button variant="primary" size="sm" leftIcon={<Receipt className="h-4 w-4" />}>
              {t('dashboard.admin.manageInvoices')}
            </Button>
          </Link>
        </div>
      </div>

      {isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(firstError)}
          onRetry={refetchAll}
          retryLabel={t('common.retry')}
        />
      ) : isLoading ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {Array.from({ length: 4 }).map((_, i) => (
            <CardSkeleton key={i} rows={1} />
          ))}
        </div>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <StatCard
              label={t('dashboard.admin.totalUsers')}
              value={usersQuery.data?.totalCount ?? 0}
              icon={<Users className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.admin.activeClasses')}
              value={classesQuery.data?.length ?? 0}
              hint={`${sessions.length} ${t('dashboard.admin.scheduledSessions').toLowerCase()}`}
              icon={<GraduationCap className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.admin.publishedExams')}
              value={publishedExams}
              icon={<ClipboardCheck className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.admin.outstandingBalance')}
              value={`${outstandingTotal.toLocaleString(numberLocale)} ₫`}
              tone={outstandingTotal > 0 ? 'warning' : 'success'}
              icon={<Wallet className="h-4 w-4" />}
            />
          </div>

          <div className="grid gap-6 lg:grid-cols-2">
            {/* Recent Invoices */}
            <Card>
              <CardHeader
                title={t('dashboard.admin.recentInvoices')}
                action={
                  <Link
                    to={to('/admin/invoices')}
                    className="inline-flex items-center gap-1 text-ds-xs font-medium text-info hover:underline"
                  >
                    {t('common.viewAll')}
                    <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                  </Link>
                }
              />
              <div className="mt-4">
                {invoices.length === 0 ? (
                  <EmptyState title={t('dashboard.admin.noInvoices')} />
                ) : (
                  <div className="divide-y divide-border-subtle">
                    {invoices.slice(0, 5).map((inv) => (
                      <div key={inv.id} className="flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                        <div className="min-w-0">
                          <div className="text-ds-sm font-medium text-fg truncate">{inv.studentName}</div>
                          <div className="text-ds-xs text-fg-secondary font-mono">{inv.invoiceCode}</div>
                        </div>
                        <div className="text-right shrink-0 space-y-1">
                          <div className="text-ds-sm font-semibold tabular-nums text-fg">
                            {inv.netAmount.toLocaleString(numberLocale)} ₫
                          </div>
                          <Badge
                            tone={invoiceTone(inv.status)}
                            icon={inv.status === 'Paid' ? <CheckCircle2 className="h-3 w-3" /> : undefined}
                          >
                            {t(`status.${inv.status}`, { defaultValue: inv.status })}
                          </Badge>
                        </div>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </Card>

            {/* Upcoming Sessions */}
            <Card>
              <CardHeader
                title={t('dashboard.admin.upcomingSessions')}
                action={
                  <Link
                    to={to('/admin/classes')}
                    className="inline-flex items-center gap-1 text-ds-xs font-medium text-info hover:underline"
                  >
                    {t('common.viewAll')}
                    <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                  </Link>
                }
              />
              <div className="mt-4">
                {sessions.length === 0 ? (
                  <EmptyState title={t('dashboard.admin.noSessions')} />
                ) : (
                  <div className="divide-y divide-border-subtle">
                    {sessions.slice(0, 5).map((s) => (
                      <div key={s.id} className="flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                        <div className="min-w-0">
                          <div className="text-ds-sm font-medium text-fg truncate">{s.className}</div>
                          <div className="text-ds-xs text-fg-secondary truncate">
                            {s.classroomName}
                            {s.topicTitle ? ` · ${s.topicTitle}` : ''}
                          </div>
                        </div>
                        <div className="text-right text-ds-xs text-fg-secondary shrink-0 inline-flex items-center gap-1 tabular-nums">
                          <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                          {new Date(s.startsAt).toLocaleDateString(numberLocale)}
                        </div>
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
