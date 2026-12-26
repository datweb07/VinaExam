import { Edit3, Trash2 } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, CardSkeleton, Dialog, IconButton, Input, Textarea } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import type {
  QuestionIssueReportDto,
  QuestionPassageDto,
  QuestionVersionDto,
} from '../../../lib/types';
import type { CreatePassagePayload, UpdatePassagePayload } from './types';
import { MathText } from '../../../components/math/MathText';

interface QuestionVersionsDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  isLoading: boolean;
  versions: QuestionVersionDto[];
}

export function QuestionVersionsDialog({
  open,
  onOpenChange,
  isLoading,
  versions,
}: QuestionVersionsDialogProps) {
  const { t } = useTranslation();

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('phase21.versionsTitle')} size="lg">
      {isLoading ? (
        <CardSkeleton rows={3} />
      ) : (
        <div className="space-y-3 max-h-96 overflow-y-auto">
          {versions.map((v) => (
            <div key={v.id} className="rounded-control border border-border p-3 space-y-2">
              <div className="flex items-center justify-between text-ds-xs">
                <Badge tone="info">v{v.versionNumber}</Badge>
                <span className="text-fg-secondary">{new Date(v.createdAt).toLocaleString()}</span>
              </div>
              <p className="text-ds-sm text-fg whitespace-pre-wrap"><MathText>{v.content}</MathText></p>
              <div className="flex flex-wrap gap-1.5">
                {v.options.map((opt) => (
                  <Badge key={opt.optionId} tone={opt.isCorrect ? 'success' : 'neutral'}>
                    <MathText>{opt.content}</MathText>
                  </Badge>
                ))}
              </div>
            </div>
          ))}
        </div>
      )}
    </Dialog>
  );
}

interface QuestionIssueReportsDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  isLoading: boolean;
  reports: QuestionIssueReportDto[];
  onUpdateStatus: (id: string, status: 'Resolved' | 'Dismissed') => void;
}

export function QuestionIssueReportsDialog({
  open,
  onOpenChange,
  isLoading,
  reports,
  onUpdateStatus,
}: QuestionIssueReportsDialogProps) {
  const { t } = useTranslation();

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('phase21.issueReports')} size="lg">
      {isLoading ? (
        <CardSkeleton rows={3} />
      ) : reports.length === 0 ? (
        <p className="text-ds-sm text-fg-secondary">{t('phase21.noIssueReports')}</p>
      ) : (
        <div className="space-y-3 max-h-96 overflow-y-auto">
          {reports.map((r) => (
            <div key={r.id} className="rounded-control border border-border p-3 space-y-2">
              <div className="flex items-center justify-between gap-2 text-ds-xs">
                <span className="font-medium text-fg">
                  {r.examTitle} · {r.studentName}
                </span>
                <Badge
                  tone={
                    r.status === 'Open' ? 'warning' : r.status === 'Resolved' ? 'success' : 'neutral'
                  }
                >
                  {r.status}
                </Badge>
              </div>
              <p className="text-ds-xs text-fg-secondary">{r.questionContentPreview}</p>
              <p className="text-ds-sm text-fg">{r.reason}</p>
              {r.status === 'Open' && (
                <div className="flex justify-end gap-2">
                  <Button
                    size="sm"
                    variant="secondary"
                    onClick={() => onUpdateStatus(r.id, 'Dismissed')}
                  >
                    {t('phase21.dismissIssue')}
                  </Button>
                  <Button size="sm" onClick={() => onUpdateStatus(r.id, 'Resolved')}>
                    {t('phase21.resolveIssue')}
                  </Button>
                </div>
              )}
            </div>
          ))}
        </div>
      )}
    </Dialog>
  );
}

interface QuestionPassagesDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  isLoading: boolean;
  isCreating: boolean;
  isUpdating: boolean;
  isDeleting: boolean;
  passages: QuestionPassageDto[];
  onCreatePassage: (payload: CreatePassagePayload) => Promise<void>;
  onUpdatePassage: (payload: UpdatePassagePayload) => Promise<void>;
  onDeletePassage: (id: string) => Promise<void>;
}

export function QuestionPassagesDialog({
  open,
  onOpenChange,
  isLoading,
  isCreating,
  isUpdating,
  isDeleting,
  passages,
  onCreatePassage,
  onUpdatePassage,
  onDeletePassage,
}: QuestionPassagesDialogProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isEn = locale === 'en';
  const [editingPassage, setEditingPassage] = useState<QuestionPassageDto | null>(null);
  const [passageTitle, setPassageTitle] = useState('');
  const [passageContent, setPassageContent] = useState('');
  const [passageAudioUrl, setPassageAudioUrl] = useState('');

  useEffect(() => {
    if (!open) {
      setEditingPassage(null);
      setPassageTitle('');
      setPassageContent('');
      setPassageAudioUrl('');
    }
  }, [open]);

  function startEdit(p: QuestionPassageDto) {
    setEditingPassage(p);
    setPassageTitle(p.title);
    setPassageContent(p.content);
    setPassageAudioUrl(p.audioUrl ?? '');
  }

  function resetForm() {
    setEditingPassage(null);
    setPassageTitle('');
    setPassageContent('');
    setPassageAudioUrl('');
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('phase21.passagesTitle')} size="lg">
      <div className="space-y-4">
        <form
          onSubmit={async (e) => {
            e.preventDefault();
            if (!passageTitle.trim() || !passageContent.trim()) return;
            try {
              if (editingPassage) {
                await onUpdatePassage({
                  id: editingPassage.id,
                  topicId: editingPassage.topicId,
                  title: passageTitle,
                  content: passageContent,
                  audioUrl: passageAudioUrl,
                  imageUrl: editingPassage.imageUrl ?? null,
                });
              } else {
                await onCreatePassage({
                  title: passageTitle,
                  content: passageContent,
                  audioUrl: passageAudioUrl,
                });
              }
              resetForm();
            } catch {
              // Error toast handled by mutation
            }
          }}
          className="space-y-3 border-b border-border-subtle pb-4"
        >
          <Input
            label={t('phase21.passageTitle')}
            required
            value={passageTitle}
            onChange={(e) => setPassageTitle(e.target.value)}
          />
          <Textarea
            label={t('phase21.passageContent')}
            required
            rows={3}
            value={passageContent}
            onChange={(e) => setPassageContent(e.target.value)}
          />
          <Input
            label={t('phase21.passageAudioUrl')}
            value={passageAudioUrl}
            onChange={(e) => setPassageAudioUrl(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            {editingPassage && (
              <Button variant="secondary" size="sm" onClick={resetForm}>
                {t('common.cancel')}
              </Button>
            )}
            <Button type="submit" size="sm" loading={editingPassage ? isUpdating : isCreating}>
              {editingPassage ? t('common.save') : t('phase21.addPassage')}
            </Button>
          </div>
        </form>

        {isLoading ? (
          <CardSkeleton rows={2} />
        ) : passages.length === 0 ? (
          <p className="text-ds-sm text-fg-secondary">{t('phase21.noPassages')}</p>
        ) : (
          <div className="space-y-2 max-h-60 overflow-y-auto">
            {passages.map((p) => (
              <div key={p.id} className="rounded-control border border-border p-3 space-y-1">
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2 min-w-0">
                    <span className="text-ds-sm font-medium text-fg truncate">{p.title}</span>
                    <Badge tone="neutral">{p.questionCount}</Badge>
                  </div>
                  <div className="flex items-center gap-1 shrink-0">
                    <IconButton
                      aria-label={isEn ? 'Edit passage' : 'Sửa đoạn văn'}
                      size="sm"
                      onClick={() => startEdit(p)}
                    >
                      <Edit3 className="h-4 w-4" />
                    </IconButton>
                    <IconButton
                      aria-label={isEn ? 'Delete passage' : 'Xóa đoạn văn'}
                      size="sm"
                      variant="danger"
                      disabled={isDeleting}
                      onClick={() => {
                        if (
                          window.confirm(
                            isEn
                              ? `Delete passage "${p.title}"? Linked questions will be kept.`
                              : `Xóa đoạn văn "${p.title}"? Các câu hỏi liên kết sẽ vẫn được giữ lại.`
                          )
                        ) {
                          void onDeletePassage(p.id);
                          if (editingPassage?.id === p.id) resetForm();
                        }
                      }}
                    >
                      <Trash2 className="h-4 w-4" />
                    </IconButton>
                  </div>
                </div>
                <p className="text-ds-xs text-fg-secondary line-clamp-2">{p.content}</p>
              </div>
            ))}
          </div>
        )}
      </div>
    </Dialog>
  );
}
