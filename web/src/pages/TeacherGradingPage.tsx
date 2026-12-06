import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  CheckCircle2,
  ClipboardEdit,
  MessageSquareWarning,
  ShieldAlert,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Tabs,
  Textarea,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import type {
  FlaggedAttemptDto,
  GradeAppealDto,
  ManualGradingItemDto,
  ManualGradingQueueResponse,
} from '../lib/types';

export function TeacherGradingPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  // Manual grading modal
  const [gradingItem, setGradingItem] = useState<ManualGradingItemDto | null>(null);
  const [gradeScore, setGradeScore] = useState(0);
  const [gradeComment, setGradeComment] = useState('');

  // Appeal resolve modal
  const [resolvingAppeal, setResolvingAppeal] = useState<GradeAppealDto | null>(null);
  const [adjustedScore, setAdjustedScore] = useState('');
  const [teacherResponse, setTeacherResponse] = useState('');

  // Anti-cheat review modal
  const [reviewingAttempt, setReviewingAttempt] = useState<FlaggedAttemptDto | null>(null);
  const [reviewNotes, setReviewNotes] = useState('');

  const queueQuery = useQuery({
    queryKey: ['manual-grading-queue'],
    queryFn: async () => (await api.get<ManualGradingQueueResponse>('/grading/queue?includeGraded=true')).data,
  });

  const appealsQuery = useQuery({
    queryKey: ['grade-appeals'],
    queryFn: async () => (await api.get<GradeAppealDto[]>('/appeals')).data,
  });

  const flaggedQuery = useQuery({
    queryKey: ['flagged-attempts'],
    queryFn: async () => (await api.get<FlaggedAttemptDto[]>('/attempts/flagged')).data,
  });

  const saveGradeMutation = useMutation({
    mutationFn: async () => {
      if (!gradingItem) return;
      await api.post(`/grading/answers/${gradingItem.answerId}`, {
        score: gradeScore,
        comment: gradeComment.trim() || null,
      });
    },
    onSuccess: () => {
      setGradingItem(null);
      toast({ tone: 'success', title: t('grading.gradeSaved') });
      void queryClient.invalidateQueries({ queryKey: ['manual-grading-queue'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const resolveAppealMutation = useMutation({
    mutationFn: async (approve: boolean) => {
      if (!resolvingAppeal) return;
      await api.post(`/appeals/${resolvingAppeal.id}/resolve`, {
        approve,
        adjustedScore: approve && adjustedScore.trim() !== '' ? Number(adjustedScore) : null,
        teacherResponse: teacherResponse.trim() || null,
      });
    },
    onSuccess: () => {
      setResolvingAppeal(null);
      toast({ tone: 'success', title: t('grading.appealResolved') });
      void queryClient.invalidateQueries({ queryKey: ['grade-appeals'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const reviewAttemptMutation = useMutation({
    mutationFn: async () => {
      if (!reviewingAttempt) return;
      await api.post(`/attempts/${reviewingAttempt.attemptId}/review`, {
        notes: reviewNotes.trim() || null,
      });
    },
    onSuccess: () => {
      setReviewingAttempt(null);
      toast({ tone: 'success', title: t('grading.reviewSaved') });
      void queryClient.invalidateQueries({ queryKey: ['flagged-attempts'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[{ label: t('nav.dashboard'), to: to('/teacher') }, { label: t('grading.title') }]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('grading.title')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('grading.subtitle')}</p>
      </div>

      <Tabs
        items={[
          {
            value: 'queue',
            label: `${t('grading.queueTab')} (${queueQuery.data?.pendingCount ?? 0})`,
            icon: <ClipboardEdit className="h-4 w-4" />,
            content: queueQuery.isError ? (
              <ErrorState
                title={t('common.somethingWentWrong')}
                description={extractErrorMessage(queueQuery.error)}
                onRetry={() => void queueQuery.refetch()}
              />
            ) : queueQuery.isLoading ? (
              <CardSkeleton rows={4} />
            ) : (
              <div className="space-y-4">
                <div className="flex flex-wrap gap-2">
                  <Badge tone="warning">
                    {t('grading.pendingCount', { count: queueQuery.data?.pendingCount ?? 0 })}
                  </Badge>
                  <Badge tone="success">
                    {t('grading.gradedCount', { count: queueQuery.data?.gradedCount ?? 0 })}
                  </Badge>
                </div>

                {(queueQuery.data?.items.length ?? 0) === 0 ? (
                  <EmptyState icon={<ClipboardEdit className="h-5 w-5" />} title={t('grading.noPendingEssays')} />
                ) : (
                  <div className="space-y-3">
                    {queueQuery.data!.items.map((item) => (
                      <Card key={item.answerId} padding="md" className="space-y-3">
                        <div className="flex flex-wrap items-start justify-between gap-3">
                          <div>
                            <div className="text-ds-xs text-fg-secondary">
                              {item.examTitle} · <strong className="text-fg">{item.studentName}</strong>
                            </div>
                            <p className="mt-1 text-ds-sm font-medium text-fg">{item.questionContent}</p>
                          </div>
                          <div className="flex items-center gap-2">
                            <Badge tone={item.requiresManualGrading ? 'warning' : 'success'}>
                              {item.requiresManualGrading
                                ? `0 / ${item.maxPoints}`
                                : `${item.earnedPoints ?? 0} / ${item.maxPoints}`}
                            </Badge>
                            <Button
                              variant={item.requiresManualGrading ? 'primary' : 'secondary'}
                              size="sm"
                              onClick={() => {
                                setGradingItem(item);
                                setGradeScore(item.earnedPoints ?? 0);
                                setGradeComment(item.teacherComment ?? '');
                              }}
                            >
                              {t('grading.saveGrade')}
                            </Button>
                          </div>
                        </div>

                        <div className="rounded-control bg-surface p-3 text-ds-sm text-fg whitespace-pre-wrap">
                          <div className="text-ds-xs font-semibold text-fg-secondary mb-1">
                            {t('grading.studentAnswer')}
                          </div>
                          {item.studentTextAnswer || '-'}
                        </div>
                      </Card>
                    ))}
                  </div>
                )}
              </div>
            ),
          },
          {
            value: 'appeals',
            label: `${t('grading.appealsTab')} (${(appealsQuery.data ?? []).filter((a) => a.status === 'Pending').length})`,
            icon: <MessageSquareWarning className="h-4 w-4" />,
            content: appealsQuery.isError ? (
              <ErrorState
                title={t('common.somethingWentWrong')}
                description={extractErrorMessage(appealsQuery.error)}
                onRetry={() => void appealsQuery.refetch()}
              />
            ) : appealsQuery.isLoading ? (
              <CardSkeleton rows={4} />
            ) : (appealsQuery.data?.length ?? 0) === 0 ? (
              <EmptyState icon={<MessageSquareWarning className="h-5 w-5" />} title={t('grading.noAppeals')} />
            ) : (
              <div className="space-y-3">
                {appealsQuery.data!.map((ap) => (
                  <Card key={ap.id} padding="md" className="space-y-2.5">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div>
                        <div className="text-ds-sm font-semibold text-fg">
                          {ap.studentName} · <span className="font-normal text-fg-secondary">{ap.examTitle}</span>
                        </div>
                        <p className="mt-1 text-ds-sm text-fg">{ap.reason}</p>
                        <div className="mt-1 text-ds-xs text-fg-secondary">
                          {t('exams.result.score')}: {ap.originalScore}
                          {ap.adjustedScore !== null && ap.adjustedScore !== undefined && ` → ${ap.adjustedScore}`}
                          {' · '}
                          {new Date(ap.createdAt).toLocaleString(intlLocale)}
                        </div>
                      </div>
                      <div className="flex items-center gap-2">
                        <Badge
                          tone={
                            ap.status === 'Approved'
                              ? 'success'
                              : ap.status === 'Rejected'
                                ? 'danger'
                                : 'warning'
                          }
                        >
                          {ap.status}
                        </Badge>
                        {ap.status === 'Pending' && (
                          <Button
                            size="sm"
                            onClick={() => {
                              setResolvingAppeal(ap);
                              setAdjustedScore(String(ap.originalScore));
                              setTeacherResponse('');
                            }}
                          >
                            {t('common.edit')}
                          </Button>
                        )}
                      </div>
                    </div>
                    {ap.teacherResponse && (
                      <div className="rounded-control bg-surface px-3 py-2 text-ds-xs text-fg-secondary">
                        <strong className="text-fg">{t('grading.teacherResponse')}: </strong>
                        {ap.teacherResponse}
                      </div>
                    )}
                  </Card>
                ))}
              </div>
            ),
          },
          {
            value: 'anticheat',
            label: `${t('grading.antiCheatTab')} (${flaggedQuery.data?.length ?? 0})`,
            icon: <ShieldAlert className="h-4 w-4" />,
            content: flaggedQuery.isError ? (
              <ErrorState
                title={t('common.somethingWentWrong')}
                description={extractErrorMessage(flaggedQuery.error)}
                onRetry={() => void flaggedQuery.refetch()}
              />
            ) : flaggedQuery.isLoading ? (
              <CardSkeleton rows={4} />
            ) : (flaggedQuery.data?.length ?? 0) === 0 ? (
              <EmptyState icon={<ShieldAlert className="h-5 w-5" />} title={t('grading.noFlagged')} />
            ) : (
              <div className="space-y-3">
                {flaggedQuery.data!.map((att) => (
                  <Card key={att.attemptId} padding="md" className="space-y-2.5">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div>
                        <div className="text-ds-sm font-semibold text-fg">
                          {att.studentName}{' '}
                          <span className="font-normal text-fg-secondary">({att.studentEmail})</span>
                        </div>
                        <div className="text-ds-xs text-fg-secondary mt-0.5">
                          {att.examTitle} · {t('exams.result.score')}: {att.score}/{att.maxScore}
                        </div>
                      </div>
                      <div className="flex flex-wrap items-center gap-2">
                        <Badge
                          tone={att.suspicionScore >= 40 ? 'danger' : 'warning'}
                          icon={<AlertTriangle className="h-3 w-3" />}
                        >
                          {t('grading.suspicionScore')}: {att.suspicionScore} ({t('grading.eventsCount', { count: att.suspiciousEventCount })})
                        </Badge>
                        <Badge
                          tone={att.reviewedAt ? 'success' : 'neutral'}
                          icon={att.reviewedAt ? <CheckCircle2 className="h-3 w-3" /> : undefined}
                        >
                          {att.reviewedAt ? t('grading.reviewed') : t('grading.unreviewed')}
                        </Badge>
                        <Button
                          variant="secondary"
                          size="sm"
                          onClick={() => {
                            setReviewingAttempt(att);
                            setReviewNotes(att.reviewNotes ?? '');
                          }}
                        >
                          {t('grading.markReviewed')}
                        </Button>
                      </div>
                    </div>
                    {att.reviewNotes && (
                      <div className="rounded-control bg-surface px-3 py-2 text-ds-xs text-fg-secondary">
                        <strong className="text-fg">{t('grading.reviewNotes')}: </strong>
                        {att.reviewNotes}
                      </div>
                    )}
                  </Card>
                ))}
              </div>
            ),
          },
        ]}
      />

      {/* Grade Essay Dialog */}
      <Dialog
        open={Boolean(gradingItem)}
        onOpenChange={(open) => !open && setGradingItem(null)}
        title={t('grading.saveGrade')}
        size="md"
      >
        {gradingItem && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              saveGradeMutation.mutate();
            }}
            className="space-y-4"
          >
            <div className="rounded-control bg-surface p-3 text-ds-sm text-fg">
              {gradingItem.studentTextAnswer || '-'}
            </div>
            <Input
              label={`${t('grading.enterScore')} (0 – ${gradingItem.maxPoints})`}
              type="number"
              min={0}
              max={gradingItem.maxPoints}
              step="0.25"
              required
              value={gradeScore}
              onChange={(e) => setGradeScore(Number(e.target.value))}
            />
            <Textarea
              label={t('grading.comment')}
              value={gradeComment}
              onChange={(e) => setGradeComment(e.target.value)}
            />
            <div className="flex justify-end gap-2">
              <Button variant="secondary" onClick={() => setGradingItem(null)}>
                {t('common.cancel')}
              </Button>
              <Button type="submit" loading={saveGradeMutation.isPending}>
                {t('grading.saveGrade')}
              </Button>
            </div>
          </form>
        )}
      </Dialog>

      {/* Resolve Appeal Dialog */}
      <Dialog
        open={Boolean(resolvingAppeal)}
        onOpenChange={(open) => !open && setResolvingAppeal(null)}
        title={t('grading.appealsTab')}
        size="md"
      >
        {resolvingAppeal && (
          <div className="space-y-4">
            <p className="text-ds-sm text-fg">{resolvingAppeal.reason}</p>
            <Input
              label={t('grading.adjustedScore')}
              type="number"
              min={0}
              step="0.25"
              value={adjustedScore}
              onChange={(e) => setAdjustedScore(e.target.value)}
            />
            <Textarea
              label={t('grading.teacherResponse')}
              value={teacherResponse}
              onChange={(e) => setTeacherResponse(e.target.value)}
            />
            <div className="flex justify-end gap-2">
              <Button
                variant="danger"
                loading={resolveAppealMutation.isPending}
                onClick={() => resolveAppealMutation.mutate(false)}
              >
                {t('grading.reject')}
              </Button>
              <Button
                variant="primary"
                loading={resolveAppealMutation.isPending}
                onClick={() => resolveAppealMutation.mutate(true)}
              >
                {t('grading.approve')}
              </Button>
            </div>
          </div>
        )}
      </Dialog>

      {/* Review Flagged Attempt Dialog */}
      <Dialog
        open={Boolean(reviewingAttempt)}
        onOpenChange={(open) => !open && setReviewingAttempt(null)}
        title={t('grading.markReviewed')}
        size="sm"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            reviewAttemptMutation.mutate();
          }}
          className="space-y-4"
        >
          <Textarea
            label={t('grading.reviewNotes')}
            value={reviewNotes}
            onChange={(e) => setReviewNotes(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setReviewingAttempt(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={reviewAttemptMutation.isPending}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
