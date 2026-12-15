import { Table2, TrendingUp } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useLocale } from '../../i18n/useLocale';
import type { StudentScoreTrendPointDto } from '../../lib/types';
import { Button, Card, CardHeader, EmptyState } from '../ui';

interface ScoreTrendChartProps {
  points: StudentScoreTrendPointDto[];
}

export function ScoreTrendChart({ points }: ScoreTrendChartProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const [showTable, setShowTable] = useState(false);

  if (points.length === 0) {
    return (
      <Card>
        <CardHeader title={t('studentResults.trendTitle')} />
        <div className="mt-4">
          <EmptyState
            icon={<TrendingUp className="h-5 w-5" />}
            title={t('studentResults.noTrendData')}
            description={t('studentResults.noTrendDataDesc')}
          />
        </div>
      </Card>
    );
  }

  const width = 640;
  const height = 220;
  const padX = 40;
  const padY = 20;
  const innerW = width - padX * 2;
  const innerH = height - padY * 2;

  const xAt = (idx: number) =>
    points.length === 1 ? padX + innerW / 2 : padX + (idx / (points.length - 1)) * innerW;
  const yAt = (pct: number) => padY + innerH - (Math.max(0, Math.min(100, pct)) / 100) * innerH;

  const studentLine = points.map((p, i) => `${xAt(i)},${yAt(p.percentage)}`).join(' ');
  const avgPoints = points
    .map((p, i) => (typeof p.anonymousClassAveragePercent === 'number' ? { i, v: p.anonymousClassAveragePercent } : null))
    .filter((x): x is { i: number; v: number } => x !== null);
  const avgLine = avgPoints.map((p) => `${xAt(p.i)},${yAt(p.v)}`).join(' ');

  return (
    <Card className="space-y-4">
      <CardHeader
        title={t('studentResults.trendTitle')}
        description={t('studentResults.trendSubtitle')}
        action={
          <Button
            variant="secondary"
            size="sm"
            leftIcon={showTable ? <TrendingUp className="h-3.5 w-3.5" /> : <Table2 className="h-3.5 w-3.5" />}
            onClick={() => setShowTable((v) => !v)}
          >
            {showTable ? t('studentResults.viewChart') : t('studentResults.viewDataTable')}
          </Button>
        }
      />

      {!showTable ? (
        <div className="space-y-3">
          <div className="w-full overflow-x-auto">
            <svg
              viewBox={`0 0 ${width} ${height}`}
              role="img"
              aria-label={t('studentResults.trendTitle')}
              className="w-full min-w-[320px] h-52"
            >
              {[0, 25, 50, 75, 100].map((tick) => {
                const y = yAt(tick);
                return (
                  <g key={tick}>
                    <line
                      x1={padX}
                      y1={y}
                      x2={width - padX}
                      y2={y}
                      stroke="currentColor"
                      className="text-border"
                      strokeDasharray={tick === 0 ? undefined : '3 3'}
                    />
                    <text
                      x={padX - 8}
                      y={y + 4}
                      textAnchor="end"
                      className="fill-fg-secondary text-[10px] tabular-nums"
                    >
                      {tick}%
                    </text>
                  </g>
                );
              })}

              {avgPoints.length >= 2 && (
                <polyline
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2"
                  strokeDasharray="5 4"
                  className="text-fg-secondary"
                  points={avgLine}
                />
              )}

              {points.length >= 2 && (
                <polyline
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.5"
                  className="text-accent"
                  points={studentLine}
                />
              )}

              {points.map((p, i) => (
                <g key={p.attemptId}>
                  <circle cx={xAt(i)} cy={yAt(p.percentage)} r="4.5" className="fill-accent" />
                  <title>{`${p.examTitle}: ${p.percentage}% (${p.score}/${p.maxScore})`}</title>
                </g>
              ))}
            </svg>
          </div>

          <div className="flex flex-wrap items-center gap-4 text-ds-xs text-fg-secondary">
            <span className="inline-flex items-center gap-1.5">
              <span className="h-2.5 w-2.5 rounded-full bg-accent" aria-hidden="true" />
              {t('studentResults.myScoreLegend')}
            </span>
            {avgPoints.length > 0 && (
              <span className="inline-flex items-center gap-1.5">
                <span className="h-0.5 w-4 border-t-2 border-dashed border-fg-secondary" aria-hidden="true" />
                {t('studentResults.anonymousClassAvgLegend')}
              </span>
            )}
          </div>
        </div>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-left text-ds-xs">
            <thead className="border-b border-border text-fg-secondary">
              <tr>
                <th className="py-2 pr-3">{t('studentResults.colExam')}</th>
                <th className="py-2 px-3">{t('studentResults.colDate')}</th>
                <th className="py-2 px-3 text-right">{t('studentResults.colScore')}</th>
                <th className="py-2 pl-3 text-right">{t('studentResults.colClassAvg')}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border-subtle tabular-nums">
              {points.map((p) => (
                <tr key={p.attemptId}>
                  <td className="py-2 pr-3 font-medium text-fg">{p.examTitle}</td>
                  <td className="py-2 px-3 text-fg-secondary">
                    {new Date(p.submittedAt).toLocaleDateString(intlLocale)}
                  </td>
                  <td className="py-2 px-3 text-right font-semibold text-fg">
                    {p.percentage}% ({p.score}/{p.maxScore})
                  </td>
                  <td className="py-2 pl-3 text-right text-fg-secondary">
                    {typeof p.anonymousClassAveragePercent === 'number'
                      ? `${p.anonymousClassAveragePercent}%`
                      : '-'}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}
