import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, ClipboardList, Clock, FileText, Send } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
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
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import type { ClassGroupDto, StudentAssignmentItemDto } from '../../lib/types';

function statusTone(status: string): BadgeTone {
  if (status === 'Graded') return 'success';
  if (status === 'Submitted') return 'info';
  if (status === 'Late') return 'warning';
  return 'neutral';
}

export function StudentAssignmentsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const [classFilter, setClassFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [submitTarget, setSubmitTarget] = useState<StudentAssignmentItemDto | null>(null);
  const [textContent, setTextContent] = useState('');
  const [fileUrl, setFileUrl] = useState('');

  const classesQuery = useQuery({
    queryKey: ['student-assignments-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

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

  const submitMutation = useMutation({
    mutationFn: async () => {
      if (!submitTarget) return;
      await api.post(`/assignments/${submitTarget.assignmentId}/submissions`, {
        textContent: textContent.trim() || null,
        fileUrl: fileUrl.trim() || null,
      });
    },
    onSuccess: () => {
      setSubmitTarget(null);
      setTextContent('');
      setFileUrl('');
      void queryClient.invalidateQueries({ queryKey: ['student-all-assignments'] });
      void queryClient.invalidateQueries({ queryKey: ['student-nav-badges'] });
      toast({ tone: 'success', title: t('workspace.submittedSuccess') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  function openSubmitDialog(item: StudentAssignmentItemDto) {
    setSubmitTarget(item);
    setTextContent(item.myTextContent ?? '');
    setFileUrl(item.myFileUrl ?? '');
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (!textContent.trim() && !fileUrl.trim()) return;
    submitMutation.mutate();
  }

  const classes = classesQuery.data ?? [];
  const assignments = assignmentsQuery.data ?? [];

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
          {(['', 'NotSubmitted', 'Submitted', 'Late', 'Graded'] as const).map((st) => (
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
          {assignments.map((a) => (
            <Card key={a.assignmentId} padding="md" className="space-y-3">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="min-w-0 space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge tone="info">{a.className}</Badge>
                    <Badge
                      tone={statusTone(a.submissionStatus)}
                      icon={a.submissionStatus === 'Graded' ? <CheckCircle2 className="h-3 w-3" /> : undefined}
                    >
                      {t(`studentLms.assignmentStatus.${a.submissionStatus}`, {
                        defaultValue: a.submissionStatus,
                      })}
                    </Badge>
                  </div>
                  <h2 className="text-ds-base font-semibold text-fg">{a.title}</h2>
                  {a.description && (
                    <p className="text-ds-xs text-fg-secondary whitespace-pre-wrap">{a.description}</p>
                  )}
                </div>

                <div className="flex flex-col items-end gap-2 shrink-0">
                  <span className="inline-flex items-center gap-1 text-ds-xs text-fg-secondary tabular-nums">
                    <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                    {t('studentLms.dueAt')}: {new Date(a.dueAt).toLocaleString(intlLocale)}
                  </span>
                  {a.score !== null && a.score !== undefined && (
                    <Badge tone="success">
                      {t('studentResults.colScore')}: {a.score}/{a.maxScore}
                    </Badge>
                  )}
                  {a.canSubmitOrResubmit && (
                    <Button
                      variant={a.submissionStatus === 'NotSubmitted' ? 'accent' : 'secondary'}
                      size="sm"
                      leftIcon={<Send className="h-3.5 w-3.5" />}
                      onClick={() => openSubmitDialog(a)}
                    >
                      {a.submissionStatus === 'NotSubmitted'
                        ? t('studentLms.submitBtn')
                        : t('studentLms.resubmitBtn')}
                    </Button>
                  )}
                </div>
              </div>

              {a.feedback && (
                <div className="rounded-control border border-border-subtle bg-surface/60 px-3.5 py-2.5 text-ds-xs text-fg">
                  <span className="font-semibold">{t('studentLms.teacherFeedback')}: </span>
                  <span className="text-fg-secondary">{a.feedback}</span>
                </div>
              )}

              {a.myFileUrl && (
                <div className="text-ds-xs text-fg-secondary inline-flex items-center gap-1.5">
                  <FileText className="h-3.5 w-3.5" aria-hidden="true" />
                  <a
                    href={a.myFileUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="text-accent hover:underline break-all"
                  >
                    {a.myFileUrl}
                  </a>
                </div>
              )}
            </Card>
          ))}
        </div>
      )}

      {/* Submit / Resubmit Dialog */}
      <Dialog
        open={Boolean(submitTarget)}
        onOpenChange={(open) => !open && setSubmitTarget(null)}
        title={submitTarget?.title ?? ''}
        description={submitTarget?.className}
        size="md"
      >
        <form onSubmit={handleSubmit} className="space-y-4">
          <Textarea
            label={t('studentLms.submissionTextLabel')}
            rows={5}
            value={textContent}
            onChange={(e) => setTextContent(e.target.value)}
            placeholder={t('studentLms.submissionTextPlaceholder')}
          />
          <Input
            label={t('studentLms.attachmentUrlLabel')}
            type="url"
            placeholder="https://..."
            value={fileUrl}
            onChange={(e) => setFileUrl(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setSubmitTarget(null)}>
              {t('common.cancel')}
            </Button>
            <Button
              type="submit"
              variant="accent"
              loading={submitMutation.isPending}
              disabled={!textContent.trim() && !fileUrl.trim()}
            >
              {t('studentLms.submitBtn')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
