import {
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
import { useState } from 'react';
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
  EmptyState,
  ErrorState,
  IconButton,
  Input,
  Pagination,
  Select,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { extractErrorMessage } from '../../../lib/api';
import { useAuth } from '../../../lib/auth';
import type { QuestionApprovalStatus, QuestionDto } from '../../../lib/types';
import { QuestionFormDialog } from './QuestionFormDialog';
import {
  CreateSubjectDialog,
  CreateTopicDialog,
  ImportErrorsPanel,
} from './QuestionImportAndTaxonomyDialogs';
import {
  QuestionIssueReportsDialog,
  QuestionPassagesDialog,
  QuestionVersionsDialog,
} from './QuestionVersionsIssuesPassagesDialogs';
import type { ImportErrorItem } from './types';
import { useTeacherQuestionsData } from './useTeacherQuestionsData';

export function TeacherQuestionsPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { to } = useLocale();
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

  // Dialogs
  const [versionQuestionId, setVersionQuestionId] = useState<string | null>(null);
  const [issuesOpen, setIssuesOpen] = useState(false);
  const [passagesOpen, setPassagesOpen] = useState(false);
  const [importErrors, setImportErrors] = useState<ImportErrorItem[]>([]);
  const [qDialogOpen, setQDialogOpen] = useState(false);
  const [editingQuestion, setEditingQuestion] = useState<QuestionDto | null>(null);
  const [deletingQuestion, setDeletingQuestion] = useState<QuestionDto | null>(null);
  const [subjectDialogOpen, setSubjectDialogOpen] = useState(false);
  const [topicDialogOpen, setTopicDialogOpen] = useState(false);

  const {
    subjects,
    activeSubject,
    questionsQuery,
    versionsQuery,
    issueReportsQuery,
    passagesQuery,
    approveMutation,
    rejectMutation,
    bulkActionMutation,
    updateIssueMutation,
    createPassageMutation,
    saveQuestionMutation,
    deleteQuestionMutation,
    createSubjectMutation,
    createTopicMutation,
    handleUploadImage,
    handleImport,
  } = useTeacherQuestionsData({
    selectedSubjectId,
    difficultyFilter,
    approvalFilter,
    tagFilter,
    search,
    page,
    selectedQuestionIds,
    versionQuestionId,
    issuesOpen,
    passagesOpen,
    onBulkActionSuccess: () => setSelectedQuestionIds([]),
    onDeleteQuestionSuccess: () => setDeletingQuestion(null),
    onImportErrors: setImportErrors,
  });

  function openCreateQuestion() {
    setEditingQuestion(null);
    setQDialogOpen(true);
  }

  function openEditQuestion(q: QuestionDto) {
    setEditingQuestion(q);
    setQDialogOpen(true);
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
            <Button variant="secondary" size="sm" onClick={() => setTopicDialogOpen(true)}>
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

      <ImportErrorsPanel errors={importErrors} onClear={() => setImportErrors([])} />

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
                        <Badge key={tag} tone="neutral">
                          #{tag}
                        </Badge>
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

      <QuestionFormDialog
        open={qDialogOpen}
        onOpenChange={setQDialogOpen}
        editingQuestion={editingQuestion}
        activeSubject={activeSubject}
        isSaving={saveQuestionMutation.isPending}
        onSave={async (payload) => {
          await saveQuestionMutation.mutateAsync(payload);
        }}
      />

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

      <CreateSubjectDialog
        open={subjectDialogOpen}
        onOpenChange={setSubjectDialogOpen}
        isCreating={createSubjectMutation.isPending}
        onCreate={async (payload) => {
          await createSubjectMutation.mutateAsync(payload);
        }}
      />

      <CreateTopicDialog
        open={topicDialogOpen}
        onOpenChange={setTopicDialogOpen}
        isCreating={createTopicMutation.isPending}
        onCreate={async (payload) => {
          await createTopicMutation.mutateAsync(payload);
        }}
      />

      <QuestionVersionsDialog
        open={Boolean(versionQuestionId)}
        onOpenChange={(open) => {
          if (!open) setVersionQuestionId(null);
        }}
        isLoading={versionsQuery.isLoading}
        versions={versionsQuery.data ?? []}
      />

      <QuestionIssueReportsDialog
        open={issuesOpen}
        onOpenChange={setIssuesOpen}
        isLoading={issueReportsQuery.isLoading}
        reports={issueReportsQuery.data ?? []}
        onUpdateStatus={(id, status) => updateIssueMutation.mutate({ id, status })}
      />

      <QuestionPassagesDialog
        open={passagesOpen}
        onOpenChange={setPassagesOpen}
        isLoading={passagesQuery.isLoading}
        isCreating={createPassageMutation.isPending}
        passages={passagesQuery.data ?? []}
        onCreatePassage={async (payload) => {
          await createPassageMutation.mutateAsync(payload);
        }}
      />
    </div>
  );
}
