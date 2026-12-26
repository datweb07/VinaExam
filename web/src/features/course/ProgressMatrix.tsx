import { useMutation, useQuery } from '@tanstack/react-query';
import { Check, Minus } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, CardSkeleton, Checkbox, EmptyState, ErrorState, Input, Select, Textarea, useToast } from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';
import type { ContentProgress } from './types';

export function ProgressMatrix({ classId }: { classId: string }) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const [itemId, setItemId] = useState('all');
  const [onlyMissing, setOnlyMissing] = useState(false);
  const [title, setTitle] = useState('');
  const [message, setMessage] = useState('');
  const progress = useQuery({
    queryKey: ['course-content', classId, 'progress'],
    queryFn: async () => (await api.get<ContentProgress>(`/classes/${classId}/content/progress`)).data,
  });

  const columns = (progress.data?.columns ?? []).filter((c) => itemId === 'all' || c.itemId === itemId);
  const isMissing = (row: ContentProgress['rows'][number]) =>
    itemId === 'all' ? row.completedCount < row.trackedCount : !row.completedItemIds.includes(itemId);
  const rows = (progress.data?.rows ?? []).filter((r) => !onlyMissing || isMissing(r));
  const recipients = (progress.data?.rows ?? []).filter(isMissing);

  const remind = useMutation({
    mutationFn: async () =>
      (
        await api.post<{ studentNotificationsSent: number }>(`/teachers/me/classes/${classId}/targeted-notifications`, {
          audienceGroup: 'All',
          title: title.trim(),
          message: message.trim(),
          includeParents: false,
          studentIds: recipients.map((r) => r.studentId),
        })
      ).data,
    onSuccess: (result) => {
      toast({ tone: 'success', title: t('course.progress.reminded', { count: result.studentNotificationsSent }) });
      setTitle('');
      setMessage('');
    },
    onError: (error) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(error) }),
  });

  if (progress.isLoading) return <CardSkeleton rows={6} />;
  if (progress.isError) {
    return <ErrorState title={t('common.somethingWentWrong')} description={extractErrorMessage(progress.error)} onRetry={() => void progress.refetch()} retryLabel={t('common.retry')} />;
  }
  if (!progress.data?.columns.length || !progress.data.rows.length) {
    return <EmptyState title={t('course.progress.empty')} description={t('course.progress.emptyHint')} />;
  }

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-end gap-4">
        <Select
          className="w-full sm:w-72"
          label={t('course.progress.item')}
          value={itemId}
          onValueChange={setItemId}
          options={[{ value: 'all', label: t('course.progress.allItems') }, ...progress.data.columns.map((c) => ({ value: c.itemId, label: c.title || t('course.untitled') }))]}
        />
        <div className="pb-2">
          <Checkbox checked={onlyMissing} onCheckedChange={setOnlyMissing} label={t('course.progress.onlyMissing')} />
        </div>
      </div>
      <div className="max-h-[60vh] overflow-auto rounded-card border border-border">
        <table className="w-full border-collapse text-ds-sm">
          <thead className="sticky top-0 z-10 bg-surface">
            <tr>
              <th scope="col" className="sticky left-0 z-10 min-w-[160px] bg-surface px-3 py-2 text-left font-medium text-fg-secondary">{t('course.progress.student')}</th>
              <th scope="col" className="px-3 py-2 text-right font-medium text-fg-secondary">%</th>
              {columns.map((c) => (
                <th key={c.itemId} scope="col" className="min-w-[110px] max-w-[160px] px-3 py-2 text-left font-medium text-fg-secondary">
                  <span className="line-clamp-2">{c.title || t('course.untitled')}</span>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => {
              const done = new Set(row.completedItemIds);
              return (
                <tr key={row.studentId} className="border-t border-border-subtle">
                  <th scope="row" className="sticky left-0 bg-bg px-3 py-2 text-left font-medium text-fg">{row.studentName}</th>
                  <td className="px-3 py-2 text-right tabular-nums text-fg">{row.progressPercent}%</td>
                  {columns.map((c) => (
                    <td key={c.itemId} className="px-3 py-2">
                      {done.has(c.itemId) ? (
                        <Check className="h-4 w-4 text-success" aria-label={t('course.doneState')} />
                      ) : (
                        <Minus className="h-4 w-4 text-fg-secondary" aria-label={t('course.progress.notDone')} />
                      )}
                    </td>
                  ))}
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      <form
        className="space-y-3 rounded-card border border-border p-4"
        onSubmit={(e) => {
          e.preventDefault();
          remind.mutate();
        }}
      >
        <h3 className="text-ds-sm font-semibold text-fg">{t('course.progress.remindTitle', { count: recipients.length })}</h3>
        <Input label={t('course.field.title')} value={title} maxLength={200} onChange={(e) => setTitle(e.target.value)} />
        <Textarea label={t('course.progress.message')} rows={2} maxLength={1000} value={message} onChange={(e) => setMessage(e.target.value)} />
        <Button type="submit" size="sm" variant="secondary" loading={remind.isPending} disabled={!recipients.length || !title.trim() || !message.trim()}>
          {t('course.progress.remind')}
        </Button>
      </form>
    </div>
  );
}
