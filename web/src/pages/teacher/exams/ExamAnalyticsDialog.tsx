import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  BarChart3,
  Download,
  ExternalLink,
  Flag,
  Lock,
  Printer,
  SlidersHorizontal,
  Trophy,
  Users,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Select,
  StatCard,
  Tabs,
  Textarea,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  AttemptEvidenceTimelineDto,
  ExamItemAnalysisDto,
  ExamQuestionAnalyticsDto,
  ExamStatisticsDto,
  RegradeAction,
  RegradeRunDto,
} from '../../../lib/types';
import type { ExamClassComparisonRowDto } from './types';

type LeaderboardRow = ExamStatisticsDto['leaderboard'][number];

interface ExamAnalyticsPanelProps {
  examId: string | null;
}

export function ExamAnalyticsPanel({ examId }: ExamAnalyticsPanelProps) {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [adjustTarget, setAdjustTarget] = useState<LeaderboardRow | null>(null);
  const [scoreDelta, setScoreDelta] = useState('');
  const [adjustReason, setAdjustReason] = useState('');

  const [reviewFlagTarget, setReviewFlagTarget] = useState<LeaderboardRow | null>(null);
  const [reviewFlagNotes, setReviewFlagNotes] = useState('');

  const activeEvidenceAttemptId = adjustTarget?.attemptId ?? reviewFlagTarget?.attemptId ?? null;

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

  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements-exam-analytics'],
    queryFn: async () =>
      (await api.get<{ features?: string[] }>('/tenants/entitlements')).data,
    staleTime: 60_000,
  });
  const hasClassComparisonAccess = (entitlementsQuery.data?.features ?? []).some(
    (f) => f.toLowerCase() === 'analytics.item_analysis'
  );

  const classComparisonQuery = useQuery({
    queryKey: ['exam-class-comparison', examId],
    queryFn: async () =>
      (await api.get<ExamClassComparisonRowDto[]>(`/exams/${examId}/class-comparison`)).data,
    enabled: Boolean(examId) && hasClassComparisonAccess,
  });

  const evidenceQuery = useQuery({
    queryKey: ['attempt-evidence', activeEvidenceAttemptId],
    queryFn: async () =>
      (await api.get<AttemptEvidenceTimelineDto>(`/attempts/${activeEvidenceAttemptId}/evidence`)).data,
    enabled: Boolean(activeEvidenceAttemptId),
  });

  const adjustScoreMutation = useMutation({
    mutationFn: async ({
      attemptId,
      delta,
      reason,
    }: {
      attemptId: string;
      delta: number;
      reason: string;
    }) => {
      await api.post(`/attempts/${attemptId}/interventions/adjust-score`, {
        scoreDelta: delta,
        reason,
        idempotencyKey: `adj-${attemptId}-${Date.now()}`,
      });
    },
    onSuccess: (_, variables) => {
      toast({
        tone: 'success',
        title: isVi ? 'Đã điều chỉnh điểm bài làm' : 'Attempt score adjusted',
      });
      setScoreDelta('');
      setAdjustReason('');
      void queryClient.invalidateQueries({ queryKey: ['exam-stats', examId] });
      void queryClient.invalidateQueries({ queryKey: ['attempt-evidence', variables.attemptId] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      }),
  });

  const reviewFlagMutation = useMutation({
    mutationFn: async ({ attemptId, notes }: { attemptId: string; notes: string }) => {
      await api.post(`/attempts/${attemptId}/review-flag`, {
        notes: notes.trim() || null,
      });
    },
    onSuccess: (_, variables) => {
      toast({
        tone: 'success',
        title: isVi ? 'Đã ghi nhận kết quả rà soát' : 'Review flag conclusion saved',
      });
      setReviewFlagTarget(null);
      setReviewFlagNotes('');
      void queryClient.invalidateQueries({ queryKey: ['exam-stats', examId] });
      void queryClient.invalidateQueries({ queryKey: ['attempt-evidence', variables.attemptId] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      }),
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
          <div className="flex flex-wrap items-center gap-2 print:hidden">
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Printer className="h-3.5 w-3.5" />}
              onClick={() => window.print()}
            >
              {isVi ? 'In / Xuất PDF' : 'Print / Export PDF Report'}
            </Button>
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Download className="h-3.5 w-3.5" />}
              onClick={() => void handleExportCsv(stats.examId)}
            >
              {t('grading.exportCsv')}
            </Button>
          </div>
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
                        <th className="px-4 py-2.5 text-right">{isVi ? 'Thao tác' : 'Actions'}</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-border-subtle">
                      {stats.leaderboard.map((row) => (
                        <tr key={row.attemptId ?? `${row.rank}-${row.studentEmail}`} className="hover:bg-surface">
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
                          <td className="px-4 py-2.5 text-right">
                            {row.attemptId ? (
                              <div className="inline-flex flex-wrap items-center justify-end gap-1.5">
                                <Link
                                  to={to(`/student/attempts/${row.attemptId}/result`)}
                                  className="inline-flex items-center gap-1 rounded-pill border border-border bg-bg px-2.5 h-8 text-ds-xs font-medium text-fg hover:bg-surface-hover transition-colors"
                                >
                                  <ExternalLink className="h-3.5 w-3.5" />
                                  {isVi ? 'Bài làm' : 'Result'}
                                </Link>
                                <Button
                                  size="sm"
                                  variant="secondary"
                                  leftIcon={<SlidersHorizontal className="h-3.5 w-3.5" />}
                                  onClick={() => {
                                    setScoreDelta('');
                                    setAdjustReason('');
                                    setAdjustTarget(row);
                                  }}
                                >
                                  {isVi ? 'Điều chỉnh điểm' : 'Adjust Score'}
                                </Button>
                                <Button
                                  size="sm"
                                  variant={row.flaggedForReview ? 'danger' : 'secondary'}
                                  leftIcon={<Flag className="h-3.5 w-3.5" />}
                                  onClick={() => {
                                    setReviewFlagNotes('');
                                    setReviewFlagTarget(row);
                                  }}
                                >
                                  {row.flaggedForReview
                                    ? isVi
                                      ? 'Rà soát cờ'
                                      : 'Review Flag'
                                    : isVi
                                      ? 'Ghi nhận rà soát'
                                      : 'Mark Reviewed'}
                                </Button>
                              </div>
                            ) : (
                              <span className="text-ds-xs text-fg-tertiary">-</span>
                            )}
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
            {
              value: 'class-comparison',
              label: isVi ? 'So sánh theo lớp (Pro)' : 'Class Comparison (Pro)',
              icon: <Users className="h-4 w-4" />,
              content: entitlementsQuery.isLoading ? (
                <CardSkeleton rows={3} />
              ) : !hasClassComparisonAccess ? (
                <div className="rounded-card border border-border bg-surface/60 p-6 text-center space-y-2.5">
                  <div className="mx-auto flex h-10 w-10 items-center justify-center rounded-full bg-primary/10 text-primary">
                    <Lock className="h-5 w-5" />
                  </div>
                  <div className="flex items-center justify-center gap-2">
                    <h3 className="text-ds-base font-semibold text-fg">
                      {isVi ? 'So sánh hiệu suất giữa các lớp' : 'Cross-Class Performance Comparison'}
                    </h3>
                    <Badge tone="info">Pro</Badge>
                  </div>
                  <p className="mx-auto max-w-md text-ds-sm text-fg-secondary">
                    {isVi
                      ? 'Tính năng so sánh tỷ lệ nộp bài, điểm trung bình/cao nhất/thấp nhất và tỷ lệ đạt giữa các lớp thuộc gói Pro (analytics.item_analysis).'
                      : 'Compare submission turnout, average/highest/lowest scores, and pass rates across assigned classes with a Pro plan (analytics.item_analysis).'}
                  </p>
                </div>
              ) : classComparisonQuery.isLoading ? (
                <CardSkeleton rows={3} />
              ) : classComparisonQuery.isError ? (
                <ErrorState
                  title={t('common.somethingWentWrong')}
                  description={extractErrorMessage(classComparisonQuery.error)}
                  onRetry={() => void classComparisonQuery.refetch()}
                  retryLabel={t('common.retry')}
                />
              ) : (classComparisonQuery.data?.length ?? 0) === 0 ? (
                <EmptyState
                  icon={<Users className="h-5 w-5" />}
                  title={
                    isVi
                      ? 'Chưa có dữ liệu lớp học để so sánh'
                      : 'No assigned classes with comparison data yet'
                  }
                />
              ) : (
                <div className="overflow-x-auto rounded-card border border-border">
                  <table className="w-full text-left text-ds-sm">
                    <thead className="bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
                      <tr>
                        <th className="px-4 py-2.5">{isVi ? 'Lớp học' : 'Class'}</th>
                        <th className="px-4 py-2.5 text-right">{isVi ? 'Đã nộp / Sĩ số' : 'Submitted / Enrolled'}</th>
                        <th className="px-4 py-2.5 text-right">{isVi ? 'Điểm TB' : 'Avg Score'}</th>
                        <th className="px-4 py-2.5 text-right">{isVi ? 'Cao nhất / Thấp nhất' : 'High / Low'}</th>
                        <th className="px-4 py-2.5 w-48">{isVi ? 'Tỷ lệ đạt' : 'Pass Rate'}</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-border-subtle">
                      {classComparisonQuery.data?.map((row) => {
                        const passRate = Math.max(0, Math.min(100, Math.round(row.passRatePercent)));
                        return (
                          <tr key={row.classGroupId} className="hover:bg-surface">
                            <td className="px-4 py-2.5">
                              <div className="font-medium text-fg">{row.className}</div>
                              <div className="text-ds-xs font-mono text-fg-secondary">{row.classCode}</div>
                            </td>
                            <td className="px-4 py-2.5 text-right tabular-nums">
                              <span className="font-semibold text-fg">{row.submittedStudents}</span>
                              <span className="text-fg-secondary"> / {row.enrolledStudents}</span>
                            </td>
                            <td className="px-4 py-2.5 text-right font-semibold tabular-nums">
                              {typeof row.averageScore === 'number' ? row.averageScore.toFixed(2) : '-'}
                            </td>
                            <td className="px-4 py-2.5 text-right tabular-nums text-fg-secondary">
                              {typeof row.highestScore === 'number' ? row.highestScore : '-'} /{' '}
                              {typeof row.lowestScore === 'number' ? row.lowestScore : '-'}
                            </td>
                            <td className="px-4 py-2.5">
                              <div className="flex items-center gap-2">
                                <div className="h-2 flex-1 overflow-hidden rounded-full bg-border-subtle">
                                  <div
                                    className={
                                      passRate >= 50
                                        ? 'h-full rounded-full bg-success transition-all'
                                        : 'h-full rounded-full bg-warning transition-all'
                                    }
                                    style={{ width: `${passRate}%` }}
                                  />
                                </div>
                                <span className="w-10 text-right text-ds-xs font-semibold tabular-nums text-fg">
                                  {passRate}%
                                </span>
                              </div>
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              ),
            },
          ]}
        />
      )}

      {/* Adjust Score + Evidence Interventions Dialog */}
      <Dialog
        open={Boolean(adjustTarget)}
        onOpenChange={(open) => {
          if (!open) {
            setAdjustTarget(null);
            setScoreDelta('');
            setAdjustReason('');
          }
        }}
        title={isVi ? 'Điều chỉnh điểm bài làm' : 'Adjust Attempt Score'}
        size="lg"
      >
        {adjustTarget?.attemptId && (
          <div className="space-y-5">
            <div className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-border-subtle bg-surface px-3.5 py-2.5 text-ds-xs">
              <div>
                <div className="font-semibold text-fg">{adjustTarget.studentName}</div>
                <div className="text-fg-secondary">{adjustTarget.studentEmail}</div>
              </div>
              <div className="text-right tabular-nums">
                <div className="text-fg-secondary">{isVi ? 'Điểm hiện tại' : 'Current score'}</div>
                <div className="font-semibold text-fg">
                  {adjustTarget.score} / {adjustTarget.maxScore}
                </div>
              </div>
            </div>

            <form
              onSubmit={(e) => {
                e.preventDefault();
                const parsedDelta = Number(scoreDelta);
                if (!adjustTarget.attemptId || !Number.isFinite(parsedDelta) || parsedDelta === 0 || !adjustReason.trim()) {
                  return;
                }
                adjustScoreMutation.mutate({
                  attemptId: adjustTarget.attemptId,
                  delta: parsedDelta,
                  reason: adjustReason.trim(),
                });
              }}
              className="space-y-3"
            >
              <Input
                label={isVi ? 'Mức điều chỉnh điểm (cộng/trừ)' : 'Score delta (+/-)'}
                type="number"
                step="0.25"
                required
                value={scoreDelta}
                onChange={(e) => setScoreDelta(e.target.value)}
                placeholder={isVi ? 'Ví dụ: 0.5 hoặc -0.5' : 'e.g. 0.5 or -0.5'}
                hint={
                  isVi
                    ? 'Nhập số dương để cộng điểm hoặc số âm để trừ điểm (khác 0).'
                    : 'Enter a positive value to add points or negative to deduct (non-zero).'
                }
              />
              <Textarea
                label={isVi ? 'Lý do điều chỉnh (bắt buộc)' : 'Reason for adjustment (required)'}
                required
                rows={3}
                value={adjustReason}
                onChange={(e) => setAdjustReason(e.target.value)}
                placeholder={
                  isVi
                    ? 'Nêu rõ lý do điều chỉnh điểm để lưu nhật ký kiểm toán...'
                    : 'Provide a clear reason for audit log and student notification...'
                }
              />
              <div className="flex justify-end gap-2">
                <Button
                  variant="secondary"
                  onClick={() => {
                    setAdjustTarget(null);
                    setScoreDelta('');
                    setAdjustReason('');
                  }}
                >
                  {isVi ? 'Đóng' : 'Close'}
                </Button>
                <Button
                  type="submit"
                  variant="primary"
                  loading={adjustScoreMutation.isPending}
                  disabled={
                    !scoreDelta.trim() ||
                    !Number.isFinite(Number(scoreDelta)) ||
                    Number(scoreDelta) === 0 ||
                    !adjustReason.trim()
                  }
                >
                  {isVi ? 'Áp dụng điều chỉnh' : 'Apply Adjustment'}
                </Button>
              </div>
            </form>

            <div className="border-t border-border-subtle pt-4 space-y-2.5">
              <div className="flex items-center justify-between">
                <h3 className="text-ds-sm font-semibold text-fg">
                  {isVi ? 'Lịch sử can thiệp & bằng chứng' : 'Intervention History & Evidence'}
                </h3>
                {evidenceQuery.data && (
                  <span className="text-ds-xs text-fg-secondary tabular-nums">
                    {isVi
                      ? `${evidenceQuery.data.suspiciousEventCount} sự kiện đáng ngờ`
                      : `${evidenceQuery.data.suspiciousEventCount} suspicious events`}
                  </span>
                )}
              </div>

              {evidenceQuery.isLoading ? (
                <CardSkeleton rows={2} />
              ) : (evidenceQuery.data?.interventions.length ?? 0) === 0 ? (
                <p className="text-ds-xs text-fg-secondary">
                  {isVi ? 'Chưa có can thiệp nào cho bài làm này.' : 'No interventions recorded for this attempt yet.'}
                </p>
              ) : (
                <div className="space-y-2 max-h-56 overflow-y-auto">
                  {evidenceQuery.data?.interventions.map((item) => (
                    <div key={item.id} className="rounded-control border border-border p-3 text-ds-xs space-y-1">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <div className="flex items-center gap-2">
                          <Badge tone="info">{item.action}</Badge>
                          {typeof item.scoreDelta === 'number' && (
                            <Badge tone={item.scoreDelta >= 0 ? 'success' : 'danger'}>
                              {item.scoreDelta > 0 ? `+${item.scoreDelta}` : item.scoreDelta}
                            </Badge>
                          )}
                          {typeof item.deltaMinutes === 'number' && (
                            <Badge tone="neutral">+{item.deltaMinutes}m</Badge>
                          )}
                        </div>
                        <span className="text-fg-secondary">
                          {new Date(item.performedAt).toLocaleString(intlLocale)}
                        </span>
                      </div>
                      <p className="text-fg whitespace-pre-wrap">{item.reason}</p>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        )}
      </Dialog>

      {/* Review Flag Conclusion Dialog */}
      <Dialog
        open={Boolean(reviewFlagTarget)}
        onOpenChange={(open) => {
          if (!open) {
            setReviewFlagTarget(null);
            setReviewFlagNotes('');
          }
        }}
        title={isVi ? 'Rà soát & kết luận bài làm' : 'Review Attempt Flag'}
        size="md"
      >
        {reviewFlagTarget?.attemptId && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!reviewFlagTarget.attemptId) return;
              reviewFlagMutation.mutate({
                attemptId: reviewFlagTarget.attemptId,
                notes: reviewFlagNotes,
              });
            }}
            className="space-y-4"
          >
            <div className="rounded-control border border-border-subtle bg-surface p-3 text-ds-xs space-y-1.5">
              <div className="flex items-center justify-between gap-2">
                <span className="font-semibold text-fg">{reviewFlagTarget.studentName}</span>
                {reviewFlagTarget.flaggedForReview && (
                  <Badge tone="warning" icon={<AlertTriangle className="h-3 w-3" />}>
                    {t('exams.teacher.flagged')}
                  </Badge>
                )}
              </div>
              {evidenceQuery.data?.reviewedAt && (
                <div className="text-fg-secondary">
                  {isVi ? 'Đã rà soát lần cuối: ' : 'Last reviewed: '}
                  {new Date(evidenceQuery.data.reviewedAt).toLocaleString(intlLocale)}
                  {evidenceQuery.data.reviewNotes && ` - ${evidenceQuery.data.reviewNotes}`}
                </div>
              )}
            </div>

            <Textarea
              label={isVi ? 'Ghi chú kết luận rà soát' : 'Review conclusion notes'}
              rows={3}
              value={reviewFlagNotes}
              onChange={(e) => setReviewFlagNotes(e.target.value)}
              placeholder={
                isVi
                  ? 'Ví dụ: Đã kiểm tra nhật ký chuyển tab, xác nhận không có dấu hiệu gian lận...'
                  : 'e.g. Verified suspicious events log, no academic integrity violation found...'
              }
            />

            <div className="flex justify-end gap-2">
              <Button
                variant="secondary"
                onClick={() => {
                  setReviewFlagTarget(null);
                  setReviewFlagNotes('');
                }}
              >
                {isVi ? 'Hủy' : 'Cancel'}
              </Button>
              <Button type="submit" variant="primary" loading={reviewFlagMutation.isPending}>
                {isVi ? 'Lưu kết luận rà soát' : 'Save Review'}
              </Button>
            </div>
          </form>
        )}
      </Dialog>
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
