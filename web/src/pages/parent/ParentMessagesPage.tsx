import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus, Send } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import {
  Button,
  Dialog,
  Input,
  Textarea,
  useToast,
} from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';
import { AttachmentPicker, MessageThreads } from '../../features/messages/MessageThreads';
import { useAuth } from '../../lib/auth';
import type { FileAssetDto } from '../../lib/files';
import type {
  ParentMessageRecipientDto,
  ParentThreadSummaryDto,
} from '../../lib/types';

export function ParentMessagesPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const { selectedChildId } = useParentChild();

  const [activeThreadId, setActiveThreadId] = useState<string | null>(null);
  const [files, setFiles] = useState<FileAssetDto[]>([]);
  const [isUploading, setIsUploading] = useState(false);
  const [composeOpen, setComposeOpen] = useState(false);
  const [selectedRecipientKey, setSelectedRecipientKey] = useState('');
  const [subject, setSubject] = useState('');
  const [initialBody, setInitialBody] = useState('');

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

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
          fileIds: files.map((f) => f.id),
        })
      ).data;
    },
    onSuccess: (created) => {
      setComposeOpen(false);
      setSubject('');
      setInitialBody('');
      setFiles([]);
      setSelectedRecipientKey('');
      setActiveThreadId(created.id);
      toast({ tone: 'success', title: t('parent.messages.createSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['message-threads'] });
      void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('parent.messages.createError'), description: extractErrorMessage(err) });
    },
  });

  function handleCreate(e: FormEvent) {
    e.preventDefault();
    if (!selectedRecipientKey || !subject.trim() || !initialBody.trim()) return;
    createMutation.mutate();
  }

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

      <MessageThreads studentId={studentParam} activeId={activeThreadId} onSelect={setActiveThreadId} />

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
                    {r.teacherName} - {r.studentName}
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
          <AttachmentPicker files={files} setFiles={setFiles} onBusyChange={setIsUploading} />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setComposeOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button
              type="submit"
              loading={createMutation.isPending}
              disabled={!selectedRecipientKey || !subject.trim() || !initialBody.trim() || isUploading || files.length > 5}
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
