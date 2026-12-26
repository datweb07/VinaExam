import { useQuery } from '@tanstack/react-query';
import { CheckCircle2, MessageSquare, Paperclip, Send } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, CardSkeleton, EmptyState, ErrorState, Textarea, useToast } from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { cn } from '../../lib/cn';
import { downloadLibraryFile, type FileAssetDto } from '../../lib/files';
import type { ParentThreadDetailDto, ParentThreadSummaryDto } from '../../lib/types';
import { useAction, useFormat } from '../center/shared';
import { FileDropzone } from '../course/FileDropzone';

const MAX_FILES = 5;

export function useMessageThreads(studentId?: string) {
  const { user } = useAuth();
  return useQuery({
    queryKey: ['message-threads', user?.id, studentId ?? 'all'],
    queryFn: async () =>
      (await api.get<ParentThreadSummaryDto[]>('/parents/messages/threads', { params: studentId ? { studentId } : {} })).data,
    enabled: user?.role === 'Parent' || user?.role === 'Teacher',
    refetchInterval: 20_000,
  });
}

export function AttachmentPicker({ files, setFiles, onBusyChange }: {
  files: FileAssetDto[];
  setFiles: (update: (files: FileAssetDto[]) => FileAssetDto[]) => void;
  onBusyChange: (busy: boolean) => void;
}) {
  const { t } = useTranslation();
  return (
    <div className="space-y-1.5">
      <FileDropzone files={files} onChange={setFiles} onBusyChange={onBusyChange} />
      {files.length > MAX_FILES && <p role="alert" className="text-ds-xs text-danger">{t('center.messages.tooManyFiles', { count: MAX_FILES })}</p>}
    </div>
  );
}

/** Conversation list and reader shared by parents and teachers. */
export function MessageThreads({ studentId, activeId, onSelect }: {
  studentId?: string;
  activeId: string | null;
  onSelect: (id: string) => void;
}) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { toast } = useToast();
  const { dateTime } = useFormat();
  const isTeacher = user?.role === 'Teacher';
  const [body, setBody] = useState('');
  const [files, setFiles] = useState<FileAssetDto[]>([]);
  const [isAttaching, setIsAttaching] = useState(false);
  const [isUploading, setIsUploading] = useState(false);

  const threads = useMessageThreads(studentId);
  const detailKey = ['message-thread', user?.id, activeId];
  const detail = useQuery({
    queryKey: detailKey,
    queryFn: async () => (await api.get<ParentThreadDetailDto>(`/parents/messages/threads/${activeId}`)).data,
    enabled: Boolean(activeId),
    refetchInterval: 15_000,
  });
  const refresh = [detailKey, ['message-threads'], ['parent-nav-badges']];

  const reply = useAction(
    () => api.post(`/parents/messages/threads/${activeId}/replies`, { body: body.trim(), fileIds: files.map((f) => f.id) }),
    {
      refresh,
      onDone: () => {
        setBody('');
        setFiles([]);
        setIsAttaching(false);
      },
    }
  );
  const setStatus = useAction((status: 'Open' | 'Resolved') => api.patch(`/parents/messages/threads/${activeId}/status`, { status }), { refresh });

  function submit(e: FormEvent) {
    e.preventDefault();
    if (body.trim() && !isUploading && files.length <= MAX_FILES) reply.mutate();
  }

  if (threads.isLoading) return <CardSkeleton />;
  if (threads.isError) return <ErrorState title={t('common.errorLoading')} onRetry={() => void threads.refetch()} retryLabel={t('common.retry')} />;

  const list = threads.data ?? [];
  const active = detail.data;
  return (
    <div className="grid gap-4 lg:grid-cols-12">
      <Card className="overflow-hidden p-0 lg:col-span-5">
        {list.length === 0 ? (
          <div className="p-6">
            <EmptyState
              icon={<MessageSquare className="h-5 w-5" />}
              title={t('parent.messages.emptyTitle')}
              description={isTeacher ? t('center.messages.teacherEmpty') : t('parent.messages.emptyDescription')}
            />
          </div>
        ) : (
          <ul className="max-h-[620px] divide-y divide-border-subtle overflow-y-auto">
            {list.map((th) => (
              <li key={th.id}>
                <button
                  type="button"
                  onClick={() => onSelect(th.id)}
                  aria-current={activeId === th.id}
                  className={cn('w-full p-4 text-left transition-colors', activeId === th.id ? 'bg-accent-bg' : 'hover:bg-surface-hover')}
                >
                  <span className="flex items-start justify-between gap-2">
                    <span className={cn('line-clamp-1 text-ds-sm text-fg', th.unreadCount > 0 ? 'font-bold' : 'font-medium')}>{th.subject}</span>
                    {th.unreadCount > 0 && <Badge tone="accent">{th.unreadCount}</Badge>}
                  </span>
                  <span className="mt-1 block text-ds-xs text-fg-secondary">
                    {[isTeacher ? th.parentName : th.teacherName, th.studentName, th.className].filter(Boolean).join(' · ')}
                  </span>
                  <span className="mt-1.5 flex items-center justify-between text-ds-xs text-fg-secondary">
                    <Badge tone={th.status === 'Open' ? 'accent' : 'neutral'}>{t(`center.messages.status.${th.status}`)}</Badge>
                    <span className="tabular-nums">{dateTime(th.lastMessageAt)}</span>
                  </span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </Card>

      <Card className="flex min-h-[420px] flex-col lg:col-span-7">
        {!activeId ? (
          <div className="flex flex-1 items-center justify-center">
            <EmptyState icon={<MessageSquare className="h-5 w-5" />} title={t('parent.messages.selectThreadTitle')} description={t('parent.messages.selectThreadDesc')} />
          </div>
        ) : detail.isLoading ? (
          <CardSkeleton />
        ) : detail.isError || !active ? (
          <ErrorState title={t('common.errorLoading')} description={extractErrorMessage(detail.error)} onRetry={() => void detail.refetch()} retryLabel={t('common.retry')} />
        ) : (
          <>
            <div className="flex flex-wrap items-start justify-between gap-2 border-b border-border-subtle pb-3">
              <div className="min-w-0">
                <h2 className="text-ds-base font-semibold text-fg">{active.thread.subject}</h2>
                <p className="text-ds-xs text-fg-secondary">
                  {[isTeacher ? active.thread.parentName : active.thread.teacherName, active.thread.studentName, active.thread.className].filter(Boolean).join(' · ')}
                </p>
              </div>
              {active.thread.status === 'Open' ? (
                <Button size="sm" variant="secondary" loading={setStatus.isPending} leftIcon={<CheckCircle2 className="h-3.5 w-3.5" />} onClick={() => setStatus.mutate('Resolved')}>
                  {t('parent.messages.markResolved')}
                </Button>
              ) : (
                <Badge tone="neutral">{t(`center.messages.status.${active.thread.status}`)}</Badge>
              )}
            </div>

            <ol className="max-h-[420px] flex-1 space-y-3 overflow-y-auto py-4" aria-live="polite">
              {active.messages.map((msg) => {
                const isMine = msg.senderUserId === user?.id;
                return (
                  <li key={msg.id} className={cn('flex flex-col', isMine ? 'items-end' : 'items-start')}>
                    <div className={cn('max-w-[85%] rounded-card px-3.5 py-2.5 text-ds-sm', isMine ? 'bg-accent-solid text-accent-solid-fg' : 'bg-surface-hover text-fg')}>
                      <div className="mb-0.5 text-ds-xs font-medium">{msg.senderName}</div>
                      <p className="whitespace-pre-wrap break-words">{msg.body}</p>
                      {msg.files?.map((file) => (
                        <button
                          key={file.id}
                          type="button"
                          className="mt-1.5 flex max-w-full items-center gap-1.5 text-ds-xs underline"
                          onClick={() => void downloadLibraryFile(file.url, file.fileName).catch((e: unknown) => toast({ tone: 'danger', title: t('center.actionFailed'), description: extractErrorMessage(e) }))}
                        >
                          <Paperclip className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                          <span className="truncate">{file.fileName}</span>
                        </button>
                      ))}
                    </div>
                    <span className="mt-1 text-ds-xs tabular-nums text-fg-secondary">{dateTime(msg.sentAt)}</span>
                  </li>
                );
              })}
            </ol>

            {active.thread.status !== 'Closed' && (
              <form onSubmit={submit} className="mt-auto space-y-3 border-t border-border-subtle pt-3">
                <Textarea aria-label={t('parent.messages.replyPlaceholder')} value={body} onChange={(e) => setBody(e.target.value)} placeholder={t('parent.messages.replyPlaceholder')} rows={2} maxLength={4000} />
                {isAttaching && <AttachmentPicker files={files} setFiles={setFiles} onBusyChange={setIsUploading} />}
                <div className="flex justify-between gap-2">
                  <Button type="button" size="sm" variant="secondary" aria-expanded={isAttaching} leftIcon={<Paperclip className="h-4 w-4" />} onClick={() => setIsAttaching((v) => !v)}>
                    {t('center.messages.attach')}
                  </Button>
                  <Button type="submit" size="sm" loading={reply.isPending} disabled={!body.trim() || isUploading || files.length > MAX_FILES} leftIcon={<Send className="h-4 w-4" />}>
                    {t('parent.messages.sendButton')}
                  </Button>
                </div>
              </form>
            )}
          </>
        )}
      </Card>
    </div>
  );
}
