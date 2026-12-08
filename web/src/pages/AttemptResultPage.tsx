import { useMutation, useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowLeft,
  CheckCircle2,
  Clock,
  Download,
  Flag,
  Info,
  MessageSquareWarning,
  XCircle,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router-dom';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Dialog,
  ErrorState,
  Progress,
  Textarea,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import type { AttemptResultDto } from '../lib/types';

export function AttemptResultPage() {
  const { attemptId } = useParams<{ attemptId: string }>();
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const [appealOpen, setAppealOpen] = useState(false);
  const [appealReason, setAppealReason] = useState('');
  const [reportQuestionId, setReportQuestionId] = useState<string | null>(null);
  const [issueReason, setIssueReason] = useState('');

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
  const scorePct = result.maxScore > 0 ? Math.round((result.score / result.maxScore) * 100) : 0;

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
        <h2 className="text-ds-base font-semibold text-fg">{t('exams.result.breakdownTitle')}</h2>
        {result.questions.map((q) => {
          const partial = !q.isCorrect && q.earnedPoints > 0;
          return (
            <Card key={q.questionId} padding="md" className="space-y-3">
              <div className="flex items-start justify-between gap-3">
                <div className="flex items-start gap-2.5 min-w-0">
                  {q.isCorrect ? (
                    <CheckCircle2 className="h-4 w-4 text-success shrink-0 mt-0.5" aria-hidden="true" />
                  ) : partial ? (
                    <AlertTriangle className="h-4 w-4 text-warning shrink-0 mt-0.5" aria-hidden="true" />
                  ) : (
                    <XCircle className="h-4 w-4 text-danger shrink-0 mt-0.5" aria-hidden="true" />
                  )}
                  <div className="text-ds-sm font-medium text-fg">
                    <span className="text-fg-secondary mr-1.5">
                      {t('exams.take.questionNumber', { number: q.order })}:
                    </span>
                    {q.content}
                  </div>
                </div>
                <div className="flex items-center gap-2 shrink-0">
                  <Badge tone={q.isCorrect ? 'success' : partial ? 'warning' : 'danger'}>
                    {q.earnedPoints} / {q.maxPoints}
                  </Badge>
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
                    {q.explanation}
                  </div>
                </div>
              )}
            </Card>
          );
        })}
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
