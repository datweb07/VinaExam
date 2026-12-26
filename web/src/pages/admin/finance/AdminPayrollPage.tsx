import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Download, Save, Settings, Wallet } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Input,
  Select,
  StatCard,
  Tabs,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  MonthlyPayrollSummaryDto,
  PagedResult,
  TeacherPayRateDto,
  UserDto,
} from '../../../lib/types';
import { PayrollMonth } from '../../../features/finance/PayrollMonth';

export function AdminPayrollPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (n: number) => `${n.toLocaleString(intlLocale)} ₫`;

  const now = new Date();
  const [year, setYear] = useState(now.getFullYear());
  const [month, setMonth] = useState(now.getMonth() + 1);

  const [teacherId, setTeacherId] = useState('');
  const [ratePerSession, setRatePerSession] = useState(250000);
  const [makeupBonus, setMakeupBonus] = useState(50000);
  const [ratePerHour, setRatePerHour] = useState(0);
  const [ratePerStudent, setRatePerStudent] = useState(0);
  const [effectiveFrom, setEffectiveFrom] = useState(() => now.toISOString().slice(0, 10));

  const summaryQuery = useQuery({
    queryKey: ['admin-payroll-summary', year, month],
    queryFn: async () =>
      (await api.get<MonthlyPayrollSummaryDto>(`/payroll/summary?year=${year}&month=${month}`)).data,
  });

  const ratesQuery = useQuery({
    queryKey: ['admin-payroll-rates'],
    queryFn: async () => (await api.get<TeacherPayRateDto[]>('/payroll/rates')).data,
  });

  const teachersQuery = useQuery({
    queryKey: ['admin-payroll-teachers'],
    queryFn: async () => (await api.get<PagedResult<UserDto>>('/users?page=1&pageSize=100&role=Teacher')).data,
  });

  const teachers = teachersQuery.data?.items ?? [];
  const rates = ratesQuery.data ?? [];
  const summary = summaryQuery.data;

  const upsertRateMutation = useMutation({
    mutationFn: async () => {
      const tid = teacherId || teachers[0]?.id;
      if (!tid) throw new Error('Teacher is required.');
      await api.put('/payroll/rates', {
        teacherId: tid,
        ratePerSession,
        makeupBonusPerSession: makeupBonus,
        ratePerHour,
        ratePerStudent,
        effectiveFrom,
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('finance.payRateSaved') });
      void queryClient.invalidateQueries({ queryKey: ['admin-payroll-rates'] });
      void queryClient.invalidateQueries({ queryKey: ['admin-payroll-summary'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  function handleExportCsv() {
    if (!summary) return;
    const escape = (v: string | number) => `"${String(v).replace(/"/g, '""')}"`;
    const headers = [
      'TeacherName',
      'RegularSessions',
      'SubstituteSessions',
      'MakeupSessions',
      'TotalTaught',
      'RatePerSessionVND',
      'MakeupBonusVND',
      'TaughtHours',
      'RatePerHourVND',
      'StudentsPresent',
      'RatePerStudentVND',
      'AdjustmentsVND',
      'TotalPayVND',
    ];
    const rows = summary.teachers.map((r) => [
      r.teacherName,
      r.regularSessionsCount,
      r.substituteSessionsCount,
      r.makeupSessionsCount,
      r.totalTaughtSessions,
      r.ratePerSession,
      r.makeupBonusPerSession,
      r.taughtHours,
      r.ratePerHour,
      r.attendedStudents,
      r.ratePerStudent,
      r.adjustments.reduce((sum, a) => sum + a.amount, 0),
      r.totalPayVnd,
    ]);
    const csv = '\uFEFF' + [headers.map(escape).join(','), ...rows.map((r) => r.map(escape).join(','))].join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `vinaexam-payroll-${year}-${String(month).padStart(2, '0')}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.payroll') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.payroll')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('finance.payrollSubtitle')}</p>
        </div>

        <Button
          variant="secondary"
          size="sm"
          leftIcon={<Download className="h-4 w-4" />}
          onClick={handleExportCsv}
          disabled={!summary || summary.teachers.length === 0}
        >
          {t('finance.exportCsv')}
        </Button>
      </div>

      <Tabs
        items={[
          {
            value: 'summary',
            label: t('finance.monthlySummaryTab'),
            icon: <Wallet className="h-4 w-4" />,
            content: (
              <div className="space-y-4">
                <Card padding="sm">
                  <div className="flex flex-wrap items-end gap-3">
                    <div className="w-32">
                      <Input
                        label={t('finance.yearLabel')}
                        type="number"
                        min={2020}
                        max={2100}
                        value={year}
                        onChange={(e) => setYear(Number(e.target.value))}
                      />
                    </div>
                    <div className="w-32">
                      <Select
                        label={t('finance.monthLabel')}
                        value={String(month)}
                        onValueChange={(v) => setMonth(Number(v))}
                        options={Array.from({ length: 12 }, (_, i) => ({
                          value: String(i + 1),
                          label: `${t('finance.monthLabel')} ${i + 1}`,
                        }))}
                      />
                    </div>
                    {summary && (
                      <div className="ml-auto">
                        <StatCard
                          label={t('finance.grandTotalPay')}
                          value={formatVnd(summary.grandTotalPayVnd)}
                        />
                      </div>
                    )}
                  </div>
                </Card>

                {summaryQuery.isError ? (
                  <ErrorState
                    title={t('common.somethingWentWrong')}
                    description={extractErrorMessage(summaryQuery.error)}
                    onRetry={() => void summaryQuery.refetch()}
                    retryLabel={t('common.retry')}
                  />
                ) : summaryQuery.isLoading ? (
                  <CardSkeleton rows={4} />
                ) : !summary || summary.teachers.length === 0 ? (
                  <Card>
                    <EmptyState icon={<Wallet className="h-5 w-5" />} title={t('common.noData')} />
                  </Card>
                ) : (
                  <PayrollMonth summary={summary} />
                )}
              </div>
            ),
          },
          {
            value: 'rates',
            label: `${t('finance.payRatesTab')} (${rates.length})`,
            icon: <Settings className="h-4 w-4" />,
            content: (
              <div className="grid gap-6 lg:grid-cols-5">
                <Card className="lg:col-span-2">
                  <CardHeader title={t('finance.configurePayRate')} />
                  <form
                    onSubmit={(e: FormEvent) => {
                      e.preventDefault();
                      upsertRateMutation.mutate();
                    }}
                    className="mt-4 space-y-3"
                  >
                    <Select
                      label={t('lms.teacherLabel')}
                      value={teacherId || teachers[0]?.id || ''}
                      onValueChange={(id) => {
                        setTeacherId(id);
                        const current = rates.find((r) => r.teacherId === id);
                        if (!current) return;
                        setRatePerSession(current.ratePerSession);
                        setMakeupBonus(current.makeupBonusPerSession);
                        setRatePerHour(current.ratePerHour);
                        setRatePerStudent(current.ratePerStudent);
                        setEffectiveFrom(current.effectiveFrom);
                      }}
                      options={teachers.map((tr) => ({ value: tr.id, label: `${tr.fullName} (${tr.email})` }))}
                    />
                    <Input
                      label={t('finance.ratePerSession')}
                      type="number"
                      min={0}
                      step={10000}
                      required
                      value={ratePerSession}
                      onChange={(e) => setRatePerSession(Number(e.target.value))}
                    />
                    <p className="text-ds-xs text-fg-secondary">{t('payroll.ratesHint')}</p>
                    <Input
                      label={t('finance.ratePerHour')}
                      type="number"
                      min={0}
                      step={1000}
                      value={ratePerHour}
                      onChange={(e) => setRatePerHour(Number(e.target.value))}
                    />
                    <Input
                      label={t('finance.ratePerStudent')}
                      type="number"
                      min={0}
                      step={1000}
                      value={ratePerStudent}
                      onChange={(e) => setRatePerStudent(Number(e.target.value))}
                    />
                    <Input
                      label={t('finance.makeupBonus')}
                      type="number"
                      min={0}
                      step={10000}
                      value={makeupBonus}
                      onChange={(e) => setMakeupBonus(Number(e.target.value))}
                    />
                    <Input
                      label={t('finance.effectiveFrom')}
                      type="date"
                      required
                      value={effectiveFrom}
                      onChange={(e) => setEffectiveFrom(e.target.value)}
                    />
                    <Button
                      type="submit"
                      leftIcon={<Save className="h-4 w-4" />}
                      loading={upsertRateMutation.isPending}
                      disabled={teachers.length === 0}
                    >
                      {t('common.save')}
                    </Button>
                  </form>
                </Card>

                <Card className="lg:col-span-3">
                  <CardHeader title={t('finance.configuredRatesList')} />
                  <div className="mt-4">
                    {ratesQuery.isLoading ? (
                      <CardSkeleton rows={3} />
                    ) : rates.length === 0 ? (
                      <EmptyState icon={<Wallet className="h-5 w-5" />} title={t('common.noData')} />
                    ) : (
                      <div className="divide-y divide-border-subtle">
                        {rates.map((r) => (
                          <div key={r.id} className="flex flex-wrap items-center justify-between gap-2 py-3 first:pt-0 last:pb-0">
                            <div>
                              <div className="text-ds-sm font-semibold text-fg">{r.teacherName}</div>
                              <div className="text-ds-xs text-fg-secondary">
                                {t('finance.effectiveFrom')}: {r.effectiveFrom}
                              </div>
                            </div>
                            <div className="text-right tabular-nums">
                              <div className="text-ds-sm font-semibold text-fg">{formatVnd(r.ratePerSession)}</div>
                              <div className="text-ds-xs text-fg-secondary">
                                +{formatVnd(r.makeupBonusPerSession)} ({t('finance.makeupBonusShort')})
                                {r.ratePerHour > 0 && <span className="block">{t('finance.ratePerHour')}: {formatVnd(r.ratePerHour)}</span>}
                                {r.ratePerStudent > 0 && <span className="block">{t('finance.ratePerStudent')}: {formatVnd(r.ratePerStudent)}</span>}
                              </div>
                            </div>
                          </div>
                        ))}
                      </div>
                    )}
                  </div>
                </Card>
              </div>
            ),
          },
        ]}
      />
    </div>
  );
}
