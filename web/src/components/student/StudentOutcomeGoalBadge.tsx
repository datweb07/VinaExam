import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Target, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Dialog, Input, Textarea, useToast } from '../ui';
import { api, extractErrorMessage } from '../../lib/api';
import type { StudentOutcomeGoalDto } from '../../lib/types';

interface Props {
  outcomeId: string;
  outcomeCode: string;
  outcomeTitle: string;
  currentPercent?: number | null;
  goal?: StudentOutcomeGoalDto;
}

export function StudentOutcomeGoalBadge({
  outcomeId,
  outcomeCode,
  outcomeTitle,
  currentPercent,
  goal,
}: Props) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [open, setOpen] = useState(false);
  const [targetPercent, setTargetPercent] = useState(String(goal?.targetPercent ?? 80));
  const [targetDate, setTargetDate] = useState(goal?.targetDate ?? '');
  const [personalPlan, setPersonalPlan] = useState(goal?.personalPlan ?? '');

  const openModal = () => {
    setTargetPercent(String(goal?.targetPercent ?? 80));
    setTargetDate(goal?.targetDate ?? '');
    setPersonalPlan(goal?.personalPlan ?? '');
    setOpen(true);
  };

  const saveMutation = useMutation({
    mutationFn: async () =>
      (
        await api.put<StudentOutcomeGoalDto>(`/students/me/learning-outcome-goals/${outcomeId}`, {
          targetPercent: Math.min(100, Math.max(1, Number(targetPercent) || 80)),
          targetDate: targetDate.trim() || null,
          personalPlan: personalPlan.trim() || null,
        })
      ).data,
    onSuccess: () => {
      setOpen(false);
      void queryClient.invalidateQueries({ queryKey: ['student-outcome-goals'] });
      toast({ tone: 'success', title: t('studentPhase9.cloGoalSaved') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: async () => {
      await api.delete(`/students/me/learning-outcome-goals/${outcomeId}`);
    },
    onSuccess: () => {
      setOpen(false);
      void queryClient.invalidateQueries({ queryKey: ['student-outcome-goals'] });
      toast({ tone: 'success', title: t('studentPhase9.cloGoalDeleted') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const reached = goal && typeof currentPercent === 'number' && currentPercent >= goal.targetPercent;

  return (
    <>
      <div className="flex flex-wrap items-center gap-2 mt-2">
        {goal ? (
          <Badge tone={reached ? 'success' : 'info'}>
            <Target className="mr-1 h-3 w-3" aria-hidden="true" />
            {t('studentPhase9.cloGoalSummary', { target: goal.targetPercent })}
            {goal.targetDate ? ` · ${goal.targetDate}` : ''}
          </Badge>
        ) : null}
        <Button size="sm" variant="text" onClick={openModal}>
          {goal ? t('studentPhase9.cloGoalEditBtn') : t('studentPhase9.cloGoalSetBtn')}
        </Button>
      </div>

      {goal?.personalPlan && (
        <p className="text-ds-xs text-fg-tertiary mt-1">
          {t('studentPhase9.cloGoalPlanPrefix')}: {goal.personalPlan}
        </p>
      )}

      <Dialog
        open={open}
        onOpenChange={setOpen}
        title={`${t('studentPhase9.cloGoalDialogTitle')} (${outcomeCode})`}
      >
        <div className="space-y-3">
          <p className="text-ds-xs text-fg-secondary">{outcomeTitle}</p>
          <Input
            label={t('studentPhase9.cloGoalTargetPercentLabel')}
            type="number"
            min={1}
            max={100}
            value={targetPercent}
            onChange={(e) => setTargetPercent(e.target.value)}
          />
          <Input
            label={t('studentPhase9.cloGoalTargetDateLabel')}
            type="date"
            value={targetDate}
            onChange={(e) => setTargetDate(e.target.value)}
          />
          <Textarea
            label={t('studentPhase9.cloGoalPlanLabel')}
            placeholder={t('studentPhase9.cloGoalPlanPlaceholder')}
            rows={3}
            maxLength={500}
            value={personalPlan}
            onChange={(e) => setPersonalPlan(e.target.value)}
          />
          <div className="flex items-center justify-between gap-2 pt-2">
            {goal ? (
              <Button
                size="sm"
                variant="text"
                leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                loading={deleteMutation.isPending}
                onClick={() => deleteMutation.mutate()}
              >
                {t('common.delete')}
              </Button>
            ) : (
              <span />
            )}
            <div className="flex items-center gap-2">
              <Button variant="secondary" onClick={() => setOpen(false)}>
                {t('common.cancel')}
              </Button>
              <Button
                variant="accent"
                loading={saveMutation.isPending}
                onClick={() => saveMutation.mutate()}
              >
                {t('common.save')}
              </Button>
            </div>
          </div>
        </div>
      </Dialog>
    </>
  );
}
