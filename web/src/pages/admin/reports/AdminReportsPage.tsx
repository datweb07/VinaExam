import { useQuery } from '@tanstack/react-query';
import { BarChart3, CheckSquare, ClipboardCheck, Download, GraduationCap, Wallet } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Input,
  Progress,
  Select,
  StatCard,
  Tabs,
} from '../../../components/ui';
import { TermSelect } from '../../../features/center/Terms';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { ExamsOverview } from './ExamsOverview';
import type { ClassGroupDto, FinancialSummaryDto } from '../../../lib/types';

interface AdminOperationsReportDto {
  classFillRates: Array<{
    classGroupId: string;
    classCode: string;
    className: string;
    activeStudents: number;
    maxStudents: number;
    fillRatePercent: number;
  }>;
  attendanceByClass: Array<{
    classGroupId: string;
    className: string;
    totalRecords: number;
    presentCount: number;
    lateCount: number;
    absentCount: number;
    attendanceRatePercent: number;
  }>;
  highAbsenceStudents: Array<{
    studentId: string;
    studentName: string;
    studentEmail: string;
    absentCount: number;
    totalRecords: number;
    absenceRatePercent: number;
  }>;
  examPerformance: Array<{
    examId: string;
    examTitle: string;
    submittedAttempts: number;
    passedCount: number;
    passRatePercent: number;
    meanScore: number;
    maxScore: number;
    flaggedCount: number;
  }>;
  enrollmentTrend: Array<{
    yearMonth: string;
    newEnrollments: number;
    droppedEnrollments: number;
  }>;
}

function downloadCsv(filename: string, headers: string[], rows: Array<Array<string | number>>) {
  const esc = (v: string | number) => `"${String(v).replace(/"/g, '""')}"`;
  const csv = '\uFEFF' + [headers.map(esc).join(','), ...rows.map((r) => r.map(esc).join(','))].join('\n');
  const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  a.click();
  URL.revokeObjectURL(url);
}

export function AdminReportsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (n: number) => `${n.toLocaleString(intlLocale)} ₫`;

  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [classGroupId, setClassGroupId] = useState('__all__');
  const [termId, setTermId] = useState<string | null>(null);

  const classesQuery = useQuery({
    queryKey: ['reports-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const opsQuery = useQuery({
    queryKey: ['admin-ops-report', fromDate, toDate, classGroupId, termId],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (fromDate) params.set('fromDate', fromDate);
      if (toDate) params.set('toDate', toDate);
      if (classGroupId !== '__all__') params.set('classGroupId', classGroupId);
      if (termId) params.set('academicTermId', termId);
      const qs = params.toString();
      return (await api.get<AdminOperationsReportDto>(qs ? `/admin/reports/operations?${qs}` : '/admin/reports/operations')).data;
    },
  });

  const financeQuery = useQuery({
    queryKey: ['admin-reports-finance'],
    queryFn: async () => (await api.get<FinancialSummaryDto>('/invoices/financial-summary')).data,
  });

  const ops = opsQuery.data;
  const fin = financeQuery.data;
  const maxMonthRev = Math.max(1, ...(fin?.monthlyRevenue.map((m) => m.collectedAmount) ?? [1]));

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.reports') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.reports')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('reports.subtitle')}</p>
        </div>
      </div>

      {/* Filters */}
      <Card padding="sm">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <TermSelect
            value={termId}
            onChange={(id, term) => {
              setTermId(id);
              setClassGroupId('__all__');
              setFromDate(term?.startDate ?? '');
              setToDate(term?.endDate ?? '');
            }}
          />
          <Input label={t('finance.fromDate')} type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
          <Input label={t('finance.toDate')} type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />
          <Select
            label={t('lms.classLabel')}
            value={classGroupId}
            onValueChange={setClassGroupId}
            options={[
              { value: '__all__', label: t('common.all') },
              ...(classesQuery.data ?? []).filter((c) => !termId || c.academicTermId === termId).map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` })),
            ]}
          />
        </div>
      </Card>

      {opsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(opsQuery.error)}
          onRetry={() => void opsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : opsQuery.isLoading || !ops ? (
        <CardSkeleton rows={5} />
      ) : (
        <Tabs
          items={[
            {
              value: 'finance',
              label: t('reports.revenueTab'),
              icon: <Wallet className="h-4 w-4" />,
              content: fin ? (
                <div className="space-y-4">
                  <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
                    <StatCard label={t('billing.totalBilled')} value={formatVnd(fin.totalBilled)} />
                    <StatCard label={t('billing.netRevenue')} value={formatVnd(fin.netRevenue)} tone="success" />
                    <StatCard label={t('billing.balanceDue')} value={formatVnd(fin.totalOutstanding)} tone="warning" />
                    <StatCard label={t('billing.overdueCount')} value={fin.overdueInvoicesCount} tone={fin.overdueInvoicesCount > 0 ? 'danger' : 'default'} />
                  </div>

                  <Card>
                    <CardHeader
                      title={t('reports.monthlyRevenueTitle')}
                      action={
                        <Button
                          size="sm"
                          variant="secondary"
                          leftIcon={<Download className="h-3.5 w-3.5" />}
                          disabled={fin.monthlyRevenue.length === 0}
                          onClick={() =>
                            downloadCsv(
                              'vinaexam-monthly-revenue.csv',
                              ['Month', 'CollectedVND', 'RefundedVND'],
                              fin.monthlyRevenue.map((m) => [m.month, m.collectedAmount, m.refundedAmount])
                            )
                          }
                        >
                          {t('finance.exportCsv')}
                        </Button>
                      }
                    />
                    {fin.monthlyRevenue.length === 0 ? (
                      <div className="mt-4">
                        <EmptyState icon={<BarChart3 className="h-5 w-5" />} title={t('common.noData')} />
                      </div>
                    ) : (
                      <div className="mt-4 space-y-2.5">
                        {fin.monthlyRevenue.map((m) => (
                          <div key={m.month} className="space-y-1">
                            <div className="flex justify-between text-ds-xs">
                              <span className="font-mono font-medium text-fg">{m.month}</span>
                              <span className="tabular-nums font-semibold text-fg">{formatVnd(m.collectedAmount)}</span>
                            </div>
                            <Progress value={Math.round((m.collectedAmount / maxMonthRev) * 100)} />
                          </div>
                        ))}
                      </div>
                    )}
                  </Card>
                </div>
              ) : (
                <CardSkeleton rows={3} />
              ),
            },
            {
              value: 'classes',
              label: t('reports.classesTab'),
              icon: <GraduationCap className="h-4 w-4" />,
              content: (
                <div className="grid gap-6 lg:grid-cols-2">
                  <Card>
                    <CardHeader
                      title={t('reports.classFillRates')}
                      action={
                        <Button
                          size="sm"
                          variant="secondary"
                          leftIcon={<Download className="h-3.5 w-3.5" />}
                          disabled={ops.classFillRates.length === 0}
                          onClick={() =>
                            downloadCsv(
                              'vinaexam-class-fill.csv',
                              ['Code', 'ClassName', 'ActiveStudents', 'MaxStudents', 'FillRatePercent'],
                              ops.classFillRates.map((c) => [c.classCode, c.className, c.activeStudents, c.maxStudents, c.fillRatePercent])
                            )
                          }
                        >
                          {t('finance.exportCsv')}
                        </Button>
                      }
                    />
                    <div className="mt-4 space-y-3">
                      {ops.classFillRates.length === 0 ? (
                        <EmptyState icon={<GraduationCap className="h-5 w-5" />} title={t('common.noData')} />
                      ) : (
                        ops.classFillRates.map((c) => (
                          <div key={c.classGroupId} className="space-y-1">
                            <div className="flex justify-between text-ds-xs">
                              <span className="font-medium text-fg truncate">
                                <span className="font-mono text-fg-secondary mr-1.5">{c.classCode}</span>
                                {c.className}
                              </span>
                              <span className="tabular-nums text-fg-secondary shrink-0">
                                {c.activeStudents}/{c.maxStudents} ({c.fillRatePercent}%)
                              </span>
                            </div>
                            <Progress value={Math.min(100, c.fillRatePercent)} />
                          </div>
                        ))
                      )}
                    </div>
                  </Card>

                  <Card>
                    <CardHeader title={t('reports.enrollmentTrend')} />
                    <div className="mt-4">
                      {ops.enrollmentTrend.length === 0 ? (
                        <EmptyState icon={<BarChart3 className="h-5 w-5" />} title={t('common.noData')} />
                      ) : (
                        <table className="w-full text-left text-ds-sm">
                          <thead className="border-b border-border text-ds-xs text-fg-secondary">
                            <tr>
                              <th className="pb-2">{t('finance.monthLabel')}</th>
                              <th className="pb-2 text-right">{t('reports.newEnrollments')}</th>
                              <th className="pb-2 text-right">{t('reports.droppedEnrollments')}</th>
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-border-subtle tabular-nums">
                            {ops.enrollmentTrend.map((m) => (
                              <tr key={m.yearMonth}>
                                <td className="py-2 font-mono">{m.yearMonth}</td>
                                <td className="py-2 text-right text-success font-medium">+{m.newEnrollments}</td>
                                <td className="py-2 text-right text-danger">{m.droppedEnrollments}</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      )}
                    </div>
                  </Card>
                </div>
              ),
            },
            {
              value: 'attendance',
              label: t('reports.attendanceTab'),
              icon: <CheckSquare className="h-4 w-4" />,
              content: (
                <div className="grid gap-6 lg:grid-cols-2">
                  <Card>
                    <CardHeader title={t('reports.attendanceByClass')} />
                    <div className="mt-4">
                      {ops.attendanceByClass.length === 0 ? (
                        <EmptyState icon={<CheckSquare className="h-5 w-5" />} title={t('common.noData')} />
                      ) : (
                        <table className="w-full text-left text-ds-sm">
                          <thead className="border-b border-border text-ds-xs text-fg-secondary">
                            <tr>
                              <th className="pb-2">{t('lms.classLabel')}</th>
                              <th className="pb-2 text-right">{t('dashboard.parent.present')}</th>
                              <th className="pb-2 text-right">{t('dashboard.parent.absent')}</th>
                              <th className="pb-2 text-right">%</th>
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-border-subtle tabular-nums">
                            {ops.attendanceByClass.map((a) => (
                              <tr key={a.classGroupId}>
                                <td className="py-2 font-medium text-fg">{a.className}</td>
                                <td className="py-2 text-right text-success">{a.presentCount + a.lateCount}</td>
                                <td className="py-2 text-right text-danger">{a.absentCount}</td>
                                <td className="py-2 text-right font-semibold">{a.attendanceRatePercent}%</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      )}
                    </div>
                  </Card>

                  <Card>
                    <CardHeader title={t('reports.highAbsenceStudents')} />
                    <div className="mt-4">
                      {ops.highAbsenceStudents.length === 0 ? (
                        <EmptyState icon={<CheckSquare className="h-5 w-5" />} title={t('common.noData')} />
                      ) : (
                        <table className="w-full text-left text-ds-sm">
                          <thead className="border-b border-border text-ds-xs text-fg-secondary">
                            <tr>
                              <th className="pb-2">{t('lms.studentLabel')}</th>
                              <th className="pb-2 text-right">{t('dashboard.parent.absent')}</th>
                              <th className="pb-2 text-right">%</th>
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-border-subtle tabular-nums">
                            {ops.highAbsenceStudents.map((s) => (
                              <tr key={s.studentId}>
                                <td className="py-2">
                                  <div className="font-medium text-fg">{s.studentName}</div>
                                  <div className="text-ds-xs text-fg-secondary">{s.studentEmail}</div>
                                </td>
                                <td className="py-2 text-right text-danger font-semibold">
                                  {s.absentCount}/{s.totalRecords}
                                </td>
                                <td className="py-2 text-right">
                                  <Badge tone="danger">{s.absenceRatePercent}%</Badge>
                                </td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      )}
                    </div>
                  </Card>
                </div>
              ),
            },
            { value: 'allExams', label: t('examsOverview.tab'), icon: <ClipboardCheck className="h-4 w-4" />, content: <ExamsOverview /> },
            {
              value: 'exams',
              label: t('reports.examsTab'),
              icon: <ClipboardCheck className="h-4 w-4" />,
              content: (
                <Card padding="none" className="overflow-x-auto">
                  <CardHeader
                    title={t('reports.examPerformanceTitle')}
                    className="p-4 border-b border-border"
                    action={
                      <Button
                        size="sm"
                        variant="secondary"
                        leftIcon={<Download className="h-3.5 w-3.5" />}
                        disabled={ops.examPerformance.length === 0}
                        onClick={() =>
                          downloadCsv(
                            'vinaexam-exam-performance.csv',
                            ['ExamTitle', 'Attempts', 'Passed', 'PassRatePercent', 'MeanScore', 'MaxScore', 'Flagged'],
                            ops.examPerformance.map((e) => [
                              e.examTitle,
                              e.submittedAttempts,
                              e.passedCount,
                              e.passRatePercent,
                              e.meanScore,
                              e.maxScore,
                              e.flaggedCount,
                            ])
                          )
                        }
                      >
                        {t('finance.exportCsv')}
                      </Button>
                    }
                  />
                  {ops.examPerformance.length === 0 ? (
                    <div className="p-6">
                      <EmptyState icon={<ClipboardCheck className="h-5 w-5" />} title={t('common.noData')} />
                    </div>
                  ) : (
                    <table className="w-full text-left text-ds-sm">
                      <thead className="border-b border-border bg-surface text-ds-xs font-semibold uppercase text-fg-secondary">
                        <tr>
                          <th className="px-4 py-3">{t('nav.studentExams')}</th>
                          <th className="px-4 py-3 text-right">{t('reports.attemptsCount')}</th>
                          <th className="px-4 py-3 text-right">{t('reports.meanScore')}</th>
                          <th className="px-4 py-3 text-right">{t('reports.passRate')}</th>
                          <th className="px-4 py-3 text-right">{t('reports.flaggedCount')}</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-border-subtle tabular-nums">
                        {ops.examPerformance.map((e) => (
                          <tr key={e.examId} className="hover:bg-surface-hover/50">
                            <td className="px-4 py-3 font-medium text-fg">{e.examTitle}</td>
                            <td className="px-4 py-3 text-right text-fg-secondary">{e.submittedAttempts}</td>
                            <td className="px-4 py-3 text-right font-medium text-fg">
                              {e.meanScore}/{e.maxScore}
                            </td>
                            <td className="px-4 py-3 text-right">
                              <Badge tone={e.passRatePercent >= 50 ? 'success' : 'warning'}>{e.passRatePercent}%</Badge>
                            </td>
                            <td className="px-4 py-3 text-right">
                              {e.flaggedCount > 0 ? <Badge tone="danger">{e.flaggedCount}</Badge> : '0'}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  )}
                </Card>
              ),
            },
          ]}
        />
      )}
    </div>
  );
}
