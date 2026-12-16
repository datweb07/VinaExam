import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BookOpen, Lock, Save } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Textarea, useToast } from '../ui';
import { api, extractErrorMessage } from '../../lib/api';
import type { StudentSessionNoteDto } from '../../lib/types';

interface Props {
  sessionId: string;
}

export function StudentSessionNoteEditor({ sessionId }: Props) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const noteQuery = useQuery({
    queryKey: ['student-session-note', sessionId],
    queryFn: async () => (await api.get<StudentSessionNoteDto>(`/students/me/sessions/${sessionId}/note`)).data,
    enabled: Boolean(sessionId),
  });

  const [content, setContent] = useState('');
  const [keyTakeaways, setKeyTakeaways] = useState('');

  useEffect(() => {
    if (noteQuery.data) {
      setContent(noteQuery.data.content ?? '');
      setKeyTakeaways(noteQuery.data.keyTakeaways ?? '');
    }
  }, [noteQuery.data]);

  const saveMutation = useMutation({
    mutationFn: async () =>
      (
        await api.put<StudentSessionNoteDto>(`/students/me/sessions/${sessionId}/note`, {
          content,
          keyTakeaways: keyTakeaways.trim() || null,
        })
      ).data,
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['student-session-note', sessionId] });
      toast({ tone: 'success', title: t('studentPhase9.sessionNoteSaved') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  return (
    <div className="rounded-ds-md border border-border-subtle bg-surface-subtle p-3.5 space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-1.5 font-semibold text-ds-sm text-fg-primary">
          <BookOpen className="h-4 w-4 text-accent-fg" aria-hidden="true" />
          <span>{t('studentPhase9.sessionNoteTitle')}</span>
        </div>
        <Badge tone="neutral">
          <Lock className="mr-1 h-3 w-3" aria-hidden="true" />
          {t('studentPhase9.sessionNotePrivateBadge')}
        </Badge>
      </div>

      {noteQuery.isLoading ? (
        <p className="text-ds-xs text-fg-secondary">{t('common.loading')}</p>
      ) : (
        <>
          <Textarea
            label={t('studentPhase9.sessionNoteContentLabel')}
            placeholder={t('studentPhase9.sessionNoteContentPlaceholder')}
            rows={3}
            value={content}
            onChange={(e) => setContent(e.target.value)}
          />
          <Textarea
            label={t('studentPhase9.sessionNoteTakeawaysLabel')}
            placeholder={t('studentPhase9.sessionNoteTakeawaysPlaceholder')}
            rows={2}
            value={keyTakeaways}
            onChange={(e) => setKeyTakeaways(e.target.value)}
          />
          <div className="flex items-center justify-between gap-2">
            <span className="text-ds-xs text-fg-tertiary">
              {noteQuery.data?.updatedAt
                ? t('studentPhase9.sessionNoteLastSaved', {
                    date: new Date(noteQuery.data.updatedAt).toLocaleString(),
                  })
                : t('studentPhase9.sessionNoteHint')}
            </span>
            <Button
              size="sm"
              variant="secondary"
              leftIcon={<Save className="h-3.5 w-3.5" />}
              loading={saveMutation.isPending}
              onClick={() => saveMutation.mutate()}
            >
              {t('common.save')}
            </Button>
          </div>
        </>
      )}
    </div>
  );
}
