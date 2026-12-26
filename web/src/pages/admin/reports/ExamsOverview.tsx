import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Badge, DataTable, StatCard } from '../../../components/ui';
import { QueryView, useFormat } from '../../../features/center/shared';
import { api } from '../../../lib/api';

interface Overview {
  pendingQuestionsCount: number;
  openQuestionIssuesCount: number;
  pendingGradeAppealsCount: number;
  flaggedAttemptsCount: number;
  exams: Array<{ id: string; title: string; subjectName: string; isPublished: boolean; startsAt?: string | null; endsAt?: string | null; durationMinutes: number; totalAttempts: number; inProgressAttempts: number; flaggedAttempts: number }>;
}

/** Every exam of the center with what still needs attention. */
export function ExamsOverview() {
  const { t } = useTranslation();
  const { dateTime } = useFormat();
  const query = useQuery({ queryKey: ['admin-exams-overview'], queryFn: async () => (await api.get<Overview>('/admin/exams/overview')).data });
  return (
    <QueryView query={query}>
      {(data) => (
        <div className="space-y-4">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <StatCard label={t('examsOverview.pendingQuestions')} value={data.pendingQuestionsCount} />
            <StatCard label={t('examsOverview.issues')} value={data.openQuestionIssuesCount} />
            <StatCard label={t('examsOverview.appeals')} value={data.pendingGradeAppealsCount} />
            <StatCard label={t('examsOverview.flagged')} value={data.flaggedAttemptsCount} />
          </div>
          <DataTable
            data={data.exams}
            getRowId={(e) => e.id}
            columns={[
              { key: 'title', header: t('examsOverview.exam'), sortValue: (e) => e.title, cell: (e) => <><span className="font-medium text-fg">{e.title}</span><span className="block text-ds-xs text-fg-secondary">{e.subjectName} · {t('examsOverview.minutes', { count: e.durationMinutes })}</span></> },
              { key: 'state', header: t('common.status'), cell: (e) => <Badge tone={e.isPublished ? 'success' : 'neutral'}>{t(e.isPublished ? 'examsOverview.published' : 'examsOverview.draft')}</Badge> },
              { key: 'window', header: t('examsOverview.window'), sortValue: (e) => e.startsAt ?? '', cell: (e) => (e.startsAt || e.endsAt ? `${dateTime(e.startsAt)} – ${dateTime(e.endsAt)}` : t('examsOverview.always')) },
              { key: 'attempts', header: t('examsOverview.attempts'), align: 'right', sortValue: (e) => e.totalAttempts, cell: (e) => e.totalAttempts },
              { key: 'running', header: t('examsOverview.running'), align: 'right', sortValue: (e) => e.inProgressAttempts, cell: (e) => e.inProgressAttempts },
              { key: 'flags', header: t('examsOverview.flagged'), align: 'right', sortValue: (e) => e.flaggedAttempts, cell: (e) => e.flaggedAttempts },
            ]}
          />
        </div>
      )}
    </QueryView>
  );
}
