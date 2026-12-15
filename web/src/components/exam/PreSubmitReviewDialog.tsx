import { AlertTriangle, CheckCircle2, Flag, Send } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { cn } from '../../lib/cn';
import type { AttemptQuestionViewDto } from '../../lib/types';
import { Button, Checkbox, Dialog } from '../ui';
import { isQuestionAnswered } from './examAnswerHelpers';

interface PreSubmitReviewDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  questions: AttemptQuestionViewDto[];
  answers: Record<string, string[]>;
  textAnswers: Record<string, string>;
  flagged: Record<string, boolean>;
  answeredCount: number;
  unansweredCount: number;
  submitting: boolean;
  onJumpToQuestion: (index: number) => void;
  onConfirmSubmit: () => void;
}

export function PreSubmitReviewDialog({
  open,
  onOpenChange,
  questions,
  answers,
  textAnswers,
  flagged,
  answeredCount,
  unansweredCount,
  submitting,
  onJumpToQuestion,
  onConfirmSubmit,
}: PreSubmitReviewDialogProps) {
  const { t } = useTranslation();
  const [confirmed, setConfirmed] = useState(false);

  const flaggedCount = questions.filter((q) => flagged[q.questionId]).length;

  function handleClose(nextOpen: boolean) {
    if (!nextOpen) setConfirmed(false);
    onOpenChange(nextOpen);
  }

  return (
    <Dialog
      open={open}
      onOpenChange={handleClose}
      title={t('examPhase3.reviewBeforeSubmitTitle')}
      description={t('examPhase3.reviewBeforeSubmitDesc')}
      size="md"
    >
      <div className="space-y-4">
        {/* Summary Counters */}
        <div className="grid grid-cols-3 gap-2.5 text-center text-ds-xs tabular-nums">
          <div className="rounded-control border border-border bg-surface/60 p-2.5">
            <div className="text-ds-lg font-bold text-success">{answeredCount}</div>
            <div className="text-fg-secondary">{t('exams.take.legendAnswered')}</div>
          </div>
          <div className="rounded-control border border-border bg-surface/60 p-2.5">
            <div className={cn('text-ds-lg font-bold', unansweredCount > 0 ? 'text-danger' : 'text-fg')}>
              {unansweredCount}
            </div>
            <div className="text-fg-secondary">{t('exams.take.legendUnanswered')}</div>
          </div>
          <div className="rounded-control border border-border bg-surface/60 p-2.5">
            <div className={cn('text-ds-lg font-bold', flaggedCount > 0 ? 'text-warning' : 'text-fg')}>
              {flaggedCount}
            </div>
            <div className="text-fg-secondary">{t('exams.take.legendFlagged')}</div>
          </div>
        </div>

        {unansweredCount > 0 && (
          <div className="flex items-start gap-2 rounded-control border border-warning/40 bg-warning-bg/35 p-3 text-ds-xs text-fg">
            <AlertTriangle className="h-4 w-4 shrink-0 text-warning mt-0.5" aria-hidden="true" />
            <span>{t('examPhase3.unansweredWarning', { count: unansweredCount })}</span>
          </div>
        )}

        {/* Interactive Status Grid */}
        <div className="space-y-1.5">
          <div className="text-ds-xs font-medium text-fg-secondary">{t('examPhase3.clickQuestionToReturn')}</div>
          <div className="grid grid-cols-6 sm:grid-cols-8 gap-1.5 max-h-48 overflow-y-auto p-1">
            {questions.map((q, idx) => {
              const isAns = isQuestionAnswered(q, answers[q.questionId], textAnswers[q.questionId]);
              const isFlg = Boolean(flagged[q.questionId]);
              return (
                <button
                  key={q.questionId}
                  type="button"
                  onClick={() => {
                    handleClose(false);
                    onJumpToQuestion(idx);
                  }}
                  className={cn(
                    'relative flex h-9 items-center justify-center rounded-control border text-ds-xs font-medium tabular-nums transition-colors',
                    isAns
                      ? 'bg-primary text-primary-fg border-primary'
                      : 'bg-bg text-fg border-border hover:bg-surface-hover',
                    isFlg && !isAns && 'border-warning text-warning bg-warning-bg'
                  )}
                >
                  {q.order}
                  {isFlg && (
                    <Flag className="h-2.5 w-2.5 absolute right-1 top-1 text-warning" aria-hidden="true" />
                  )}
                </button>
              );
            })}
          </div>
        </div>

        {/* Two-step confirmation */}
        <div className="rounded-control border border-border-subtle bg-surface/40 p-3">
          <Checkbox
            checked={confirmed}
            onCheckedChange={setConfirmed}
            label={t('examPhase3.confirmFinalSubmitCheckbox')}
          />
        </div>

        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={() => handleClose(false)} disabled={submitting}>
            {t('common.cancel')}
          </Button>
          <Button
            variant="accent"
            loading={submitting}
            disabled={!confirmed}
            leftIcon={confirmed ? <Send className="h-4 w-4" /> : <CheckCircle2 className="h-4 w-4" />}
            onClick={onConfirmSubmit}
          >
            {t('exams.take.submitExam')}
          </Button>
        </div>
      </div>
    </Dialog>
  );
}
