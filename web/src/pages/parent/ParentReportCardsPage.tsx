import { useQuery } from '@tanstack/react-query';
import { Award, Download, ShieldAlert } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  EmptyState,
  ErrorState,
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { ParentReportCardsOverviewDto } from '../../lib/types';

export function ParentReportCardsPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const { selectedChildId } = useParentChild();

  const [periodFilter, setPeriodFilter] = useState<string>('all');
  const [downloadingId, setDownloadingId] = useState<string | null>(null);

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

  const reportCardsQuery = useQuery({
    queryKey: ['parent', user?.id, 'report-cards', studentParam ?? 'all'],
    queryFn: async () =>
      (
        await api.get<ParentReportCardsOverviewDto>('/parents/me/report-cards', {
          params: studentParam ? { studentId: studentParam } : {},
        })
      ).data,
    enabled: !!user?.id,
  });

  const data = reportCardsQuery.data;
  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  const periods = useMemo(
    () => Array.from(new Set((data?.reportCards ?? []).map((r) => r.periodLabel))),
    [data?.reportCards]
  );

  const filteredCards = useMemo(() => {
    const all = data?.reportCards ?? [];
    if (periodFilter === 'all') return all;
    return all.filter((r) => r.periodLabel === periodFilter);
  }, [data?.reportCards, periodFilter]);

  async function handleDownloadPdf(id: string, classCode: string, periodLabel: string) {
    setDownloadingId(id);
    try {
      const res = await api.get<Blob>(`/parents/me/report-cards/${id}/pdf`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `report-card-${classCode}-${periodLabel}.pdf`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast({
        tone: 'danger',
        title: t('parent.reportCards.downloadError'),
        description: extractErrorMessage(err),
      });
    } finally {
      setDownloadingId(null);
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.reportCards.title')}</h1>
          <p className="mt-1 text-sm text-fg-secondary">{t('parent.reportCards.subtitle')}</p>
        </div>
        {periods.length > 0 && (
          <select
            aria-label={t('parent.reportCards.filterPeriod')}
            value={periodFilter}
            onChange={(e) => setPeriodFilter(e.target.value)}
            className="h-9 rounded-lg border border-border bg-surface px-3 text-sm text-fg"
          >
            <option value="all">{t('parent.reportCards.allPeriods')}</option>
            {periods.map((p) => (
              <option key={p} value={p}>
                {p}
              </option>
            ))}
          </select>
        )}
      </div>

      <ParentChildSelector allowAll />

      {reportCardsQuery.isLoading ? (
        <CardSkeleton />
      ) : reportCardsQuery.isError || !data ? (
        <ErrorState title={t('common.errorLoading')} onRetry={() => void reportCardsQuery.refetch()} />
      ) : data.gradesConsentRevoked ? (
        <Card>
          <EmptyState
            icon={<ShieldAlert className="h-10 w-10 text-warning" />}
            title={t('parent.consent.gradesBlockedTitle')}
            description={t('parent.consent.gradesBlockedDescription')}
          />
        </Card>
      ) : filteredCards.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Award className="h-10 w-10 text-fg-muted" />}
            title={t('parent.reportCards.emptyTitle')}
            description={t('parent.reportCards.emptyDescription')}
          />
        </Card>
      ) : (
        <div className="grid gap-4 lg:grid-cols-2">
          {filteredCards.map((rc) => (
            <Card key={rc.id} className="space-y-4">
              <div className="flex items-start justify-between gap-3">
                <div>
                  <div className="flex flex-wrap items-center gap-2">
                    <h2 className="font-semibold text-fg">{rc.className}</h2>
                    <Badge tone="accent">{rc.periodLabel}</Badge>
                  </div>
                  <p className="mt-0.5 text-xs text-fg-secondary">
                    {rc.studentName} · {rc.classCode} · {t('parent.reportCards.publishedAt')}:{' '}
                    {new Date(rc.publishedAt).toLocaleDateString(dateLocale)}
                  </p>
                </div>
                {data.canDownloadPdf && (
                  <Button
                    variant="secondary"
                    size="sm"
                    loading={downloadingId === rc.id}
                    onClick={() => void handleDownloadPdf(rc.id, rc.classCode, rc.periodLabel)}
                  >
                    <Download className="mr-1.5 h-3.5 w-3.5" />
                    PDF
                  </Button>
                )}
              </div>

              <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">
                <div className="rounded-lg bg-surface-sunken p-2.5 text-center">
                  <div className="text-[11px] text-fg-muted">{t('parent.reportCards.finalScore')}</div>
                  <div className="mt-0.5 text-lg font-bold tabular-nums text-accent">
                    {rc.finalScore10 !== null && rc.finalScore10 !== undefined ? rc.finalScore10.toFixed(1) : '-'}
                  </div>
                </div>
                <div className="rounded-lg bg-surface-sunken p-2.5 text-center">
                  <div className="text-[11px] text-fg-muted">{t('parent.reportCards.examScore')}</div>
                  <div className="mt-0.5 text-sm font-semibold tabular-nums text-fg">
                    {rc.examScore10 !== null && rc.examScore10 !== undefined ? rc.examScore10.toFixed(1) : '-'}
                  </div>
                </div>
                <div className="rounded-lg bg-surface-sunken p-2.5 text-center">
                  <div className="text-[11px] text-fg-muted">{t('parent.reportCards.assignmentScore')}</div>
                  <div className="mt-0.5 text-sm font-semibold tabular-nums text-fg">
                    {rc.assignmentScore10 !== null && rc.assignmentScore10 !== undefined
                      ? rc.assignmentScore10.toFixed(1)
                      : '-'}
                  </div>
                </div>
                <div className="rounded-lg bg-surface-sunken p-2.5 text-center">
                  <div className="text-[11px] text-fg-muted">{t('parent.reportCards.progressScore')}</div>
                  <div className="mt-0.5 text-sm font-semibold tabular-nums text-fg">
                    {rc.progressScore10 !== null && rc.progressScore10 !== undefined ? rc.progressScore10.toFixed(1) : '-'}
                  </div>
                </div>
                <div className="rounded-lg bg-surface-sunken p-2.5 text-center">
                  <div className="text-[11px] text-fg-muted">{t('parent.attendance.rate')}</div>
                  <div className="mt-0.5 text-sm font-semibold tabular-nums text-fg">
                    {rc.attendanceHiddenByConsent
                      ? t('parent.consent.hiddenShort')
                      : rc.attendanceRatePercent !== null && rc.attendanceRatePercent !== undefined
                        ? `${rc.attendanceRatePercent}%`
                        : '-'}
                  </div>
                </div>
              </div>

              {rc.teacherRemark && (
                <div className="rounded-lg border border-border-subtle p-3 text-sm text-fg-secondary">
                  <div className="mb-1 text-xs font-semibold text-fg">{t('parent.reportCards.teacherRemark')}</div>
                  <p className="whitespace-pre-wrap">{rc.teacherRemark}</p>
                </div>
              )}
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
