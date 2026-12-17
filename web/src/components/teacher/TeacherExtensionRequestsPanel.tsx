import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, Clock, X } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Dialog, Textarea, useToast } from '../ui';
import { api, extractErrorMessage } from '../../lib/api';
import type { AssignmentExtensionRequestDto } from '../../lib/types';

export function TeacherExtensionRequestsPanel() {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [resolving, setResolving] = useState<{ item: AssignmentExtensionRequestDto; approve: boolean } | null>(null);
  const [teacherNote, setTeacherNote] = useState('');

  const requestsQuery = useQuery({
    queryKey: ['teacher-extension-requests'],
    queryFn: async () =>
      (await api.get<AssignmentExtensionRequestDto[]>('/teachers/me/extension-requests?status=Pending')).data,
  });

  const resolveMutation = useMutation({
    mutationFn: async (payload: { id: string; approve: boolean; note: string }) =>
      (
        await api.post<AssignmentExtensionRequestDto>(`/teachers/me/extension-requests/${payload.id}/resolve`, {
          approve: payload.approve,
          teacherNote: payload.note.trim() || null,
        })
      ).data,
    onSuccess: (_, vars) => {
      setResolving(null);
      setTeacherNote('');
      void queryClient.invalidateQueries({ queryKey: ['teacher-extension-requests'] });
      toast({
        tone: 'success',
        title: vars.approve
          ? t('studentPhase9.extensionApprovedToast')
          : t('studentPhase9.extensionRejectedToast'),
      });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const pending = requestsQuery.data ?? [];
  if (requestsQuery.isLoading || pending.length === 0) {
    return null;
  }

  return (
    <Card className="space-y-3 border-warning/40">
      <div className="flex items-center justify-between gap-2">
        <div className="flex items-center gap-2">
          <Clock className="h-4 w-4 text-warning" aria-hidden="true" />
          <h2 className="font-semibold text-ds-sm text-fg-primary">
            {t('studentPhase9.teacherExtensionQueueTitle')}
          </h2>
        </div>
        <Badge tone="warning">{pending.length}</Badge>
      </div>

      <div className="divide-y divide-border-subtle">
        {pending.map((req) => (
          <div key={req.id} className="flex flex-col gap-2 py-2.5 sm:flex-row sm:items-center sm:justify-between">
            <div className="space-y-0.5 text-ds-xs">
              <p className="font-medium text-fg-primary">
                {req.studentName} · <span className="text-fg-secondary">{req.assignmentTitle}</span> ({req.className})
              </p>
              <p className="text-fg-secondary">
                {t('studentPhase9.extensionRequestedDue')}:{' '}
                <strong>{new Date(req.requestedDueAt).toLocaleString()}</strong>
              </p>
              <p className="text-fg-tertiary">{req.reason}</p>
            </div>
            <div className="flex items-center gap-2 shrink-0">
              <Button
                size="sm"
                variant="secondary"
                leftIcon={<Check className="h-3.5 w-3.5" />}
                onClick={() => {
                  setTeacherNote('');
                  setResolving({ item: req, approve: true });
                }}
              >
                {t('studentPhase9.extensionApproveBtn')}
              </Button>
              <Button
                size="sm"
                variant="text"
                leftIcon={<X className="h-3.5 w-3.5" />}
                onClick={() => {
                  setTeacherNote('');
                  setResolving({ item: req, approve: false });
                }}
              >
                {t('studentPhase9.extensionRejectBtn')}
              </Button>
            </div>
          </div>
        ))}
      </div>

      <Dialog
        open={Boolean(resolving)}
        onOpenChange={(o) => {
          if (!o) setResolving(null);
        }}
        title={
          resolving?.approve
            ? t('studentPhase9.extensionApproveBtn')
            : t('studentPhase9.extensionRejectBtn')
        }
      >
        <div className="space-y-3">
          {resolving && (
            <p className="text-ds-sm text-fg-secondary">
              {resolving.item.studentName} - {resolving.item.assignmentTitle}
            </p>
          )}
          <Textarea
            label={t('studentPhase9.extensionTeacherNoteLabel')}
            rows={2}
            value={teacherNote}
            onChange={(e) => setTeacherNote(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setResolving(null)}>
              {t('common.cancel')}
            </Button>
            <Button
              variant="accent"
              loading={resolveMutation.isPending}
              onClick={() => {
                if (resolving) {
                  resolveMutation.mutate({
                    id: resolving.item.id,
                    approve: resolving.approve,
                    note: teacherNote,
                  });
                }
              }}
            >
              {t('common.confirm')}
            </Button>
          </div>
        </div>
      </Dialog>
    </Card>
  );
}
