import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Clock } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Dialog, Input, Textarea, useToast } from '../ui';
import { api, extractErrorMessage } from '../../lib/api';
import type { AssignmentExtensionRequestDto } from '../../lib/types';

interface Props {
  assignmentId: string;
  assignmentTitle: string;
  currentDueAt: string;
  existingRequest?: AssignmentExtensionRequestDto;
}

export function StudentExtensionRequestButton({
  assignmentId,
  assignmentTitle,
  currentDueAt,
  existingRequest,
}: Props) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [open, setOpen] = useState(false);
  const defaultNextDate = new Date(new Date(currentDueAt).getTime() + 48 * 3600 * 1000)
    .toISOString()
    .slice(0, 16);
  const [requestedDueAt, setRequestedDueAt] = useState(defaultNextDate);
  const [reason, setReason] = useState('');

  const createMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<AssignmentExtensionRequestDto>(
          `/students/me/assignments/${assignmentId}/extension-requests`,
          {
            requestedDueAt: new Date(requestedDueAt).toISOString(),
            reason: reason.trim(),
          },
        )
      ).data,
    onSuccess: () => {
      setOpen(false);
      setReason('');
      void queryClient.invalidateQueries({ queryKey: ['student-extension-requests'] });
      toast({ tone: 'success', title: t('studentPhase9.extensionSubmittedToast') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  if (existingRequest?.status === 'Pending') {
    return (
      <span className="inline-flex items-center gap-1 rounded-full bg-warning/15 px-2.5 py-1 text-ds-xs font-medium text-warning">
        <Clock className="h-3 w-3" aria-hidden="true" />
        {t('studentPhase9.extensionPendingBadge')}
      </span>
    );
  }

  if (existingRequest?.status === 'Approved') {
    return (
      <span className="inline-flex items-center gap-1 rounded-full bg-success/15 px-2.5 py-1 text-ds-xs font-medium text-success">
        <Clock className="h-3 w-3" aria-hidden="true" />
        {t('studentPhase9.extensionApprovedBadge', {
          date: new Date(existingRequest.requestedDueAt).toLocaleDateString(),
        })}
      </span>
    );
  }

  return (
    <>
      <Button
        size="sm"
        variant="text"
        leftIcon={<Clock className="h-3.5 w-3.5" />}
        onClick={() => setOpen(true)}
      >
        {t('studentPhase9.requestExtensionBtn')}
      </Button>

      <Dialog
        open={open}
        onOpenChange={setOpen}
        title={t('studentPhase9.requestExtensionTitle')}
      >
        <div className="space-y-3">
          <p className="text-ds-sm font-medium text-fg-primary">{assignmentTitle}</p>
          <Input
            label={t('studentPhase9.extensionRequestedDue')}
            type="datetime-local"
            value={requestedDueAt}
            onChange={(e) => setRequestedDueAt(e.target.value)}
            required
          />
          <Textarea
            label={t('studentPhase9.extensionReasonLabel')}
            placeholder={t('studentPhase9.extensionReasonPlaceholder')}
            rows={3}
            maxLength={1000}
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            required
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button
              variant="accent"
              disabled={!reason.trim() || !requestedDueAt}
              loading={createMutation.isPending}
              onClick={() => createMutation.mutate()}
            >
              {t('studentPhase9.extensionSubmitBtn')}
            </Button>
          </div>
        </div>
      </Dialog>
    </>
  );
}
