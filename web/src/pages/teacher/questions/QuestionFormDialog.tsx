import { Plus } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Dialog, Input, Select, Textarea } from '../../../components/ui';
import { extractErrorMessage } from '../../../lib/api';
import type { Difficulty, QuestionDto, QuestionType, SubjectDto } from '../../../lib/types';
import { createDefaultOptions, type OptionDraft, type SaveQuestionPayload } from './types';

interface QuestionFormDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  editingQuestion: QuestionDto | null;
  activeSubject: SubjectDto | undefined;
  isSaving: boolean;
  onSave: (payload: SaveQuestionPayload) => Promise<void>;
}

export function QuestionFormDialog({
  open,
  onOpenChange,
  editingQuestion,
  activeSubject,
  isSaving,
  onSave,
}: QuestionFormDialogProps) {
  const { t } = useTranslation();

  const [qTopicId, setQTopicId] = useState('');
  const [qDifficulty, setQDifficulty] = useState<Difficulty>('Easy');
  const [qType, setQType] = useState<QuestionType>('SingleChoice');
  const [qContent, setQContent] = useState('');
  const [qExplanation, setQExplanation] = useState('');
  const [qTags, setQTags] = useState('');
  const [qOptions, setQOptions] = useState<OptionDraft[]>(createDefaultOptions);
  const [qError, setQError] = useState<string | null>(null);

  useEffect(() => {
    if (!open) return;
    if (editingQuestion) {
      setQTopicId(editingQuestion.topicId);
      setQDifficulty(editingQuestion.difficulty);
      setQType(editingQuestion.type);
      setQContent(editingQuestion.content);
      setQExplanation(editingQuestion.explanation ?? '');
      setQTags((editingQuestion.tags ?? []).join(', '));
      setQOptions(
        editingQuestion.options.map((o) => ({ content: o.content, isCorrect: o.isCorrect }))
      );
      setQError(null);
    } else {
      setQTopicId(activeSubject?.topics[0]?.id ?? '');
      setQDifficulty('Easy');
      setQType('SingleChoice');
      setQContent('');
      setQExplanation('');
      setQTags('');
      setQOptions(createDefaultOptions());
      setQError(null);
    }
  }, [open, editingQuestion, activeSubject]);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setQError(null);
    try {
      await onSave({
        editingQuestion,
        subjectId: activeSubject?.id,
        topicId: qTopicId || activeSubject?.topics[0]?.id,
        difficulty: qDifficulty,
        type: qType,
        content: qContent,
        explanation: qExplanation,
        tags: qTags,
        options: qOptions,
      });
      onOpenChange(false);
    } catch (err) {
      setQError(extractErrorMessage(err));
    }
  }

  return (
    <Dialog
      open={open}
      onOpenChange={onOpenChange}
      title={editingQuestion ? t('questions.editQuestion') : t('questions.addQuestion')}
      size="lg"
    >
      <form onSubmit={(e) => void handleSubmit(e)} className="space-y-4">
        <div className="grid gap-3 sm:grid-cols-3">
          <Select
            label={t('exams.teacher.topic')}
            value={qTopicId || activeSubject?.topics[0]?.id || ''}
            onValueChange={setQTopicId}
            options={(activeSubject?.topics ?? []).map((tp) => ({ value: tp.id, label: tp.name }))}
          />
          <Select
            label={t('exams.teacher.difficulty')}
            value={qDifficulty}
            onValueChange={(v) => setQDifficulty(v as Difficulty)}
            options={[
              { value: 'Easy', label: t('difficulty.Easy') },
              { value: 'Medium', label: t('difficulty.Medium') },
              { value: 'Hard', label: t('difficulty.Hard') },
            ]}
          />
          <Select
            label={t('questions.type')}
            value={qType}
            onValueChange={(v) => {
              const nextType = v as QuestionType;
              setQType(nextType);
              if (nextType === 'TrueFalse') {
                setQOptions([
                  { content: 'True', isCorrect: true },
                  { content: 'False', isCorrect: false },
                ]);
              } else if (nextType === 'SingleChoice') {
                const firstCorrect = Math.max(0, qOptions.findIndex((o) => o.isCorrect));
                setQOptions((prev) => prev.map((o, i) => ({ ...o, isCorrect: i === firstCorrect })));
              }
            }}
            options={[
              { value: 'SingleChoice', label: t('questionType.SingleChoice') },
              { value: 'MultipleChoice', label: t('questionType.MultipleChoice') },
              { value: 'TrueFalse', label: t('questionType.TrueFalse') },
              { value: 'FillInTheBlank', label: t('questionType.FillInTheBlank') },
              { value: 'Essay', label: t('questionType.Essay') },
              { value: 'Matching', label: t('questionType.Matching') },
              { value: 'Ordering', label: t('questionType.Ordering') },
            ]}
          />
        </div>

        <Textarea
          label={t('questions.content')}
          required
          rows={3}
          placeholder={t('questions.contentPlaceholder')}
          value={qContent}
          onChange={(e) => setQContent(e.target.value)}
        />

        <div className="space-y-2">
          <div className="flex items-center justify-between">
            <span className="text-ds-sm font-medium text-fg">{t('questions.options')}</span>
            {qOptions.length < 6 && (
              <Button
                variant="text"
                size="sm"
                leftIcon={<Plus className="h-3.5 w-3.5" />}
                onClick={() => setQOptions((prev) => [...prev, { content: '', isCorrect: false }])}
              >
                {t('questions.addOption')}
              </Button>
            )}
          </div>
          <div className="space-y-2">
            {qOptions.map((opt, idx) => (
              <div key={idx} className="flex items-center gap-2.5">
                <input
                  type={qType === 'SingleChoice' ? 'radio' : 'checkbox'}
                  name="correctOption"
                  checked={opt.isCorrect}
                  onChange={() => {
                    setQOptions((prev) =>
                      prev.map((item, i) =>
                        qType === 'SingleChoice'
                          ? { ...item, isCorrect: i === idx }
                          : i === idx
                            ? { ...item, isCorrect: !item.isCorrect }
                            : item
                      )
                    );
                  }}
                  className="h-4 w-4 accent-[var(--primary)] shrink-0"
                />
                <div className="flex-1">
                  <Input
                    required={idx < 2}
                    placeholder={t('questions.optionPlaceholder', {
                      label: String.fromCharCode(65 + idx),
                    })}
                    value={opt.content}
                    onChange={(e) =>
                      setQOptions((prev) =>
                        prev.map((item, i) => (i === idx ? { ...item, content: e.target.value } : item))
                      )
                    }
                  />
                </div>
              </div>
            ))}
          </div>
        </div>

        <Input
          label={t('questions.tags')}
          placeholder={t('questions.tagsPlaceholder')}
          value={qTags}
          onChange={(e) => setQTags(e.target.value)}
        />

        <Textarea
          label={t('questions.explanation')}
          rows={2}
          placeholder={t('questions.explanationPlaceholder')}
          value={qExplanation}
          onChange={(e) => setQExplanation(e.target.value)}
        />

        {qError && (
          <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">
            {qError}
          </div>
        )}

        <div className="flex justify-end gap-2 pt-2">
          <Button variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={isSaving}>
            {t('common.save')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
