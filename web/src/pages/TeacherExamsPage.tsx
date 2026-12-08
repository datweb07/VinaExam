import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Activity,
  AlertTriangle,
  Archive,
  BarChart3,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  Copy,
  Download,
  Eye,
  Megaphone,
  Plus,
  RefreshCw,
  RotateCcw,
  Send,
  ShieldAlert,
  Trash2,
  Trophy,
  Users,
} from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Checkbox,
  Dialog,
  EmptyState,
  ErrorState,
  IconButton,
  Input,
  Select,
  StatCard,
  Tabs,
  Textarea,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { cn } from '../lib/cn';
import type {
  AttemptEvidenceTimelineDto,
  AttemptScoringMethod,
  ClassGroupDto,
  Difficulty,
  ExamAccommodationDto,
  ExamAssignmentDto,
  ExamItemAnalysisDto,
  ExamLiveMonitorDto,
  ExamQuestionAnalyticsDto,
  ExamStatisticsDto,
  ExamSummaryDto,
  GeneratedExamPaperDto,
  PagedResult,
  RegradeAction,
  RegradeRunDto,
  ResultVisibilityPolicy,
  SubjectDto,
} from '../lib/types';

interface MatrixRuleDraft {
  topicId: string;
  difficulty: Difficulty;
  questionCount: number;
  pointsPerQuestion: number;
}

export function TeacherExamsPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [selectedExamId, setSelectedExamId] = useState<string | null>(null);
  const [createOpen, setCreateOpen] = useState(false);

  // Create exam form state
  const [subjectId, setSubjectId] = useState('');
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [durationMinutes, setDurationMinutes] = useState(30);
  const [passScore, setPassScore] = useState(5);
  const [startsAt, setStartsAt] = useState('');
  const [endsAt, setEndsAt] = useState('');
  const [maxAttempts, setMaxAttempts] = useState(1);
  const [wrongPenalty, setWrongPenalty] = useState(0);
  const [resultPolicy, setResultPolicy] = useState<ResultVisibilityPolicy>('Immediate');
  const [showCorrectAnswers, setShowCorrectAnswers] = useState(true);
  const [accessCode, setAccessCode] = useState('');
  const [assignedClassId, setAssignedClassId] = useState('');
  const [shuffleQuestions, setShuffleQuestions] = useState(true);
  const [shuffleOptions, setShuffleOptions] = useState(true);
  const [lateEntryMinutes, setLateEntryMinutes] = useState('');
  const [cooldownMinutes, setCooldownMinutes] = useState(0);
  const [scoringMethod, setScoringMethod] = useState<AttemptScoringMethod>('Highest');
  const [isTemplate, setIsTemplate] = useState(false);
  const [showArchived, setShowArchived] = useState(false);
  const [rules, setRules] = useState<MatrixRuleDraft[]>([]);
  const [formError, setFormError] = useState<string | null>(null);

  // Assignments & Regrade dialogs
  const [assignExamId, setAssignExamId] = useState<string | null>(null);
  const [selectedClassIds, setSelectedClassIds] = useState<string[]>([]);
  const [regradeExamId, setRegradeExamId] = useState<string | null>(null);
  const [regradeQuestionId, setRegradeQuestionId] = useState('');
  const [regradeAction, setRegradeAction] = useState<RegradeAction>('VoidQuestionAwardAll');
  const [regradeReason, setRegradeReason] = useState('');

  // Phase 22 Live Monitor & Evidence dialogs
  const [monitorExamId, setMonitorExamId] = useState<string | null>(null);
  const [evidenceAttemptId, setEvidenceAttemptId] = useState<string | null>(null);

  // Preview & Accommodations dialogs
  const [previewExamId, setPreviewExamId] = useState<string | null>(null);
  const [previewSeed, setPreviewSeed] = useState<number | undefined>(undefined);
  const [accomExamId, setAccomExamId] = useState<string | null>(null);
  const [accomStudentId, setAccomStudentId] = useState('');
  const [accomMinutes, setAccomMinutes] = useState(15);
  const [accomAttempts, setAccomAttempts] = useState(0);
  const [accomReason, setAccomReason] = useState('');

  const subjectsQuery = useQuery({
    queryKey: ['subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
  });

  const examsQuery = useQuery({
    queryKey: ['teacher-exams', showArchived],
    queryFn: async () =>
      (await api.get<PagedResult<ExamSummaryDto>>(`/exams?page=1&pageSize=50&includeArchived=${showArchived}`)).data,
  });

  const assignmentsQuery = useQuery({
    queryKey: ['exam-assignments', assignExamId],
    queryFn: async () => {
      const data = (await api.get<ExamAssignmentDto[]>(`/exams/${assignExamId}/assignments`)).data;
      setSelectedClassIds(data.filter((a) => a.classGroupId).map((a) => a.classGroupId!));
      return data;
    },
    enabled: Boolean(assignExamId),
  });

  const regradeRunsQuery = useQuery({
    queryKey: ['exam-regrade-runs', regradeExamId],
    queryFn: async () => (await api.get<RegradeRunDto[]>(`/exams/${regradeExamId}/regrade-runs`)).data,
    enabled: Boolean(regradeExamId),
  });

  const liveMonitorQuery = useQuery({
    queryKey: ['exam-live-monitor', monitorExamId],
    queryFn: async () => (await api.get<ExamLiveMonitorDto>(`/exams/${monitorExamId}/live-monitor`)).data,
    enabled: Boolean(monitorExamId),
    refetchInterval: monitorExamId ? 6000 : false,
  });

  const evidenceQuery = useQuery({
    queryKey: ['attempt-evidence', evidenceAttemptId],
    queryFn: async () => (await api.get<AttemptEvidenceTimelineDto>(`/attempts/${evidenceAttemptId}/evidence`)).data,
    enabled: Boolean(evidenceAttemptId),
  });

  const publishResultsMutation = useMutation({
    mutationFn: async (examId: string) =>
      (await api.post<{ alreadyPublished: boolean; notifiedCount: number }>(`/exams/${examId}/publish-results`)).data,
    onSuccess: (res) => {
      toast({
        tone: 'success',
        title: res.alreadyPublished
          ? t('phase22.resultsAlreadyPublished')
          : t('phase22.resultsPublished', { count: res.notifiedCount }),
      });
      void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', monitorExamId] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const extendTimeMutation = useMutation({
    mutationFn: async ({ examId, attemptId, extraMinutes, reason }: { examId: string; attemptId?: string; extraMinutes: number; reason: string }) => {
      await api.post(`/exams/${examId}/interventions/extend-time`, {
        attemptId: attemptId ?? null,
        extraMinutes,
        reason,
        idempotencyKey: `ext-${examId}-${attemptId ?? 'all'}-${Date.now()}`,
      });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', monitorExamId] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const forceSubmitMutation = useMutation({
    mutationFn: async ({ attemptId, reason }: { attemptId: string; reason: string }) => {
      await api.post(`/attempts/${attemptId}/interventions/force-submit`, {
        reason,
        idempotencyKey: `fs-${attemptId}-${Date.now()}`,
      });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', monitorExamId] }),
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
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', monitorExamId] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const recordIncidentMutation = useMutation({
    mutationFn: async ({ attemptId, note }: { attemptId: string; note: string }) => {
      await api.post(`/attempts/${attemptId}/interventions/incident`, {
        note,
        idempotencyKey: `inc-${attemptId}-${Date.now()}`,
      });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-live-monitor', monitorExamId] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const duplicateMutation = useMutation({
    mutationFn: async (examId: string) => {
      await api.post(`/exams/${examId}/duplicate`, {});
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('phase21.duplicateSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const archiveMutation = useMutation({
    mutationFn: async ({ examId, archive }: { examId: string; archive: boolean }) => {
      await api.post(`/exams/${examId}/${archive ? 'archive' : 'unarchive'}`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const unpublishMutation = useMutation({
    mutationFn: async (examId: string) => {
      await api.post(`/exams/${examId}/unpublish`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteExamMutation = useMutation({
    mutationFn: async (examId: string) => {
      await api.delete(`/exams/${examId}`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const saveAssignmentsMutation = useMutation({
    mutationFn: async () => {
      if (!assignExamId) return;
      await api.put(`/exams/${assignExamId}/assignments`, {
        classGroupIds: selectedClassIds,
        studentIds: [],
        notifyNewStudents: true,
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('phase21.assignmentsSaved') });
      setAssignExamId(null);
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const runRegradeMutation = useMutation({
    mutationFn: async () => {
      if (!regradeExamId) return null;
      const res = await api.post<RegradeRunDto>(`/exams/${regradeExamId}/regrade`, {
        questionId: regradeQuestionId.trim(),
        action: regradeAction,
        reason: regradeReason.trim(),
        idempotencyKey: `ui-${regradeExamId}-${regradeQuestionId.trim()}-${Date.now()}`,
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
      void queryClient.invalidateQueries({ queryKey: ['exam-regrade-runs', regradeExamId] });
      void queryClient.invalidateQueries({ queryKey: ['exam-stats'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const classesQuery = useQuery({
    queryKey: ['teacher-exam-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const accommodationsQuery = useQuery({
    queryKey: ['exam-accommodations', accomExamId],
    queryFn: async () => (await api.get<ExamAccommodationDto[]>(`/exams/${accomExamId}/accommodations`)).data,
    enabled: Boolean(accomExamId),
  });

  const upsertAccomMutation = useMutation({
    mutationFn: async () => {
      if (!accomExamId || !accomStudentId.trim()) return;
      await api.put(`/exams/${accomExamId}/accommodations`, {
        studentId: accomStudentId.trim(),
        extraMinutes: accomMinutes,
        extraAttempts: accomAttempts,
        reason: accomReason.trim() || null,
      });
    },
    onSuccess: () => {
      setAccomStudentId('');
      setAccomReason('');
      void queryClient.invalidateQueries({ queryKey: ['exam-accommodations', accomExamId] });
      toast({ tone: 'success', title: t('common.save') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteAccomMutation = useMutation({
    mutationFn: async (studentId: string) => {
      if (!accomExamId) return;
      await api.delete(`/exams/${accomExamId}/accommodations/${studentId}`);
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-accommodations', accomExamId] }),
  });

  const subjects = subjectsQuery.data ?? [];
  const exams = examsQuery.data?.items ?? [];
  const activeExamId = selectedExamId ?? exams[0]?.id ?? null;

  const statsQuery = useQuery({
    queryKey: ['exam-stats', activeExamId],
    queryFn: async () => (await api.get<ExamStatisticsDto>(`/exams/${activeExamId}/statistics`)).data,
    enabled: Boolean(activeExamId),
  });

  const qAnalyticsQuery = useQuery({
    queryKey: ['exam-q-analytics', activeExamId],
    queryFn: async () => (await api.get<ExamQuestionAnalyticsDto>(`/exams/${activeExamId}/question-analytics`)).data,
    enabled: Boolean(activeExamId),
  });

  const itemAnalysisQuery = useQuery({
    queryKey: ['exam-item-analysis', activeExamId],
    queryFn: async () => (await api.get<ExamItemAnalysisDto>(`/exams/${activeExamId}/item-analysis`)).data,
    enabled: Boolean(activeExamId),
  });

  async function handleExportCsv(examId: string) {
    try {
      const res = await api.get<Blob>(`/exams/${examId}/report/csv`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `exam-report-${examId}.csv`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  const previewQuery = useQuery({
    queryKey: ['exam-preview', previewExamId, previewSeed],
    queryFn: async () => {
      const qs = previewSeed !== undefined ? `?seed=${previewSeed}` : '';
      return (await api.get<GeneratedExamPaperDto>(`/exams/${previewExamId}/preview${qs}`)).data;
    },
    enabled: Boolean(previewExamId),
  });

  const activeFormSubject = subjects.find((s) => s.id === subjectId) ?? subjects[0];

  function openCreateDialog() {
    const sub = subjects[0];
    setSubjectId(sub?.id ?? '');
    setTitle('');
    setDescription('');
    setDurationMinutes(30);
    setPassScore(5);
    setShuffleQuestions(true);
    setShuffleOptions(true);
    setRules(
      sub?.topics[0]
        ? [{ topicId: sub.topics[0].id, difficulty: 'Easy', questionCount: 5, pointsPerQuestion: 2 }]
        : []
    );
    setFormError(null);
    setCreateOpen(true);
  }

  const createExamMutation = useMutation({
    mutationFn: async () => {
      if (!activeFormSubject) throw new Error('Subject is required.');
      await api.post('/exams', {
        subjectId: activeFormSubject.id,
        title: title.trim(),
        description: description.trim() || null,
        durationMinutes,
        startsAt: startsAt ? new Date(startsAt).toISOString() : null,
        endsAt: endsAt ? new Date(endsAt).toISOString() : null,
        passScore,
        shuffleQuestions,
        shuffleOptions,
        matrixRules: rules,
        maxAttempts,
        wrongAnswerPenaltyRatio: wrongPenalty,
        resultPolicy,
        showCorrectAnswers,
        accessCode: accessCode.trim() || null,
        assignedClassGroupId: assignedClassId || null,
        lateEntryMinutes: lateEntryMinutes ? Number(lateEntryMinutes) : null,
        cooldownMinutes,
        scoringMethod,
        isTemplate,
      });
    },
    onSuccess: () => {
      setCreateOpen(false);
      toast({ tone: 'success', title: t('exams.teacher.createdSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => setFormError(extractErrorMessage(err)),
  });

  const publishMutation = useMutation({
    mutationFn: async (examId: string) => {
      await api.post(`/exams/${examId}/publish`);
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('exams.teacher.publishedSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  function handleCreateSubmit(e: FormEvent) {
    e.preventDefault();
    setFormError(null);
    createExamMutation.mutate();
  }

  const totalDraftQuestions = rules.reduce((s, r) => s + r.questionCount, 0);
  const totalDraftPoints = rules.reduce((s, r) => s + r.questionCount * r.pointsPerQuestion, 0);

  const stats = statsQuery.data;
  const qAnalytics = qAnalyticsQuery.data;
  const maxBucket = Math.max(1, ...(stats?.histogram.map((b) => b.count) ?? [1]));

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/teacher') }, { label: t('exams.teacher.title') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('exams.teacher.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('exams.teacher.subtitle')}</p>
        </div>

        <div className="flex flex-wrap items-center gap-3">
          <Checkbox
            checked={showArchived}
            onCheckedChange={setShowArchived}
            label={t('phase21.showArchived')}
          />
          <Button
            variant="primary"
            size="sm"
            leftIcon={<Plus className="h-4 w-4" />}
            onClick={openCreateDialog}
            disabled={subjects.length === 0}
          >
            {t('exams.teacher.createExam')}
          </Button>
        </div>
      </div>

      {examsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(examsQuery.error)}
          onRetry={() => void examsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : examsQuery.isLoading ? (
        <div className="grid gap-4 md:grid-cols-2">
          <CardSkeleton rows={2} />
          <CardSkeleton rows={2} />
        </div>
      ) : exams.length === 0 ? (
        <EmptyState
          icon={<ClipboardCheck className="h-5 w-5" />}
          title={t('dashboard.teacher.noExams')}
          action={
            <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={openCreateDialog}>
              {t('exams.teacher.createExam')}
            </Button>
          }
        />
      ) : (
        <>
          {/* Exams Grid */}
          <div className="grid gap-3 md:grid-cols-2">
            {exams.map((exam) => {
              const selected = activeExamId === exam.id;
              return (
                <Card
                  key={exam.id}
                  padding="md"
                  interactive
                  onClick={() => setSelectedExamId(exam.id)}
                  className={cn(selected && 'border-primary ring-1 ring-primary')}
                >
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0">
                      <div className="text-ds-xs font-medium text-fg-secondary">{exam.subjectName}</div>
                      <div className="mt-0.5 text-ds-base font-semibold text-fg truncate">{exam.title}</div>
                      <div className="mt-2 flex flex-wrap items-center gap-3 text-ds-xs text-fg-secondary">
                        <span>{t('dashboard.student.questionsCount', { count: exam.totalQuestions })}</span>
                        <span className="inline-flex items-center gap-1">
                          <Clock className="h-3 w-3" aria-hidden="true" />
                          {exam.durationMinutes} {t('dashboard.student.minutes')}
                        </span>
                        <span>{t('dashboard.student.passScore', { score: exam.passScore, total: exam.totalPoints })}</span>
                      </div>
                    </div>

                    <div className="flex flex-col items-end gap-2 shrink-0" onClick={(e) => e.stopPropagation()}>
                      <div className="flex flex-wrap items-center justify-end gap-1">
                        {exam.isTemplate && <Badge tone="info">{t('phase21.template')}</Badge>}
                        {exam.isArchived && <Badge tone="warning">{t('phase21.archived')}</Badge>}
                        <Badge
                          tone={exam.isPublished ? 'success' : 'neutral'}
                          icon={exam.isPublished ? <CheckCircle2 className="h-3 w-3" /> : undefined}
                        >
                          {exam.isPublished ? t('status.Published') : t('status.Draft')}
                        </Badge>
                      </div>
                      <div className="flex flex-wrap items-center justify-end gap-1">
                        <Button
                          variant="text"
                          size="sm"
                          leftIcon={<Activity className="h-3.5 w-3.5" />}
                          onClick={() => setMonitorExamId(exam.id)}
                        >
                          {t('phase22.liveMonitor')}
                        </Button>
                        <Button
                          variant="text"
                          size="sm"
                          leftIcon={<Users className="h-3.5 w-3.5" />}
                          onClick={() => setAssignExamId(exam.id)}
                        >
                          {t('phase21.assignments')}
                        </Button>
                        <Button
                          variant="text"
                          size="sm"
                          onClick={() => setAccomExamId(exam.id)}
                        >
                          {t('exams.teacher.accommodations')}
                        </Button>
                        <Button
                          variant="text"
                          size="sm"
                          leftIcon={<Copy className="h-3.5 w-3.5" />}
                          onClick={() => duplicateMutation.mutate(exam.id)}
                        >
                          {t('phase21.duplicate')}
                        </Button>
                        <Button
                          variant="text"
                          size="sm"
                          leftIcon={<RotateCcw className="h-3.5 w-3.5" />}
                          onClick={() => setRegradeExamId(exam.id)}
                        >
                          {t('phase21.regrade')}
                        </Button>
                        <Button
                          variant="text"
                          size="sm"
                          leftIcon={<Eye className="h-3.5 w-3.5" />}
                          onClick={() => {
                            setPreviewSeed(undefined);
                            setPreviewExamId(exam.id);
                          }}
                        >
                          {t('exams.teacher.preview')}
                        </Button>
                        <Button
                          variant="text"
                          size="sm"
                          leftIcon={<Archive className="h-3.5 w-3.5" />}
                          onClick={() => archiveMutation.mutate({ examId: exam.id, archive: !exam.isArchived })}
                        >
                          {exam.isArchived ? t('phase21.unarchive') : t('phase21.archive')}
                        </Button>
                        {exam.isPublished && (exam.attemptCount ?? 0) === 0 && (
                          <Button
                            variant="text"
                            size="sm"
                            onClick={() => unpublishMutation.mutate(exam.id)}
                          >
                            {t('phase21.unpublish')}
                          </Button>
                        )}
                        {(exam.attemptCount ?? 0) === 0 && (
                          <IconButton
                            aria-label={t('phase21.deleteExam')}
                            variant="danger"
                            size="sm"
                            onClick={() => deleteExamMutation.mutate(exam.id)}
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </IconButton>
                        )}
                        {!exam.isPublished && (
                          <Button
                            variant="primary"
                            size="sm"
                            leftIcon={<Send className="h-3.5 w-3.5" />}
                            loading={publishMutation.isPending}
                            onClick={() => publishMutation.mutate(exam.id)}
                          >
                            {t('exams.teacher.publish')}
                          </Button>
                        )}
                      </div>
                    </div>
                  </div>
                </Card>
              );
            })}
          </div>

          {/* Analytics Section */}
          {statsQuery.isLoading ? (
            <CardSkeleton rows={5} />
          ) : stats ? (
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
          ) : null}
        </>
      )}

      {/* Create Exam Dialog with Multi-Row Matrix Builder */}
      <Dialog
        open={createOpen}
        onOpenChange={setCreateOpen}
        title={t('exams.teacher.createExam')}
        size="lg"
      >
        <form onSubmit={handleCreateSubmit} className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-2">
            <Select
              label={t('exams.teacher.subject')}
              value={activeFormSubject?.id ?? ''}
              onValueChange={(v) => {
                setSubjectId(v);
                const nextSub = subjects.find((s) => s.id === v);
                setRules(
                  nextSub?.topics[0]
                    ? [{ topicId: nextSub.topics[0].id, difficulty: 'Easy', questionCount: 5, pointsPerQuestion: 2 }]
                    : []
                );
              }}
              options={subjects.map((s) => ({ value: s.id, label: `${s.code} - ${s.name}` }))}
            />
            <Input
              label={t('exams.teacher.examTitle')}
              required
              placeholder={t('exams.teacher.examTitlePlaceholder')}
              value={title}
              onChange={(e) => setTitle(e.target.value)}
            />
          </div>

          <Textarea
            label={t('exams.teacher.description')}
            rows={2}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />

          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={t('exams.teacher.duration')}
              type="number"
              min={1}
              required
              value={durationMinutes}
              onChange={(e) => setDurationMinutes(Number(e.target.value))}
            />
            <Input
              label={t('exams.teacher.passScore')}
              type="number"
              min={0}
              step="0.5"
              required
              value={passScore}
              onChange={(e) => setPassScore(Number(e.target.value))}
            />
            <Input
              label={t('lms.startsAt')}
              type="datetime-local"
              value={startsAt}
              onChange={(e) => setStartsAt(e.target.value)}
            />
            <Input
              label={t('lms.endsAt')}
              type="datetime-local"
              value={endsAt}
              onChange={(e) => setEndsAt(e.target.value)}
            />
            <Input
              label={t('exams.teacher.maxAttempts')}
              type="number"
              min={0}
              value={maxAttempts}
              onChange={(e) => setMaxAttempts(Number(e.target.value))}
            />
            <Input
              label={t('exams.teacher.wrongPenalty')}
              type="number"
              min={0}
              max={1}
              step="0.05"
              value={wrongPenalty}
              onChange={(e) => setWrongPenalty(Number(e.target.value))}
            />
            <Select
              label={t('exams.teacher.resultPolicyLabel')}
              value={resultPolicy}
              onValueChange={(v) => setResultPolicy(v as ResultVisibilityPolicy)}
              options={[
                { value: 'Immediate', label: t('resultPolicy.Immediate') },
                { value: 'AfterExamCloses', label: t('resultPolicy.AfterExamCloses') },
                { value: 'Hidden', label: t('resultPolicy.Hidden') },
              ]}
            />
            <Input
              label={t('exams.teacher.accessCode')}
              value={accessCode}
              onChange={(e) => setAccessCode(e.target.value)}
            />
            <Select
              label={t('exams.teacher.assignedClass')}
              value={assignedClassId}
              onValueChange={setAssignedClassId}
              placeholder="-"
              options={(classesQuery.data ?? []).map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
            />
          </div>

          <div className="flex flex-wrap gap-6">
            <Checkbox
              checked={shuffleQuestions}
              onCheckedChange={setShuffleQuestions}
              label={t('exams.teacher.shuffleQuestions')}
            />
            <Checkbox
              checked={shuffleOptions}
              onCheckedChange={setShuffleOptions}
              label={t('exams.teacher.shuffleOptions')}
            />
            <Checkbox
              checked={showCorrectAnswers}
              onCheckedChange={setShowCorrectAnswers}
              label={t('exams.teacher.showCorrectAnswers')}
            />
            <Checkbox
              checked={isTemplate}
              onCheckedChange={setIsTemplate}
              label={t('phase21.isTemplate')}
            />
          </div>

          <div className="grid gap-3 sm:grid-cols-3">
            <Input
              label={t('phase21.lateEntryMinutes')}
              type="number"
              min={1}
              value={lateEntryMinutes}
              onChange={(e) => setLateEntryMinutes(e.target.value)}
            />
            <Input
              label={t('phase21.cooldownMinutes')}
              type="number"
              min={0}
              value={cooldownMinutes}
              onChange={(e) => setCooldownMinutes(Number(e.target.value))}
            />
            <Select
              label={t('phase21.scoringMethod')}
              value={scoringMethod}
              onValueChange={(v) => setScoringMethod(v as AttemptScoringMethod)}
              options={[
                { value: 'Highest', label: t('phase21.scoringHighest') },
                { value: 'Latest', label: t('phase21.scoringLatest') },
                { value: 'Average', label: t('phase21.scoringAverage') },
              ]}
            />
          </div>

          {/* Matrix Rules */}
          <div className="space-y-2.5 pt-2 border-t border-border-subtle">
            <div className="flex items-center justify-between">
              <span className="text-ds-sm font-semibold text-fg">{t('exams.teacher.matrixRules')}</span>
              <Button
                variant="secondary"
                size="sm"
                leftIcon={<Plus className="h-3.5 w-3.5" />}
                disabled={!activeFormSubject?.topics.length}
                onClick={() => {
                  const firstTopic = activeFormSubject?.topics[0]?.id;
                  if (!firstTopic) return;
                  setRules((prev) => [
                    ...prev,
                    { topicId: firstTopic, difficulty: 'Medium', questionCount: 2, pointsPerQuestion: 2 },
                  ]);
                }}
              >
                {t('exams.teacher.addRule')}
              </Button>
            </div>

            <div className="space-y-2">
              {rules.map((rule, idx) => (
                <div key={idx} className="grid gap-2 sm:grid-cols-[1.5fr_1fr_80px_90px_auto] items-end rounded-control border border-border p-2.5 bg-surface/50">
                  <Select
                    label={idx === 0 ? t('exams.teacher.topic') : undefined}
                    value={rule.topicId}
                    onValueChange={(v) =>
                      setRules((prev) => prev.map((r, i) => (i === idx ? { ...r, topicId: v } : r)))
                    }
                    options={(activeFormSubject?.topics ?? []).map((tp) => ({ value: tp.id, label: tp.name }))}
                  />
                  <Select
                    label={idx === 0 ? t('exams.teacher.difficulty') : undefined}
                    value={rule.difficulty}
                    onValueChange={(v) =>
                      setRules((prev) => prev.map((r, i) => (i === idx ? { ...r, difficulty: v as Difficulty } : r)))
                    }
                    options={[
                      { value: 'Easy', label: t('difficulty.Easy') },
                      { value: 'Medium', label: t('difficulty.Medium') },
                      { value: 'Hard', label: t('difficulty.Hard') },
                    ]}
                  />
                  <Input
                    label={idx === 0 ? t('exams.teacher.count') : undefined}
                    type="number"
                    min={1}
                    value={rule.questionCount}
                    onChange={(e) =>
                      setRules((prev) =>
                        prev.map((r, i) => (i === idx ? { ...r, questionCount: Number(e.target.value) } : r))
                      )
                    }
                  />
                  <Input
                    label={idx === 0 ? t('exams.teacher.pointsPerQ') : undefined}
                    type="number"
                    min={0.5}
                    step="0.5"
                    value={rule.pointsPerQuestion}
                    onChange={(e) =>
                      setRules((prev) =>
                        prev.map((r, i) => (i === idx ? { ...r, pointsPerQuestion: Number(e.target.value) } : r))
                      )
                    }
                  />
                  <IconButton
                    aria-label={t('common.delete')}
                    variant="danger"
                    disabled={rules.length <= 1}
                    onClick={() => setRules((prev) => prev.filter((_, i) => i !== idx))}
                  >
                    <Trash2 className="h-4 w-4" />
                  </IconButton>
                </div>
              ))}
            </div>

            <div className="text-ds-xs font-medium text-fg-secondary">
              {t('exams.teacher.totalSummary', {
                questions: totalDraftQuestions,
                points: totalDraftPoints,
              })}
            </div>
          </div>

          {formError && (
            <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">
              {formError}
            </div>
          )}

          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCreateOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createExamMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Accommodations Dialog */}
      <Dialog
        open={Boolean(accomExamId)}
        onOpenChange={(open) => !open && setAccomExamId(null)}
        title={t('exams.teacher.accommodations')}
        size="md"
      >
        <div className="space-y-4">
          <form
            onSubmit={(e) => {
              e.preventDefault();
              upsertAccomMutation.mutate();
            }}
            className="space-y-3 rounded-control border border-border bg-surface/50 p-3.5"
          >
            <Input
              label={`${t('lms.studentLabel')} (UUID)`}
              required
              value={accomStudentId}
              onChange={(e) => setAccomStudentId(e.target.value)}
            />
            <div className="grid grid-cols-2 gap-3">
              <Input
                label={t('exams.teacher.extraMinutes')}
                type="number"
                min={0}
                value={accomMinutes}
                onChange={(e) => setAccomMinutes(Number(e.target.value))}
              />
              <Input
                label={t('exams.teacher.extraAttempts')}
                type="number"
                min={0}
                value={accomAttempts}
                onChange={(e) => setAccomAttempts(Number(e.target.value))}
              />
            </div>
            <Input
              label={t('billing.reason')}
              value={accomReason}
              onChange={(e) => setAccomReason(e.target.value)}
            />
            <Button type="submit" size="sm" loading={upsertAccomMutation.isPending}>
              {t('common.save')}
            </Button>
          </form>

          {(accommodationsQuery.data?.length ?? 0) === 0 ? (
            <p className="text-ds-sm text-fg-secondary">{t('common.noData')}</p>
          ) : (
            <div className="divide-y divide-border-subtle rounded-control border border-border">
              {accommodationsQuery.data?.map((a) => (
                <div key={a.id} className="flex items-center justify-between gap-3 px-3.5 py-2.5 text-ds-sm">
                  <div>
                    <div className="font-medium text-fg">{a.studentName}</div>
                    <div className="text-ds-xs text-fg-secondary">
                      +{a.extraMinutes} min · +{a.extraAttempts} attempts{a.reason ? ` · ${a.reason}` : ''}
                    </div>
                  </div>
                  <IconButton
                    aria-label={t('common.delete')}
                    size="sm"
                    variant="danger"
                    onClick={() => deleteAccomMutation.mutate(a.studentId)}
                  >
                    <Trash2 className="h-4 w-4" />
                  </IconButton>
                </div>
              ))}
            </div>
          )}
        </div>
      </Dialog>

      {/* Preview Paper Dialog */}
      <Dialog
        open={Boolean(previewExamId)}
        onOpenChange={(open) => !open && setPreviewExamId(null)}
        title={t('exams.teacher.previewTitle')}
        description={
          previewQuery.data
            ? t('exams.teacher.previewSeed', { seed: previewQuery.data.seed })
            : undefined
        }
        size="lg"
        footer={
          <>
            <Button
              variant="secondary"
              leftIcon={<RefreshCw className="h-4 w-4" />}
              onClick={() => setPreviewSeed(Math.floor(Math.random() * 1_000_000))}
            >
              {t('exams.teacher.regenerate')}
            </Button>
            <Button onClick={() => setPreviewExamId(null)}>{t('common.close')}</Button>
          </>
        }
      >
        {previewQuery.isLoading ? (
          <CardSkeleton rows={4} />
        ) : previewQuery.isError ? (
          <ErrorState
            title={t('common.somethingWentWrong')}
            description={extractErrorMessage(previewQuery.error)}
          />
        ) : previewQuery.data ? (
          <div className="space-y-3">
            {previewQuery.data.questions.map((q) => (
              <div key={q.questionId} className="rounded-control border border-border p-3.5 space-y-2">
                <div className="flex justify-between gap-2 text-ds-sm font-medium text-fg">
                  <span>
                    {t('exams.take.questionNumber', { number: q.order })}. {q.content}
                  </span>
                  <Badge tone="neutral">{t('exams.take.points', { points: q.points })}</Badge>
                </div>
                <ul className="space-y-1 pl-4 text-ds-xs text-fg-secondary list-disc">
                  {q.options.map((o) => (
                    <li key={o.optionId}>{o.content}</li>
                  ))}
                </ul>
              </div>
            ))}
          </div>
        ) : null}
      </Dialog>

      {/* Multi-class Assignments Dialog */}
      <Dialog
        open={Boolean(assignExamId)}
        onOpenChange={(open) => {
          if (!open) setAssignExamId(null);
        }}
        title={t('phase21.assignmentsTitle')}
        size="md"
        footer={
          <>
            <Button variant="secondary" onClick={() => setAssignExamId(null)}>
              {t('common.cancel')}
            </Button>
            <Button
              loading={saveAssignmentsMutation.isPending}
              onClick={() => saveAssignmentsMutation.mutate()}
            >
              {t('common.save')}
            </Button>
          </>
        }
      >
        {assignmentsQuery.isLoading ? (
          <CardSkeleton rows={3} />
        ) : (
          <div className="space-y-2 max-h-72 overflow-y-auto">
            {(classesQuery.data ?? []).map((cls) => {
              const checked = selectedClassIds.includes(cls.id);
              return (
                <div key={cls.id} className="rounded-control border border-border p-2.5">
                  <Checkbox
                    checked={checked}
                    onCheckedChange={(next) =>
                      setSelectedClassIds((prev) =>
                        next ? [...prev, cls.id] : prev.filter((id) => id !== cls.id)
                      )
                    }
                    label={`${cls.name} (${cls.code})`}
                  />
                </div>
              );
            })}
          </div>
        )}
      </Dialog>

      {/* Batch Regrade Dialog */}
      <Dialog
        open={Boolean(regradeExamId)}
        onOpenChange={(open) => {
          if (!open) setRegradeExamId(null);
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

      {/* Live Monitor Dialog (6s polling + ETag) */}
      <Dialog
        open={Boolean(monitorExamId)}
        onOpenChange={(open) => {
          if (!open) setMonitorExamId(null);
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
                  if (reason?.trim() && monitorExamId) {
                    extendTimeMutation.mutate({ examId: monitorExamId, extraMinutes: 10, reason: reason.trim() });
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
                onClick={() => monitorExamId && publishResultsMutation.mutate(monitorExamId)}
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
                              monitorExamId &&
                              extendTimeMutation.mutate({
                                examId: monitorExamId,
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
    </div>
  );
}
