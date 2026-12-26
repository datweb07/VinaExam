import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CalendarOff,
  CheckCircle2,
  EyeOff,
  Flag,
  MessageCircle,
  Send,
  Star,
  UserPlus,
} from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import type {
  ClassDiscussionPostDto,
  EnrollmentRequestType,
  OpenClassCatalogItemDto,
  StudentEnrollmentRequestDto,
  StudentLeaveRequestDto,
} from '../../lib/types';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  Input,
  Select,
  Textarea,
  useToast,
} from '../ui';
import { LeaveEvidence } from '../../features/center/LeaveEvidence';
import type { FileAssetDto } from '../../lib/files';

export function ClassDiscussionsPanel({
  classId,
  isStaff,
}: {
  classId: string;
  isStaff: boolean;
}) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [title, setTitle] = useState('');
  const [content, setContent] = useState('');

  const postsQuery = useQuery({
    queryKey: ['class-discussions', classId],
    queryFn: async () => (await api.get<ClassDiscussionPostDto[]>(`/classes/${classId}/discussions`)).data,
    enabled: Boolean(classId),
  });

  const postMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<ClassDiscussionPostDto>(`/classes/${classId}/discussions`, {
          title: title.trim() || null,
          content: content.trim(),
        })
      ).data,
    onSuccess: () => {
      setTitle('');
      setContent('');
      void queryClient.invalidateQueries({ queryKey: ['class-discussions', classId] });
      toast({ tone: 'success', title: t('studentLms.postCreated') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const reportMutation = useMutation({
    mutationFn: async (postId: string) => {
      await api.post(`/classes/discussions/${postId}/report`);
    },
    onSuccess: () => {
      toast({ tone: 'info', title: t('studentLms.postReported') });
      void queryClient.invalidateQueries({ queryKey: ['class-discussions', classId] });
    },
  });

  const moderateMutation = useMutation({
    mutationFn: async ({ postId, hide }: { postId: string; hide: boolean }) => {
      await api.post(`/classes/discussions/${postId}/moderate`, { hide, note: null });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-discussions', classId] });
    },
  });

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    if (!content.trim()) return;
    postMutation.mutate();
  }

  return (
    <div className="space-y-4">
      <Card padding="md">
        <form onSubmit={handleSubmit} className="space-y-3">
          <Input
            label={t('studentLms.qaTitleLabel')}
            placeholder={t('studentLms.qaTitlePlaceholder')}
            value={title}
            onChange={(e) => setTitle(e.target.value)}
          />
          <Textarea
            label={t('studentLms.qaContentLabel')}
            required
            rows={3}
            placeholder={t('studentLms.qaContentPlaceholder')}
            value={content}
            onChange={(e) => setContent(e.target.value)}
          />
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="text-[11px] text-fg-secondary">{t('studentLms.qaPrivacyHint')}</span>
            <Button
              type="submit"
              size="sm"
              loading={postMutation.isPending}
              disabled={!content.trim()}
              leftIcon={<Send className="h-3.5 w-3.5" />}
            >
              {t('studentLms.qaPostBtn')}
            </Button>
          </div>
        </form>
      </Card>

      {postsQuery.isLoading ? (
        <CardSkeleton rows={3} />
      ) : (postsQuery.data?.length ?? 0) === 0 ? (
        <EmptyState
          icon={<MessageCircle className="h-5 w-5" />}
          title={t('studentLms.noDiscussionsTitle')}
          description={t('studentLms.noDiscussionsDesc')}
        />
      ) : (
        <div className="space-y-3">
          {postsQuery.data!.map((p) => (
            <Card key={p.id} padding="md" className="space-y-2">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="flex flex-wrap items-center gap-2 text-ds-xs">
                  <span className="font-semibold text-fg">{p.authorDisplayName}</span>
                  <Badge tone={p.authorRole === 'Teacher' || p.authorRole === 'Admin' ? 'info' : 'neutral'}>
                    {t(`roles.${p.authorRole}`, { defaultValue: p.authorRole })}
                  </Badge>
                  <span className="text-fg-secondary tabular-nums">
                    {new Date(p.createdAt).toLocaleString(intlLocale)}
                  </span>
                  {p.isHiddenByModerator && <Badge tone="warning">{t('studentLms.hiddenByMod')}</Badge>}
                </div>

                <div className="flex items-center gap-1.5">
                  {!isStaff && (
                    <Button
                      variant="text"
                      size="sm"
                      leftIcon={<Flag className="h-3.5 w-3.5" />}
                      onClick={() => reportMutation.mutate(p.id)}
                    >
                      {t('studentLms.reportBtn')}
                    </Button>
                  )}
                  {isStaff && (
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<EyeOff className="h-3.5 w-3.5" />}
                      onClick={() =>
                        moderateMutation.mutate({ postId: p.id, hide: !p.isHiddenByModerator })
                      }
                    >
                      {p.isHiddenByModerator ? t('studentLms.unhideBtn') : t('studentLms.hideBtn')}
                    </Button>
                  )}
                </div>
              </div>
              {p.title && <h3 className="text-ds-sm font-semibold text-fg">{p.title}</h3>}
              <p className="text-ds-sm text-fg whitespace-pre-wrap break-words">{p.content}</p>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}

export function ClassSelfServicePanel({ classId }: { classId: string }) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  // Leave request form
  const [leaveReason, setLeaveReason] = useState('');
  const [makeupPref, setMakeupPref] = useState('');
  const [evidence, setEvidence] = useState<FileAssetDto | null>(null);
  const [isUploading, setIsUploading] = useState(false);

  // Enrollment/Hold/Transfer request form
  const [reqType, setReqType] = useState<EnrollmentRequestType>('Enroll');
  const [targetClassId, setTargetClassId] = useState('');
  const [enrollReason, setEnrollReason] = useState('');

  // Anonymous feedback survey
  const [rating, setRating] = useState(5);
  const [surveyComment, setSurveyComment] = useState('');

  const leavesQuery = useQuery({
    queryKey: ['student-leave-requests'],
    queryFn: async () => (await api.get<StudentLeaveRequestDto[]>('/students/me/leave-requests')).data,
  });

  const openClassesQuery = useQuery({
    queryKey: ['student-open-classes'],
    queryFn: async () => (await api.get<OpenClassCatalogItemDto[]>('/students/me/open-classes')).data,
  });

  const enrollReqsQuery = useQuery({
    queryKey: ['student-enrollment-requests'],
    queryFn: async () =>
      (await api.get<StudentEnrollmentRequestDto[]>('/students/me/enrollment-requests')).data,
  });

  const createLeaveMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<StudentLeaveRequestDto>('/students/me/leave-requests', {
          classGroupId: classId,
          classSessionId: null,
          reason: leaveReason.trim(),
          fileId: evidence?.id ?? null,
          makeupPreference: makeupPref.trim() || null,
        })
      ).data,
    onSuccess: () => {
      setLeaveReason('');
      setMakeupPref('');
      setEvidence(null);
      void queryClient.invalidateQueries({ queryKey: ['student-leave-requests'] });
      toast({ tone: 'success', title: t('studentLms.leaveSubmitted') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const createEnrollReqMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<StudentEnrollmentRequestDto>('/students/me/enrollment-requests', {
          requestType: reqType,
          targetClassGroupId: reqType === 'Hold' ? null : targetClassId || null,
          fromClassGroupId: reqType === 'Enroll' ? null : classId,
          reason: enrollReason.trim() || null,
        })
      ).data,
    onSuccess: () => {
      setEnrollReason('');
      void queryClient.invalidateQueries({ queryKey: ['student-enrollment-requests'] });
      toast({ tone: 'success', title: t('studentLms.enrollmentReqSubmitted') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const surveyMutation = useMutation({
    mutationFn: async () => {
      await api.post(`/students/me/classes/${classId}/feedback`, {
        rating,
        comment: surveyComment.trim() || null,
      });
    },
    onSuccess: () => {
      setSurveyComment('');
      toast({ tone: 'success', title: t('studentLms.surveySubmitted') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const openClasses = openClassesQuery.data ?? [];

  return (
    <div className="space-y-6">
      {/* 1. Leave / Makeup Request */}
      <Card>
        <CardHeader
          title={
            <span className="inline-flex items-center gap-2">
              <CalendarOff className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
              {t('studentLms.leaveTitle')}
            </span>
          }
          description={t('studentLms.leaveSubtitle')}
        />
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (leaveReason.trim() && !isUploading) createLeaveMutation.mutate();
          }}
          className="mt-4 space-y-3"
        >
          <Textarea
            label={t('studentLms.leaveReasonLabel')}
            required
            rows={2}
            value={leaveReason}
            onChange={(e) => setLeaveReason(e.target.value)}
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={t('studentLms.makeupPrefLabel')}
              placeholder={t('studentLms.makeupPrefPlaceholder')}
              value={makeupPref}
              onChange={(e) => setMakeupPref(e.target.value)}
            />
          </div>
          <LeaveEvidence file={evidence} onChange={setEvidence} onBusyChange={setIsUploading} />
          <div className="flex justify-end">
            <Button
              type="submit"
              size="sm"
              loading={createLeaveMutation.isPending}
              disabled={!leaveReason.trim() || isUploading}
            >
              {t('studentLms.submitLeaveBtn')}
            </Button>
          </div>
        </form>

        {(leavesQuery.data?.length ?? 0) > 0 && (
          <div className="mt-4 pt-4 border-t border-border-subtle divide-y divide-border-subtle text-ds-xs">
            {leavesQuery.data!.map((r) => (
              <div key={r.id} className="flex flex-wrap items-center justify-between gap-2 py-2.5">
                <div className="min-w-0">
                  <div className="font-medium text-fg">{r.className} · {r.reason}</div>
                  {r.reviewNote && <div className="text-fg-secondary">{r.reviewNote}</div>}
                </div>
                <Badge
                  tone={r.status === 'Approved' ? 'success' : r.status === 'Rejected' ? 'danger' : 'warning'}
                >
                  {t(`studentLms.requestStatus.${r.status}`, { defaultValue: r.status })}
                </Badge>
              </div>
            ))}
          </div>
        )}
      </Card>

      {/* 2. Self-Service Open Classes & Hold/Transfer Request */}
      <Card>
        <CardHeader
          title={
            <span className="inline-flex items-center gap-2">
              <UserPlus className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
              {t('studentLms.selfEnrollTitle')}
            </span>
          }
          description={t('studentLms.selfEnrollSubtitle')}
        />
        <form
          onSubmit={(e) => {
            e.preventDefault();
            createEnrollReqMutation.mutate();
          }}
          className="mt-4 space-y-3"
        >
          <div className="grid gap-3 sm:grid-cols-2">
            <Select
              label={t('studentLms.requestTypeLabel')}
              value={reqType}
              onValueChange={(v) => setReqType(v as EnrollmentRequestType)}
              options={[
                { value: 'Enroll', label: t('studentLms.reqEnroll') },
                { value: 'Hold', label: t('studentLms.reqHold') },
                { value: 'Transfer', label: t('studentLms.reqTransfer') },
              ]}
            />
            {reqType !== 'Hold' && (
              <Select
                label={t('studentLms.targetClassLabel')}
                value={targetClassId}
                onValueChange={setTargetClassId}
                placeholder={t('studentLms.selectOpenClass')}
                options={openClasses.map((c) => ({
                  value: c.classGroupId,
                  label: `${c.name} (${c.code}) - ${c.availableSeats}/${c.maxStudents}`,
                }))}
              />
            )}
          </div>
          <Input
            label={t('studentLms.enrollReasonLabel')}
            value={enrollReason}
            onChange={(e) => setEnrollReason(e.target.value)}
          />
          <div className="flex justify-end">
            <Button
              type="submit"
              size="sm"
              loading={createEnrollReqMutation.isPending}
              disabled={reqType !== 'Hold' && !targetClassId}
            >
              {t('studentLms.submitEnrollReqBtn')}
            </Button>
          </div>
        </form>

        {(enrollReqsQuery.data?.length ?? 0) > 0 && (
          <div className="mt-4 pt-4 border-t border-border-subtle divide-y divide-border-subtle text-ds-xs">
            {enrollReqsQuery.data!.map((r) => (
              <div key={r.id} className="flex flex-wrap items-center justify-between gap-2 py-2.5">
                <div className="min-w-0">
                  <span className="font-semibold text-fg">
                    {t(`studentLms.req${r.requestType}`, { defaultValue: r.requestType })}
                  </span>
                  {r.targetClassName && <span className="text-fg-secondary"> → {r.targetClassName}</span>}
                  <span className="text-fg-secondary ml-2 tabular-nums">
                    ({new Date(r.createdAt).toLocaleDateString(intlLocale)})
                  </span>
                </div>
                <Badge
                  tone={r.status === 'Approved' ? 'success' : r.status === 'Rejected' ? 'danger' : 'warning'}
                >
                  {t(`studentLms.requestStatus.${r.status}`, { defaultValue: r.status })}
                </Badge>
              </div>
            ))}
          </div>
        )}
      </Card>

      {/* 3. Anonymous Class Feedback Survey */}
      <Card>
        <CardHeader
          title={
            <span className="inline-flex items-center gap-2">
              <Star className="h-4 w-4 text-warning" aria-hidden="true" />
              {t('studentLms.surveyTitle')}
            </span>
          }
          description={t('studentLms.surveySubtitle')}
        />
        <form
          onSubmit={(e) => {
            e.preventDefault();
            surveyMutation.mutate();
          }}
          className="mt-4 space-y-3"
        >
          <div className="flex items-center gap-1.5">
            {[1, 2, 3, 4, 5].map((star) => (
              <button
                key={star}
                type="button"
                aria-label={`${star}/5`}
                onClick={() => setRating(star)}
                className="p-1 rounded hover:bg-surface-hover transition-colors"
              >
                <Star
                  className={
                    star <= rating
                      ? 'h-5 w-5 fill-warning text-warning'
                      : 'h-5 w-5 text-fg-disabled'
                  }
                />
              </button>
            ))}
            <span className="ml-2 text-ds-xs font-medium text-fg tabular-nums">{rating}/5</span>
          </div>
          <Textarea
            label={t('studentLms.surveyCommentLabel')}
            rows={2}
            value={surveyComment}
            onChange={(e) => setSurveyComment(e.target.value)}
            placeholder={t('studentLms.surveyCommentPlaceholder')}
          />
          <div className="flex justify-end">
            <Button
              type="submit"
              variant="secondary"
              size="sm"
              loading={surveyMutation.isPending}
              leftIcon={<CheckCircle2 className="h-3.5 w-3.5" />}
            >
              {t('studentLms.submitSurveyBtn')}
            </Button>
          </div>
        </form>
      </Card>
    </div>
  );
}
