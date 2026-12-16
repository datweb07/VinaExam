import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, MessageSquare, Plus, Send } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Textarea,
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type {
  ParentMessageRecipientDto,
  ParentThreadDetailDto,
  ParentThreadSummaryDto,
} from '../../lib/types';

export function ParentMessagesPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const { selectedChildId } = useParentChild();

  const [activeThreadId, setActiveThreadId] = useState<string | null>(null);
  const [replyBody, setReplyBody] = useState('');
  const [composeOpen, setComposeOpen] = useState(false);
  const [selectedRecipientKey, setSelectedRecipientKey] = useState('');
  const [subject, setSubject] = useState('');
  const [initialBody, setInitialBody] = useState('');

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

  const threadsQuery = useQuery({
    queryKey: ['parent', user?.id, 'message-threads', studentParam ?? 'all'],
    queryFn: async () =>
      (
        await api.get<ParentThreadSummaryDto[]>('/parents/messages/threads', {
          params: studentParam ? { studentId: studentParam } : {},
        })
      ).data,
    enabled: !!user?.id,
    refetchInterval: 20_000,
  });

  const recipientsQuery = useQuery({
    queryKey: ['parent', user?.id, 'message-recipients', studentParam ?? 'all'],
    queryFn: async () =>
      (
        await api.get<ParentMessageRecipientDto[]>('/parents/me/message-recipients', {
          params: studentParam ? { studentId: studentParam } : {},
        })
      ).data,
    enabled: !!user?.id && composeOpen,
  });

  const detailQuery = useQuery({
    queryKey: ['parent', user?.id, 'message-thread-detail', activeThreadId],
    queryFn: async () => (await api.get<ParentThreadDetailDto>(`/parents/messages/threads/${activeThreadId}`)).data,
    enabled: !!user?.id && !!activeThreadId,
    refetchInterval: 15_000,
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      const rec = (recipientsQuery.data ?? []).find(
        (r) => `${r.teacherUserId}|${r.studentId}|${r.classGroupId ?? ''}` === selectedRecipientKey
      );
      if (!rec) throw new Error('Recipient is required.');
      return (
        await api.post<ParentThreadSummaryDto>('/parents/messages/threads', {
          studentId: rec.studentId,
          teacherUserId: rec.teacherUserId,
          classGroupId: rec.classGroupId ?? null,
          subject: subject.trim(),
          body: initialBody.trim(),
        })
      ).data;
    },
    onSuccess: (created) => {
      setComposeOpen(false);
      setSubject('');
      setInitialBody('');
      setSelectedRecipientKey('');
      setActiveThreadId(created.id);
      toast({ tone: 'success', title: t('parent.messages.createSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'message-threads'] });
      void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('parent.messages.createError'), description: extractErrorMessage(err) });
    },
  });

  const replyMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post(`/parents/messages/threads/${activeThreadId}/replies`, {
          body: replyBody.trim(),
        })
      ).data,
    onSuccess: () => {
      setReplyBody('');
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'message-thread-detail', activeThreadId] });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'message-threads'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('parent.messages.replyError'), description: extractErrorMessage(err) });
    },
  });

  const statusMutation = useMutation({
    mutationFn: async (status: 'Open' | 'Resolved') => {
      await api.patch(`/parents/messages/threads/${activeThreadId}/status`, { status });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'message-thread-detail', activeThreadId] });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'message-threads'] });
    },
  });

  function handleCreate(e: FormEvent) {
    e.preventDefault();
    if (!selectedRecipientKey || !subject.trim() || !initialBody.trim()) return;
    createMutation.mutate();
  }

  function handleReply(e: FormEvent) {
    e.preventDefault();
    if (!activeThreadId || !replyBody.trim()) return;
    replyMutation.mutate();
  }

  const threads = threadsQuery.data ?? [];
  const activeDetail = detailQuery.data;
  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.messages.title')}</h1>
          <p className="mt-1 text-sm text-fg-secondary">{t('parent.messages.subtitle')}</p>
        </div>
        <Button size="sm" onClick={() => setComposeOpen(true)}>
          <Plus className="mr-1.5 h-4 w-4" />
          {t('parent.messages.newThread')}
        </Button>
      </div>

      <ParentChildSelector allowAll />

      {threadsQuery.isLoading ? (
        <CardSkeleton />
      ) : threadsQuery.isError ? (
        <ErrorState title={t('common.errorLoading')} onRetry={() => void threadsQuery.refetch()} />
      ) : (
        <div className="grid gap-4 lg:grid-cols-12">
          {/* Thread list */}
          <Card className="lg:col-span-5 divide-y divide-border-subtle p-0 overflow-hidden">
            {threads.length === 0 ? (
              <div className="p-6">
                <EmptyState
                  icon={<MessageSquare className="h-10 w-10 text-fg-muted" />}
                  title={t('parent.messages.emptyTitle')}
                  description={t('parent.messages.emptyDescription')}
                />
              </div>
            ) : (
              threads.map((th) => {
                const isSelected = activeThreadId === th.id;
                return (
                  <button
                    key={th.id}
                    type="button"
                    onClick={() => setActiveThreadId(th.id)}
                    className={`w-full p-4 text-left transition-colors ${
                      isSelected ? 'bg-accent-soft/40' : 'hover:bg-surface-sunken'
                    }`}
                  >
                    <div className="flex items-start justify-between gap-2">
                      <span className="font-semibold text-sm text-fg line-clamp-1">{th.subject}</span>
                      {th.unreadCount > 0 && <Badge tone="accent">{th.unreadCount}</Badge>}
                    </div>
                    <div className="mt-1 flex flex-wrap items-center gap-1.5 text-xs text-fg-secondary">
                      <span>{th.teacherName}</span>
                      <span>·</span>
                      <span>{th.studentName}</span>
                      {th.className && (
                        <>
                          <span>·</span>
                          <span>{th.className}</span>
                        </>
                      )}
                    </div>
                    <div className="mt-1.5 flex items-center justify-between text-[11px] text-fg-muted">
                      <Badge tone={th.status === 'Open' ? 'accent' : 'neutral'}>{th.status}</Badge>
                      <span>
                        {new Date(th.lastMessageAt).toLocaleString(dateLocale, {
                          month: 'short',
                          day: 'numeric',
                          hour: '2-digit',
                          minute: '2-digit',
                        })}
                      </span>
                    </div>
                  </button>
                );
              })
            )}
          </Card>

          {/* Conversation detail */}
          <Card className="lg:col-span-7 flex flex-col min-h-[420px]">
            {!activeThreadId ? (
              <div className="flex flex-1 items-center justify-center">
                <EmptyState
                  icon={<MessageSquare className="h-10 w-10 text-fg-muted" />}
                  title={t('parent.messages.selectThreadTitle')}
                  description={t('parent.messages.selectThreadDesc')}
                />
              </div>
            ) : detailQuery.isLoading ? (
              <CardSkeleton />
            ) : detailQuery.isError || !activeDetail ? (
              <ErrorState title={t('common.errorLoading')} onRetry={() => void detailQuery.refetch()} />
            ) : (
              <>
                <div className="flex flex-wrap items-start justify-between gap-2 border-b border-border-subtle pb-3">
                  <div>
                    <h2 className="font-semibold text-fg">{activeDetail.thread.subject}</h2>
                    <p className="text-xs text-fg-secondary">
                      {activeDetail.thread.teacherName} · {activeDetail.thread.studentName}
                      {activeDetail.thread.className ? ` · ${activeDetail.thread.className}` : ''}
                    </p>
                  </div>
                  {activeDetail.thread.status === 'Open' ? (
                    <Button
                      size="sm"
                      variant="secondary"
                      loading={statusMutation.isPending}
                      onClick={() => statusMutation.mutate('Resolved')}
                    >
                      <CheckCircle2 className="mr-1.5 h-3.5 w-3.5" />
                      {t('parent.messages.markResolved')}
                    </Button>
                  ) : (
                    <Badge tone="neutral">{activeDetail.thread.status}</Badge>
                  )}
                </div>

                <div className="flex-1 space-y-3 overflow-y-auto py-4 max-h-[380px]">
                  {activeDetail.messages.map((msg) => {
                    const isMine = msg.senderUserId === user?.id;
                    return (
                      <div key={msg.id} className={`flex flex-col ${isMine ? 'items-end' : 'items-start'}`}>
                        <div
                          className={`max-w-[85%] rounded-2xl px-3.5 py-2.5 text-sm ${
                            isMine
                              ? 'bg-accent-solid text-accent-solid-fg'
                              : 'bg-surface-sunken text-fg'
                          }`}
                        >
                          <div className="mb-0.5 text-[11px] font-medium opacity-80">{msg.senderName}</div>
                          <p className="whitespace-pre-wrap">{msg.body}</p>
                        </div>
                        <span className="mt-1 text-[10px] text-fg-muted">
                          {new Date(msg.sentAt).toLocaleString(dateLocale, {
                            month: 'short',
                            day: 'numeric',
                            hour: '2-digit',
                            minute: '2-digit',
                          })}
                        </span>
                      </div>
                    );
                  })}
                </div>

                {activeDetail.thread.status !== 'Closed' && (
                  <form onSubmit={handleReply} className="mt-auto flex gap-2 border-t border-border-subtle pt-3">
                    <Input
                      value={replyBody}
                      onChange={(e) => setReplyBody(e.target.value)}
                      placeholder={t('parent.messages.replyPlaceholder')}
                      maxLength={4000}
                    />
                    <Button type="submit" loading={replyMutation.isPending} disabled={!replyBody.trim()}>
                      <Send className="h-4 w-4" />
                    </Button>
                  </form>
                )}
              </>
            )}
          </Card>
        </div>
      )}

      {/* Compose New Thread Dialog */}
      <Dialog
        open={composeOpen}
        onOpenChange={setComposeOpen}
        title={t('parent.messages.newThread')}
        description={t('parent.messages.newThreadDesc')}
      >
        <form onSubmit={handleCreate} className="space-y-4">
          <div>
            <label htmlFor="msg-recipient" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.messages.recipientLabel')}
            </label>
            <select
              id="msg-recipient"
              value={selectedRecipientKey}
              onChange={(e) => setSelectedRecipientKey(e.target.value)}
              required
              className="h-9 w-full rounded-lg border border-border bg-surface px-3 text-sm text-fg"
            >
              <option value="">{t('parent.messages.selectRecipient')}</option>
              {(recipientsQuery.data ?? []).map((r) => {
                const key = `${r.teacherUserId}|${r.studentId}|${r.classGroupId ?? ''}`;
                return (
                  <option key={key} value={key}>
                    {r.teacherName} — {r.studentName}
                    {r.className ? ` (${r.className})` : ''}
                  </option>
                );
              })}
            </select>
          </div>
          <div>
            <label htmlFor="msg-subject" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.messages.subjectLabel')}
            </label>
            <Input
              id="msg-subject"
              value={subject}
              onChange={(e) => setSubject(e.target.value)}
              placeholder={t('parent.messages.subjectPlaceholder')}
              maxLength={200}
              required
            />
          </div>
          <div>
            <label htmlFor="msg-body" className="mb-1 block text-xs font-medium text-fg-secondary">
              {t('parent.messages.bodyLabel')}
            </label>
            <Textarea
              id="msg-body"
              value={initialBody}
              onChange={(e) => setInitialBody(e.target.value)}
              placeholder={t('parent.messages.bodyPlaceholder')}
              rows={4}
              maxLength={4000}
              required
            />
          </div>
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setComposeOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button
              type="submit"
              loading={createMutation.isPending}
              disabled={!selectedRecipientKey || !subject.trim() || !initialBody.trim()}
            >
              <Send className="mr-1.5 h-4 w-4" />
              {t('parent.messages.sendButton')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
