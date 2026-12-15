import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, CardSkeleton, Dialog, Input, Textarea } from '../../../components/ui';
import type {
  QuestionIssueReportDto,
  QuestionPassageDto,
  QuestionVersionDto,
} from '../../../lib/types';
import type { CreatePassagePayload } from './types';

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
              <p className="text-ds-sm text-fg whitespace-pre-wrap">{v.content}</p>
              <div className="flex flex-wrap gap-1.5">
                {v.options.map((opt) => (
                  <Badge key={opt.optionId} tone={opt.isCorrect ? 'success' : 'neutral'}>
                    {opt.content}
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
  passages: QuestionPassageDto[];
  onCreatePassage: (payload: CreatePassagePayload) => Promise<void>;
}

export function QuestionPassagesDialog({
  open,
  onOpenChange,
  isLoading,
  isCreating,
  passages,
  onCreatePassage,
}: QuestionPassagesDialogProps) {
  const { t } = useTranslation();
  const [passageTitle, setPassageTitle] = useState('');
  const [passageContent, setPassageContent] = useState('');
  const [passageAudioUrl, setPassageAudioUrl] = useState('');

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('phase21.passagesTitle')} size="lg">
      <div className="space-y-4">
        <form
          onSubmit={async (e) => {
            e.preventDefault();
            if (!passageTitle.trim() || !passageContent.trim()) return;
            try {
              await onCreatePassage({
                title: passageTitle,
                content: passageContent,
                audioUrl: passageAudioUrl,
              });
              setPassageTitle('');
              setPassageContent('');
              setPassageAudioUrl('');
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
          <div className="flex justify-end">
            <Button type="submit" size="sm" loading={isCreating}>
              {t('phase21.addPassage')}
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
                  <span className="text-ds-sm font-medium text-fg">{p.title}</span>
                  <Badge tone="neutral">{p.questionCount}</Badge>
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
