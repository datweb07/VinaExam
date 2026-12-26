import { useMutation, useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowLeft,
  Bookmark,
  CheckCircle2,
  Clock,
  Download,
  Flag,
  Info,
  MessageSquareWarning,
  Sparkles,
  StickyNote,
  XCircle,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Chip,
  Dialog,
  EmptyState,
  ErrorState,
  Progress,
  Textarea,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import type { AttemptResultDto } from '../lib/types';
import { MathText } from '../components/math/MathText';

export function AttemptResultPage() {
  const { attemptId } = useParams<{ attemptId: string }>();
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const navigate = useNavigate();
  const [appealOpen, setAppealOpen] = useState(false);
  const [appealReason, setAppealReason] = useState('');
  const [reportQuestionId, setReportQuestionId] = useState<string | null>(null);
  const [issueReason, setIssueReason] = useState('');
  const [questionFilter, setQuestionFilter] = useState<'all' | 'wrong' | 'flagged' | 'unanswered'>('all');

  const notesStorageKey = `vinaexam_result_notes_${attemptId ?? ''}`;
  const notebookStorageKey = 'vinaexam_student_mistake_bookmarks';
  const [notesByQuestion, setNotesByQuestion] = useState<Record<string, string>>(() => {
    try {
      const raw = localStorage.getItem(`vinaexam_result_notes_${attemptId ?? ''}`);
      return raw ? (JSON.parse(raw) as Record<string, string>) : {};
    } catch {
      return {};
    }
  });
  const [bookmarkedIds, setBookmarkedIds] = useState<string[]>(() => {
    try {
      const raw = localStorage.getItem('vinaexam_student_mistake_bookmarks');
      return raw ? (JSON.parse(raw) as string[]) : [];
    } catch {
      return [];
    }
  });
  const [editingNoteQId, setEditingNoteQId] = useState<string | null>(null);

  const flaggedInTakeExam = useMemo<Set<string>>(() => {
    try {
      const raw = localStorage.getItem(`vinaexam_flagged_${attemptId ?? ''}`);
      if (!raw) return new Set();
      return new Set(JSON.parse(raw) as string[]);
    } catch {
      return new Set();
    }
  }, [attemptId]);

  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements-result'],
    queryFn: async () =>
      (await api.get<{ features?: string[] }>('/tenants/entitlements')).data,
    staleTime: 60_000,
  });
  const hasAiAccess = (entitlementsQuery.data?.features ?? []).some(
    (f) => f.toLowerCase() === 'ai.study_plan'
  );

  function saveQuestionNote(questionId: string, text: string) {
    const next = { ...notesByQuestion, [questionId]: text };
    setNotesByQuestion(next);
    try {
      localStorage.setItem(notesStorageKey, JSON.stringify(next));
    } catch {
      // Ignore storage quota errors.
    }
  }

  function toggleBookmark(questionId: string) {
    setBookmarkedIds((prev) => {
      const exists = prev.includes(questionId);
      const next = exists ? prev.filter((id) => id !== questionId) : [...prev, questionId];
      try {
        localStorage.setItem(notebookStorageKey, JSON.stringify(next));
      } catch {
        // Ignore storage quota errors.
      }
      toast({
        tone: 'info',
        title: exists
          ? t('studentResults.removedFromNotebook')
          : t('studentResults.addedToNotebook'),
      });
      return next;
    });
  }

  const reportIssueMutation = useMutation({
    mutationFn: async () => {
      if (!attemptId || !reportQuestionId) return;
      await api.post(`/attempts/${attemptId}/questions/${reportQuestionId}/report-issue`, {
        reason: issueReason.trim(),
      });
    },
    onSuccess: () => {
      setReportQuestionId(null);
      setIssueReason('');
      toast({ tone: 'success', title: t('phase21.reportIssueSuccess') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  async function handleDownloadPdf() {
    if (!attemptId) return;
    try {
      const res = await api.get<Blob>(`/attempts/${attemptId}/certificate.pdf`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `score-report-${attemptId}.pdf`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  const appealMutation = useMutation({
    mutationFn: async () => {
      if (!attemptId) return;
      await api.post('/appeals', { attemptId, questionId: null, reason: appealReason.trim() });
    },
    onSuccess: () => {
      setAppealOpen(false);
      setAppealReason('');
      toast({ tone: 'success', title: t('grading.appealSubmitted') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const {
    data: result,
    isLoading,
    isError,
    error,
    refetch,
  } = useQuery({
    queryKey: ['attempt-result', attemptId],
    queryFn: async () => (await api.get<AttemptResultDto>(`/attempts/${attemptId}/result`)).data,
    enabled: Boolean(attemptId),
  });

  if (isLoading) {
    return (
      <div className="space-y-4">
        <CardSkeleton rows={2} />
        <CardSkeleton rows={4} />
      </div>
    );
  }

  if (isError || !result) {
    return (
      <ErrorState
        title={t('common.somethingWentWrong')}
        description={extractErrorMessage(error)}
        onRetry={() => void refetch()}
        retryLabel={t('common.retry')}
      />
    );
  }

  const correctCount = result.questions.filter((q) => q.isCorrect).length;
  const wrongCount = result.questions.filter((q) => !q.isCorrect).length;
  const unansweredCount = result.questions.filter(
    (q) => (q.selectedOptionIds?.length ?? 0) === 0 && !q.isCorrect && q.earnedPoints === 0
  ).length;
  const scorePct = result.maxScore > 0 ? Math.round((result.score / result.maxScore) * 100) : 0;

  const filteredQuestions = result.questions.filter((q) => {
    if (questionFilter === 'wrong') return !q.isCorrect;
    if (questionFilter === 'flagged') return flaggedInTakeExam.has(q.questionId);
    if (questionFilter === 'unanswered') {
      return (q.selectedOptionIds?.length ?? 0) === 0 && !q.isCorrect && q.earnedPoints === 0;
    }
    return true;
  });

  return (
    <div className="space-y-6 max-w-4xl">
      <div>
        <Breadcrumb
          items={[
            { label: t('nav.studentExams'), to: to('/student/exams') },
            { label: t('exams.result.title') },
          ]}
        />
      </div>

      {/* Hero Score Card */}
      <Card padding="lg" className="space-y-5">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="space-y-2">
            <h1 className="text-ds-xl font-semibold text-fg">{result.examTitle}</h1>
            <div className="flex flex-wrap items-center gap-2">
              <Badge tone="neutral">
                {t(`status.${result.status}`, { defaultValue: result.status })}
              </Badge>
              {result.autoSubmitted && (
                <Badge tone="warning" icon={<Clock className="h-3 w-3" />}>
                  {t('exams.result.autoSubmitted')}
                </Badge>
              )}
              {result.flaggedForReview && (
                <Badge tone="warning" icon={<AlertTriangle className="h-3 w-3" />}>
                  {t('exams.result.flaggedWarning', { count: result.suspiciousEventCount })}
                </Badge>
              )}
            </div>
          </div>

          <div className="text-left sm:text-right">
            <div className="text-ds-2xl font-bold tracking-tight tabular-nums text-fg">
              {result.score} <span className="text-ds-lg font-normal text-fg-secondary">/ {result.maxScore}</span>
            </div>
            <div className="mt-1.5">
              <Badge
                tone={result.isPassed ? 'success' : 'danger'}
                icon={
                  result.isPassed ? (
                    <CheckCircle2 className="h-3.5 w-3.5" />
                  ) : (
                    <XCircle className="h-3.5 w-3.5" />
                  )
                }
              >
                {result.isPassed ? t('exams.result.passed') : t('exams.result.failed')}
              </Badge>
            </div>
          </div>
        </div>

        <div className="grid gap-4 sm:grid-cols-2 pt-4 border-t border-border-subtle">
          <Progress
            value={scorePct}
            tone={result.isPassed ? 'success' : 'danger'}
            label={t('exams.result.scoreRatio')}
          />
          <Progress
            value={correctCount}
            max={Math.max(1, result.questions.length)}
            tone="default"
            label={`${t('exams.result.accuracy')} (${t('exams.result.correctSummary', {
              correct: correctCount,
              total: result.questions.length,
            })})`}
          />
        </div>
      </Card>

      {/* Per-Question Breakdown */}
      <div className="space-y-3">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 className="text-ds-base font-semibold text-fg">{t('exams.result.breakdownTitle')}</h2>
          <div className="flex flex-wrap gap-1.5">
            <Chip
              label={`${t('common.all')} (${result.questions.length})`}
              selected={questionFilter === 'all'}
              onClick={() => setQuestionFilter('all')}
            />
            <Chip
              label={`${t('studentResults.filterWrong')} (${wrongCount})`}
              selected={questionFilter === 'wrong'}
              onClick={() => setQuestionFilter('wrong')}
            />
            <Chip
              label={`${t('studentResults.filterFlagged')} (${flaggedInTakeExam.size})`}
              selected={questionFilter === 'flagged'}
              onClick={() => setQuestionFilter('flagged')}
            />
            <Chip
              label={`${t('studentResults.filterUnanswered')} (${unansweredCount})`}
              selected={questionFilter === 'unanswered'}
              onClick={() => setQuestionFilter('unanswered')}
            />
          </div>
        </div>

        {filteredQuestions.length === 0 ? (
          <Card>
            <EmptyState title={t('studentResults.noFilteredQuestions')} />
          </Card>
        ) : (
          filteredQuestions.map((q) => {
            const partial = !q.isCorrect && q.earnedPoints > 0;
            const isBookmarked = bookmarkedIds.includes(q.questionId);
            const savedNote = notesByQuestion[q.questionId] ?? '';
            const isEditingNote = editingNoteQId === q.questionId;
            return (
              <Card key={q.questionId} padding="md" className="space-y-3">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div className="flex items-start gap-2.5 min-w-0 flex-1">
                    {q.isCorrect ? (
                      <CheckCircle2 className="h-4 w-4 text-success shrink-0 mt-0.5" aria-hidden="true" />
                    ) : partial ? (
                      <AlertTriangle className="h-4 w-4 text-warning shrink-0 mt-0.5" aria-hidden="true" />
                    ) : (
                      <XCircle className="h-4 w-4 text-danger shrink-0 mt-0.5" aria-hidden="true" />
                    )}
                    <div className="text-ds-sm font-medium text-fg break-words">
                      <span className="text-fg-secondary mr-1.5">
                        {t('exams.take.questionNumber', { number: q.order })}:
                      </span>
                      <MathText>{q.content}</MathText>
                    </div>
                  </div>
                  <div className="flex flex-wrap items-center gap-1.5 shrink-0">
                    <Badge tone={q.isCorrect ? 'success' : partial ? 'warning' : 'danger'}>
                      {q.earnedPoints} / {q.maxPoints}
                    </Badge>
                    {!q.isCorrect && (
                      <Button
                        variant="text"
                        size="sm"
                        leftIcon={<Bookmark className="h-3.5 w-3.5" />}
                        onClick={() => toggleBookmark(q.questionId)}
                      >
                        {isBookmarked
                          ? t('studentResults.savedInNotebook')
                          : t('studentResults.saveToNotebook')}
                      </Button>
                    )}
                    <Button
                      variant="text"
                      size="sm"
                      leftIcon={<StickyNote className="h-3.5 w-3.5" />}
                      onClick={() => setEditingNoteQId(isEditingNote ? null : q.questionId)}
                    >
                      {t('studentResults.personalNote')}
                    </Button>
                    {hasAiAccess && !q.isCorrect && (
                      <Button
                        variant="text"
                        size="sm"
                        leftIcon={<Sparkles className="h-3.5 w-3.5" />}
                        onClick={() => navigate(to('/ai'))}
                      >
                        {t('studentResults.askAiExplain')}
                      </Button>
                    )}
                    <Button
                      variant="text"
                      size="sm"
                      leftIcon={<Flag className="h-3.5 w-3.5" />}
                      onClick={() => {
                        setReportQuestionId(q.questionId);
                        setIssueReason('');
                      }}
                    >
                      {t('phase21.reportIssue')}
                    </Button>
                  </div>
                </div>

                {q.explanation && (
                  <div className="flex items-start gap-2 rounded-control bg-surface px-3.5 py-2.5 text-ds-xs text-fg-secondary">
                    <Info className="h-3.5 w-3.5 shrink-0 mt-0.5 text-info" aria-hidden="true" />
                    <div>
                      <span className="font-medium text-fg">{t('exams.result.explanation')}: </span>
                      <MathText>{q.explanation}</MathText>
                    </div>
                  </div>
                )}

                {(isEditingNote || savedNote) && (
                  <div className="rounded-control border border-border-subtle bg-surface/50 p-3 space-y-2">
                    <div className="text-ds-xs font-medium text-fg-secondary">
                      {t('studentResults.personalNoteLabel')}
                    </div>
                    {isEditingNote ? (
                      <Textarea
                        rows={2}
                        placeholder={t('studentResults.personalNotePlaceholder')}
                        value={savedNote}
                        onChange={(e) => saveQuestionNote(q.questionId, e.target.value)}
                      />
                    ) : (
                      <p className="text-ds-xs text-fg whitespace-pre-wrap">{savedNote}</p>
                    )}
                  </div>
                )}
              </Card>
            );
          })
        )}
      </div>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <Link to={to('/student/exams')}>
          <Button variant="secondary" leftIcon={<ArrowLeft className="h-4 w-4" />}>
            {t('exams.result.backToExams')}
          </Button>
        </Link>
        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="primary"
            leftIcon={<Download className="h-4 w-4" />}
            onClick={() => void handleDownloadPdf()}
          >
            {t('phase22.downloadPdf')}
          </Button>
          <Button
            variant="secondary"
            leftIcon={<MessageSquareWarning className="h-4 w-4" />}
            onClick={() => setAppealOpen(true)}
          >
            {t('grading.requestAppeal')}
          </Button>
        </div>
      </div>

      <Dialog
        open={appealOpen}
        onOpenChange={setAppealOpen}
        title={t('grading.requestAppeal')}
        size="sm"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (appealReason.trim()) appealMutation.mutate();
          }}
          className="space-y-4"
        >
          <Textarea
            label={t('grading.appealReason')}
            required
            rows={4}
            value={appealReason}
            onChange={(e) => setAppealReason(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setAppealOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={appealMutation.isPending}>
              {t('common.confirm')}
            </Button>
          </div>
        </form>
      </Dialog>
      <Dialog
        open={Boolean(reportQuestionId)}
        onOpenChange={(open) => {
          if (!open) setReportQuestionId(null);
        }}
        title={t('phase21.reportIssueTitle')}
        size="sm"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (issueReason.trim()) reportIssueMutation.mutate();
          }}
          className="space-y-4"
        >
          <Textarea
            label={t('phase21.reportIssueReason')}
            required
            rows={4}
            value={issueReason}
            onChange={(e) => setIssueReason(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setReportQuestionId(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={reportIssueMutation.isPending}>
              {t('common.confirm')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
