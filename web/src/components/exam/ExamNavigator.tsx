import { useTranslation } from 'react-i18next';
import { cn } from '../../lib/cn';
import type { AttemptQuestionViewDto } from '../../lib/types';
import { Progress } from '../ui';
import { isQuestionAnswered } from './examAnswerHelpers';

interface ExamNavigatorProps {
  questions: AttemptQuestionViewDto[];
  answers: Record<string, string[]>;
  textAnswers: Record<string, string>;
  flagged: Record<string, boolean>;
  currentIndex: number;
  answeredCount: number;
  onSelectIndex: (index: number) => void;
}

export function ExamNavigator({
  questions,
  answers,
  textAnswers,
  flagged,
  currentIndex,
  answeredCount,
  onSelectIndex,
}: ExamNavigatorProps) {
  const { t } = useTranslation();

  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between text-ds-xs">
        <span className="font-semibold text-fg">{t('exams.take.navigatorTitle')}</span>
        <span className="text-fg-secondary tabular-nums">
          {t('exams.take.answeredCount', { answered: answeredCount, total: questions.length })}
        </span>
      </div>

      <Progress value={answeredCount} max={Math.max(1, questions.length)} tone="default" />

      <div className="grid grid-cols-5 gap-2">
        {questions.map((q, idx) => {
          const isAnswered = isQuestionAnswered(q, answers[q.questionId], textAnswers[q.questionId]);
          const isFlagged = Boolean(flagged[q.questionId]);
          const isCurrent = idx === currentIndex;

          return (
            <button
              key={q.questionId}
              type="button"
              onClick={() => onSelectIndex(idx)}
              aria-label={t('exams.take.questionNumber', { number: q.order })}
              aria-current={isCurrent ? 'step' : undefined}
              className={cn(
                'relative flex h-9 items-center justify-center rounded-control border text-ds-xs font-medium tabular-nums transition-colors',
                isAnswered
                  ? 'bg-primary text-primary-fg border-primary'
                  : 'bg-bg text-fg border-border hover:bg-surface-hover',
                isCurrent && 'ring-2 ring-accent ring-offset-1 ring-offset-bg',
                isFlagged && !isAnswered && 'border-warning text-warning bg-warning-bg'
              )}
            >
              {q.order}
              {isFlagged && (
                <span
                  className="absolute -right-1 -top-1 h-2.5 w-2.5 rounded-full bg-warning border border-bg"
                  aria-hidden="true"
                />
              )}
            </button>
          );
        })}
      </div>

      <div className="flex flex-wrap gap-3 pt-2 border-t border-border-subtle text-ds-xs text-fg-secondary">
        <span className="inline-flex items-center gap-1.5">
          <span className="h-3 w-3 rounded border border-border bg-bg" />
          {t('exams.take.legendUnanswered')}
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="h-3 w-3 rounded bg-primary" />
          {t('exams.take.legendAnswered')}
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="h-3 w-3 rounded-full bg-warning" />
          {t('exams.take.legendFlagged')}
        </span>
      </div>
    </div>
  );
}
