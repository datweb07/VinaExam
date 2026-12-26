import {
  AlertTriangle,
  CheckCircle2,
  Edit3,
  Eye,
  EyeOff,
  Folder,
  Headphones,
  Lock,
  Sparkles,
  Trash2,
} from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  CardSkeleton,
  Dialog,
  IconButton,
  Input,
  Select,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import type {
  Phase5QuestionDto,
  QuestionFolderDto,
  QuestionReviewCandidateDto,
  QuestionShareScope,
  UpsertFolderPayload,
} from './types';
import { MathText } from '../../../components/math/MathText';

function shareScopeLabel(scope: QuestionShareScope | undefined, isEn: boolean): string {
  switch (scope) {
    case 'Private':
      return isEn ? 'Private' : 'Riêng tư';
    case 'Subject':
      return isEn ? 'Subject' : 'Tổ bộ môn';
    case 'Tenant':
    default:
      return isEn ? 'School / Tenant' : 'Toàn trường';
  }
}

interface QuestionFoldersDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  isLoading: boolean;
  isSaving: boolean;
  isDeleting: boolean;
  subjectId: string | undefined;
  folders: QuestionFolderDto[];
  onSaveFolder: (payload: UpsertFolderPayload) => Promise<void>;
  onDeleteFolder: (folderId: string) => Promise<void>;
}

export function QuestionFoldersDialog({
  open,
  onOpenChange,
  isLoading,
  isSaving,
  isDeleting,
  subjectId,
  folders,
  onSaveFolder,
  onDeleteFolder,
}: QuestionFoldersDialogProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isEn = locale === 'en';

  const [editingFolderId, setEditingFolderId] = useState<string | null>(null);
  const [name, setName] = useState('');
  const [shareScope, setShareScope] = useState<QuestionShareScope>('Private');

  useEffect(() => {
    if (!open) {
      setEditingFolderId(null);
      setName('');
      setShareScope('Private');
    }
  }, [open]);

  function startEdit(folder: QuestionFolderDto) {
    setEditingFolderId(folder.id);
    setName(folder.name);
    setShareScope(folder.shareScope);
  }

  function resetForm() {
    setEditingFolderId(null);
    setName('');
    setShareScope('Private');
  }

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (!name.trim()) return;
    try {
      await onSaveFolder({
        folderId: editingFolderId,
        name: name.trim(),
        subjectId: subjectId ?? null,
        shareScope,
      });
      resetForm();
    } catch {
      // Error toast handled by mutation
    }
  }

  return (
    <Dialog
      open={open}
      onOpenChange={onOpenChange}
      title={isEn ? 'Manage Question Folders' : 'Quản lý thư mục câu hỏi'}
      size="lg"
    >
      <div className="space-y-4">
        <form
          onSubmit={(e) => void handleSubmit(e)}
          className="space-y-3 border-b border-border-subtle pb-4"
        >
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={isEn ? 'Folder Name' : 'Tên thư mục'}
              required
              placeholder={isEn ? 'e.g. Midterm Review, Chapter 1' : 'VD: Ôn tập giữa kỳ, Chương 1'}
              value={name}
              onChange={(e) => setName(e.target.value)}
            />
            <Select
              label={isEn ? 'Share Scope' : 'Phạm vi chia sẻ'}
              value={shareScope}
              onValueChange={(v) => setShareScope(v as QuestionShareScope)}
              options={[
                { value: 'Private', label: shareScopeLabel('Private', isEn) },
                { value: 'Subject', label: shareScopeLabel('Subject', isEn) },
                { value: 'Tenant', label: shareScopeLabel('Tenant', isEn) },
              ]}
            />
          </div>
          <div className="flex justify-end gap-2">
            {editingFolderId && (
              <Button variant="secondary" size="sm" onClick={resetForm}>
                {t('common.cancel')}
              </Button>
            )}
            <Button type="submit" size="sm" loading={isSaving}>
              {editingFolderId
                ? t('common.save')
                : isEn
                  ? 'Create Folder'
                  : 'Tạo thư mục'}
            </Button>
          </div>
        </form>

        {isLoading ? (
          <CardSkeleton rows={2} />
        ) : folders.length === 0 ? (
          <p className="text-ds-sm text-fg-secondary">
            {isEn
              ? 'No folders in this subject yet. Create one above to organize your questions.'
              : 'Chưa có thư mục nào cho môn học này. Hãy tạo thư mục mới ở trên để phân loại câu hỏi.'}
          </p>
        ) : (
          <div className="space-y-2 max-h-72 overflow-y-auto">
            {folders.map((f) => (
              <div
                key={f.id}
                className="flex items-center justify-between gap-3 rounded-control border border-border p-3"
              >
                <div className="min-w-0 flex items-center gap-2.5">
                  <Folder className="h-4 w-4 shrink-0 text-fg-secondary" aria-hidden="true" />
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="text-ds-sm font-medium text-fg truncate">{f.name}</span>
                      <Badge tone={f.shareScope === 'Private' ? 'neutral' : f.shareScope === 'Subject' ? 'info' : 'success'}>
                        {shareScopeLabel(f.shareScope, isEn)}
                      </Badge>
                      <Badge tone="neutral">
                        {isEn ? `${f.questionCount} questions` : `${f.questionCount} câu`}
                      </Badge>
                    </div>
                  </div>
                </div>
                <div className="flex items-center gap-1 shrink-0">
                  <IconButton
                    aria-label={isEn ? 'Edit folder' : 'Sửa thư mục'}
                    size="sm"
                    onClick={() => startEdit(f)}
                  >
                    <Edit3 className="h-4 w-4" />
                  </IconButton>
                  <IconButton
                    aria-label={isEn ? 'Delete folder' : 'Xóa thư mục'}
                    size="sm"
                    variant="danger"
                    disabled={isDeleting}
                    onClick={() => {
                      if (
                        window.confirm(
                          isEn
                            ? `Delete folder "${f.name}"? Questions inside will be kept unfiled.`
                            : `Xóa thư mục "${f.name}"? Các câu hỏi bên trong sẽ được giữ nguyên.`
                        )
                      ) {
                        void onDeleteFolder(f.id);
                      }
                    }}
                  >
                    <Trash2 className="h-4 w-4" />
                  </IconButton>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </Dialog>
  );
}

interface StudentPreviewDialogProps {
  question: Phase5QuestionDto | null;
  onClose: () => void;
}

export function StudentPreviewDialog({ question, onClose }: StudentPreviewDialogProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isEn = locale === 'en';

  const [selectedOptionIds, setSelectedOptionIds] = useState<string[]>([]);
  const [revealAnswer, setRevealAnswer] = useState(false);

  useEffect(() => {
    setSelectedOptionIds([]);
    setRevealAnswer(false);
  }, [question?.id]);

  if (!question) return null;

  const isMulti = question.type === 'MultipleChoice';

  function toggleOption(optionId: string) {
    if (isMulti) {
      setSelectedOptionIds((prev) =>
        prev.includes(optionId) ? prev.filter((id) => id !== optionId) : [...prev, optionId]
      );
    } else {
      setSelectedOptionIds([optionId]);
    }
  }

  return (
    <Dialog
      open={Boolean(question)}
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
      title={isEn ? 'Student View Preview' : 'Xem trước giao diện học sinh'}
      size="lg"
    >
      <div className="space-y-4">
        <div className="flex flex-wrap items-center gap-2">
          <Badge tone="info">{question.topicName}</Badge>
          <Badge
            tone={
              question.difficulty === 'Hard'
                ? 'danger'
                : question.difficulty === 'Medium'
                  ? 'warning'
                  : 'success'
            }
          >
            {t(`difficulty.${question.difficulty}`)}
          </Badge>
          <Badge tone="neutral">{t(`questionType.${question.type}`)}</Badge>
          {question.passageTitle && <Badge tone="info">{question.passageTitle}</Badge>}
        </div>

        <div className="rounded-control border border-border bg-surface p-4 space-y-3">
          <p className="text-ds-md font-medium text-fg whitespace-pre-wrap"><MathText>{question.content}</MathText></p>

          {question.imageUrl && (
            <img
              src={question.imageUrl}
              alt="Question visual"
              className="max-h-56 rounded-control border border-border object-contain"
            />
          )}

          {question.audioUrl && (
            <div className="space-y-1.5 pt-1">
              <div className="flex items-center gap-1.5 text-ds-xs text-fg-secondary">
                <Headphones className="h-3.5 w-3.5" aria-hidden="true" />
                <span>
                  {isEn
                    ? `Listening audio (max ${question.maxAudioPlays ?? 2} plays)`
                    : `Audio bài nghe (tối đa ${question.maxAudioPlays ?? 2} lần phát)`}
                </span>
              </div>
              <audio controls src={question.audioUrl} className="w-full max-w-md h-9" />
            </div>
          )}
        </div>

        {question.type === 'Essay' ? (
          <div className="rounded-control border border-dashed border-border p-3 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Students will see a rich text / essay answer box here.'
              : 'Học sinh sẽ thấy khung nhập bài tự luận tại đây.'}
          </div>
        ) : question.type === 'FillInTheBlank' ? (
          <div className="space-y-2">
            <Input
              placeholder={isEn ? 'Student types answer here...' : 'Học sinh nhập đáp án tại đây...'}
              disabled
            />
            {revealAnswer && question.options.length > 0 && (
              <div className="rounded-control bg-success-bg px-3 py-2 text-ds-xs text-success">
                <strong>{isEn ? 'Accepted answers:' : 'Đáp án chấp nhận:'} </strong>
                {question.options.map((o) => o.content).join(' / ')}
              </div>
            )}
          </div>
        ) : (
          <div className="space-y-2">
            {question.options.map((opt, idx) => {
              const isSelected = selectedOptionIds.includes(opt.id);
              const showCorrect = revealAnswer && opt.isCorrect;
              const showWrongSelected = revealAnswer && isSelected && !opt.isCorrect;

              return (
                <button
                  key={opt.id}
                  type="button"
                  onClick={() => toggleOption(opt.id)}
                  className={`w-full flex items-center justify-between gap-3 rounded-control border px-3.5 py-2.5 text-left text-ds-sm transition-colors ${
                    showCorrect
                      ? 'border-success bg-success-bg text-success font-medium'
                      : showWrongSelected
                        ? 'border-danger bg-danger-bg text-danger'
                        : isSelected
                          ? 'border-accent bg-accent/10 text-fg font-medium'
                          : 'border-border bg-bg text-fg hover:bg-surface-hover'
                  }`}
                >
                  <span className="flex items-center gap-2.5">
                    <span className="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-full border border-current text-ds-xs font-semibold">
                      {String.fromCharCode(65 + idx)}
                    </span>
                    <span><MathText>{opt.content}</MathText></span>
                  </span>
                  {showCorrect && <CheckCircle2 className="h-4 w-4 shrink-0" aria-hidden="true" />}
                </button>
              );
            })}
          </div>
        )}

        {revealAnswer && question.explanation && (
          <div className="rounded-control bg-surface border border-border-subtle px-3.5 py-2.5 text-ds-xs text-fg-secondary">
            <strong className="text-fg">{t('questions.explanation')}: </strong>
            <MathText>{question.explanation}</MathText>
          </div>
        )}

        <div className="flex items-center justify-between gap-2 pt-2 border-t border-border-subtle">
          <Button
            variant="secondary"
            size="sm"
            leftIcon={revealAnswer ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
            onClick={() => setRevealAnswer((v) => !v)}
          >
            {revealAnswer
              ? isEn
                ? 'Hide Answer'
                : 'Ẩn đáp án'
              : isEn
                ? 'Reveal Answer'
                : 'Hiện đáp án'}
          </Button>
          <Button variant="primary" size="sm" onClick={onClose}>
            {t('common.close')}
          </Button>
        </div>
      </div>
    </Dialog>
  );
}

interface QuestionReviewCandidatesDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  hasItemAnalysis: boolean;
  isLoading: boolean;
  candidates: QuestionReviewCandidateDto[];
}

export function QuestionReviewCandidatesDialog({
  open,
  onOpenChange,
  hasItemAnalysis,
  isLoading,
  candidates,
}: QuestionReviewCandidatesDialogProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isEn = locale === 'en';

  return (
    <Dialog
      open={open}
      onOpenChange={onOpenChange}
      title={isEn ? 'Needs Review (Item Quality)' : 'Câu cần xem lại (Chất lượng câu hỏi)'}
      size="lg"
    >
      {!hasItemAnalysis ? (
        <div className="rounded-control border border-border bg-surface p-5 space-y-3 text-center">
          <div className="mx-auto inline-flex h-10 w-10 items-center justify-center rounded-full bg-warning-bg text-warning">
            <Lock className="h-5 w-5" aria-hidden="true" />
          </div>
          <div className="space-y-1">
            <div className="flex items-center justify-center gap-1.5">
              <Sparkles className="h-4 w-4 text-accent" aria-hidden="true" />
              <h3 className="text-ds-md font-semibold text-fg">
                {isEn ? 'Pro Feature: Item Analysis' : 'Tính năng Pro: Phân tích câu hỏi'}
              </h3>
            </div>
            <p className="text-ds-sm text-fg-secondary max-w-md mx-auto">
              {isEn
                ? 'Automatically surface questions with open student issue reports, unusually low (<20%) or high (>95%) correct rates. Upgrade to a Pro plan with analytics.item_analysis to unlock.'
                : 'Tự động phát hiện các câu hỏi đang bị học sinh báo lỗi, quá khó (<20% đúng) hoặc quá dễ (>95% đúng). Nâng cấp gói Pro (analytics.item_analysis) để mở khóa.'}
            </p>
          </div>
        </div>
      ) : isLoading ? (
        <CardSkeleton rows={3} />
      ) : candidates.length === 0 ? (
        <p className="text-ds-sm text-fg-secondary">
          {isEn
            ? 'Great news! No questions are currently flagged for review in this subject.'
            : 'Tuyệt vời! Hiện không có câu hỏi nào cần xem lại trong môn học này.'}
        </p>
      ) : (
        <div className="space-y-3 max-h-96 overflow-y-auto">
          {candidates.map((c) => (
            <div key={c.questionId} className="rounded-control border border-border p-3 space-y-2">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="flex flex-wrap items-center gap-1.5">
                  <Badge tone="info">{c.topicName}</Badge>
                  <Badge
                    tone={
                      c.difficulty === 'Hard'
                        ? 'danger'
                        : c.difficulty === 'Medium'
                          ? 'warning'
                          : 'success'
                    }
                  >
                    {t(`difficulty.${c.difficulty}`)}
                  </Badge>
                  <Badge tone="warning">
                    <span className="inline-flex items-center gap-1">
                      <AlertTriangle className="h-3 w-3" aria-hidden="true" />
                      {c.flagReason}
                    </span>
                  </Badge>
                </div>
                <div className="flex flex-wrap items-center gap-2 text-ds-xs text-fg-secondary">
                  {typeof c.correctRatePercent === 'number' && (
                    <span>
                      {isEn ? 'Correct' : 'Đúng'}:{' '}
                      <strong className="text-fg">{c.correctRatePercent.toFixed(1)}%</strong> ({c.totalAttempts})
                    </span>
                  )}
                  {c.openIssueCount > 0 && (
                    <Badge tone="danger">
                      {isEn ? `${c.openIssueCount} open issues` : `${c.openIssueCount} báo lỗi`}
                    </Badge>
                  )}
                  <span>
                    {isEn ? `Used: ${c.usageCount}` : `Dùng: ${c.usageCount}`}
                  </span>
                </div>
              </div>
              <p className="text-ds-sm text-fg whitespace-pre-wrap">{c.contentPreview}</p>
            </div>
          ))}
        </div>
      )}
    </Dialog>
  );
}
