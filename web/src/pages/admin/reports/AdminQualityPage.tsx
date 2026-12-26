import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Card, Input, Progress, Tabs } from '../../../components/ui';
import { isoDate, monthStart, PageHeader, QueryView } from '../../../features/center/shared';
import { TermSelect } from '../../../features/center/Terms';
import { api } from '../../../lib/api';

interface SurveyReport {
  minimumResponses: number;
  classes: Array<{
    classGroupId: string;
    className: string;
    teacherName: string;
    responses: number;
    activeStudents: number;
    averageRating?: number | null;
    ratingCounts?: number[] | null;
    comments?: string[] | null;
  }>;
}

interface RoomUsage {
  openHoursPerRoom: number;
  rooms: Array<{ classroomId: string; code: string; name: string; branchName?: string | null; capacity: number; sessions: number; bookedHours: number; usagePercent: number; averageFillPercent?: number | null }>;
}

export function AdminQualityPage() {
  const { t } = useTranslation();
  return (
    <div className="space-y-6">
      <PageHeader home="/admin" title={t('quality.title')} subtitle={t('quality.subtitle')} />
      <Tabs items={[
        { value: 'surveys', label: t('quality.surveys'), content: <Surveys /> },
        { value: 'rooms', label: t('quality.rooms'), content: <Rooms /> },
      ]} />
    </div>
  );
}

function Surveys() {
  const { t } = useTranslation();
  const [academicTermId, setTermId] = useState<string | null>(null);
  const query = useQuery({
    queryKey: ['class-surveys', academicTermId],
    queryFn: async () => (await api.get<SurveyReport>('/reports/class-surveys', { params: { academicTermId } })).data,
  });
  return (
    <div className="space-y-4">
    <div className="sm:w-64"><TermSelect value={academicTermId} onChange={setTermId} /></div>
    <QueryView query={query} isEmpty={(d) => d.classes.length === 0} emptyTitle={t('quality.noSurveys')} emptyDescription={t('quality.noSurveysHint')}>
      {(data) => (
        <div className="space-y-4">
          <p className="text-ds-sm text-fg-secondary">{t('quality.anonymous', { count: data.minimumResponses })}</p>
          {data.classes.map((c) => (
            <Card key={c.classGroupId} className="space-y-3">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <h2 className="text-ds-base font-semibold text-fg">{c.className}</h2>
                  <p className="text-ds-sm text-fg-secondary">{c.teacherName}</p>
                </div>
                <p className="text-right text-ds-sm text-fg-secondary">
                  {c.averageRating != null && <span className="block text-ds-xl font-semibold tabular-nums text-fg">{t('quality.average', { value: c.averageRating })}</span>}
                  {t('quality.responses', { count: c.responses, total: c.activeStudents })}
                </p>
              </div>
              {c.ratingCounts ? (
                <ul className="space-y-1.5">
                  {[5, 4, 3, 2, 1].map((star) => (
                    <li key={star} className="grid grid-cols-[4rem_1fr_2rem] items-center gap-3 text-ds-xs text-fg-secondary">
                      <span>{t('quality.stars', { count: star })}</span>
                      <Progress value={(c.ratingCounts![star - 1] / c.responses) * 100} />
                      <span className="text-right tabular-nums">{c.ratingCounts![star - 1]}</span>
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="text-ds-sm text-fg-secondary">{t('quality.waiting', { count: data.minimumResponses - c.responses })}</p>
              )}
              {(c.comments?.length ?? 0) > 0 && (
                <details>
                  <summary className="cursor-pointer text-ds-sm font-medium text-accent">{t('quality.comments', { count: c.comments!.length })}</summary>
                  <ul className="mt-2 space-y-2">
                    {c.comments!.map((comment, i) => <li key={i} className="whitespace-pre-wrap break-words rounded-control bg-surface px-3 py-2 text-ds-sm text-fg">{comment}</li>)}
                  </ul>
                </details>
              )}
            </Card>
          ))}
        </div>
      )}
    </QueryView>
    </div>
  );
}

function Rooms() {
  const { t, i18n } = useTranslation();
  const [from, setFrom] = useState(monthStart);
  const [to, setTo] = useState(() => isoDate(new Date()));
  const [hours, setHours] = useState('12');
  const openHours = Math.min(24, Math.max(1, Number(hours) || 12));
  const query = useQuery({
    queryKey: ['room-usage', from, to, openHours],
    queryFn: async () => (await api.get<RoomUsage>('/reports/room-usage', { params: { from, to, openHoursPerDay: openHours } })).data,
    enabled: Boolean(from && to && from <= to),
  });
  const number = (value: number) => value.toLocaleString(i18n.language === 'en' ? 'en-US' : 'vi-VN');
  return (
    <div className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-3">
        <Input type="date" label={t('quality.from')} value={from} max={to} onChange={(e) => setFrom(e.target.value)} />
        <Input type="date" label={t('quality.to')} value={to} min={from} onChange={(e) => setTo(e.target.value)} />
        <Input type="number" min={1} max={24} label={t('quality.openHours')} value={hours} onChange={(e) => setHours(e.target.value)} />
      </div>
      <QueryView query={query} isEmpty={(d) => d.rooms.length === 0} emptyTitle={t('quality.noRooms')}>
        {(data) => (
          <Card padding="none" className="overflow-x-auto">
            <table className="w-full min-w-[640px] text-left text-ds-sm">
              <thead className="border-b border-border bg-surface text-ds-xs text-fg-secondary">
                <tr>
                  <th className="px-4 py-2.5 font-medium">{t('quality.room')}</th>
                  <th className="px-4 py-2.5 text-right font-medium">{t('quality.sessions')}</th>
                  <th className="px-4 py-2.5 text-right font-medium">{t('quality.hours')}</th>
                  <th className="px-4 py-2.5 font-medium">{t('quality.usage')}</th>
                  <th className="px-4 py-2.5 text-right font-medium">{t('quality.fill')}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle">
                {data.rooms.map((r) => (
                  <tr key={r.classroomId}>
                    <td className="px-4 py-3">
                      <span className="block font-medium text-fg">{r.name}</span>
                      <span className="text-ds-xs text-fg-secondary">{[r.code, r.branchName, t('quality.capacity', { count: r.capacity })].filter(Boolean).join(', ')}</span>
                    </td>
                    <td className="px-4 py-3 text-right tabular-nums text-fg">{r.sessions}</td>
                    <td className="px-4 py-3 text-right tabular-nums text-fg">{number(r.bookedHours)} / {number(data.openHoursPerRoom)}</td>
                    <td className="px-4 py-3">
                      <span className="tabular-nums text-fg">{number(r.usagePercent)}%</span>
                      <Progress value={Math.min(100, r.usagePercent)} />
                    </td>
                    <td className="px-4 py-3 text-right tabular-nums text-fg">{r.averageFillPercent == null ? '–' : `${number(r.averageFillPercent)}%`}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Card>
        )}
      </QueryView>
    </div>
  );
}
