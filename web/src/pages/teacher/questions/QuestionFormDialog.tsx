import { AlertTriangle, Plus, Search } from 'lucide-react';
import { FormEvent, useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Dialog, Input, Select, Switch, Textarea } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { Difficulty, QuestionType, SubjectDto } from '../../../lib/types';
import {
  createDefaultOptions,
  type DuplicateCandidateDto,
  type OptionDraft,
  type Phase5QuestionDto,
  type QuestionFolderDto,
  type QuestionShareScope,
  type SaveQuestionPayload,
} from './types';
import { MathText } from '../../../components/math/MathText';
import { splitMath } from '../../../lib/math';

const NO_FOLDER_VALUE = '__none__';

interface QuestionFormDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  editingQuestion: Phase5QuestionDto | null;
  activeSubject: SubjectDto | undefined;
  folders: QuestionFolderDto[];
  isSaving: boolean;
  onSave: (payload: SaveQuestionPayload) => Promise<void>;
}

export function QuestionFormDialog({
  open,
  onOpenChange,
  editingQuestion,
  activeSubject,
  folders,
  isSaving,
  onSave,
}: QuestionFormDialogProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isEn = locale === 'en';

  const [qTopicId, setQTopicId] = useState('');
  const [qDifficulty, setQDifficulty] = useState<Difficulty>('Easy');
  const [qType, setQType] = useState<QuestionType>('SingleChoice');
  const [qContent, setQContent] = useState('');
  const [qExplanation, setQExplanation] = useState('');
  const [qTags, setQTags] = useState('');
  const [qOptions, setQOptions] = useState<OptionDraft[]>(createDefaultOptions);
  const [qShareScope, setQShareScope] = useState<QuestionShareScope>('Private');
  const [qFolderId, setQFolderId] = useState<string>(NO_FOLDER_VALUE);
  const [qIsPracticeEligible, setQIsPracticeEligible] = useState(false);
  const [qAudioUrl, setQAudioUrl] = useState('');
  const [qMaxAudioPlays, setQMaxAudioPlays] = useState(2);
  const [qError, setQError] = useState<string | null>(null);

  const [duplicates, setDuplicates] = useState<DuplicateCandidateDto[]>([]);
  const [checkingDuplicates, setCheckingDuplicates] = useState(false);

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
      setQShareScope(editingQuestion.shareScope ?? 'Tenant');
      setQFolderId(editingQuestion.folderId ?? NO_FOLDER_VALUE);
      setQIsPracticeEligible(Boolean(editingQuestion.isPracticeEligible));
      setQAudioUrl(editingQuestion.audioUrl ?? '');
      setQMaxAudioPlays(editingQuestion.maxAudioPlays ?? 2);
      setQError(null);
      setDuplicates([]);
    } else {
      setQTopicId(activeSubject?.topics[0]?.id ?? '');
      setQDifficulty('Easy');
      setQType('SingleChoice');
      setQContent('');
      setQExplanation('');
      setQTags('');
      setQOptions(createDefaultOptions());
      setQShareScope('Private'); // ADR-054 default
      setQFolderId(NO_FOLDER_VALUE);
      setQIsPracticeEligible(false);
      setQAudioUrl('');
      setQMaxAudioPlays(2); // ADR-055 default
      setQError(null);
      setDuplicates([]);
    }
  }, [open, editingQuestion, activeSubject]);

  const runDuplicateCheck = useCallback(
    async (contentText: string) => {
      if (!activeSubject?.id || contentText.trim().length < 8) {
        setDuplicates([]);
        return;
      }
      setCheckingDuplicates(true);
      try {
        const { data } = await api.post<DuplicateCandidateDto[]>('/questions/check-duplicates', {
          subjectId: activeSubject.id,
          content: contentText.trim(),
        });
        setDuplicates(data);
      } catch {
        // Non-blocking live check
      } finally {
        setCheckingDuplicates(false);
      }
    },
    [activeSubject?.id]
  );

  // Debounced live duplicate check while creating a new question
  useEffect(() => {
    if (!open || editingQuestion || !activeSubject?.id) {
      setDuplicates([]);
      return;
    }
    if (qContent.trim().length < 8) {
      setDuplicates([]);
      return;
    }
    const timer = window.setTimeout(() => {
      void runDuplicateCheck(qContent);
    }, 550);
    return () => window.clearTimeout(timer);
  }, [open, editingQuestion, activeSubject?.id, qContent, runDuplicateCheck]);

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
        isPracticeEligible: qIsPracticeEligible,
        folderId: qFolderId === NO_FOLDER_VALUE ? null : qFolderId,
        shareScope: qShareScope,
        audioUrl: qAudioUrl,
        maxAudioPlays: qMaxAudioPlays,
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

        {/* Phase 5: ShareScope & Folder */}
        <div className="grid gap-3 sm:grid-cols-2">
          <Select
            label={isEn ? 'Share Scope' : 'Phạm vi chia sẻ'}
            value={qShareScope}
            onValueChange={(v) => setQShareScope(v as QuestionShareScope)}
            options={[
              { value: 'Private', label: isEn ? 'Private (only me)' : 'Riêng tư (chỉ mình tôi)' },
              { value: 'Subject', label: isEn ? 'Subject team' : 'Tổ bộ môn' },
              { value: 'Tenant', label: isEn ? 'Whole school / Tenant' : 'Toàn trường' },
            ]}
          />
          <Select
            label={isEn ? 'Folder' : 'Thư mục'}
            value={qFolderId}
            onValueChange={setQFolderId}
            options={[
              { value: NO_FOLDER_VALUE, label: isEn ? '- No folder -' : '- Không chọn thư mục -' },
              ...folders.map((f) => ({ value: f.id, label: f.name })),
            ]}
          />
        </div>

        <div className="space-y-2">
          <div className="flex items-end justify-between gap-2">
            <span className="text-ds-sm font-medium text-fg">
              {t('questions.content')}
              <span className="text-danger ml-0.5" aria-hidden="true">*</span>
            </span>
            {!editingQuestion && (
              <Button
                type="button"
                variant="text"
                size="sm"
                leftIcon={<Search className="h-3.5 w-3.5" />}
                loading={checkingDuplicates}
                disabled={qContent.trim().length < 8}
                onClick={() => void runDuplicateCheck(qContent)}
              >
                {isEn ? 'Check duplicates' : 'Kiểm tra trùng lặp'}
              </Button>
            )}
          </div>
          <Textarea
            required
            rows={3}
            placeholder={t('questions.contentPlaceholder')}
            value={qContent}
            onChange={(e) => setQContent(e.target.value)}
          />
          <p className="text-ds-xs text-fg-secondary">{t('exams.mathHint')}</p>
          {splitMath(qContent).some((part) => part.kind !== 'text') && (
            <div className="whitespace-pre-wrap rounded-control border border-border bg-surface px-3 py-2 text-ds-sm text-fg">
              <MathText>{qContent}</MathText>
            </div>
          )}
        </div>

        {!editingQuestion && duplicates.length > 0 && (
          <div
            role="status"
            className="rounded-control border border-warning bg-warning-bg px-3.5 py-2.5 space-y-2"
          >
            <div className="flex items-center gap-2 text-ds-xs font-semibold text-warning">
              <AlertTriangle className="h-4 w-4 shrink-0" aria-hidden="true" />
              <span>
                {isEn
                  ? `Potential duplicate question(s) found (${duplicates.length})`
                  : `Phát hiện ${duplicates.length} câu hỏi có nội dung tương tự`}
              </span>
            </div>
            <ul className="space-y-1.5 text-ds-xs text-fg">
              {duplicates.map((dup) => (
                <li
                  key={dup.questionId}
                  className="flex items-start justify-between gap-2 rounded bg-bg/70 px-2.5 py-1.5"
                >
                  <span className="line-clamp-2">{dup.content}</span>
                  <div className="flex items-center gap-1 shrink-0">
                    <Badge tone="neutral">{t(`difficulty.${dup.difficulty}`)}</Badge>
                    <Badge tone="info">{dup.approvalStatus}</Badge>
                  </div>
                </li>
              ))}
            </ul>
          </div>
        )}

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

        {/* Phase 5: Audio URL + MaxAudioPlays (ADR-055) */}
        <div className="grid gap-3 sm:grid-cols-3">
          <div className="sm:col-span-2">
            <Input
              label={isEn ? 'Audio URL (optional)' : 'Liên kết Audio (tùy chọn)'}
              placeholder="https://..."
              value={qAudioUrl}
              onChange={(e) => setQAudioUrl(e.target.value)}
            />
          </div>
          <Input
            label={isEn ? 'Max Audio Plays (1–10)' : 'Số lần nghe tối đa (1–10)'}
            type="number"
            min={1}
            max={10}
            value={String(qMaxAudioPlays)}
            onChange={(e) => {
              const parsed = Number(e.target.value);
              setQMaxAudioPlays(Number.isNaN(parsed) ? 2 : Math.min(10, Math.max(1, parsed)));
            }}
          />
        </div>

        {/* Phase 5: Practice Eligible switch */}
        <div className="rounded-control border border-border-subtle bg-surface px-3.5 py-2.5">
          <Switch
            checked={qIsPracticeEligible}
            onCheckedChange={setQIsPracticeEligible}
            label={isEn ? 'Eligible for Student Practice' : 'Cho phép học sinh tự luyện tập'}
            description={
              isEn
                ? 'Allow this question to appear in student self-practice sessions.'
                : 'Cho phép câu hỏi này xuất hiện trong ngân hàng tự luyện tập của học sinh.'
            }
          />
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
