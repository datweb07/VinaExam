import { useQuery } from '@tanstack/react-query';
import { Trash2 } from 'lucide-react';
import { useDeferredValue, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Dialog, EmptyState, IconButton, Input, Pagination } from '../../components/ui';
import { api } from '../../lib/api';
import { formatBytes, type FileAssetDto } from '../../lib/files';
import type { PagedResult } from '../../lib/types';
import { QueryView, useAction, useFormat } from '../center/shared';

/** Files the person has already uploaded, so the same document is not sent twice. */
export function MyFilesDialog({ chosenIds, onPick, onClose }: { chosenIds: string[]; onPick: (file: FileAssetDto) => void; onClose: () => void }) {
  const { t } = useTranslation();
  const { date } = useFormat();
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const term = useDeferredValue(search.trim());
  const query = useQuery({
    queryKey: ['my-files', term, page],
    queryFn: async () => (await api.get<PagedResult<FileAssetDto>>('/files/mine', { params: { search: term || undefined, page, pageSize: 10 } })).data,
  });
  const remove = useAction((id: string) => api.delete(`/files/${id}`), { refresh: [['my-files']], success: t('myFiles.deleted') });

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('myFiles.title')} size="md">
      <div className="space-y-4">
        <Input label={t('myFiles.search')} value={search} onChange={(e) => { setSearch(e.target.value); setPage(1); }} />
        <QueryView query={query}>
          {(result) => result.items.length === 0 ? <EmptyState title={t('myFiles.empty')} /> : (
            <>
              <ul className="divide-y divide-border-subtle">
                {result.items.map((file) => (
                  <li key={file.id} className="flex items-center gap-2 py-2.5">
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-ds-sm font-medium text-fg">{file.fileName}</p>
                      <p className="text-ds-xs text-fg-secondary">
                        {formatBytes(file.sizeBytes)} · {date(file.createdAt)} · {file.usageCount ? t('myFiles.used', { count: file.usageCount }) : t('myFiles.unused')}
                      </p>
                    </div>
                    {!file.usageCount && !chosenIds.includes(file.id) && (
                      <IconButton type="button" size="sm" disabled={remove.isPending} aria-label={t('myFiles.delete', { name: file.fileName })} onClick={() => remove.mutate(file.id)}>
                        <Trash2 className="h-4 w-4" aria-hidden="true" />
                      </IconButton>
                    )}
                    <Button type="button" size="sm" variant="secondary" disabled={chosenIds.includes(file.id)} onClick={() => onPick(file)}>
                      {t(chosenIds.includes(file.id) ? 'myFiles.chosen' : 'myFiles.choose')}
                    </Button>
                  </li>
                ))}
              </ul>
              {result.totalPages > 1 && (
                <Pagination page={page} totalPages={result.totalPages} onPageChange={setPage} previousLabel={t('common.previous')} nextLabel={t('common.next')} pageLabel={t('common.page')} ofLabel={t('common.of')} />
              )}
            </>
          )}
        </QueryView>
      </div>
    </Dialog>
  );
}
