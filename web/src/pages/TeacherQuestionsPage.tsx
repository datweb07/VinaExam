import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  BookOpen,
  Check,
  CheckCircle2,
  Edit3,
  FileQuestion,
  Flag,
  FolderPlus,
  History,
  ImagePlus,
  Plus,
  Search,
  Trash2,
  Upload,
  X,
} from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Chip,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  IconButton,
  Input,
  Pagination,
  Select,
  Textarea,
  useToast,
} from '../components/ui';
import { useAuth } from '../lib/auth';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import type {
  Difficulty,
  PagedResult,
  QuestionApprovalStatus,
  QuestionDto,
  QuestionIssueReportDto,
  QuestionPassageDto,
  QuestionType,
  QuestionVersionDto,
  SubjectDto,
} from '../lib/types';

interface OptionDraft {
  content: string;
  isCorrect: boolean;
}

export function TeacherQuestionsPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();
  const isAdmin = user?.role === 'Admin';

  // Filters
  const [selectedSubjectId, setSelectedSubjectId] = useState('');
  const [difficultyFilter, setDifficultyFilter] = useState('');
  const [approvalFilter, setApprovalFilter] = useState<'' | QuestionApprovalStatus>('');
  const [tagFilter, setTagFilter] = useState('');
  const [search, setSearch] = useState(searchParams.get('q') ?? '');
  const [page, setPage] = useState(1);
  const [selectedQuestionIds, setSelectedQuestionIds] = useState<string[]>([]);

  // Phase 21 dialogs: version history, issue reports, passages
  const [versionQuestionId, setVersionQuestionId] = useState<string | null>(null);
  const [issuesOpen, setIssuesOpen] = useState(false);
  const [passagesOpen, setPassagesOpen] = useState(false);
  const [passageTitle, setPassageTitle] = useState('');
  const [passageContent, setPassageContent] = useState('');
  const [passageAudioUrl, setPassageAudioUrl] = useState('');

  // Import errors
  const [importErrors, setImportErrors] = useState<Array<{ rowNumber: number; message: string }>>([]);

  // Question modal state
  const [qDialogOpen, setQDialogOpen] = useState(false);
  const [editingQuestion, setEditingQuestion] = useState<QuestionDto | null>(null);
  const [qTopicId, setQTopicId] = useState('');
  const [qDifficulty, setQDifficulty] = useState<Difficulty>('Easy');
  const [qType, setQType] = useState<QuestionType>('SingleChoice');
  const [qContent, setQContent] = useState('');
  const [qExplanation, setQExplanation] = useState('');
  const [qTags, setQTags] = useState('');
  const [qOptions, setQOptions] = useState<OptionDraft[]>([
    { content: '', isCorrect: true },
    { content: '', isCorrect: false },
    { content: '', isCorrect: false },
    { content: '', isCorrect: false },
  ]);
  const [qError, setQError] = useState<string | null>(null);

  // Delete confirm
  const [deletingQuestion, setDeletingQuestion] = useState<QuestionDto | null>(null);

  // Subject & Topic dialogs
  const [subjectDialogOpen, setSubjectDialogOpen] = useState(false);
  const [subCode, setSubCode] = useState('');
  const [subName, setSubName] = useState('');

  const [topicDialogOpen, setTopicDialogOpen] = useState(false);
  const [topicName, setTopicName] = useState('');
  const [topicDesc, setTopicDesc] = useState('');

  const subjectsQuery = useQuery({
    queryKey: ['subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
  });

  const subjects = subjectsQuery.data ?? [];
  const activeSubject = subjects.find((s) => s.id === selectedSubjectId) ?? subjects[0];

  const questionsQuery = useQuery({
    queryKey: ['questions', activeSubject?.id, difficultyFilter, approvalFilter, tagFilter, search, page],
    queryFn: async () => {
      const params = new URLSearchParams({ page: String(page), pageSize: '15' });
      if (activeSubject?.id) params.set('subjectId', activeSubject.id);
      if (difficultyFilter) params.set('difficulty', difficultyFilter);
      if (approvalFilter) params.set('approvalStatus', approvalFilter);
      if (tagFilter.trim()) params.set('tag', tagFilter.trim());
      if (search.trim()) params.set('search', search.trim());
      return (await api.get<PagedResult<QuestionDto>>(`/questions?${params}`)).data;
    },
  });

  const versionsQuery = useQuery({
    queryKey: ['question-versions', versionQuestionId],
    queryFn: async () => (await api.get<QuestionVersionDto[]>(`/questions/${versionQuestionId}/versions`)).data,
    enabled: Boolean(versionQuestionId),
  });

  const issueReportsQuery = useQuery({
    queryKey: ['question-issue-reports'],
    queryFn: async () => (await api.get<QuestionIssueReportDto[]>('/questions/issue-reports')).data,
    enabled: issuesOpen,
  });

  const passagesQuery = useQuery({
    queryKey: ['question-passages', activeSubject?.id],
    queryFn: async () =>
      (await api.get<QuestionPassageDto[]>(`/passages${activeSubject?.id ? `?subjectId=${activeSubject.id}` : ''}`)).data,
    enabled: passagesOpen,
  });

  const approveMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/questions/${id}/approve`, {});
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['questions'] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const rejectMutation = useMutation({
    mutationFn: async ({ id, reason }: { id: string; reason: string }) => {
      await api.post(`/questions/${id}/reject`, { reason });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['questions'] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const bulkActionMutation = useMutation({
    mutationFn: async (payload: { approvalStatus?: QuestionApprovalStatus; archive?: boolean }) => {
      await api.post('/questions/bulk-action', {
        questionIds: selectedQuestionIds,
        ...payload,
      });
    },
    onSuccess: () => {
      setSelectedQuestionIds([]);
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const updateIssueMutation = useMutation({
    mutationFn: async ({ id, status }: { id: string; status: 'Resolved' | 'Dismissed' }) => {
      await api.patch(`/questions/issue-reports/${id}`, { status });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['question-issue-reports'] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const createPassageMutation = useMutation({
    mutationFn: async () => {
      if (!activeSubject || !activeSubject.topics[0]) return;
      await api.post('/passages', {
        subjectId: activeSubject.id,
        topicId: activeSubject.topics[0].id,
        title: passageTitle.trim(),
        content: passageContent.trim(),
        audioUrl: passageAudioUrl.trim() || null,
      });
    },
    onSuccess: () => {
      setPassageTitle('');
      setPassageContent('');
      setPassageAudioUrl('');
      void queryClient.invalidateQueries({ queryKey: ['question-passages'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  function openCreateQuestion() {
    setEditingQuestion(null);
    setQTopicId(activeSubject?.topics[0]?.id ?? '');
    setQDifficulty('Easy');
    setQType('SingleChoice');
    setQContent('');
    setQExplanation('');
    setQTags('');
    setQOptions([
      { content: '', isCorrect: true },
      { content: '', isCorrect: false },
      { content: '', isCorrect: false },
      { content: '', isCorrect: false },
    ]);
    setQError(null);
    setQDialogOpen(true);
  }

  function openEditQuestion(q: QuestionDto) {
    setEditingQuestion(q);
    setQTopicId(q.topicId);
    setQDifficulty(q.difficulty);
    setQType(q.type);
    setQContent(q.content);
    setQExplanation(q.explanation ?? '');
    setQTags((q.tags ?? []).join(', '));
    setQOptions(
      q.options.map((o) => ({ content: o.content, isCorrect: o.isCorrect }))
    );
    setQError(null);
    setQDialogOpen(true);
  }

  const saveQuestionMutation = useMutation({
    mutationFn: async () => {
      const sid = activeSubject?.id;
      const tid = qTopicId || activeSubject?.topics[0]?.id;
      if (!sid || !tid) throw new Error('Subject and topic are required.');

      const cleanedOptions = qType === 'Essay'
        ? []
        : qOptions
          .map((o) => ({ content: o.content.trim(), isCorrect: qType === 'FillInTheBlank' || qType === 'Matching' || qType === 'Ordering' ? true : o.isCorrect }))
          .filter((o) => o.content.length > 0);
      const parsedTags = qTags
        .split(',')
        .map((x) => x.trim())
        .filter(Boolean);

      if (editingQuestion) {
        await api.put(`/questions/${editingQuestion.id}`, {
          topicId: tid,
          difficulty: qDifficulty,
          type: qType,
          content: qContent.trim(),
          imageUrl: editingQuestion.imageUrl ?? null,
          explanation: qExplanation.trim() || null,
          options: cleanedOptions,
          tags: parsedTags,
        });
      } else {
        await api.post('/questions', {
          subjectId: sid,
          topicId: tid,
          difficulty: qDifficulty,
          type: qType,
          content: qContent.trim(),
          explanation: qExplanation.trim() || null,
          options: cleanedOptions,
          tags: parsedTags,
        });
      }
    },
    onSuccess: () => {
      setQDialogOpen(false);
      toast({
        tone: 'success',
        title: editingQuestion ? t('questions.updated') : t('questions.created'),
      });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
    },
    onError: (err) => setQError(extractErrorMessage(err)),
  });

  const deleteQuestionMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/questions/${id}`);
    },
    onSuccess: () => {
      setDeletingQuestion(null);
      toast({ tone: 'success', title: t('questions.deleted') });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const createSubjectMutation = useMutation({
    mutationFn: async () => {
      await api.post('/subjects', { code: subCode.trim(), name: subName.trim() });
    },
    onSuccess: () => {
      setSubjectDialogOpen(false);
      setSubCode('');
      setSubName('');
      toast({ tone: 'success', title: t('questions.subjectCreated') });
      void queryClient.invalidateQueries({ queryKey: ['subjects'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const createTopicMutation = useMutation({
    mutationFn: async () => {
      if (!activeSubject) return;
      await api.post(`/subjects/${activeSubject.id}/topics`, {
        name: topicName.trim(),
        description: topicDesc.trim() || null,
      });
    },
    onSuccess: () => {
      setTopicDialogOpen(false);
      setTopicName('');
      setTopicDesc('');
      toast({ tone: 'success', title: t('questions.topicCreated') });
      void queryClient.invalidateQueries({ queryKey: ['subjects'] });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  async function handleUploadImage(questionId: string, file: File | undefined) {
    if (!file) return;
    const form = new FormData();
    form.append('file', file);
    try {
      await api.post(`/questions/${questionId}/image`, form, {
        headers: { 'Content-Type': 'multipart/form-data' },
      });
      toast({ tone: 'success', title: t('questions.imageUploaded') });
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  async function handleImport(file: File | undefined) {
    if (!file || !activeSubject) return;
    setImportErrors([]);
    const form = new FormData();
    form.append('file', file);
    try {
      const { data } = await api.post<{
        importedCount: number;
        failedCount: number;
        errors: Array<{ rowNumber: number; message: string }>;
      }>(`/questions/import?subjectId=${activeSubject.id}`, form, {
        headers: { 'Content-Type': 'multipart/form-data' },
      });
      if (data.failedCount > 0) {
        setImportErrors(data.errors);
      } else {
        toast({ tone: 'success', title: t('questions.importSuccess', { count: data.importedCount }) });
        void queryClient.invalidateQueries({ queryKey: ['questions'] });
      }
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  function handleSaveQuestion(e: FormEvent) {
    e.preventDefault();
    setQError(null);
    saveQuestionMutation.mutate();
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/teacher') }, { label: t('questions.title') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('questions.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('questions.subtitle')}</p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<BookOpen className="h-4 w-4" />}
            onClick={() => setPassagesOpen(true)}
            disabled={!activeSubject}
          >
            {t('phase21.passages')}
          </Button>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Flag className="h-4 w-4" />}
            onClick={() => setIssuesOpen(true)}
          >
            {t('phase21.issueReports')}
          </Button>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<FolderPlus className="h-4 w-4" />}
            onClick={() => setSubjectDialogOpen(true)}
          >
            {t('questions.addSubject')}
          </Button>
          {activeSubject && (
            <Button
              variant="secondary"
              size="sm"
              onClick={() => setTopicDialogOpen(true)}
            >
              {t('questions.addTopic')}
            </Button>
          )}
          <label className="inline-flex h-8 cursor-pointer items-center gap-1.5 rounded-pill border border-border bg-bg px-3.5 text-ds-xs font-medium text-fg hover:bg-surface-hover transition-colors">
            <Upload className="h-3.5 w-3.5" aria-hidden="true" />
            <span>{t('questions.importExcel')}</span>
            <input
              type="file"
              accept=".xlsx,.csv"
              className="hidden"
              onChange={(e) => {
                void handleImport(e.target.files?.[0]);
                e.target.value = '';
              }}
            />
          </label>
          <Button
            variant="primary"
            size="sm"
            leftIcon={<Plus className="h-4 w-4" />}
            onClick={openCreateQuestion}
            disabled={!activeSubject || activeSubject.topics.length === 0}
          >
            {t('questions.addQuestion')}
          </Button>
        </div>
      </div>

      {/* Detailed row-by-row import error panel */}
      {importErrors.length > 0 && (
        <Card className="border-danger/40 bg-danger-bg/40 space-y-2">
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2 text-ds-sm font-semibold text-danger">
              <AlertCircle className="h-4 w-4" aria-hidden="true" />
              {t('questions.importErrorsTitle', { count: importErrors.length })}
            </div>
            <Button variant="text" size="sm" onClick={() => setImportErrors([])}>
              {t('common.close')}
            </Button>
          </div>
          <ul className="max-h-44 overflow-y-auto space-y-1 text-ds-xs text-fg">
            {importErrors.map((err, idx) => (
              <li key={`${err.rowNumber}-${idx}`}>
                <strong className="text-danger">{t('questions.rowNumber', { row: err.rowNumber })}:</strong>{' '}
                {err.message}
              </li>
            ))}
          </ul>
        </Card>
      )}

      {/* Filter Bar */}
      <Card padding="sm">
        <div className="flex flex-col md:flex-row md:items-center gap-3">
          <div className="w-full md:w-64">
            <Select
              value={activeSubject?.id ?? ''}
              onValueChange={(v) => {
                setSelectedSubjectId(v);
                setPage(1);
              }}
              options={subjects.map((s) => ({ value: s.id, label: `${s.code} - ${s.name}` }))}
              placeholder={t('exams.teacher.subject')}
            />
          </div>
          <div className="flex-1">
            <Input
              value={search}
              onChange={(e) => {
                setSearch(e.target.value);
                setPage(1);
              }}
              placeholder={t('questions.searchPlaceholder')}
              leftIcon={<Search className="h-4 w-4" />}
            />
          </div>
          <div className="w-full md:w-44">
            <Input
              value={tagFilter}
              onChange={(e) => {
                setTagFilter(e.target.value);
                setPage(1);
              }}
              placeholder={t('questions.tagFilterPlaceholder')}
            />
          </div>
          <div className="flex flex-wrap items-center gap-1.5">
            {(['', 'Easy', 'Medium', 'Hard'] as const).map((d) => (
              <Chip
                key={d || 'all'}
                label={d ? t(`difficulty.${d}`) : t('common.all')}
                selected={difficultyFilter === d}
                onClick={() => {
                  setDifficultyFilter(d);
                  setPage(1);
                }}
              />
            ))}
          </div>
          <div className="flex flex-wrap items-center gap-1.5">
            {(['', 'Draft', 'Approved', 'Rejected'] as const).map((st) => (
              <Chip
                key={st || 'all-approval'}
                label={
                  st === ''
                    ? t('phase21.approvalAll')
                    : st === 'Draft'
                      ? t('phase21.approvalDraft')
                      : st === 'Approved'
                        ? t('phase21.approvalApproved')
                        : t('phase21.approvalRejected')
                }
                selected={approvalFilter === st}
                onClick={() => {
                  setApprovalFilter(st);
                  setPage(1);
                }}
              />
            ))}
          </div>
          {selectedQuestionIds.length > 0 && (
            <div className="flex flex-wrap items-center gap-2 pt-2 border-t border-border-subtle">
              {isAdmin && (
                <Button
                  size="sm"
                  variant="secondary"
                  loading={bulkActionMutation.isPending}
                  onClick={() => bulkActionMutation.mutate({ approvalStatus: 'Approved' })}
                >
                  {t('phase21.bulkApprove', { count: selectedQuestionIds.length })}
                </Button>
              )}
              <Button
                size="sm"
                variant="danger"
                loading={bulkActionMutation.isPending}
                onClick={() => bulkActionMutation.mutate({ archive: true })}
              >
                {t('phase21.bulkArchive', { count: selectedQuestionIds.length })}
              </Button>
            </div>
          )}
        </div>
      </Card>

      {/* Questions List */}
      {questionsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(questionsQuery.error)}
          onRetry={() => void questionsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : questionsQuery.isLoading ? (
        <div className="space-y-3">
          {Array.from({ length: 4 }).map((_, i) => (
            <CardSkeleton key={i} rows={2} />
          ))}
        </div>
      ) : (questionsQuery.data?.items.length ?? 0) === 0 ? (
        <EmptyState
          icon={<FileQuestion className="h-5 w-5" />}
          title={t('questions.noQuestions')}
          action={
            activeSubject && activeSubject.topics.length > 0 ? (
              <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={openCreateQuestion}>
                {t('questions.addQuestion')}
              </Button>
            ) : undefined
          }
        />
      ) : (
        <>
          <div className="space-y-3">
            {questionsQuery.data?.items.map((q) => (
              <Card key={q.id} padding="md" className="space-y-3">
                <div className="flex items-start justify-between gap-3">
                  <div className="space-y-1 min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <input
                        type="checkbox"
                        aria-label="Select question"
                        className="h-4 w-4 rounded border-border"
                        checked={selectedQuestionIds.includes(q.id)}
                        onChange={(e) =>
                          setSelectedQuestionIds((prev) =>
                            e.target.checked ? [...prev, q.id] : prev.filter((id) => id !== q.id)
                          )
                        }
                      />
                      <Badge tone="info">{q.topicName}</Badge>
                      <Badge
                        tone={
                          q.difficulty === 'Hard'
                            ? 'danger'
                            : q.difficulty === 'Medium'
                              ? 'warning'
                              : 'success'
                        }
                      >
                        {t(`difficulty.${q.difficulty}`)}
                      </Badge>
                      <Badge tone="neutral">{t(`questionType.${q.type}`)}</Badge>
                      {q.approvalStatus && (
                        <Badge
                          tone={
                            q.approvalStatus === 'Approved'
                              ? 'success'
                              : q.approvalStatus === 'Rejected'
                                ? 'danger'
                                : 'warning'
                          }
                        >
                          {q.approvalStatus === 'Draft'
                            ? t('phase21.approvalDraft')
                            : q.approvalStatus === 'Approved'
                              ? t('phase21.approvalApproved')
                              : t('phase21.approvalRejected')}
                        </Badge>
                      )}
                      {q.passageTitle && <Badge tone="info">{q.passageTitle}</Badge>}
                      {typeof q.usageCount === 'number' && (
                        <Badge tone="neutral">{t('questions.usageCount', { count: q.usageCount })}</Badge>
                      )}
                      {(q.tags ?? []).map((tag) => (
                        <Badge key={tag} tone="neutral">#{tag}</Badge>
                      ))}
                    </div>
                    <p className="text-ds-sm font-medium text-fg pt-1 whitespace-pre-wrap">{q.content}</p>
                  </div>

                  <div className="flex items-center gap-1 shrink-0">
                    <Button
                      variant="text"
                      size="sm"
                      leftIcon={<History className="h-3.5 w-3.5" />}
                      onClick={() => setVersionQuestionId(q.id)}
                    >
                      {t('phase21.versions', { version: q.currentVersion ?? 1 })}
                    </Button>
                    {isAdmin && q.approvalStatus !== 'Approved' && (
                      <IconButton
                        aria-label={t('phase21.approve')}
                        size="sm"
                        onClick={() => approveMutation.mutate(q.id)}
                      >
                        <Check className="h-4 w-4 text-success" />
                      </IconButton>
                    )}
                    {isAdmin && q.approvalStatus === 'Draft' && (
                      <IconButton
                        aria-label={t('phase21.reject')}
                        size="sm"
                        variant="danger"
                        onClick={() => {
                          const reason = window.prompt(t('phase21.rejectReason'));
                          if (reason?.trim()) rejectMutation.mutate({ id: q.id, reason: reason.trim() });
                        }}
                      >
                        <X className="h-4 w-4" />
                      </IconButton>
                    )}
                    <label
                      title={t('questions.uploadImage')}
                      className="inline-flex h-8 w-8 cursor-pointer items-center justify-center rounded-pill text-fg-secondary hover:bg-surface-hover hover:text-fg transition-colors"
                    >
                      <ImagePlus className="h-4 w-4" aria-hidden="true" />
                      <input
                        type="file"
                        accept="image/*"
                        className="hidden"
                        onChange={(e) => {
                          void handleUploadImage(q.id, e.target.files?.[0]);
                          e.target.value = '';
                        }}
                      />
                    </label>
                    <IconButton
                      aria-label={t('questions.editQuestion')}
                      size="sm"
                      onClick={() => openEditQuestion(q)}
                    >
                      <Edit3 className="h-4 w-4" />
                    </IconButton>
                    <IconButton
                      aria-label={t('questions.deleteQuestion')}
                      size="sm"
                      variant="danger"
                      onClick={() => setDeletingQuestion(q)}
                    >
                      <Trash2 className="h-4 w-4" />
                    </IconButton>
                  </div>
                </div>

                {q.imageUrl && (
                  <img
                    src={q.imageUrl}
                    alt="Question visual"
                    className="max-h-40 rounded-control border border-border object-contain"
                  />
                )}

                <div className="flex flex-wrap gap-2">
                  {q.options.map((opt) => (
                    <span
                      key={opt.id}
                      className={
                        opt.isCorrect
                          ? 'inline-flex items-center gap-1 rounded-control bg-success-bg px-2.5 py-1 text-ds-xs font-medium text-success'
                          : 'inline-flex items-center rounded-control bg-surface px-2.5 py-1 text-ds-xs text-fg-secondary border border-border-subtle'
                      }
                    >
                      {opt.isCorrect && <CheckCircle2 className="h-3 w-3" aria-hidden="true" />}
                      {opt.content}
                    </span>
                  ))}
                </div>

                {q.explanation && (
                  <p className="text-ds-xs text-fg-secondary bg-surface rounded-control px-3 py-2">
                    <strong className="text-fg">{t('questions.explanation')}: </strong>
                    {q.explanation}
                  </p>
                )}
              </Card>
            ))}
          </div>

          {questionsQuery.data && questionsQuery.data.totalPages > 1 && (
            <Pagination
              page={page}
              totalPages={questionsQuery.data.totalPages}
              onPageChange={setPage}
              previousLabel={t('common.previous')}
              nextLabel={t('common.next')}
              pageLabel={t('common.page')}
              ofLabel={t('common.of')}
            />
          )}
        </>
      )}

      {/* Create / Edit Question Dialog */}
      <Dialog
        open={qDialogOpen}
        onOpenChange={setQDialogOpen}
        title={editingQuestion ? t('questions.editQuestion') : t('questions.addQuestion')}
        size="lg"
      >
        <form onSubmit={handleSaveQuestion} className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-3">
            <Select
              label={t('exams.teacher.topic')}
              value={qTopicId || activeSubject?.topics[0]?.id || ''}
              onValueChange={setQTopicId}
              options={(activeSubject?.topics ?? []).map((tp) => ({ value: tp.id, label: tp.name }))}
            />
            <Select
              label={t('exams.teacher.difficulty')}
              value={qDifficulty}
              onValueChange={(v) => setQDifficulty(v as Difficulty)}
              options={[
                { value: 'Easy', label: t('difficulty.Easy') },
                { value: 'Medium', label: t('difficulty.Medium') },
                { value: 'Hard', label: t('difficulty.Hard') },
              ]}
            />
            <Select
              label={t('questions.type')}
              value={qType}
              onValueChange={(v) => {
                const nextType = v as QuestionType;
                setQType(nextType);
                if (nextType === 'TrueFalse') {
                  setQOptions([
                    { content: 'True', isCorrect: true },
                    { content: 'False', isCorrect: false },
                  ]);
                } else if (nextType === 'SingleChoice') {
                  const firstCorrect = Math.max(0, qOptions.findIndex((o) => o.isCorrect));
                  setQOptions((prev) => prev.map((o, i) => ({ ...o, isCorrect: i === firstCorrect })));
                }
              }}
              options={[
                { value: 'SingleChoice', label: t('questionType.SingleChoice') },
                { value: 'MultipleChoice', label: t('questionType.MultipleChoice') },
                { value: 'TrueFalse', label: t('questionType.TrueFalse') },
                { value: 'FillInTheBlank', label: t('questionType.FillInTheBlank') },
                { value: 'Essay', label: t('questionType.Essay') },
                { value: 'Matching', label: t('questionType.Matching') },
                { value: 'Ordering', label: t('questionType.Ordering') },
              ]}
            />
          </div>

          <Textarea
            label={t('questions.content')}
            required
            rows={3}
            placeholder={t('questions.contentPlaceholder')}
            value={qContent}
            onChange={(e) => setQContent(e.target.value)}
          />

          <div className="space-y-2">
            <div className="flex items-center justify-between">
              <span className="text-ds-sm font-medium text-fg">{t('questions.options')}</span>
              {qOptions.length < 6 && (
                <Button
                  variant="text"
                  size="sm"
                  leftIcon={<Plus className="h-3.5 w-3.5" />}
                  onClick={() => setQOptions((prev) => [...prev, { content: '', isCorrect: false }])}
                >
                  {t('questions.addOption')}
                </Button>
              )}
            </div>
            <div className="space-y-2">
              {qOptions.map((opt, idx) => (
                <div key={idx} className="flex items-center gap-2.5">
                  <input
                    type={qType === 'SingleChoice' ? 'radio' : 'checkbox'}
                    name="correctOption"
                    checked={opt.isCorrect}
                    onChange={() => {
                      setQOptions((prev) =>
                        prev.map((item, i) =>
                          qType === 'SingleChoice'
                            ? { ...item, isCorrect: i === idx }
                            : i === idx
                              ? { ...item, isCorrect: !item.isCorrect }
                              : item
                        )
                      );
                    }}
                    className="h-4 w-4 accent-[var(--primary)] shrink-0"
                  />
                  <div className="flex-1">
                    <Input
                      required={idx < 2}
                      placeholder={t('questions.optionPlaceholder', { label: String.fromCharCode(65 + idx) })}
                      value={opt.content}
                      onChange={(e) =>
                        setQOptions((prev) =>
                          prev.map((item, i) => (i === idx ? { ...item, content: e.target.value } : item))
                        )
                      }
                    />
                  </div>
                </div>
              ))}
            </div>
          </div>

          <Input
            label={t('questions.tags')}
            placeholder={t('questions.tagsPlaceholder')}
            value={qTags}
            onChange={(e) => setQTags(e.target.value)}
          />

          <Textarea
            label={t('questions.explanation')}
            rows={2}
            placeholder={t('questions.explanationPlaceholder')}
            value={qExplanation}
            onChange={(e) => setQExplanation(e.target.value)}
          />

          {qError && (
            <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">
              {qError}
            </div>
          )}

          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setQDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={saveQuestionMutation.isPending}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Delete Confirm */}
      <ConfirmDialog
        open={Boolean(deletingQuestion)}
        onOpenChange={(open) => !open && setDeletingQuestion(null)}
        title={t('questions.deleteConfirmTitle')}
        description={t('questions.deleteConfirmDesc')}
        confirmLabel={t('common.delete')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={deleteQuestionMutation.isPending}
        onConfirm={() => {
          if (deletingQuestion) deleteQuestionMutation.mutate(deletingQuestion.id);
        }}
      />

      {/* Create Subject Dialog */}
      <Dialog
        open={subjectDialogOpen}
        onOpenChange={setSubjectDialogOpen}
        title={t('questions.addSubject')}
        size="sm"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            createSubjectMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={t('questions.subjectCode')}
            required
            placeholder="MATH10"
            value={subCode}
            onChange={(e) => setSubCode(e.target.value)}
          />
          <Input
            label={t('questions.subjectName')}
            required
            value={subName}
            onChange={(e) => setSubName(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setSubjectDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createSubjectMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Create Topic Dialog */}
      <Dialog
        open={topicDialogOpen}
        onOpenChange={setTopicDialogOpen}
        title={t('questions.addTopic')}
        size="sm"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            createTopicMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={t('questions.topicName')}
            required
            value={topicName}
            onChange={(e) => setTopicName(e.target.value)}
          />
          <Textarea
            label={t('questions.topicDesc')}
            value={topicDesc}
            onChange={(e) => setTopicDesc(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setTopicDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createTopicMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>
      {/* Version History Dialog */}
      <Dialog
        open={Boolean(versionQuestionId)}
        onOpenChange={(open) => {
          if (!open) setVersionQuestionId(null);
        }}
        title={t('phase21.versionsTitle')}
        size="lg"
      >
        {versionsQuery.isLoading ? (
          <CardSkeleton rows={3} />
        ) : (
          <div className="space-y-3 max-h-96 overflow-y-auto">
            {(versionsQuery.data ?? []).map((v) => (
              <div key={v.id} className="rounded-control border border-border p-3 space-y-2">
                <div className="flex items-center justify-between text-ds-xs">
                  <Badge tone="info">v{v.versionNumber}</Badge>
                  <span className="text-fg-secondary">{new Date(v.createdAt).toLocaleString()}</span>
                </div>
                <p className="text-ds-sm text-fg whitespace-pre-wrap">{v.content}</p>
                <div className="flex flex-wrap gap-1.5">
                  {v.options.map((opt) => (
                    <Badge key={opt.optionId} tone={opt.isCorrect ? 'success' : 'neutral'}>
                      {opt.content}
                    </Badge>
                  ))}
                </div>
              </div>
            ))}
          </div>
        )}
      </Dialog>

      {/* Question Issue Reports Dialog */}
      <Dialog
        open={issuesOpen}
        onOpenChange={setIssuesOpen}
        title={t('phase21.issueReports')}
        size="lg"
      >
        {issueReportsQuery.isLoading ? (
          <CardSkeleton rows={3} />
        ) : (issueReportsQuery.data?.length ?? 0) === 0 ? (
          <p className="text-ds-sm text-fg-secondary">{t('phase21.noIssueReports')}</p>
        ) : (
          <div className="space-y-3 max-h-96 overflow-y-auto">
            {issueReportsQuery.data?.map((r) => (
              <div key={r.id} className="rounded-control border border-border p-3 space-y-2">
                <div className="flex items-center justify-between gap-2 text-ds-xs">
                  <span className="font-medium text-fg">{r.examTitle} · {r.studentName}</span>
                  <Badge tone={r.status === 'Open' ? 'warning' : r.status === 'Resolved' ? 'success' : 'neutral'}>
                    {r.status}
                  </Badge>
                </div>
                <p className="text-ds-xs text-fg-secondary">{r.questionContentPreview}</p>
                <p className="text-ds-sm text-fg">{r.reason}</p>
                {r.status === 'Open' && (
                  <div className="flex justify-end gap-2">
                    <Button
                      size="sm"
                      variant="secondary"
                      onClick={() => updateIssueMutation.mutate({ id: r.id, status: 'Dismissed' })}
                    >
                      {t('phase21.dismissIssue')}
                    </Button>
                    <Button
                      size="sm"
                      onClick={() => updateIssueMutation.mutate({ id: r.id, status: 'Resolved' })}
                    >
                      {t('phase21.resolveIssue')}
                    </Button>
                  </div>
                )}
              </div>
            ))}
          </div>
        )}
      </Dialog>

      {/* Reading/Listening Passages Dialog */}
      <Dialog
        open={passagesOpen}
        onOpenChange={setPassagesOpen}
        title={t('phase21.passagesTitle')}
        size="lg"
      >
        <div className="space-y-4">
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (passageTitle.trim() && passageContent.trim()) createPassageMutation.mutate();
            }}
            className="space-y-3 border-b border-border-subtle pb-4"
          >
            <Input
              label={t('phase21.passageTitle')}
              required
              value={passageTitle}
              onChange={(e) => setPassageTitle(e.target.value)}
            />
            <Textarea
              label={t('phase21.passageContent')}
              required
              rows={3}
              value={passageContent}
              onChange={(e) => setPassageContent(e.target.value)}
            />
            <Input
              label={t('phase21.passageAudioUrl')}
              value={passageAudioUrl}
              onChange={(e) => setPassageAudioUrl(e.target.value)}
            />
            <div className="flex justify-end">
              <Button type="submit" size="sm" loading={createPassageMutation.isPending}>
                {t('phase21.addPassage')}
              </Button>
            </div>
          </form>

          {passagesQuery.isLoading ? (
            <CardSkeleton rows={2} />
          ) : (passagesQuery.data?.length ?? 0) === 0 ? (
            <p className="text-ds-sm text-fg-secondary">{t('phase21.noPassages')}</p>
          ) : (
            <div className="space-y-2 max-h-60 overflow-y-auto">
              {passagesQuery.data?.map((p) => (
                <div key={p.id} className="rounded-control border border-border p-3 space-y-1">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-ds-sm font-medium text-fg">{p.title}</span>
                    <Badge tone="neutral">{p.questionCount}</Badge>
                  </div>
                  <p className="text-ds-xs text-fg-secondary line-clamp-2">{p.content}</p>
                </div>
              ))}
            </div>
          )}
        </div>
      </Dialog>
    </div>
  );
}
