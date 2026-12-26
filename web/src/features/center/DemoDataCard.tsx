import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Card, ConfirmDialog } from '../../components/ui';
import { api } from '../../lib/api';
import { useAction } from './shared';

/** Sample data for a new center. Offered only while the center is empty, and removable in one step. */
export function DemoDataCard() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const [isDeleting, setIsDeleting] = useState(false);
  const { data } = useQuery({
    queryKey: ['demo-data'],
    queryFn: async () => (await api.get<{ hasDemoData: boolean; canCreate: boolean; records: number }>('/admin/demo-data')).data,
  });
  // The sample touches almost every list of the center.
  const refreshAll = () => {
    setIsDeleting(false);
    void queryClient.invalidateQueries();
  };
  const create = useAction(() => api.post('/admin/demo-data'), { success: t('demoData.created'), onDone: refreshAll });
  const remove = useAction(() => api.delete('/admin/demo-data'), { success: t('demoData.deleted'), onDone: refreshAll });
  if (!data || (!data.canCreate && !data.hasDemoData)) return null;
  return (
    <Card className="flex flex-wrap items-center justify-between gap-4">
      <div className="min-w-0 max-w-2xl">
        <h2 className="text-ds-base font-semibold text-fg">{t(data.hasDemoData ? 'demoData.activeTitle' : 'demoData.title')}</h2>
        <p className="mt-1 text-ds-sm text-fg-secondary">{data.hasDemoData ? t('demoData.activeText', { count: data.records }) : t('demoData.text')}</p>
      </div>
      {data.hasDemoData
        ? <Button size="sm" variant="danger" onClick={() => setIsDeleting(true)}>{t('demoData.delete')}</Button>
        : <Button size="sm" loading={create.isPending} onClick={() => create.mutate()}>{t('demoData.create')}</Button>}
      <ConfirmDialog
        open={isDeleting}
        onOpenChange={setIsDeleting}
        title={t('demoData.deleteTitle')}
        description={t('demoData.deleteText')}
        confirmLabel={t('demoData.delete')}
        cancelLabel={t('common.cancel')}
        loading={remove.isPending}
        onConfirm={() => remove.mutate()}
      />
    </Card>
  );
}
