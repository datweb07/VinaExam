import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, BarChart3, Download, Trophy } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Dialog,
  EmptyState,
  Input,
  Select,
  StatCard,
  Tabs,
  Textarea,
  useToast,
} from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  ExamItemAnalysisDto,
  ExamQuestionAnalyticsDto,
  ExamStatisticsDto,
  RegradeAction,
  RegradeRunDto,
} from '../../../lib/types';

interface ExamAnalyticsPanelProps {
  examId: string | null;
}

export function ExamAnalyticsPanel({ examId }: ExamAnalyticsPanelProps) {
  const { t } = useTranslation();
  const { toast } = useToast();

  const statsQuery = useQuery({
    queryKey: ['exam-stats', examId],
    queryFn: async () => (await api.get<ExamStatisticsDto>(`/exams/${examId}/statistics`)).data,
    enabled: Boolean(examId),
  });

  const qAnalyticsQuery = useQuery({
    queryKey: ['exam-q-analytics', examId],
    queryFn: async () => (await api.get<ExamQuestionAnalyticsDto>(`/exams/${examId}/question-analytics`)).data,
    enabled: Boolean(examId),
  });

  const itemAnalysisQuery = useQuery({
    queryKey: ['exam-item-analysis', examId],
    queryFn: async () => (await api.get<ExamItemAnalysisDto>(`/exams/${examId}/item-analysis`)).data,
    enabled: Boolean(examId),
  });

  async function handleExportCsv(targetExamId: string) {
    try {
      const res = await api.get<Blob>(`/exams/${targetExamId}/report/csv`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `exam-report-${targetExamId}.csv`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  const stats = statsQuery.data;
  const qAnalytics = qAnalyticsQuery.data;
  const maxBucket = Math.max(1, ...(stats?.histogram.map((b) => b.count) ?? [1]));

  if (statsQuery.isLoading) {
    return <CardSkeleton rows={5} />;
  }

  if (!stats) {
    return null;
  }

  return (
    <Card padding="lg" className="space-y-6">
      <CardHeader
        title={`${t('exams.teacher.statsTitle')}: ${stats.examTitle}`}
        action={
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Download className="h-3.5 w-3.5" />}
            onClick={() => void handleExportCsv(stats.examId)}
          >
            {t('grading.exportCsv')}
          </Button>
        }
      />

      <div className="grid grid-cols-2 sm:grid-cols-5 gap-3">
        <StatCard label={t('exams.teacher.attempts')} value={stats.totalSubmittedAttempts} />
        <StatCard label={t('exams.teacher.meanScore')} value={stats.meanScore} />
        <StatCard label={t('exams.teacher.medianScore')} value={stats.medianScore} />
        <StatCard
          label={t('exams.teacher.passRate')}
          value={`${stats.passRatePercent}%`}
          tone={stats.passRatePercent >= 50 ? 'success' : 'warning'}
        />
        <StatCard
          label={t('exams.teacher.flagged')}
          value={stats.flaggedForReviewCount}
          tone={stats.flaggedForReviewCount > 0 ? 'warning' : 'default'}
        />
      </div>

      {stats.totalSubmittedAttempts === 0 ? (
        <EmptyState
          icon={<BarChart3 className="h-5 w-5" />}
          title={t('exams.teacher.noStatsYet')}
        />
      ) : (
        <Tabs
          items={[
            {
              value: 'histogram',
              label: t('exams.teacher.histogram'),
              icon: <BarChart3 className="h-4 w-4" />,
              content: (
                <div className="pt-4">
                  <div className="grid grid-cols-10 gap-2 items-end h-44 border-b border-border pb-2">
                    {stats.histogram.map((b) => (
                      <div key={b.label} className="flex flex-col items-center h-full justify-end">
                        <span className="text-ds-xs tabular-nums text-fg-secondary mb-1">{b.count}</span>
                        <div
                          className="w-full rounded-t bg-primary/85 transition-all"
                          style={{ height: `${Math.max(4, (b.count / maxBucket) * 100)}%` }}
                        />
                        <span className="text-[11px] text-fg-secondary mt-1.5 text-center truncate w-full">
                          {b.label}
                        </span>
                      </div>
                    ))}
                  </div>
                </div>
              ),
            },
            {
              value: 'leaderboard',
              label: `${t('exams.teacher.leaderboard')} (${stats.leaderboard.length})`,
              icon: <Trophy className="h-4 w-4" />,
              content: (
                <div className="overflow-x-auto rounded-card border border-border">
                  <table className="w-full text-left text-ds-sm">
                    <thead className="bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
                      <tr>
                        <th className="px-4 py-2.5">#</th>
                        <th className="px-4 py-2.5">{t('exams.teacher.student')}</th>
                        <th className="px-4 py-2.5 text-right">{t('exams.result.score')}</th>
                        <th className="px-4 py-2.5 text-right">{t('exams.teacher.durationTaken')}</th>
                        <th className="px-4 py-2.5 text-right">{t('common.status')}</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-border-subtle">
                      {stats.leaderboard.map((row) => (
                        <tr key={`${row.rank}-${row.studentEmail}`} className="hover:bg-surface">
                          <td className="px-4 py-2.5 font-mono text-ds-xs text-fg-secondary">{row.rank}</td>
                          <td className="px-4 py-2.5">
                            <div className="font-medium text-fg">{row.studentName}</div>
                            <div className="text-ds-xs text-fg-secondary">{row.studentEmail}</div>
                          </td>
                          <td className="px-4 py-2.5 text-right font-semibold tabular-nums">
                            {row.score} / {row.maxScore}
                          </td>
                          <td className="px-4 py-2.5 text-right tabular-nums text-fg-secondary">
                            {Math.round(row.durationSeconds / 60)} {t('dashboard.student.minutes')}
                          </td>
                          <td className="px-4 py-2.5 text-right">
                            <div className="inline-flex items-center gap-1.5">
                              {row.flaggedForReview && (
                                <Badge tone="warning" icon={<AlertTriangle className="h-3 w-3" />}>
                                  {t('exams.teacher.flagged')}
                                </Badge>
                              )}
                              <Badge tone={row.isPassed ? 'success' : 'danger'}>
                                {row.isPassed ? t('exams.result.passed') : t('exams.result.failed')}
                              </Badge>
                            </div>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              ),
            },
            {
              value: 'questions',
              label: t('exams.teacher.questionAnalytics'),
              content:
                qAnalytics && qAnalytics.questions.length > 0 ? (
                  <div className="overflow-x-auto rounded-card border border-border">
                    <table className="w-full text-left text-ds-sm">
                      <thead className="bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
                        <tr>
                          <th className="px-4 py-2.5">{t('questions.content')}</th>
                          <th className="px-4 py-2.5">{t('exams.teacher.topic')}</th>
                          <th className="px-4 py-2.5 text-right">{t('exams.teacher.correctRate')}</th>
                          <th className="px-4 py-2.5 text-right">{t('exams.teacher.assessment')}</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-border-subtle">
                        {qAnalytics.questions.map((q) => (
                          <tr key={q.questionId} className="hover:bg-surface">
                            <td className="px-4 py-2.5 font-medium text-fg max-w-md">{q.content}</td>
                            <td className="px-4 py-2.5 text-fg-secondary">{q.topicName}</td>
                            <td className="px-4 py-2.5 text-right tabular-nums">
                              {q.correctRatePercent}% ({q.correctCount}/{q.timesAppeared})
                            </td>
                            <td className="px-4 py-2.5 text-right">
                              <Badge
                                tone={
                                  q.assessment === 'TooHard'
                                    ? 'danger'
                                    : q.assessment === 'TooEasy'
                                      ? 'warning'
                                      : q.assessment === 'Balanced'
                                        ? 'success'
                                        : 'neutral'
                                }
                              >
                                {t(`assessment.${q.assessment}`)}
                              </Badge>
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                ) : (
                  <EmptyState title={t('exams.teacher.noStatsYet')} />
                ),
            },
            {
              value: 'item-analysis',
              label: t('grading.itemAnalysis'),
              content:
                itemAnalysisQuery.data && itemAnalysisQuery.data.items.length > 0 ? (
                  <div className="overflow-x-auto rounded-card border border-border">
                    <table className="w-full text-left text-ds-sm">
                      <thead className="bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
                        <tr>
                          <th className="px-4 py-2.5">{t('questions.content')}</th>
                          <th className="px-4 py-2.5 text-right">{t('grading.difficultyIndex')}</th>
                          <th className="px-4 py-2.5 text-right">{t('grading.discriminationIndex')}</th>
                          <th className="px-4 py-2.5 text-right">{t('common.status')}</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-border-subtle">
                        {itemAnalysisQuery.data.items.map((item) => (
                          <tr key={item.questionId} className="hover:bg-surface">
                            <td className="px-4 py-2.5 font-medium text-fg max-w-md">{item.content}</td>
                            <td className="px-4 py-2.5 text-right tabular-nums">{item.difficultyIndex}</td>
                            <td className="px-4 py-2.5 text-right tabular-nums">{item.discriminationIndex}</td>
                            <td className="px-4 py-2.5 text-right">
                              <Badge tone={item.shouldReview ? 'warning' : 'success'}>
                                {item.shouldReview ? t('grading.shouldReview') : t('grading.goodItem')}
                              </Badge>
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                ) : (
                  <EmptyState title={t('exams.teacher.noStatsYet')} />
                ),
            },
          ]}
        />
      )}
    </Card>
  );
}

interface ExamRegradeDialogProps {
  examId: string | null;
  onClose: () => void;
}

export function ExamRegradeDialog({ examId, onClose }: ExamRegradeDialogProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [regradeQuestionId, setRegradeQuestionId] = useState('');
  const [regradeAction, setRegradeAction] = useState<RegradeAction>('VoidQuestionAwardAll');
  const [regradeReason, setRegradeReason] = useState('');

  const regradeRunsQuery = useQuery({
    queryKey: ['exam-regrade-runs', examId],
    queryFn: async () => (await api.get<RegradeRunDto[]>(`/exams/${examId}/regrade-runs`)).data,
    enabled: Boolean(examId),
  });

  const runRegradeMutation = useMutation({
    mutationFn: async () => {
      if (!examId) return null;
      const res = await api.post<RegradeRunDto>(`/exams/${examId}/regrade`, {
        questionId: regradeQuestionId.trim(),
        action: regradeAction,
        reason: regradeReason.trim(),
        idempotencyKey: `ui-${examId}-${regradeQuestionId.trim()}-${Date.now()}`,
      });
      return res.data;
    },
    onSuccess: (data) => {
      if (data) {
        toast({
          tone: 'success',
          title: t('phase21.regradeSuccess', {
            affected: data.affectedAttemptCount,
            changed: data.scoreChangedCount,
          }),
        });
      }
      setRegradeReason('');
      void queryClient.invalidateQueries({ queryKey: ['exam-regrade-runs', examId] });
      void queryClient.invalidateQueries({ queryKey: ['exam-stats'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <Dialog
      open={Boolean(examId)}
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
      title={t('phase21.regradeTitle')}
      size="lg"
    >
      <div className="space-y-5">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (regradeQuestionId.trim() && regradeReason.trim()) {
              runRegradeMutation.mutate();
            }
          }}
          className="space-y-3"
        >
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label="Question ID"
              required
              value={regradeQuestionId}
              onChange={(e) => setRegradeQuestionId(e.target.value)}
              placeholder="UUID"
            />
            <Select
              label={t('phase21.regradeAction')}
              value={regradeAction}
              onValueChange={(v) => setRegradeAction(v as RegradeAction)}
              options={[
                { value: 'VoidQuestionAwardAll', label: t('phase21.regradeVoid') },
                { value: 'ChangeCorrectOptions', label: t('phase21.regradeChange') },
                { value: 'AcceptMultipleOptions', label: t('phase21.regradeAcceptMultiple') },
              ]}
            />
          </div>
          <Textarea
            label={t('phase21.regradeReason')}
            required
            rows={2}
            value={regradeReason}
            onChange={(e) => setRegradeReason(e.target.value)}
          />
          <div className="flex justify-end">
            <Button type="submit" loading={runRegradeMutation.isPending}>
              {t('phase21.regradeRun')}
            </Button>
          </div>
        </form>

        <div className="border-t border-border-subtle pt-4 space-y-2">
          <h3 className="text-ds-sm font-semibold text-fg">{t('phase21.regradeHistory')}</h3>
          {regradeRunsQuery.isLoading ? (
            <CardSkeleton rows={2} />
          ) : (regradeRunsQuery.data?.length ?? 0) === 0 ? (
            <p className="text-ds-xs text-fg-secondary">{t('phase21.noRegradeRuns')}</p>
          ) : (
            <div className="space-y-2 max-h-60 overflow-y-auto">
              {regradeRunsQuery.data?.map((run) => (
                <div key={run.id} className="rounded-control border border-border p-3 text-ds-xs space-y-1">
                  <div className="flex items-center justify-between gap-2">
                    <Badge tone="info">{run.action}</Badge>
                    <span className="text-fg-secondary">
                      {run.affectedAttemptCount} / {run.scoreChangedCount} changed
                    </span>
                  </div>
                  <p className="text-fg">{run.reason}</p>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </Dialog>
  );
}
