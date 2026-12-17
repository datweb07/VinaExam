import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Camera, Megaphone, Monitor, ShieldAlert } from 'lucide-react';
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
import type {
  AttemptEvidenceTimelineDto,
  ExamLiveMonitorDto,
  SuspiciousActivityDto,
} from '../../../lib/types';

interface FriendlyEventMeta {
  title: string;
  hint: string;
}

function getFriendlyEventMeta(eventType: string, isVi: boolean): FriendlyEventMeta {
  switch (eventType) {
    case 'DeviceOrIpChanged':
      return isVi
        ? {
          title: 'Thay đổi mạng / địa chỉ truy cập',
          hint: 'Có thể do chuyển Wi-Fi/4G, dùng VPN hoặc mở trên thiết bị khác - xem ảnh bằng chứng bên dưới',
        }
        : {
          title: 'Network / IP address changed',
          hint: 'May be caused by switching Wi-Fi/4G, using a VPN, or opening on another device - inspect the evidence image below',
        };
    case 'TabSwitch':
      return isVi
        ? {
          title: 'Chuyển sang tab khác',
          hint: 'Học viên đã rời khỏi tab làm bài để chuyển sang một tab trình duyệt khác.',
        }
        : {
          title: 'Switched browser tab',
          hint: 'The student switched away from the exam tab to another browser tab.',
        };
    case 'WindowBlur':
      return isVi
        ? {
          title: 'Rời khỏi cửa sổ làm bài',
          hint: 'Cửa sổ làm bài mất tiêu điểm - có thể học viên đã mở ứng dụng hoặc cửa sổ khác.',
        }
        : {
          title: 'Left exam window',
          hint: 'The exam window lost focus - the student may have switched to another app or window.',
        };
    case 'ConcurrentSession':
      return isVi
        ? {
          title: 'Mở thêm tab/thiết bị thứ 2',
          hint: 'Phát hiện bài thi đang được mở song song ở nhiều tab trình duyệt hoặc thiết bị khác.',
        }
        : {
          title: 'Opened a 2nd tab or device',
          hint: 'Detected another VinaExam tab or concurrent device session while taking the exam.',
        };
    case 'CopyPasteAttempt':
      return isVi
        ? {
          title: 'Thao tác sao chép / dán',
          hint: 'Học viên đã thử sao chép hoặc dán nội dung trong lúc làm bài.',
        }
        : {
          title: 'Copy / paste attempt',
          hint: 'The student attempted to copy or paste content during the exam.',
        };
    case 'FullscreenExit':
      return isVi
        ? {
          title: 'Thoát chế độ toàn màn hình',
          hint: 'Học viên đã thoát khỏi chế độ toàn màn hình trong lúc làm bài.',
        }
        : {
          title: 'Exited fullscreen mode',
          hint: 'The student exited fullscreen mode during the exam.',
        };
    case 'RightClick':
      return isVi
        ? {
          title: 'Mở menu chuột phải',
          hint: 'Học viên đã nhấn chuột phải trên trang làm bài.',
        }
        : {
          title: 'Right-click menu',
          hint: 'The student triggered the right-click context menu on the exam page.',
        };
    case 'WindowResize':
      return isVi
        ? {
          title: 'Thay đổi kích thước cửa sổ',
          hint: 'Cửa sổ trình duyệt bị thu nhỏ hoặc chia đôi màn hình.',
        }
        : {
          title: 'Resized exam window',
          hint: 'The browser window was resized or split-screened during the exam.',
        };
    default:
      return {
        title: eventType,
        hint: isVi ? 'Sự kiện giám sát được ghi nhận trong lúc làm bài.' : 'Proctoring event recorded during the exam.',
      };
  }
}

interface ExamLiveMonitorDialogProps {
  examId: string | null;
  onClose: () => void;
}

export function ExamLiveMonitorDialog({ examId, onClose }: ExamLiveMonitorDialogProps) {
  const { t, i18n } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const isVi = i18n.language.startsWith('vi');

  const [evidenceAttemptId, setEvidenceAttemptId] = useState<string | null>(null);
  const [lightboxEvent, setLightboxEvent] = useState<SuspiciousActivityDto | null>(null);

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
            <div className="space-y-2 max-h-96 overflow-y-auto pr-1">
              {evidenceQuery.data.suspiciousEvents.length === 0 &&
                evidenceQuery.data.interventions.length === 0 && (
                  <div className="rounded-control border border-border-subtle bg-surface/40 p-4 text-center text-fg-secondary">
                    {isVi ? 'Chưa ghi nhận sự kiện bất thường nào.' : 'No suspicious events recorded.'}
                  </div>
                )}
              {evidenceQuery.data.suspiciousEvents.map((ev) => {
                const friendly = getFriendlyEventMeta(ev.eventType, isVi);
                const isScreenShare = ev.captureMode === 'ScreenShare';
                return (
                  <div
                    key={ev.id}
                    className="rounded-control border border-border bg-bg p-3 space-y-2"
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div className="space-y-0.5 min-w-0">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <strong className="text-ds-sm text-fg">{friendly.title}</strong>
                          {ev.snapshotDataUrl && (
                            <Badge
                              tone={isScreenShare ? 'info' : 'neutral'}
                              icon={
                                isScreenShare ? (
                                  <Monitor className="h-3 w-3" />
                                ) : (
                                  <Camera className="h-3 w-3" />
                                )
                              }
                            >
                              {isScreenShare
                                ? isVi
                                  ? 'Chụp toàn màn hình'
                                  : 'Full-screen capture'
                                : isVi
                                  ? 'Ảnh trạng thái bài thi'
                                  : 'Exam state snapshot'}
                            </Badge>
                          )}
                        </div>
                        <p className="text-ds-xs text-fg-secondary">{friendly.hint}</p>
                        {ev.details && (
                          <p className="text-[11px] text-fg-secondary/80">{ev.details}</p>
                        )}
                      </div>
                      <span className="text-fg-secondary shrink-0 tabular-nums">
                        {new Date(ev.occurredAt).toLocaleTimeString(isVi ? 'vi-VN' : 'en-US', {
                          hour12: false,
                        })}
                      </span>
                    </div>

                    {ev.snapshotDataUrl && (
                      <button
                        type="button"
                        onClick={() => setLightboxEvent(ev)}
                        className="group relative block overflow-hidden rounded-control border border-border bg-surface/60 transition hover:border-primary focus:outline-none focus:ring-2 focus:ring-primary/40"
                        title={isVi ? 'Nhấn để phóng to ảnh bằng chứng' : 'Click to enlarge evidence snapshot'}
                      >
                        <img
                          src={ev.snapshotDataUrl}
                          alt={friendly.title}
                          className="h-28 w-48 object-cover transition duration-150 group-hover:scale-[1.02]"
                        />
                      </button>
                    )}
                  </div>
                );
              })}
              {evidenceQuery.data.interventions.map((iv) => (
                <div key={iv.id} className="rounded-control border border-primary/30 bg-primary/5 p-2.5 flex justify-between gap-2">
                  <span>
                    <strong className="text-primary">{iv.action}</strong>: {iv.reason}
                  </span>
                  <span className="text-fg-secondary shrink-0 tabular-nums">
                    {new Date(iv.performedAt).toLocaleTimeString(isVi ? 'vi-VN' : 'en-US', {
                      hour12: false,
                    })}
                  </span>
                </div>
              ))}
            </div>
          </div>
        ) : null}
      </Dialog>

      {/* Evidence Snapshot Lightbox Dialog */}
      <Dialog
        open={Boolean(lightboxEvent)}
        onOpenChange={(open) => {
          if (!open) setLightboxEvent(null);
        }}
        title={
          lightboxEvent
            ? getFriendlyEventMeta(lightboxEvent.eventType, isVi).title
            : ''
        }
        size="lg"
      >
        {lightboxEvent && (
          <div className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs">
              <Badge
                tone={lightboxEvent.captureMode === 'ScreenShare' ? 'info' : 'neutral'}
                icon={
                  lightboxEvent.captureMode === 'ScreenShare' ? (
                    <Monitor className="h-3 w-3" />
                  ) : (
                    <Camera className="h-3 w-3" />
                  )
                }
              >
                {lightboxEvent.captureMode === 'ScreenShare'
                  ? isVi
                    ? 'Chụp toàn màn hình'
                    : 'Full-screen capture'
                  : isVi
                    ? 'Ảnh trạng thái bài thi'
                    : 'Exam state snapshot'}
              </Badge>
              <span className="text-fg-secondary tabular-nums">
                {new Date(lightboxEvent.occurredAt).toLocaleString(isVi ? 'vi-VN' : 'en-US', {
                  hour12: false,
                })}
              </span>
            </div>

            {lightboxEvent.snapshotDataUrl && (
              <div className="overflow-hidden rounded-control border border-border bg-surface/40">
                <img
                  src={lightboxEvent.snapshotDataUrl}
                  alt={getFriendlyEventMeta(lightboxEvent.eventType, isVi).title}
                  className="w-full h-auto max-h-[65vh] object-contain"
                />
              </div>
            )}

            <div className="space-y-1 text-ds-xs">
              <p className="text-fg">
                {getFriendlyEventMeta(lightboxEvent.eventType, isVi).hint}
              </p>
              {lightboxEvent.details && (
                <p className="text-fg-secondary">{lightboxEvent.details}</p>
              )}
            </div>
          </div>
        )}
      </Dialog>
    </>
  );
}
