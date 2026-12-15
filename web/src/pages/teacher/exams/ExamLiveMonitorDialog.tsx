import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Megaphone, ShieldAlert } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  CardSkeleton,
  Dialog,
  ErrorState,
  StatCard,
  useToast,
} from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import type { AttemptEvidenceTimelineDto, ExamLiveMonitorDto } from '../../../lib/types';

interface ExamLiveMonitorDialogProps {
  examId: string | null;
  onClose: () => void;
}

export function ExamLiveMonitorDialog({ examId, onClose }: ExamLiveMonitorDialogProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [evidenceAttemptId, setEvidenceAttemptId] = useState<string | null>(null);

  const liveMonitorQuery = useQuery({
    queryKey: ['exam-live-monitor', examId],
    queryFn: async () => (await api.get<ExamLiveMonitorDto>(`/exams/${examId}/live-monitor`)).data,
    enabled: Boolean(examId),
    refetchInterval: examId ? 6000 : false,
  });

  const evidenceQuery = useQuery({
    queryKey: ['attempt-evidence', evidenceAttemptId],
    queryFn: async () => (await api.get<AttemptEvidenceTimelineDto>(`/attempts/${evidenceAttemptId}/evidence`)).data,
    enabled: Boolean(evidenceAttemptId),
  });

  const publishResultsMutation = useMutation({
    mutationFn: async (targetExamId: string) =>
      (await api.post<{ alreadyPublished: boolean; notifiedCount: number }>(`/exams/${targetExamId}/publish-results`)).data,
    onSuccess: (res) => {
      toast({
        tone: 'success',
        title: res.alreadyPublished
          ? t('phase22.resultsAlreadyPublished')
          : t('phase22.resultsPublished', { count: res.notifiedCount }),
      });
      void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', examId] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const extendTimeMutation = useMutation({
    mutationFn: async ({
      examId: targetExamId,
      attemptId,
      extraMinutes,
      reason,
    }: {
      examId: string;
      attemptId?: string;
      extraMinutes: number;
      reason: string;
    }) => {
      await api.post(`/exams/${targetExamId}/interventions/extend-time`, {
        attemptId: attemptId ?? null,
        extraMinutes,
        reason,
        idempotencyKey: `ext-${targetExamId}-${attemptId ?? 'all'}-${Date.now()}`,
      });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', examId] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const forceSubmitMutation = useMutation({
    mutationFn: async ({ attemptId, reason }: { attemptId: string; reason: string }) => {
      await api.post(`/attempts/${attemptId}/interventions/force-submit`, {
        reason,
        idempotencyKey: `fs-${attemptId}-${Date.now()}`,
      });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', examId] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const reopenAttemptMutation = useMutation({
    mutationFn: async ({ attemptId, reason }: { attemptId: string; reason: string }) => {
      await api.post(`/attempts/${attemptId}/interventions/reopen`, {
        extraMinutes: 15,
        reason,
        idempotencyKey: `reopen-${attemptId}-${Date.now()}`,
      });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', examId] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const recordIncidentMutation = useMutation({
    mutationFn: async ({ attemptId, note }: { attemptId: string; note: string }) => {
      await api.post(`/attempts/${attemptId}/interventions/incident`, {
        note,
        idempotencyKey: `inc-${attemptId}-${Date.now()}`,
      });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', examId] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <>
      {/* Live Monitor Dialog (6s polling + ETag) */}
      <Dialog
        open={Boolean(examId)}
        onOpenChange={(open) => {
          if (!open) onClose();
        }}
        title={t('phase22.liveMonitorTitle')}
        size="lg"
      >
        {liveMonitorQuery.isLoading ? (
          <CardSkeleton rows={4} />
        ) : liveMonitorQuery.isError ? (
          <ErrorState
            title={t('common.somethingWentWrong')}
            description={extractErrorMessage(liveMonitorQuery.error)}
            onRetry={() => void liveMonitorQuery.refetch()}
            retryLabel={t('common.retry')}
          />
        ) : liveMonitorQuery.data ? (
          <div className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-2 flex-1">
                <StatCard label={t('phase22.notStarted')} value={liveMonitorQuery.data.notStartedCount} />
                <StatCard label={t('phase22.inProgress')} value={liveMonitorQuery.data.inProgressCount} tone="info" />
                <StatCard label={t('phase22.submitted')} value={liveMonitorQuery.data.submittedCount} tone="success" />
                <StatCard
                  label={t('phase22.flagged')}
                  value={liveMonitorQuery.data.flaggedCount}
                  tone={liveMonitorQuery.data.flaggedCount > 0 ? 'warning' : 'default'}
                />
              </div>
            </div>

            <div className="flex flex-wrap items-center justify-end gap-2">
              <Button
                size="sm"
                variant="secondary"
                onClick={() => {
                  const reason = window.prompt(t('phase22.extendTimeExam'), 'Network interruption');
                  if (reason?.trim() && examId) {
                    extendTimeMutation.mutate({ examId, extraMinutes: 10, reason: reason.trim() });
                  }
                }}
              >
                {t('phase22.extendTimeExam')}
              </Button>
              <Button
                size="sm"
                variant="primary"
                leftIcon={<Megaphone className="h-3.5 w-3.5" />}
                loading={publishResultsMutation.isPending}
                onClick={() => examId && publishResultsMutation.mutate(examId)}
              >
                {t('phase22.publishResults')}
              </Button>
            </div>

            <div className="space-y-2 max-h-96 overflow-y-auto">
              {liveMonitorQuery.data.students.map((st) => (
                <div
                  key={st.studentId}
                  className="rounded-control border border-border p-3 flex flex-wrap items-center justify-between gap-2 text-ds-xs"
                >
                  <div className="min-w-0 space-y-0.5">
                    <div className="flex items-center gap-2">
                      <span className="font-medium text-fg">{st.studentName}</span>
                      <Badge
                        tone={
                          st.monitorStatus === 'InProgress'
                            ? 'info'
                            : st.monitorStatus === 'NotStarted'
                              ? 'neutral'
                              : 'success'
                        }
                      >
                        {st.monitorStatus}
                      </Badge>
                      {st.flaggedForReview && (
                        <Badge tone="danger" icon={<ShieldAlert className="h-3 w-3" />}>
                          {st.suspiciousEventCount} ({st.suspicionScore})
                        </Badge>
                      )}
                    </div>
                    <div className="text-fg-secondary">
                      {st.answeredCount}/{st.totalQuestions} · {Math.ceil(st.remainingSeconds / 60)}m
                      {st.score !== null && st.score !== undefined ? ` · ${st.score}/${st.maxScore}` : ''}
                    </div>
                  </div>

                  {st.attemptId && (
                    <div className="flex flex-wrap items-center gap-1">
                      {st.monitorStatus === 'InProgress' && (
                        <>
                          <Button
                            size="sm"
                            variant="text"
                            onClick={() =>
                              examId &&
                              extendTimeMutation.mutate({
                                examId,
                                attemptId: st.attemptId!,
                                extraMinutes: 10,
                                reason: 'Proctor extended time',
                              })
                            }
                          >
                            {t('phase22.extendTimeStudent')}
                          </Button>
                          <Button
                            size="sm"
                            variant="text"
                            onClick={() =>
                              forceSubmitMutation.mutate({
                                attemptId: st.attemptId!,
                                reason: 'Proctor force submit',
                              })
                            }
                          >
                            {t('phase22.forceSubmit')}
                          </Button>
                        </>
                      )}
                      {st.monitorStatus !== 'InProgress' && (
                        <Button
                          size="sm"
                          variant="text"
                          onClick={() =>
                            reopenAttemptMutation.mutate({
                              attemptId: st.attemptId!,
                              reason: 'Accidental early submit',
                            })
                          }
                        >
                          {t('phase22.reopenAttempt')}
                        </Button>
                      )}
                      <Button
                        size="sm"
                        variant="text"
                        onClick={() => {
                          const note = window.prompt(t('phase22.recordIncident'));
                          if (note?.trim()) recordIncidentMutation.mutate({ attemptId: st.attemptId!, note: note.trim() });
                        }}
                      >
                        {t('phase22.recordIncident')}
                      </Button>
                      <Button
                        size="sm"
                        variant="text"
                        onClick={() => setEvidenceAttemptId(st.attemptId!)}
                      >
                        {t('phase22.evidenceTimeline')}
                      </Button>
                    </div>
                  )}
                </div>
              ))}
            </div>
          </div>
        ) : null}
      </Dialog>

      {/* Anti-cheat Evidence Timeline Dialog */}
      <Dialog
        open={Boolean(evidenceAttemptId)}
        onOpenChange={(open) => {
          if (!open) setEvidenceAttemptId(null);
        }}
        title={t('phase22.evidenceTitle')}
        size="lg"
      >
        {evidenceQuery.isLoading ? (
          <CardSkeleton rows={3} />
        ) : evidenceQuery.data ? (
          <div className="space-y-4 text-ds-xs">
            <div className="flex flex-wrap items-center gap-2">
              <span className="font-semibold text-ds-sm text-fg">{evidenceQuery.data.studentName}</span>
              <Badge tone={evidenceQuery.data.flaggedForReview ? 'danger' : 'neutral'}>
                Score: {evidenceQuery.data.suspicionScore}
              </Badge>
              {evidenceQuery.data.lastClientIp && (
                <Badge tone="neutral">IP: {evidenceQuery.data.lastClientIp}</Badge>
              )}
            </div>
            {evidenceQuery.data.incidentNotes && (
              <div className="rounded-control bg-surface p-2.5 whitespace-pre-wrap text-fg">
                {evidenceQuery.data.incidentNotes}
              </div>
            )}
            <div className="space-y-1.5 max-h-60 overflow-y-auto">
              {evidenceQuery.data.suspiciousEvents.map((ev) => (
                <div key={ev.id} className="rounded-control border border-border p-2 flex justify-between gap-2">
                  <span>
                    <strong className="text-fg">{ev.eventType}</strong>: {ev.details}
                  </span>
                  <span className="text-fg-secondary shrink-0">{new Date(ev.occurredAt).toLocaleTimeString()}</span>
                </div>
              ))}
              {evidenceQuery.data.interventions.map((iv) => (
                <div key={iv.id} className="rounded-control border border-primary/30 bg-primary/5 p-2 flex justify-between gap-2">
                  <span>
                    <strong className="text-primary">{iv.action}</strong>: {iv.reason}
                  </span>
                  <span className="text-fg-secondary shrink-0">{new Date(iv.performedAt).toLocaleTimeString()}</span>
                </div>
              ))}
            </div>
          </div>
        ) : null}
      </Dialog>
    </>
  );
}
