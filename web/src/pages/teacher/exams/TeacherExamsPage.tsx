import {
  Activity,
  Archive,
  Calendar,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  Copy,
  Eye,
  FileStack,
  List,
  Plus,
  RotateCcw,
  Send,
  Trash2,
  Users,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Checkbox,
  EmptyState,
  ErrorState,
  IconButton,
  Tabs,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { extractErrorMessage } from '../../../lib/api';
import { cn } from '../../../lib/cn';
import { ExamAnalyticsPanel, ExamRegradeDialog } from './ExamAnalyticsDialog';
import { ExamCalendarView } from './ExamCalendarView';
import { ExamCreateDialog } from './ExamCreateDialog';
import { ExamLiveMonitorDialog } from './ExamLiveMonitorDialog';
import { ExamOperationsDialogs } from './ExamOperationsDialogs';
import { ExamPrePublishDialog } from './ExamPrePublishDialog';
import { ExamTemplatesView } from './ExamTemplatesView';
import { useTeacherExamsData } from './useTeacherExamsData';

export function TeacherExamsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const isVi = locale === 'vi';

  const [viewMode, setViewMode] = useState<'list' | 'calendar' | 'templates'>('list');
  const [selectedExamId, setSelectedExamId] = useState<string | null>(null);
  const [createOpen, setCreateOpen] = useState(false);
  const [showArchived, setShowArchived] = useState(false);

  const [assignExamId, setAssignExamId] = useState<string | null>(null);
  const [regradeExamId, setRegradeExamId] = useState<string | null>(null);
  const [monitorExamId, setMonitorExamId] = useState<string | null>(null);
  const [previewExamId, setPreviewExamId] = useState<string | null>(null);
  const [accomExamId, setAccomExamId] = useState<string | null>(null);
  const [prePublishExamId, setPrePublishExamId] = useState<string | null>(null);

  const {
    subjectsQuery,
    examsQuery,
    classesQuery,
    duplicateMutation,
    archiveMutation,
    unpublishMutation,
    deleteExamMutation,
    publishMutation,
  } = useTeacherExamsData(showArchived);

  const subjects = subjectsQuery.data ?? [];
  const exams = examsQuery.data?.items ?? [];
  const classes = classesQuery.data ?? [];
  const templateCount = exams.filter((e) => e.isTemplate === true).length;
  const activeExamId = selectedExamId ?? exams[0]?.id ?? null;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4 print:hidden">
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
            onClick={() => setCreateOpen(true)}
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
            <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setCreateOpen(true)}>
              {t('exams.teacher.createExam')}
            </Button>
          }
        />
      ) : (
        <Tabs
          value={viewMode}
          onValueChange={(v) => setViewMode(v as 'list' | 'calendar' | 'templates')}
          items={[
            {
              value: 'list',
              label: `${isVi ? 'Danh sách kỳ thi' : 'Exams List'} (${exams.length})`,
              icon: <List className="h-4 w-4" />,
              content: (
                <div className="space-y-6">
                  {/* Exams Grid */}
                  <div className="grid gap-3 md:grid-cols-2 print:hidden">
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
                                  onClick={() => setPreviewExamId(exam.id)}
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
                                    loading={publishMutation.isPending && prePublishExamId === exam.id}
                                    onClick={() => setPrePublishExamId(exam.id)}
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

                  <ExamAnalyticsPanel examId={activeExamId} />
                </div>
              ),
            },
            {
              value: 'calendar',
              label: isVi ? 'Lịch thi' : 'Exam Calendar',
              icon: <Calendar className="h-4 w-4" />,
              content: (
                <ExamCalendarView
                  exams={exams}
                  classes={classes}
                  selectedExamId={activeExamId}
                  onSelectExam={(id) => {
                    setSelectedExamId(id);
                    setViewMode('list');
                  }}
                  onOpenMonitor={(id) => setMonitorExamId(id)}
                />
              ),
            },
            {
              value: 'templates',
              label: `${isVi ? 'Thư viện mẫu' : 'Templates Library'} (${templateCount})`,
              icon: <FileStack className="h-4 w-4" />,
              content: (
                <ExamTemplatesView
                  exams={exams}
                  classes={classes}
                  onCreatedFromTemplate={(newExamId) => {
                    setSelectedExamId(newExamId);
                    setViewMode('list');
                  }}
                />
              ),
            },
          ]}
        />
      )}

      <ExamPrePublishDialog
        examId={prePublishExamId}
        onClose={() => setPrePublishExamId(null)}
        isPublishing={publishMutation.isPending}
        onPublish={(examId) => {
          publishMutation.mutate(examId, {
            onSuccess: () => setPrePublishExamId(null),
          });
        }}
      />

      <ExamCreateDialog
        open={createOpen}
        onOpenChange={setCreateOpen}
        subjects={subjects}
        classes={classes}
      />

      <ExamOperationsDialogs
        accomExamId={accomExamId}
        onCloseAccom={() => setAccomExamId(null)}
        previewExamId={previewExamId}
        onClosePreview={() => setPreviewExamId(null)}
        assignExamId={assignExamId}
        onCloseAssign={() => setAssignExamId(null)}
        classes={classes}
      />

      <ExamRegradeDialog
        examId={regradeExamId}
        onClose={() => setRegradeExamId(null)}
      />

      <ExamLiveMonitorDialog
        examId={monitorExamId}
        onClose={() => setMonitorExamId(null)}
      />
    </div>
  );
}
