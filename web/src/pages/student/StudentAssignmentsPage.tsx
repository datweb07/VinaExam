import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  Award,
  CheckCircle2,
  ClipboardList,
  Clock,
  Download,
  Eye,
  FileText,
  Hourglass,
  Paperclip,
  Send,
  Users,
} from 'lucide-react';
import { FormEvent, useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { AssignmentRubricView } from '../../components/student/AssignmentRubricView';
import {
  AssignmentSubmissionUploader,
  downloadSignedAttachment,
  formatBytes,
} from '../../components/student/AssignmentSubmissionUploader';
import { StudentExtensionRequestButton } from '../../components/student/StudentExtensionRequestModal';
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
  Input,
  Textarea,
  useToast,
  type BadgeTone,
} from '../../components/ui';
import { parseKinds } from '../../features/assignments/AssignmentSetup';
import { StudentWorkPanel } from '../../features/assignments/StudentWorkPanel';
import { ResourceLink } from '../../features/center/ResourceLink';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type {
  AssignmentAttachmentDto,
  AssignmentExtensionRequestDto,
  ClassGroupDto,
  StudentAssignmentItemDto,
} from '../../lib/types';

function statusTone(status: string): BadgeTone {
  if (status === 'Graded') return 'success';
  if (status === 'Submitted') return 'info';
  if (status === 'AwaitingRelease') return 'info';
  if (status === 'Late') return 'warning';
  return 'neutral';
}

function formatDueCountdown(dueAtIso: string, t: (key: string, opts?: Record<string, unknown>) => string): {
  label: string;
  isPastDue: boolean;
  isUrgent: boolean;
} {
  const diffMs = new Date(dueAtIso).getTime() - Date.now();
  if (Number.isNaN(diffMs)) {
    return { label: '', isPastDue: false, isUrgent: false };
  }
  if (diffMs <= 0) {
    return { label: t('studentLms.pastDueLabel'), isPastDue: true, isUrgent: false };
  }
  const totalMinutes = Math.floor(diffMs / 60000);
  const days = Math.floor(totalMinutes / (60 * 24));
  const hours = Math.floor((totalMinutes % (60 * 24)) / 60);
  const minutes = totalMinutes % 60;
  const isUrgent = diffMs <= 48 * 60 * 60 * 1000;

  if (days > 0) {
    return { label: t('studentLms.dueCountdownDays', { days, hours }), isPastDue: false, isUrgent };
  }
  if (hours > 0) {
    return { label: t('studentLms.dueCountdownHours', { hours, minutes }), isPastDue: false, isUrgent };
  }
  return { label: t('studentLms.dueCountdownMinutes', { minutes: Math.max(1, minutes) }), isPastDue: false, isUrgent };
}

function countWords(text: string): number {
  const trimmed = text.trim();
  if (!trimmed) return 0;
  return trimmed.split(/\s+/).length;
}

function draftStorageKey(assignmentId: string): string {
  return `vinaexam_assignment_draft_${assignmentId}`;
}

interface SavedDraft {
  textContent: string;
  fileUrl: string;
  savedAt: string;
}

const STATUS_FILTERS = ['', 'DueSoon', 'NotSubmitted', 'Submitted', 'Late', 'AwaitingRelease', 'Graded'] as const;

export function StudentAssignmentsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const [searchParams] = useSearchParams();
  const [classFilter, setClassFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [detailTargetId, setDetailTargetId] = useState<string | null>(() => searchParams.get('assignment'));
  const [submitTarget, setSubmitTarget] = useState<StudentAssignmentItemDto | null>(null);
  const [textContent, setTextContent] = useState('');
  const [fileUrl, setFileUrl] = useState('');
  const [submitAttachments, setSubmitAttachments] = useState<AssignmentAttachmentDto[]>([]);
  const [isUploadingAttachment, setIsUploadingAttachment] = useState(false);
  const [draftSavedAt, setDraftSavedAt] = useState<string | null>(null);
  const [draftRestored, setDraftRestored] = useState(false);

  const classesQuery = useQuery({
    queryKey: ['student-assignments-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const extensionRequestsQuery = useQuery({
    queryKey: ['student-extension-requests'],
    queryFn: async () =>
      (await api.get<AssignmentExtensionRequestDto[]>('/students/me/extension-requests')).data,
  });

  const extensionByAssignment = useMemo(() => {
    const map = new Map<string, AssignmentExtensionRequestDto>();
    for (const req of extensionRequestsQuery.data ?? []) {
      if (!map.has(req.assignmentId)) {
        map.set(req.assignmentId, req);
      }
    }
    return map;
  }, [extensionRequestsQuery.data]);

  const assignmentsQuery = useQuery({
    queryKey: ['student-all-assignments', classFilter, statusFilter],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (classFilter) params.set('classGroupId', classFilter);
      if (statusFilter) params.set('status', statusFilter);
      const qs = params.toString();
      return (await api.get<StudentAssignmentItemDto[]>(`/students/me/assignments${qs ? `?${qs}` : ''}`)).data;
    },
  });

  const detailQuery = useQuery({
    queryKey: ['student-assignment-detail', detailTargetId],
    enabled: Boolean(detailTargetId),
    queryFn: async () => (await api.get<StudentAssignmentItemDto>(`/students/me/assignments/${detailTargetId}`)).data,
  });

  // Autosave text/fileUrl draft to localStorage while submit dialog is open
  useEffect(() => {
    if (!submitTarget) return;
    const key = draftStorageKey(submitTarget.assignmentId);
    const timer = window.setTimeout(() => {
      try {
        if (!textContent.trim() && !fileUrl.trim()) {
          localStorage.removeItem(key);
          setDraftSavedAt(null);
          return;
        }
        const nowIso = new Date().toISOString();
        const payload: SavedDraft = { textContent, fileUrl, savedAt: nowIso };
        localStorage.setItem(key, JSON.stringify(payload));
        setDraftSavedAt(nowIso);
      } catch {
        // Ignore quota/storage errors
      }
    }, 600);
    return () => window.clearTimeout(timer);
  }, [submitTarget, textContent, fileUrl]);

  const wordCount = useMemo(() => countWords(textContent), [textContent]);

  const { user } = useAuth();
  const kinds = parseKinds(submitTarget?.allowedSubmissionKinds);

  const submitMutation = useMutation({
    mutationFn: async () => {
      if (!submitTarget) return;
      await api.post(`/assignments/${submitTarget.assignmentId}/submissions`, {
        textContent: textContent.trim() || null,
        fileUrl: fileUrl.trim() || null,
      });
    },
    onSuccess: () => {
      const submittedId = submitTarget?.assignmentId;
      if (submittedId) {
        try {
          localStorage.removeItem(draftStorageKey(submittedId));
        } catch {
          // ignore
        }
      }
      setSubmitTarget(null);
      setTextContent('');
      setFileUrl('');
      setSubmitAttachments([]);
      setDraftSavedAt(null);
      setDraftRestored(false);
      void queryClient.invalidateQueries({ queryKey: ['student-all-assignments'] });
      if (submittedId) {
        void queryClient.invalidateQueries({ queryKey: ['student-assignment-detail', submittedId] });
      }
      void queryClient.invalidateQueries({ queryKey: ['student-nav-badges'] });
      if (submittedId) {
        void queryClient.invalidateQueries({ queryKey: ['student-work', submittedId] });
        setDetailTargetId(submittedId);
      }
      toast({ tone: 'success', title: t('center.work.receipt'), description: t('center.work.receiptAt') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  function openSubmitDialog(item: StudentAssignmentItemDto) {
    setSubmitTarget(item);
    setSubmitAttachments(item.attachments ?? []);
    setDraftRestored(false);
    setDraftSavedAt(null);

    try {
      const raw = localStorage.getItem(draftStorageKey(item.assignmentId));
      if (raw) {
        const parsed = JSON.parse(raw) as Partial<SavedDraft>;
        if (parsed.textContent || parsed.fileUrl) {
          setTextContent(parsed.textContent ?? '');
          setFileUrl(parsed.fileUrl ?? '');
          setDraftSavedAt(parsed.savedAt ?? null);
          setDraftRestored(true);
          return;
        }
      }
    } catch {
      // ignore corrupt draft
    }

    setTextContent(item.myTextContent ?? '');
    setFileUrl(item.myFileUrl ?? '');
  }

  function handleClearDraft() {
    if (!submitTarget) return;
    try {
      localStorage.removeItem(draftStorageKey(submitTarget.assignmentId));
    } catch {
      // ignore
    }
    setTextContent(submitTarget.myTextContent ?? '');
    setFileUrl(submitTarget.myFileUrl ?? '');
    setDraftSavedAt(null);
    setDraftRestored(false);
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (isUploadingAttachment) return;
    if (!textContent.trim() && !fileUrl.trim() && submitAttachments.length === 0) return;
    submitMutation.mutate();
  }

  const classes = classesQuery.data ?? [];
  const assignments = assignmentsQuery.data ?? [];
  const selectedFromList = detailTargetId
    ? assignments.find((x) => x.assignmentId === detailTargetId) ?? null
    : null;
  const detailItem = detailQuery.data ?? selectedFromList;

  function renderGradeReleaseBanner(item: StudentAssignmentItemDto) {
    if (item.gradeVisibilityState === 'Scheduled' && item.gradesPublishedAt) {
      return (
        <div className="flex items-start gap-2 rounded-control border border-border-subtle bg-surface/60 px-3 py-2 text-ds-xs text-fg-secondary">
          <Hourglass className="mt-0.5 h-3.5 w-3.5 shrink-0 text-accent" aria-hidden="true" />
          <span>
            {t('studentLms.gradeScheduledBanner', {
              time: new Date(item.gradesPublishedAt).toLocaleString(intlLocale),
            })}
          </span>
        </div>
      );
    }
    if (item.gradeVisibilityState === 'PendingRelease' || item.submissionStatus === 'AwaitingRelease') {
      return (
        <div className="flex items-start gap-2 rounded-control border border-border-subtle bg-surface/60 px-3 py-2 text-ds-xs text-fg-secondary">
          <Hourglass className="mt-0.5 h-3.5 w-3.5 shrink-0 text-accent" aria-hidden="true" />
          <span>{t('studentLms.gradePendingReleaseBanner')}</span>
        </div>
      );
    }
    return null;
  }

  function renderLatePenaltyBanner(item: StudentAssignmentItemDto) {
    const penalty = item.latePenaltyApplied ?? 0;
    if (!item.isGradePublished || penalty <= 0 || item.score === null || item.score === undefined) {
      return null;
    }
    const rawScore = Math.min(item.maxScore, Math.round((item.score + penalty) * 100) / 100);
    return (
      <div className="flex items-start gap-2 rounded-control border border-warning/30 bg-warning/10 px-3 py-2 text-ds-xs text-fg">
        <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0 text-warning" aria-hidden="true" />
        <span>
          {t('studentLms.latePenaltyAppliedBanner', {
            penalty,
            raw: rawScore,
            final: item.score,
            max: item.maxScore,
          })}
        </span>
      </div>
    );
  }

  function renderGroupInfo(item: StudentAssignmentItemDto) {
    if (!item.isGroupAssignment) return null;
    if (!item.studyGroupId || !item.studyGroupName) {
      return (
        <div className="flex items-start gap-2 rounded-control border border-warning/30 bg-warning/10 px-3 py-2 text-ds-xs text-fg">
          <Users className="mt-0.5 h-3.5 w-3.5 shrink-0 text-warning" aria-hidden="true" />
          <span>{t('studentLms.groupNotAssignedNotice')}</span>
        </div>
      );
    }

    return (
      <div className="rounded-control border border-border-subtle bg-surface/50 px-3 py-2.5 space-y-1.5 text-ds-xs">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <span className="inline-flex items-center gap-1.5 font-semibold text-fg">
            <Users className="h-3.5 w-3.5 text-accent shrink-0" aria-hidden="true" />
            {t('studentLms.groupPanelTitle', { name: item.studyGroupName })}
          </span>
          {item.submittedByStudentName && item.submittedAt && (
            <span className="text-fg-secondary tabular-nums">
              {t('studentLms.groupSubmittedBy', {
                name: item.submittedByStudentName,
                time: new Date(item.submittedAt).toLocaleString(intlLocale),
              })}
            </span>
          )}
        </div>
        {item.studyGroupMembers && item.studyGroupMembers.length > 0 && (
          <div className="flex flex-wrap gap-1.5">
            {item.studyGroupMembers.map((mem, idx) => (
              <span
                key={`${mem.fullName}_${idx}`}
                className="inline-flex items-center gap-1 rounded-full border border-border-subtle bg-bg px-2 py-0.5 text-[11px] text-fg"
              >
                <span>{mem.fullName}</span>
                {mem.isLeader && (
                  <span className="font-medium text-accent">({t('studentLms.groupLeaderTag')})</span>
                )}
                {mem.isMe && (
                  <span className="text-fg-secondary">· {t('studentLms.groupYouTag')}</span>
                )}
              </span>
            ))}
          </div>
        )}
        {item.submissionStatus !== 'NotSubmitted' && item.allowResubmission === false && (
          <p className="text-[11px] text-fg-secondary">{t('studentLms.groupAlreadySubmittedLocked')}</p>
        )}
      </div>
    );
  }

  function renderAttachmentChips(attachments?: AssignmentAttachmentDto[]) {
    if (!attachments || attachments.length === 0) return null;
    return (
      <div className="flex flex-wrap gap-1.5">
        {attachments.map((att) => (
          <button
            key={att.id}
            type="button"
            onClick={() => void downloadSignedAttachment(att)}
            className="inline-flex items-center gap-1.5 rounded-control border border-border-subtle bg-surface/60 px-2.5 py-1 text-ds-xs text-fg hover:border-accent hover:text-accent transition-colors"
          >
            <Paperclip className="h-3 w-3 shrink-0" aria-hidden="true" />
            <span className="max-w-[180px] truncate">{att.fileName}</span>
            <span className="text-[11px] text-fg-secondary tabular-nums">({formatBytes(att.sizeBytes)})</span>
            <Download className="h-3 w-3 shrink-0" aria-hidden="true" />
          </button>
        ))}
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[
            { label: t('nav.dashboard'), to: to('/student') },
            { label: t('nav.student.assignments') },
          ]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">
          {t('studentPortal.modules.assignments.title')}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {t('studentPortal.modules.assignments.description')}
        </p>
      </div>

      {/* Filters */}
      <div className="space-y-2.5">
        {classes.length > 0 && (
          <div className="flex flex-wrap gap-1.5">
            <Chip
              label={t('studentSchedule.allClasses')}
              selected={classFilter === ''}
              onClick={() => setClassFilter('')}
            />
            {classes.map((cls) => (
              <Chip
                key={cls.id}
                label={`${cls.name} (${cls.code})`}
                selected={classFilter === cls.id}
                onClick={() => setClassFilter(cls.id)}
              />
            ))}
          </div>
        )}

        <div className="flex flex-wrap gap-1.5">
          {STATUS_FILTERS.map((st) => (
            <Chip
              key={st || 'all'}
              label={st ? t(`studentLms.assignmentStatus.${st}`, { defaultValue: st }) : t('common.all')}
              selected={statusFilter === st}
              onClick={() => setStatusFilter(st)}
            />
          ))}
        </div>
      </div>

      {assignmentsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(assignmentsQuery.error)}
          onRetry={() => void assignmentsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : assignmentsQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : assignments.length === 0 ? (
        <Card>
          <EmptyState
            icon={<ClipboardList className="h-5 w-5" />}
            title={t('studentLms.noAssignmentsTitle')}
            description={t('studentLms.noAssignmentsDesc')}
          />
        </Card>
      ) : (
        <div className="space-y-3">
          {assignments.map((a) => {
            const countdown = formatDueCountdown(a.dueAt, t);
            const hasRubric = Boolean(a.rubricCriteriaJson);
            return (
              <Card key={a.assignmentId} padding="md" className="space-y-3">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div className="min-w-0 flex-1 space-y-1.5">
                    <div className="flex flex-wrap items-center gap-1.5">
                      <Badge tone="info">{a.className}</Badge>
                      <Badge
                        tone={statusTone(a.submissionStatus)}
                        icon={
                          a.submissionStatus === 'Graded' ? (
                            <CheckCircle2 className="h-3 w-3" />
                          ) : a.submissionStatus === 'AwaitingRelease' ? (
                            <Hourglass className="h-3 w-3" />
                          ) : undefined
                        }
                      >
                        {t(`studentLms.assignmentStatus.${a.submissionStatus}`, {
                          defaultValue: a.submissionStatus,
                        })}
                      </Badge>
                      {hasRubric && (
                        <Badge tone="neutral" icon={<Award className="h-3 w-3" />}>
                          {t('studentLms.hasRubricBadge')}
                        </Badge>
                      )}
                      {a.isGroupAssignment && (
                        <Badge tone="neutral" icon={<Users className="h-3 w-3" />}>
                          {t('studentLms.groupAssignmentBadge')}
                        </Badge>
                      )}
                    </div>

                    <h2 className="text-ds-base font-semibold text-fg">{a.title}</h2>
                    {a.description && (
                      <p className="line-clamp-2 text-ds-xs text-fg-secondary whitespace-pre-wrap">
                        {a.description}
                      </p>
                    )}

                    <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-ds-xs text-fg-secondary">
                      <span className="tabular-nums">
                        {t('studentLms.maxScoreLabel', { max: a.maxScore })}
                      </span>
                      {(a.latePenaltyPercentPerDay ?? 0) > 0 && (
                        <span>
                          {t('studentLms.latePolicyPenalty', { percent: a.latePenaltyPercentPerDay })}
                        </span>
                      )}
                      {a.allowResubmission === false && (
                        <span>{t('studentLms.resubmissionBlocked')}</span>
                      )}
                    </div>
                  </div>

                  <div className="flex flex-col items-end gap-2 shrink-0">
                    <div className="flex flex-col items-end gap-0.5 text-ds-xs">
                      <span className="inline-flex items-center gap-1 text-fg-secondary tabular-nums">
                        <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                        {t('studentLms.dueAt')}: {new Date(a.dueAt).toLocaleString(intlLocale)}
                      </span>
                      {a.submissionStatus === 'NotSubmitted' && countdown.label && (
                        <span
                          className={
                            countdown.isPastDue
                              ? 'font-medium text-danger'
                              : countdown.isUrgent
                                ? 'font-medium text-warning'
                                : 'text-fg-secondary'
                          }
                        >
                          {countdown.label}
                        </span>
                      )}
                    </div>

                    {a.isGradePublished && a.score !== null && a.score !== undefined && (
                      <Badge tone="success">
                        {t('studentResults.colScore')}: {a.score}/{a.maxScore}
                      </Badge>
                    )}

                    <div className="flex flex-wrap items-center justify-end gap-2">
                      <Button
                        variant="secondary"
                        size="sm"
                        leftIcon={<Eye className="h-3.5 w-3.5" />}
                        onClick={() => setDetailTargetId(a.assignmentId)}
                      >
                        {t('studentLms.viewDetailsBtn')}
                      </Button>
                      {a.canSubmitOrResubmit && (
                        <Button
                          variant="secondary"
                          size="sm"
                          leftIcon={<Send className="h-3.5 w-3.5" />}
                          onClick={() => openSubmitDialog(a)}
                        >
                          {a.submissionStatus === 'NotSubmitted'
                            ? t('studentLms.submitBtn')
                            : t('studentLms.resubmitBtn')}
                        </Button>
                      )}
                      {a.submissionStatus !== 'Graded' && (
                        <StudentExtensionRequestButton
                          assignmentId={a.assignmentId}
                          assignmentTitle={a.title}
                          currentDueAt={a.dueAt}
                          existingRequest={extensionByAssignment.get(a.assignmentId)}
                        />
                      )}
                    </div>
                  </div>
                </div>

                {renderGroupInfo(a)}
                {renderGradeReleaseBanner(a)}
                {renderLatePenaltyBanner(a)}

                {a.isGradePublished && a.feedback && (
                  <div className="rounded-control border border-border-subtle bg-surface/60 px-3.5 py-2.5 text-ds-xs text-fg">
                    <span className="font-semibold">{t('studentLms.teacherFeedback')}: </span>
                    <span className="text-fg-secondary whitespace-pre-wrap">{a.feedback}</span>
                  </div>
                )}

                {renderAttachmentChips(a.attachments)}

                {a.myFileUrl && (
                  <div className="text-ds-xs text-fg-secondary inline-flex items-center gap-1.5">
                    <FileText className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                    <ResourceLink
                      url={a.myFileUrl}
                      name={a.title}
                      className="text-accent hover:underline break-all"
                    >
                      {a.myFileUrl}
                    </ResourceLink>
                  </div>
                )}
              </Card>
            );
          })}
        </div>
      )}

      {/* Assignment Detail Dialog (Prompt, Policies, Rubric, Published Score/Feedback) */}
      <Dialog
        open={Boolean(detailTargetId)}
        onOpenChange={(open) => !open && setDetailTargetId(null)}
        title={detailItem?.title ?? ''}
        description={detailItem ? `${detailItem.className} (${detailItem.classCode})` : undefined}
        size="lg"
      >
        {detailQuery.isLoading && !detailItem ? (
          <CardSkeleton rows={3} />
        ) : detailItem ? (
          <div className="space-y-4">
            <div className="flex flex-wrap items-center gap-2">
              <Badge tone={statusTone(detailItem.submissionStatus)}>
                {t(`studentLms.assignmentStatus.${detailItem.submissionStatus}`, {
                  defaultValue: detailItem.submissionStatus,
                })}
              </Badge>
              <Badge tone="neutral">{t('studentLms.maxScoreLabel', { max: detailItem.maxScore })}</Badge>
              <Badge tone={detailItem.allowLateSubmission ? 'info' : 'warning'}>
                {detailItem.allowLateSubmission
                  ? (detailItem.latePenaltyPercentPerDay ?? 0) > 0
                    ? t('studentLms.latePolicyPenalty', { percent: detailItem.latePenaltyPercentPerDay })
                    : t('studentLms.latePolicyAllowed')
                  : t('studentLms.latePolicyBlocked')}
              </Badge>
              <Badge tone="neutral">
                {detailItem.allowResubmission === false
                  ? t('studentLms.resubmissionBlocked')
                  : t('studentLms.resubmissionAllowed')}
              </Badge>
            </div>

            <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs text-fg-secondary">
              <span className="inline-flex items-center gap-1 tabular-nums">
                <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                {t('studentLms.dueAt')}: {new Date(detailItem.dueAt).toLocaleString(intlLocale)}
              </span>
              {detailItem.submittedAt && (
                <span className="tabular-nums">
                  {t('studentLms.submittedAtLabel', {
                    time: new Date(detailItem.submittedAt).toLocaleString(intlLocale),
                  })}
                </span>
              )}
              {detailItem.isGradePublished && detailItem.gradedAt && (
                <span className="tabular-nums">
                  {t('studentLms.gradedAtLabel', {
                    time: new Date(detailItem.gradedAt).toLocaleString(intlLocale),
                  })}
                </span>
              )}
            </div>

            {detailItem.description && (
              <div className="rounded-control border border-border-subtle bg-surface/40 p-3.5 text-ds-sm text-fg whitespace-pre-wrap">
                {detailItem.description}
              </div>
            )}

            {renderGroupInfo(detailItem)}
            {renderGradeReleaseBanner(detailItem)}

            {detailItem.isGradePublished && detailItem.score !== null && detailItem.score !== undefined && (
              <div className="rounded-card border border-success/30 bg-success/10 p-3.5 space-y-2">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="text-ds-sm font-semibold text-fg">
                    {t('studentResults.colScore')}:{' '}
                    <span className="tabular-nums">
                      {detailItem.score} / {detailItem.maxScore}
                    </span>
                  </span>
                </div>
                {renderLatePenaltyBanner(detailItem)}
                {detailItem.feedback && (
                  <p className="text-ds-xs text-fg whitespace-pre-wrap">
                    <span className="font-semibold">{t('studentLms.teacherFeedback')}: </span>
                    {detailItem.feedback}
                  </p>
                )}
              </div>
            )}

            {detailItem.rubricCriteriaJson && (
              <AssignmentRubricView
                rubricTitle={detailItem.rubricTitle}
                rubricCriteriaJson={detailItem.rubricCriteriaJson}
                rubricScoresJson={detailItem.rubricScoresJson}
                isGradePublished={Boolean(detailItem.isGradePublished)}
              />
            )}

            {(detailItem.myTextContent ||
              detailItem.myFileUrl ||
              (detailItem.attachments && detailItem.attachments.length > 0)) && (
              <div className="rounded-control border border-border-subtle bg-surface/40 p-3.5 space-y-2.5">
                <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                  {t('studentLms.mySubmissionSection')}
                </h3>
                {detailItem.myTextContent && (
                  <p className="text-ds-sm text-fg whitespace-pre-wrap">{detailItem.myTextContent}</p>
                )}
                {renderAttachmentChips(detailItem.attachments)}
                {detailItem.myFileUrl && (
                  <div className="text-ds-xs text-fg-secondary inline-flex items-center gap-1.5">
                    <FileText className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                    <ResourceLink
                      url={detailItem.myFileUrl}
                      name={detailItem.title}
                      className="text-accent hover:underline break-all"
                    >
                      {detailItem.myFileUrl}
                    </ResourceLink>
                  </div>
                )}
              </div>
            )}

            {user && <StudentWorkPanel assignmentId={detailItem.assignmentId} studentId={user.id} />}

            <div className="flex justify-end gap-2 pt-1">
              <Button type="button" variant="secondary" onClick={() => setDetailTargetId(null)}>
                {t('common.close', { defaultValue: 'Close' })}
              </Button>
              {detailItem.canSubmitOrResubmit && (
                <Button
                  type="button"
                  variant="accent"
                  leftIcon={<Send className="h-3.5 w-3.5" />}
                  onClick={() => {
                    const target = detailItem;
                    setDetailTargetId(null);
                    openSubmitDialog(target);
                  }}
                >
                  {detailItem.submissionStatus === 'NotSubmitted'
                    ? t('studentLms.submitBtn')
                    : t('studentLms.resubmitBtn')}
                </Button>
              )}
            </div>
          </div>
        ) : null}
      </Dialog>

      {/* Submit / Resubmit Dialog */}
      <Dialog
        open={Boolean(submitTarget)}
        onOpenChange={(open) => !open && setSubmitTarget(null)}
        title={submitTarget?.title ?? ''}
        description={submitTarget?.className}
        size="lg"
      >
        {submitTarget && (
          <form onSubmit={handleSubmit} className="space-y-4">
            {submitTarget.isGroupAssignment && submitTarget.studyGroupName && (
              <div className="flex items-start gap-2 rounded-control border border-border-subtle bg-surface/60 px-3 py-2 text-ds-xs text-fg-secondary">
                <Users className="mt-0.5 h-3.5 w-3.5 shrink-0 text-accent" aria-hidden="true" />
                <span>{t('studentLms.groupSubmitNotice', { name: submitTarget.studyGroupName })}</span>
              </div>
            )}
            {submitTarget.rubricCriteriaJson && (
              <AssignmentRubricView
                rubricTitle={submitTarget.rubricTitle}
                rubricCriteriaJson={submitTarget.rubricCriteriaJson}
                rubricScoresJson={null}
                isGradePublished={false}
              />
            )}

            {(submitTarget.cutoffAt || (submitTarget.maxSubmissions ?? 0) > 0) && (
              <p className="text-ds-xs text-fg-secondary">
                {[
                  submitTarget.cutoffAt && t('center.work.closesAt', { at: new Date(submitTarget.cutoffAt).toLocaleString(intlLocale) }),
                  (submitTarget.maxSubmissions ?? 0) > 0 && t('center.work.attemptsLeft', { used: submitTarget.submissionCount ?? 0, max: submitTarget.maxSubmissions }),
                ].filter(Boolean).join(' · ')}
              </p>
            )}

            {kinds.includes('Text') && <div className="space-y-1.5">
              <Textarea
                label={t('studentLms.submissionTextLabel')}
                rows={6}
                value={textContent}
                onChange={(e) => setTextContent(e.target.value)}
                placeholder={t('studentLms.submissionTextPlaceholder')}
              />
              <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs text-fg-secondary">
                <span className="tabular-nums">
                  {t('studentLms.wordCountLabel', { count: wordCount })}
                </span>
                <div className="flex items-center gap-2">
                  {draftRestored && (
                    <span className="text-accent">{t('studentLms.draftRestored')}</span>
                  )}
                  {draftSavedAt && (
                    <span className="tabular-nums">
                      {t('studentLms.draftSavedAt', {
                        time: new Date(draftSavedAt).toLocaleTimeString(intlLocale, {
                          hour: '2-digit',
                          minute: '2-digit',
                        }),
                      })}
                    </span>
                  )}
                  {draftSavedAt && (
                    <button
                      type="button"
                      onClick={handleClearDraft}
                      className="text-fg-secondary underline hover:text-fg"
                    >
                      {t('studentLms.clearDraftBtn')}
                    </button>
                  )}
                </div>
              </div>
            </div>}

            {kinds.includes('File') && <AssignmentSubmissionUploader
              maxFiles={submitTarget.maxFiles}
              allowedExtensions={submitTarget.allowedFileExtensions}
              assignmentId={submitTarget.assignmentId}
              attachments={submitAttachments}
              onAttachmentsChange={(next) => {
                setSubmitAttachments(next);
                void queryClient.invalidateQueries({ queryKey: ['student-all-assignments'] });
              }}
              onUploadingStateChange={setIsUploadingAttachment}
              disabled={submitMutation.isPending}
            />}

            {kinds.includes('Link') && <Input
              label={t('studentLms.attachmentUrlLabel')}
              type="url"
              placeholder="https://..."
              value={fileUrl}
              onChange={(e) => setFileUrl(e.target.value)}
            />}

            <div className="flex justify-end gap-2">
              <Button type="button" variant="secondary" onClick={() => setSubmitTarget(null)}>
                {t('common.cancel')}
              </Button>
              <Button
                type="submit"
                variant="accent"
                loading={submitMutation.isPending}
                disabled={
                  isUploadingAttachment ||
                  (!textContent.trim() && !fileUrl.trim() && submitAttachments.length === 0)
                }
              >
                {t('studentLms.submitBtn')}
              </Button>
            </div>
          </form>
        )}
      </Dialog>
    </div>
  );
}
