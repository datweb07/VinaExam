import { ArrowDown, ArrowUp, GripVertical, Strikethrough, ZoomIn } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { cn } from '../../lib/cn';
import type { AttemptQuestionViewDto, QuestionType } from '../../lib/types';
import { Badge, Button, Dialog, IconButton, Input, Select, Textarea } from '../ui';
import {
  countWords,
  moveOrderItem,
  parseMatchingAnswer,
  parseOrderingAnswer,
  serializeMatchingAnswer,
  serializeOrderingAnswer,
} from './examAnswerHelpers';
import { MathText } from '../../components/math/MathText';

interface QuestionRendererProps {
  question: AttemptQuestionViewDto;
  selectedOptionIds: string[];
  textAnswer: string;
  struckOptions: Record<string, boolean>;
  onToggleStrike: (optionId: string) => void;
  onToggleOption: (questionId: string, optionId: string, type: QuestionType) => void;
  onTextAnswerChange: (questionId: string, value: string) => void;
  fontSizeClass: string;
}

export function QuestionRenderer({
  question,
  selectedOptionIds,
  textAnswer,
  struckOptions,
  onToggleStrike,
  onToggleOption,
  onTextAnswerChange,
  fontSizeClass,
}: QuestionRendererProps) {
  const { t } = useTranslation();
  const [zoomImageUrl, setZoomImageUrl] = useState<string | null>(null);
  const [dragIndex, setDragIndex] = useState<number | null>(null);

  const isChoice =
    question.type === 'SingleChoice' ||
    question.type === 'MultipleChoice' ||
    question.type === 'TrueFalse';

  const matchingPairs = question.type === 'Matching' ? parseMatchingAnswer(textAnswer) : {};
  const leftItems = question.matchingLeftItems ?? [];
  const rightItems = question.matchingRightItems ?? [];

  const orderingItems =
    question.type === 'Ordering'
      ? parseOrderingAnswer(textAnswer, question.orderingItems ?? [])
      : [];

  function handleMatchingChange(left: string, right: string) {
    const next = { ...matchingPairs };
    if (!right) {
      delete next[left];
    } else {
      next[left] = right;
    }
    onTextAnswerChange(question.questionId, serializeMatchingAnswer(next));
  }

  function handleMoveOrdering(fromIndex: number, toIndex: number) {
    const next = moveOrderItem(orderingItems, fromIndex, toIndex);
    onTextAnswerChange(question.questionId, serializeOrderingAnswer(next));
  }

  return (
    <div className="space-y-4">
      {/* Question prompt */}
      <div className={cn('leading-relaxed text-fg whitespace-pre-wrap break-words', fontSizeClass)}>
        <MathText>{question.content}</MathText>
      </div>

      {/* Question image with lightbox zoom */}
      {question.imageUrl && (
        <div className="relative inline-block max-w-full">
          <img
            src={question.imageUrl}
            alt={t('exams.take.questionNumber', { number: question.order })}
            className="max-h-72 rounded-control border border-border object-contain bg-bg cursor-zoom-in"
            onClick={() => setZoomImageUrl(question.imageUrl!)}
          />
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<ZoomIn className="h-3.5 w-3.5" />}
            onClick={() => setZoomImageUrl(question.imageUrl!)}
            className="mt-2"
          >
            {t('examPhase3.zoomImage')}
          </Button>
        </div>
      )}

      {/* 1-3: SingleChoice / MultipleChoice / TrueFalse */}
      {isChoice && (
        <div
          role={question.type === 'MultipleChoice' ? 'group' : 'radiogroup'}
          aria-label={t('exams.take.questionNumber', { number: question.order })}
          className="space-y-2.5"
        >
          {question.options.map((opt, idx) => {
            const checked = selectedOptionIds.includes(opt.optionId);
            const isStruck = Boolean(struckOptions[opt.optionId]);
            const letter = String.fromCharCode(65 + idx);
            return (
              <div key={opt.optionId} className="flex items-stretch gap-2">
                <button
                  type="button"
                  role={question.type === 'MultipleChoice' ? 'checkbox' : 'radio'}
                  aria-checked={checked}
                  onClick={() => onToggleOption(question.questionId, opt.optionId, question.type)}
                  className={cn(
                    'flex-1 flex items-start gap-3 rounded-card border p-3.5 text-left transition-colors',
                    checked
                      ? 'border-accent bg-accent-bg/50 text-fg'
                      : 'border-border bg-bg hover:bg-surface-hover text-fg',
                    isStruck && !checked && 'opacity-55'
                  )}
                >
                  <span
                    className={cn(
                      'mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-full border text-ds-xs font-semibold',
                      checked
                        ? 'border-accent bg-accent-solid text-accent-solid-fg'
                        : 'border-border-strong bg-surface text-fg-secondary'
                    )}
                  >
                    {letter}
                  </span>
                  <span className={cn('flex-1 break-words', fontSizeClass, isStruck && 'line-through')}>
                    <MathText>{opt.content}</MathText>
                  </span>
                </button>
                <IconButton
                  aria-label={t('examPhase3.strikeOption')}
                  title={t('examPhase3.strikeOption')}
                  onClick={() => onToggleStrike(opt.optionId)}
                  className={cn('self-center shrink-0', isStruck && 'text-accent bg-accent-bg')}
                >
                  <Strikethrough className="h-4 w-4" />
                </IconButton>
              </div>
            );
          })}
        </div>
      )}

      {/* 4: FillInTheBlank */}
      {question.type === 'FillInTheBlank' && (
        <div className="space-y-2 max-w-lg">
          <Input
            label={t('examPhase3.fillBlankLabel')}
            placeholder={t('examPhase3.fillBlankPlaceholder')}
            value={textAnswer}
            onChange={(e) => onTextAnswerChange(question.questionId, e.target.value)}
          />
          <p className="text-ds-xs text-fg-secondary">{t('examPhase3.fillBlankHint')}</p>
        </div>
      )}

      {/* 5: Essay */}
      {question.type === 'Essay' && (
        <div className="space-y-2">
          <Textarea
            label={t('examPhase3.essayLabel')}
            rows={8}
            placeholder={t('examPhase3.essayPlaceholder')}
            value={textAnswer}
            onChange={(e) => onTextAnswerChange(question.questionId, e.target.value)}
          />
          <div className="flex items-center justify-between text-ds-xs text-fg-secondary tabular-nums">
            <span>{t('examPhase3.essayAutoSaveHint')}</span>
            <Badge tone="neutral">{t('examPhase3.wordCount', { count: countWords(textAnswer) })}</Badge>
          </div>
        </div>
      )}

      {/* 6: Matching (accessible dropdown/pair selector for desktop, mobile, and keyboard) */}
      {question.type === 'Matching' && (
        <div className="space-y-3">
          <p className="text-ds-xs text-fg-secondary">{t('examPhase3.matchingInstruction')}</p>
          {leftItems.length === 0 ? (
            <Textarea
              label={t('examPhase3.fallbackAnswerLabel')}
              rows={4}
              value={textAnswer}
              onChange={(e) => onTextAnswerChange(question.questionId, e.target.value)}
            />
          ) : (
            <div className="space-y-2.5">
              {leftItems.map((left, idx) => (
                <div
                  key={`${left}-${idx}`}
                  className="grid gap-2 sm:grid-cols-[1fr_1fr] items-center rounded-control border border-border bg-surface/50 p-3"
                >
                  <div className={cn('font-medium text-fg break-words', fontSizeClass)}>
                    <span className="text-fg-secondary mr-1.5">{idx + 1}.</span>
                    {left}
                  </div>
                  <Select
                    aria-label={left}
                    value={matchingPairs[left] ?? ''}
                    onValueChange={(val) => handleMatchingChange(left, val)}
                    placeholder={t('examPhase3.selectMatchPlaceholder')}
                    options={rightItems.map((r) => ({ value: r, label: r }))}
                  />
                </div>
              ))}
            </div>
          )}
        </div>
      )}

      {/* 7: Ordering (drag-and-drop + keyboard/touch Up/Down buttons) */}
      {question.type === 'Ordering' && (
        <div className="space-y-3">
          <p className="text-ds-xs text-fg-secondary">{t('examPhase3.orderingInstruction')}</p>
          {orderingItems.length === 0 ? (
            <Textarea
              label={t('examPhase3.fallbackAnswerLabel')}
              rows={4}
              value={textAnswer}
              onChange={(e) => onTextAnswerChange(question.questionId, e.target.value)}
            />
          ) : (
            <ol className="space-y-2">
              {orderingItems.map((item, idx) => (
                <li
                  key={`${item}-${idx}`}
                  draggable
                  onDragStart={() => setDragIndex(idx)}
                  onDragOver={(e) => e.preventDefault()}
                  onDrop={() => {
                    if (dragIndex !== null && dragIndex !== idx) {
                      handleMoveOrdering(dragIndex, idx);
                    }
                    setDragIndex(null);
                  }}
                  onDragEnd={() => setDragIndex(null)}
                  className={cn(
                    'flex items-center justify-between gap-3 rounded-control border border-border bg-bg p-3 transition-colors',
                    dragIndex === idx && 'border-accent bg-accent-bg/40'
                  )}
                >
                  <div className="flex items-center gap-2.5 min-w-0 flex-1">
                    <GripVertical className="h-4 w-4 shrink-0 text-fg-secondary cursor-grab" aria-hidden="true" />
                    <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-surface text-ds-xs font-semibold text-fg-secondary tabular-nums">
                      {idx + 1}
                    </span>
                    <span className={cn('text-fg break-words', fontSizeClass)}>{item}</span>
                  </div>
                  <div className="flex items-center gap-1 shrink-0">
                    <IconButton
                      aria-label={t('examPhase3.moveUp')}
                      size="sm"
                      disabled={idx === 0}
                      onClick={() => handleMoveOrdering(idx, idx - 1)}
                    >
                      <ArrowUp className="h-4 w-4" />
                    </IconButton>
                    <IconButton
                      aria-label={t('examPhase3.moveDown')}
                      size="sm"
                      disabled={idx === orderingItems.length - 1}
                      onClick={() => handleMoveOrdering(idx, idx + 1)}
                    >
                      <ArrowDown className="h-4 w-4" />
                    </IconButton>
                  </div>
                </li>
              ))}
            </ol>
          )}
        </div>
      )}

      {/* Image Lightbox */}
      <Dialog
        open={Boolean(zoomImageUrl)}
        onOpenChange={(open) => !open && setZoomImageUrl(null)}
        title={t('examPhase3.zoomImage')}
        size="lg"
      >
        {zoomImageUrl && (
          <img
            src={zoomImageUrl}
            alt={t('examPhase3.zoomImage')}
            className="w-full max-h-[75vh] object-contain rounded-control bg-bg"
          />
        )}
      </Dialog>
    </div>
  );
}
