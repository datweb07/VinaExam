import { useQuery } from '@tanstack/react-query';
import { Award, CheckCircle2, ShieldAlert, TrendingUp } from 'lucide-react';
import { useMemo } from 'react';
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
  StatCard,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { ParentExamResultsOverviewDto } from '../../lib/types';

export function ParentResultsPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { selectedChildId } = useParentChild();

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

  const resultsQuery = useQuery({
    queryKey: ['parent', user?.id, 'exam-results', studentParam ?? 'all'],
    queryFn: async () =>
      (
        await api.get<ParentExamResultsOverviewDto>('/parents/me/exam-results', {
          params: studentParam ? { studentId: studentParam } : {},
        })
      ).data,
    enabled: !!user?.id,
  });

  const data = resultsQuery.data;
  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  // Only show score trend when viewing a single child with >= 2 published exam results
  const trendPoints = useMemo(() => {
    if (!studentParam || !data || data.results.length < 2) return [];
    return [...data.results].reverse().slice(-12);
  }, [data, studentParam]);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.results.title')}</h1>
        <p className="mt-1 text-sm text-fg-secondary">{t('parent.results.subtitle')}</p>
      </div>

      <ParentChildSelector allowAll />

      {resultsQuery.isLoading ? (
        <CardSkeleton />
      ) : resultsQuery.isError || !data ? (
        <ErrorState title={t('common.errorLoading')} onRetry={() => void resultsQuery.refetch()} />
      ) : data.gradesConsentRevoked ? (
        <Card>
          <EmptyState
            icon={<ShieldAlert className="h-10 w-10 text-warning" />}
            title={t('parent.consent.gradesBlockedTitle')}
            description={t('parent.consent.gradesBlockedDescription')}
          />
        </Card>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-3">
            <StatCard
              label={t('parent.results.kpiTotal')}
              value={data.totalExams}
              icon={<Award className="h-5 w-5" />}
            />
            <StatCard
              label={t('parent.results.kpiPassed')}
              value={data.passedCount}
              icon={<CheckCircle2 className="h-5 w-5" />}
              tone="success"
            />
            <StatCard
              label={t('parent.results.kpiAverage')}
              value={data.totalExams > 0 ? `${data.averagePercent}%` : '—'}
              icon={<TrendingUp className="h-5 w-5" />}
            />
          </div>

          {/* Score trend chart (only rendered with real >= 2 data points for a single student) */}
          {trendPoints.length >= 2 && (
            <Card className="space-y-3">
              <CardHeader title={t('parent.results.trendTitle')} />
              <div className="w-full overflow-x-auto">
                <svg viewBox="0 0 600 180" className="h-44 w-full min-w-[420px]">
                  {[0, 25, 50, 75, 100].map((v) => {
                    const y = 150 - v * 1.2;
                    return (
                      <g key={v}>
                        <line x1="36" y1={y} x2="585" y2={y} stroke="currentColor" className="text-border-subtle" strokeDasharray="3 3" />
                        <text x="4" y={y + 4} fontSize="10" className="fill-fg-muted">
                          {v}%
                        </text>
                      </g>
                    );
                  })}
                  <polyline
                    fill="none"
                    stroke="currentColor"
                    strokeWidth="2.5"
                    className="text-accent"
                    points={trendPoints
                      .map((p, i) => {
                        const x = 44 + (i / Math.max(1, trendPoints.length - 1)) * 530;
                        const y = 150 - Math.min(100, Math.max(0, p.percent)) * 1.2;
                        return `${x},${y}`;
                      })
                      .join(' ')}
                  />
                  {trendPoints.map((p, i) => {
                    const x = 44 + (i / Math.max(1, trendPoints.length - 1)) * 530;
                    const y = 150 - Math.min(100, Math.max(0, p.percent)) * 1.2;
                    return (
                      <g key={p.attemptId}>
                        <circle cx={x} cy={y} r="4.5" className="fill-accent" />
                        <title>{`${p.examTitle}: ${p.score}/${p.maxScore} (${p.percent}%)`}</title>
                      </g>
                    );
                  })}
                </svg>
              </div>
            </Card>
          )}

          {/* Exam results table */}
          <Card className="space-y-3">
            <CardHeader title={t('parent.results.historyTitle')} />
            {data.results.length === 0 ? (
              <EmptyState
                icon={<TrendingUp className="h-10 w-10 text-fg-muted" />}
                title={t('parent.results.emptyTitle')}
                description={t('parent.results.emptyDescription')}
              />
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm">
                  <thead>
                    <tr className="border-b border-border-subtle text-xs text-fg-secondary">
                      <th className="py-2 pr-4 font-medium">{t('parent.results.colExam')}</th>
                      <th className="py-2 pr-4 font-medium">{t('parent.attendance.colStudent')}</th>
                      <th className="py-2 pr-4 font-medium">{t('parent.results.colSubjectClass')}</th>
                      <th className="py-2 pr-4 font-medium">{t('parent.results.colScore')}</th>
                      <th className="py-2 pr-4 font-medium">{t('parent.results.colStatus')}</th>
                      <th className="py-2 font-medium">{t('parent.results.colDate')}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border-subtle">
                    {data.results.map((item) => (
                      <tr key={item.attemptId}>
                        <td className="py-2.5 pr-4 font-medium text-fg">{item.examTitle}</td>
                        <td className="py-2.5 pr-4 text-fg">{item.studentName}</td>
                        <td className="py-2.5 pr-4 text-xs text-fg-secondary">
                          {item.subjectName ?? '—'}
                          {item.className ? ` · ${item.className}` : ''}
                        </td>
                        <td className="py-2.5 pr-4 font-semibold tabular-nums text-fg">
                          {item.score}/{item.maxScore} ({item.percent}%)
                        </td>
                        <td className="py-2.5 pr-4">
                          <Badge tone={item.isPassed ? 'success' : 'danger'}>
                            {item.isPassed ? t('parent.results.passed') : t('parent.results.failed')}
                          </Badge>
                        </td>
                        <td className="py-2.5 whitespace-nowrap text-xs text-fg-secondary">
                          {new Date(item.submittedAt).toLocaleString(dateLocale, {
                            year: 'numeric',
                            month: 'short',
                            day: 'numeric',
                          })}
                        </td>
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
