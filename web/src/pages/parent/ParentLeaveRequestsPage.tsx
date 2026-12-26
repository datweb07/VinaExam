import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarClock, Plus } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Input,
  Textarea,
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { ClassGroupDto, ClassSessionDto, StudentLeaveRequestDto } from '../../lib/types';
import { LeaveEvidence } from '../../features/center/LeaveEvidence';
import type { FileAssetDto } from '../../lib/files';

export function ParentLeaveRequestsPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const { children, selectedChildId } = useParentChild();

  const [formStudentId, setFormStudentId] = useState<string>('');
  const [formClassId, setFormClassId] = useState<string>('');
  const [formSessionId, setFormSessionId] = useState<string>('');
  const [reason, setReason] = useState('');
  const [makeupPreference, setMakeupPreference] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('all');

  useEffect(() => {
    if (selectedChildId !== 'all') {
      setFormStudentId(selectedChildId);
    } else if (!formStudentId && children.length > 0) {
      setFormStudentId(children[0].studentId);
    }
  }, [children, formStudentId, selectedChildId]);

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

  const classesQuery = useQuery({
    queryKey: ['parent', user?.id, 'classes', formStudentId || 'none'],
    queryFn: async () =>
      (await api.get<ClassGroupDto[]>('/classes', { params: { studentId: formStudentId } })).data,
    enabled: !!user?.id && !!formStudentId,
  });

  const sessionsQuery = useQuery({
    queryKey: ['parent', user?.id, 'sessions', formStudentId || 'none', formClassId || 'none'],
    queryFn: async () =>
      (
        await api.get<ClassSessionDto[]>('/sessions', {
          params: {
            studentId: formStudentId,
            classGroupId: formClassId,
            fromUtc: new Date().toISOString(),
          },
        })
      ).data,
    enabled: !!user?.id && !!formStudentId && !!formClassId,
  });

  const requestsQuery = useQuery({
    queryKey: ['parent', user?.id, 'leave-requests', studentParam ?? 'all', statusFilter],
    queryFn: async () =>
      (
        await api.get<StudentLeaveRequestDto[]>('/parents/me/leave-requests', {
          params: {
            ...(studentParam ? { studentId: studentParam } : {}),
            ...(statusFilter !== 'all' ? { status: statusFilter } : {}),
          },
        })
      ).data,
    enabled: !!user?.id,
  });

  const [evidence, setEvidence] = useState<FileAssetDto | null>(null);
  const [isUploading, setIsUploading] = useState(false);
  const createMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<StudentLeaveRequestDto>('/parents/me/leave-requests', {
          studentId: formStudentId,
          classGroupId: formClassId,
          classSessionId: formSessionId || null,
          reason: reason.trim(),
          makeupPreference: makeupPreference.trim() || null,
          fileId: evidence?.id ?? null,
        })
      ).data,
    onSuccess: () => {
      setReason('');
      setMakeupPreference('');
      setEvidence(null);
      setFormSessionId('');
      toast({ tone: 'success', title: t('parent.leave.createSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'leave-requests'] });
      void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('parent.leave.createError'), description: extractErrorMessage(err) });
    },
  });

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (!formStudentId || !formClassId || !reason.trim()) return;
    createMutation.mutate();
  }

  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  function renderStatusBadge(status: string) {
    if (status === 'Approved') return <Badge tone="success">{t('parent.leave.statusApproved')}</Badge>;
    if (status === 'Rejected') return <Badge tone="danger">{t('parent.leave.statusRejected')}</Badge>;
    return <Badge tone="warning">{t('parent.leave.statusPending')}</Badge>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.leave.title')}</h1>
        <p className="mt-1 text-sm text-fg-secondary">{t('parent.leave.subtitle')}</p>
      </div>

      <ParentChildSelector allowAll />

      {/* Submit Leave Request Form */}
      {children.length > 0 && (
        <Card className="space-y-4">
          <CardHeader title={t('parent.leave.formTitle')} description={t('parent.leave.formSubtitle')} />
          <form onSubmit={handleSubmit} className="space-y-4">
            <div className="grid gap-3 sm:grid-cols-3">
              <div>
                <label htmlFor="leave-student" className="mb-1 block text-xs font-medium text-fg-secondary">
                  {t('parent.leave.studentLabel')}
                </label>
                <select
                  id="leave-student"
                  value={formStudentId}
                  onChange={(e) => {
                    setFormStudentId(e.target.value);
                    setFormClassId('');
                    setFormSessionId('');
                  }}
                  required
                  className="h-9 w-full rounded-lg border border-border bg-surface px-3 text-sm text-fg"
                >
                  {children.map((c) => (
                    <option key={c.studentId} value={c.studentId}>
                      {c.studentName}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label htmlFor="leave-class" className="mb-1 block text-xs font-medium text-fg-secondary">
                  {t('parent.leave.classLabel')}
                </label>
                <select
                  id="leave-class"
                  value={formClassId}
                  onChange={(e) => {
                    setFormClassId(e.target.value);
                    setFormSessionId('');
                  }}
                  required
                  className="h-9 w-full rounded-lg border border-border bg-surface px-3 text-sm text-fg"
                >
                  <option value="">{t('parent.leave.selectClass')}</option>
                  {(classesQuery.data ?? []).map((cls) => (
                    <option key={cls.id} value={cls.id}>
                      {cls.code} - {cls.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label htmlFor="leave-session" className="mb-1 block text-xs font-medium text-fg-secondary">
                  {t('parent.leave.sessionLabel')}
                </label>
                <select
                  id="leave-session"
                  value={formSessionId}
                  onChange={(e) => setFormSessionId(e.target.value)}
                  disabled={!formClassId}
                  className="h-9 w-full rounded-lg border border-border bg-surface px-3 text-sm text-fg disabled:opacity-60"
                >
                  <option value="">{t('parent.leave.anySession')}</option>
                  {(sessionsQuery.data ?? []).map((s) => (
                    <option key={s.id} value={s.id}>
                      {new Date(s.startsAt).toLocaleString(dateLocale, {
                        month: 'short',
                        day: 'numeric',
                        hour: '2-digit',
                        minute: '2-digit',
                      })}
                      {s.topicTitle ? ` - ${s.topicTitle}` : ''}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            <div>
              <label htmlFor="leave-reason" className="mb-1 block text-xs font-medium text-fg-secondary">
                {t('parent.leave.reasonLabel')}
              </label>
              <Textarea
                id="leave-reason"
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder={t('parent.leave.reasonPlaceholder')}
                rows={3}
                maxLength={1500}
                required
              />
            </div>

            <div>
              <label htmlFor="leave-makeup" className="mb-1 block text-xs font-medium text-fg-secondary">
                {t('parent.leave.makeupLabel')}
              </label>
              <Input
                id="leave-makeup"
                value={makeupPreference}
                onChange={(e) => setMakeupPreference(e.target.value)}
                placeholder={t('parent.leave.makeupPlaceholder')}
                maxLength={500}
              />
            </div>

            <LeaveEvidence file={evidence} onChange={setEvidence} onBusyChange={setIsUploading} />

            <div className="flex justify-end">
              <Button
                type="submit"
                loading={createMutation.isPending}
                disabled={!formStudentId || !formClassId || !reason.trim() || isUploading}
              >
                <Plus className="mr-1.5 h-4 w-4" />
                {t('parent.leave.submitButton')}
              </Button>
            </div>
          </form>
        </Card>
      )}

      {/* Requests List */}
      <Card className="space-y-4">
        <CardHeader
          title={t('parent.leave.historyTitle')}
          action={
            <select
              aria-label={t('parent.leave.filterStatus')}
              value={statusFilter}
              onChange={(e) => setStatusFilter(e.target.value)}
              className="h-8 rounded-lg border border-border bg-surface px-2.5 text-xs text-fg"
            >
              <option value="all">{t('common.all')}</option>
              <option value="Pending">{t('parent.leave.statusPending')}</option>
              <option value="Approved">{t('parent.leave.statusApproved')}</option>
              <option value="Rejected">{t('parent.leave.statusRejected')}</option>
            </select>
          }
        />

        {requestsQuery.isLoading ? (
          <CardSkeleton />
        ) : requestsQuery.isError ? (
          <ErrorState title={t('common.errorLoading')} onRetry={() => void requestsQuery.refetch()} />
        ) : (requestsQuery.data?.length ?? 0) === 0 ? (
          <EmptyState
            icon={<CalendarClock className="h-10 w-10 text-fg-muted" />}
            title={t('parent.leave.emptyTitle')}
            description={t('parent.leave.emptyDescription')}
          />
        ) : (
          <div className="divide-y divide-border-subtle">
            {(requestsQuery.data ?? []).map((req) => (
              <div key={req.id} className="py-3.5 space-y-1.5">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex items-center gap-2">
                    <span className="font-semibold text-fg">{req.studentName}</span>
                    <Badge tone="neutral">{req.className}</Badge>
                  </div>
                  <div className="flex items-center gap-2">
                    {renderStatusBadge(req.status)}
                    <span className="text-xs text-fg-muted">
                      {new Date(req.createdAt).toLocaleString(dateLocale, {
                        year: 'numeric',
                        month: 'short',
                        day: 'numeric',
                        hour: '2-digit',
                        minute: '2-digit',
                      })}
                    </span>
                  </div>
                </div>
                <p className="text-sm text-fg-secondary">{req.reason}</p>
                {req.makeupPreference && (
                  <p className="text-xs text-fg-muted">
                    {t('parent.leave.makeupLabel')}: {req.makeupPreference}
                  </p>
                )}
                {req.reviewNote && (
                  <div className="rounded-lg bg-surface-sunken p-2.5 text-xs text-fg">
                    <strong>{t('parent.leave.reviewNote')}:</strong> {req.reviewNote}
                  </div>
                )}
              </div>
            ))}
          </div>
        )}
      </Card>
    </div>
  );
}
