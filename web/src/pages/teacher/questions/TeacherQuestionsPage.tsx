import {
  AlertTriangle,
  BookOpen,
  Check,
  CheckCircle2,
  Copy,
  Download,
  Edit3,
  Eye,
  FileQuestion,
  FileSpreadsheet,
  Flag,
  Folder,
  FolderPlus,
  Headphones,
  History,
  ImagePlus,
  Lock,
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
import type { QuestionApprovalStatus } from '../../../lib/types';
import { QuestionFormDialog } from './QuestionFormDialog';
import {
  CreateSubjectDialog,
  CreateTopicDialog,
  ImportErrorsPanel,
} from './QuestionImportAndTaxonomyDialogs';
import {
  QuestionFoldersDialog,
  QuestionReviewCandidatesDialog,
  StudentPreviewDialog,
} from './QuestionPhase5Dialogs';
import {
  QuestionIssueReportsDialog,
  QuestionPassagesDialog,
  QuestionVersionsDialog,
} from './QuestionVersionsIssuesPassagesDialogs';
import type { ImportErrorItem, Phase5QuestionDto, QuestionShareScope } from './types';
import { useTeacherQuestionsData } from './useTeacherQuestionsData';
import { MathText } from '../../../components/math/MathText';

const ALL_FOLDERS_VALUE = '__all__';

export function TeacherQuestionsPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { locale, to } = useLocale();
  const isEn = locale === 'en';
  const [searchParams] = useSearchParams();
  const isAdmin = user?.role === 'Admin';

  // Filters
  const [selectedSubjectId, setSelectedSubjectId] = useState('');
  const [difficultyFilter, setDifficultyFilter] = useState('');
  const [approvalFilter, setApprovalFilter] = useState<'' | QuestionApprovalStatus>('');
  const [tagFilter, setTagFilter] = useState('');
  const [folderIdFilter, setFolderIdFilter] = useState('');
  const [shareScopeFilter, setShareScopeFilter] = useState<'' | QuestionShareScope>('');
  const [practiceFilter, setPracticeFilter] = useState<'' | 'true' | 'false'>('');
  const [search, setSearch] = useState(searchParams.get('q') ?? '');
  const [page, setPage] = useState(1);
  const [selectedQuestionIds, setSelectedQuestionIds] = useState<string[]>([]);

  // Dialogs
  const [versionQuestionId, setVersionQuestionId] = useState<string | null>(null);
  const [issuesOpen, setIssuesOpen] = useState(false);
  const [passagesOpen, setPassagesOpen] = useState(false);
  const [foldersDialogOpen, setFoldersDialogOpen] = useState(false);
  const [reviewCandidatesOpen, setReviewCandidatesOpen] = useState(false);
  const [previewQuestion, setPreviewQuestion] = useState<Phase5QuestionDto | null>(null);
  const [importErrors, setImportErrors] = useState<ImportErrorItem[]>([]);
  const [qDialogOpen, setQDialogOpen] = useState(false);
  const [editingQuestion, setEditingQuestion] = useState<Phase5QuestionDto | null>(null);
  const [deletingQuestion, setDeletingQuestion] = useState<Phase5QuestionDto | null>(null);
  const [subjectDialogOpen, setSubjectDialogOpen] = useState(false);
  const [topicDialogOpen, setTopicDialogOpen] = useState(false);

  const {
    subjects,
    activeSubject,
    hasItemAnalysis,
    isExportingCsv,
    foldersQuery,
    questionsQuery,
    versionsQuery,
    issueReportsQuery,
    passagesQuery,
    reviewCandidatesQuery,
    approveMutation,
    rejectMutation,
    bulkActionMutation,
    bulkPracticeMutation,
    duplicateQuestionMutation,
    upsertFolderMutation,
    deleteFolderMutation,
    updateIssueMutation,
    createPassageMutation,
    updatePassageMutation,
    deletePassageMutation,
    saveQuestionMutation,
    deleteQuestionMutation,
    createSubjectMutation,
    createTopicMutation,
    handleUploadImage,
    handleImport,
    handleExportCsv,
    handleDownloadImportTemplate,
  } = useTeacherQuestionsData({
    selectedSubjectId,
    difficultyFilter,
    approvalFilter,
    tagFilter,
    search,
    folderIdFilter,
    shareScopeFilter,
    practiceFilter,
    page,
    selectedQuestionIds,
    versionQuestionId,
    issuesOpen,
    passagesOpen,
    reviewCandidatesOpen,
    onBulkActionSuccess: () => setSelectedQuestionIds([]),
    onDeleteQuestionSuccess: () => setDeletingQuestion(null),
    onImportErrors: setImportErrors,
  });

  const folders = foldersQuery.data ?? [];

  function openCreateQuestion() {
    setEditingQuestion(null);
    setQDialogOpen(true);
  }

  function openEditQuestion(q: Phase5QuestionDto) {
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
            leftIcon={<Folder className="h-4 w-4" />}
            onClick={() => setFoldersDialogOpen(true)}
            disabled={!activeSubject}
          >
            {isEn ? 'Manage Folders' : 'Thư mục'}
          </Button>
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
            leftIcon={hasItemAnalysis ? <AlertTriangle className="h-4 w-4" /> : <Lock className="h-3.5 w-3.5" />}
            onClick={() => setReviewCandidatesOpen(true)}
          >
            {isEn ? 'Needs Review' : 'Câu cần xem lại'}
            {!hasItemAnalysis && (
              <span className="ml-1 rounded bg-warning-bg px-1.5 py-0.5 text-[10px] font-semibold text-warning">
                Pro
              </span>
            )}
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
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<FileSpreadsheet className="h-4 w-4" />}
            onClick={handleDownloadImportTemplate}
          >
            {isEn ? 'CSV Template' : 'Tải mẫu CSV'}
          </Button>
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
            variant="secondary"
            size="sm"
            leftIcon={hasItemAnalysis ? <Download className="h-4 w-4" /> : <Lock className="h-3.5 w-3.5" />}
            disabled={!hasItemAnalysis}
            loading={isExportingCsv}
            title={
              !hasItemAnalysis
                ? isEn
                  ? 'Pro feature (analytics.item_analysis)'
                  : 'Tính năng Pro (analytics.item_analysis)'
                : undefined
            }
            onClick={() => void handleExportCsv()}
          >
            {isEn ? 'Export CSV' : 'Xuất CSV'}
            {!hasItemAnalysis && (
              <span className="ml-1 rounded bg-warning-bg px-1.5 py-0.5 text-[10px] font-semibold text-warning">
                Pro
              </span>
            )}
          </Button>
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
        <div className="space-y-3">
          <div className="flex flex-col md:flex-row md:items-center gap-3">
            <div className="w-full md:w-60">
              <Select
                value={activeSubject?.id ?? ''}
                onValueChange={(v) => {
                  setSelectedSubjectId(v);
                  setFolderIdFilter('');
                  setPage(1);
                }}
                options={subjects.map((s) => ({ value: s.id, label: `${s.code} - ${s.name}` }))}
                placeholder={t('exams.teacher.subject')}
              />
            </div>
            <div className="w-full md:w-52">
              <Select
                value={folderIdFilter || ALL_FOLDERS_VALUE}
                onValueChange={(v) => {
                  setFolderIdFilter(v === ALL_FOLDERS_VALUE ? '' : v);
                  setPage(1);
                }}
                options={[
                  { value: ALL_FOLDERS_VALUE, label: isEn ? 'All folders' : 'Tất cả thư mục' },
                  ...folders.map((f) => ({ value: f.id, label: `${f.name} (${f.questionCount})` })),
                ]}
                placeholder={isEn ? 'Folder' : 'Thư mục'}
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
          </div>

          <div className="flex flex-wrap items-center gap-3">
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

            <div className="flex flex-wrap items-center gap-1.5">
              {(['', 'Private', 'Subject', 'Tenant'] as const).map((scope) => (
                <Chip
                  key={scope || 'all-scope'}
                  label={
                    scope === ''
                      ? isEn
                        ? 'Scope: All'
                        : 'Chia sẻ: Tất cả'
                      : scope === 'Private'
                        ? isEn
                          ? 'Private'
                          : 'Riêng tư'
                        : scope === 'Subject'
                          ? isEn
                            ? 'Subject'
                            : 'Tổ bộ môn'
                          : isEn
                            ? 'Tenant'
                            : 'Toàn trường'
                  }
                  selected={shareScopeFilter === scope}
                  onClick={() => {
                    setShareScopeFilter(scope);
                    setPage(1);
                  }}
                />
              ))}
            </div>

            <div className="flex flex-wrap items-center gap-1.5">
              {(['', 'true', 'false'] as const).map((pf) => (
                <Chip
                  key={pf || 'all-practice'}
                  label={
                    pf === ''
                      ? isEn
                        ? 'Practice: All'
                        : 'Luyện tập: Tất cả'
                      : pf === 'true'
                        ? isEn
                          ? 'Practice: Yes'
                          : 'Luyện tập: Có'
                        : isEn
                          ? 'Practice: No'
                          : 'Luyện tập: Không'
                  }
                  selected={practiceFilter === pf}
                  onClick={() => {
                    setPracticeFilter(pf);
                    setPage(1);
                  }}
                />
              ))}
            </div>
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
                variant="secondary"
                loading={bulkPracticeMutation.isPending}
                onClick={() => bulkPracticeMutation.mutate(true)}
              >
                {isEn
                  ? `Enable Practice (${selectedQuestionIds.length})`
                  : `Bật luyện tập (${selectedQuestionIds.length})`}
              </Button>
              <Button
                size="sm"
                variant="secondary"
                loading={bulkPracticeMutation.isPending}
                onClick={() => bulkPracticeMutation.mutate(false)}
              >
                {isEn
                  ? `Disable Practice (${selectedQuestionIds.length})`
                  : `Tắt luyện tập (${selectedQuestionIds.length})`}
              </Button>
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
                      {q.shareScope && (
                        <Badge
                          tone={
                            q.shareScope === 'Private'
                              ? 'neutral'
                              : q.shareScope === 'Subject'
                                ? 'info'
                                : 'success'
                          }
                        >
                          {q.shareScope === 'Private'
                            ? isEn
                              ? 'Private'
                              : 'Riêng tư'
                            : q.shareScope === 'Subject'
                              ? isEn
                                ? 'Subject'
                                : 'Tổ bộ môn'
                              : isEn
                                ? 'Tenant'
                                : 'Toàn trường'}
                        </Badge>
                      )}
                      {q.isPracticeEligible && (
                        <Badge tone="success">{isEn ? 'Practice' : 'Luyện tập'}</Badge>
                      )}
                      {q.audioUrl && (
                        <Badge tone="info">
                          <span className="inline-flex items-center gap-1">
                            <Headphones className="h-3 w-3" aria-hidden="true" />
                            Audio
                          </span>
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
                    <p className="text-ds-sm font-medium text-fg pt-1 whitespace-pre-wrap"><MathText>{q.content}</MathText></p>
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
                    <IconButton
                      aria-label={isEn ? 'Student Preview' : 'Xem trước học sinh'}
                      title={isEn ? 'Student Preview' : 'Xem trước học sinh'}
                      size="sm"
                      onClick={() => setPreviewQuestion(q)}
                    >
                      <Eye className="h-4 w-4" />
                    </IconButton>
                    <IconButton
                      aria-label={isEn ? 'Duplicate question' : 'Nhân bản câu hỏi'}
                      title={isEn ? 'Duplicate question' : 'Nhân bản câu hỏi'}
                      size="sm"
                      disabled={duplicateQuestionMutation.isPending}
                      onClick={() => duplicateQuestionMutation.mutate(q.id)}
                    >
                      <Copy className="h-4 w-4" />
                    </IconButton>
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

                {q.audioUrl && (
                  <div className="flex flex-wrap items-center gap-3">
                    <audio controls src={q.audioUrl} className="w-full max-w-md h-9" />
                    <span className="text-ds-xs text-fg-secondary">
                      {isEn
                        ? `Max ${q.maxAudioPlays ?? 2} plays`
                        : `Tối đa ${q.maxAudioPlays ?? 2} lần phát`}
                    </span>
                  </div>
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
                      <MathText>{opt.content}</MathText>
                    </span>
                  ))}
                </div>

                {q.explanation && (
                  <p className="text-ds-xs text-fg-secondary bg-surface rounded-control px-3 py-2">
                    <strong className="text-fg">{t('questions.explanation')}: </strong>
                    <MathText>{q.explanation}</MathText>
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
        folders={folders}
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
        isUpdating={updatePassageMutation.isPending}
        isDeleting={deletePassageMutation.isPending}
        passages={passagesQuery.data ?? []}
        onCreatePassage={async (payload) => {
          await createPassageMutation.mutateAsync(payload);
        }}
        onUpdatePassage={async (payload) => {
          await updatePassageMutation.mutateAsync(payload);
        }}
        onDeletePassage={async (id) => {
          await deletePassageMutation.mutateAsync(id);
        }}
      />

      <QuestionFoldersDialog
        open={foldersDialogOpen}
        onOpenChange={setFoldersDialogOpen}
        isLoading={foldersQuery.isLoading}
        isSaving={upsertFolderMutation.isPending}
        isDeleting={deleteFolderMutation.isPending}
        subjectId={activeSubject?.id}
        folders={folders}
        onSaveFolder={async (payload) => {
          await upsertFolderMutation.mutateAsync(payload);
        }}
        onDeleteFolder={async (folderId) => {
          await deleteFolderMutation.mutateAsync(folderId);
          if (folderIdFilter === folderId) setFolderIdFilter('');
        }}
      />

      <StudentPreviewDialog
        question={previewQuestion}
        onClose={() => setPreviewQuestion(null)}
      />

      <QuestionReviewCandidatesDialog
        open={reviewCandidatesOpen}
        onOpenChange={setReviewCandidatesOpen}
        hasItemAnalysis={hasItemAnalysis}
        isLoading={reviewCandidatesQuery.isLoading}
        candidates={reviewCandidatesQuery.data ?? []}
      />
    </div>
  );
}
