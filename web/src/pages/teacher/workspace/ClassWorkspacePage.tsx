import {
  Award,
  BookMarked,
  BookOpen,
  CalendarOff,
  Copy,
  FileText,
  LayoutList,
  ListChecks,
  Megaphone,
  MessageCircle,
  MessageSquareText,
  Table2,
  Users,
} from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Navigate, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { ClassDiscussionsPanel, ClassSelfServicePanel } from '../../../components/student/ClassSelfServiceTabs';
import { StudentClassSyllabusTab } from '../../../components/student/StudentClassSyllabusTab';
import { StudentSelfStudyGroupsTab } from '../../../components/student/StudentSelfStudyGroupsTab';
import {
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Checkbox,
  Dialog,
  EmptyState,
  Progress,
  Select,
  Tabs,
} from '../../../components/ui';
import { CourseContentTab } from '../../../features/course/CourseContentTab';
import { ClassCertificates } from '../../../features/center/ClassCertificates';
import { useLocale } from '../../../i18n/useLocale';
import { useAuth } from '../../../lib/auth';
import { useClassWorkspaceData } from './useClassWorkspaceData';
import { WorkspaceAnnouncementsTab } from './WorkspaceAnnouncementsTab';
import { WorkspaceAssignmentsTab } from './WorkspaceAssignmentsTab';
import { WorkspaceContactBookTab } from './WorkspaceContactBookTab';
import { WorkspaceGradebookTab } from './WorkspaceGradebookTab';
import { WorkspaceLogbookTab } from './WorkspaceLogbookTab';
import { WorkspaceMaterialsTab } from './WorkspaceMaterialsTab';

const LAST_CLASS_KEY = 'vinaexam_last_class';

/** The old address had no class in it; send people to the class they used last. */
export function ClassWorkspaceRedirect() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { to } = useLocale();
  const isStudent = user?.role === 'Student';
  const { classes, classesQuery } = useClassWorkspaceData({ isStaff: false, isStudent: false, classId: '' });
  if (isStudent) return <Navigate to={to('/student/courses')} replace />;
  if (classesQuery.isLoading) return <CardSkeleton rows={4} />;
  const last = localStorage.getItem(LAST_CLASS_KEY);
  const target = classes.find((c) => c.id === last) ?? classes[0];
  return target ? (
    <Navigate to={to(`/classes/${target.id}`)} replace />
  ) : (
    <EmptyState title={t('course.noClasses')} description={t('course.noClassesHint')} />
  );
}

export function ClassWorkspacePage() {
  const { classId = '' } = useParams();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const { user } = useAuth();
  const { t } = useTranslation();
  const { locale, to } = useLocale();

  const isStaff = user?.role === 'Admin' || user?.role === 'Teacher';
  const isStudent = user?.role === 'Student';
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';

  const [cloneOpen, setCloneOpen] = useState(false);
  const [sourceClassId, setSourceClassId] = useState('');
  const [includeAnnouncements, setIncludeAnnouncements] = useState(true);
  const [includeMaterials, setIncludeMaterials] = useState(true);
  const [includeAssignments, setIncludeAssignments] = useState(true);
  const [includeLessonPlan, setIncludeLessonPlan] = useState(false);

  const {
    classes,
    activeClassId,
    classesQuery,
    announcementsQuery,
    materialsQuery,
    assignmentsQuery,
    gradebookQuery,
    sessionProgressQuery,
    contactBookQuery,
    logbookQuery,
    acknowledgeContactBookMutation,
    postAnnMutation,
    updateAnnMutation,
    archiveAnnMutation,
    deleteAnnMutation,
    addMaterialMutation,
    updateMaterialMutation,
    archiveMaterialMutation,
    deleteMaterialMutation,
    createAsgMutation,
    updateAsgMutation,
    archiveAsgMutation,
    deleteAsgMutation,
    submitAsgMutation,
    cloneContentMutation,
    handleExportGradebookCsv,
  } = useClassWorkspaceData({ isStaff, isStudent, classId });

  useEffect(() => {
    if (classId) localStorage.setItem(LAST_CLASS_KEY, classId);
  }, [classId]);

  const otherClasses = classes.filter((c) => c.id !== activeClassId);
  const effectiveSourceClassId =
    otherClasses.some((c) => c.id === sourceClassId) ? sourceClassId : (otherClasses[0]?.id ?? '');

  function openCloneDialog() {
    setSourceClassId(otherClasses[0]?.id ?? '');
    setIncludeAnnouncements(true);
    setIncludeMaterials(true);
    setIncludeAssignments(true);
    setIncludeLessonPlan(false);
    setCloneOpen(true);
  }

  const activeClass = classes.find((c) => c.id === activeClassId);
  const tabs = [
    {
      value: 'content',
      label: t('course.tab'),
      icon: <LayoutList className="h-4 w-4" />,
      content: (
        <CourseContentTab
          key={activeClassId}
          classId={activeClassId}
          role={isStaff ? 'staff' : 'student'}
          classes={isStaff ? classes : undefined}
        />
      ),
    },
    {
      value: 'announcements',
      label: t('workspace.announcementsTab'),
      icon: <Megaphone className="h-4 w-4" />,
      content: (
        <WorkspaceAnnouncementsTab
          announcements={announcementsQuery.data}
          isLoading={announcementsQuery.isLoading}
          isStaff={isStaff}
          intlLocale={intlLocale}
          isSubmitting={postAnnMutation.isPending}
          isUpdating={updateAnnMutation.isPending}
          isDeleting={deleteAnnMutation.isPending}
          archivingId={archiveAnnMutation.isPending ? archiveAnnMutation.variables?.id : undefined}
          onCreateAnnouncement={(input, onSuccess) => postAnnMutation.mutate(input, { onSuccess })}
          onUpdateAnnouncement={(input, onSuccess) => updateAnnMutation.mutate(input, { onSuccess })}
          onArchiveAnnouncement={(input, onSuccess) => archiveAnnMutation.mutate(input, { onSuccess })}
          onDeleteAnnouncement={(id, onSuccess) => deleteAnnMutation.mutate(id, { onSuccess })}
        />
      ),
    },
    {
      value: 'materials',
      label: t('workspace.materialsTab'),
      icon: <BookOpen className="h-4 w-4" />,
      content: (
        <WorkspaceMaterialsTab
          materials={materialsQuery.data}
          isLoading={materialsQuery.isLoading}
          isStaff={isStaff}
          intlLocale={intlLocale}
          isSubmitting={addMaterialMutation.isPending}
          isUpdating={updateMaterialMutation.isPending}
          isDeleting={deleteMaterialMutation.isPending}
          archivingId={archiveMaterialMutation.isPending ? archiveMaterialMutation.variables?.id : undefined}
          onCreateMaterial={(input, onSuccess) => addMaterialMutation.mutate(input, { onSuccess })}
          onUpdateMaterial={(input, onSuccess) => updateMaterialMutation.mutate(input, { onSuccess })}
          onArchiveMaterial={(input, onSuccess) => archiveMaterialMutation.mutate(input, { onSuccess })}
          onDeleteMaterial={(id, onSuccess) => deleteMaterialMutation.mutate(id, { onSuccess })}
        />
      ),
    },
    {
      value: 'assignments',
      label: t('workspace.assignmentsTab'),
      icon: <FileText className="h-4 w-4" />,
      content: (
        <WorkspaceAssignmentsTab
          assignments={assignmentsQuery.data}
          isLoading={assignmentsQuery.isLoading}
          isStaff={isStaff}
          intlLocale={intlLocale}
          isCreating={createAsgMutation.isPending}
          isUpdating={updateAsgMutation.isPending}
          isDeleting={deleteAsgMutation.isPending}
          archivingId={archiveAsgMutation.isPending ? archiveAsgMutation.variables?.id : undefined}
          isSubmittingWork={submitAsgMutation.isPending}
          onCreateAssignment={(input, onSuccess) => createAsgMutation.mutate(input, { onSuccess })}
          onUpdateAssignment={(input, onSuccess) => updateAsgMutation.mutate(input, { onSuccess })}
          onArchiveAssignment={(input, onSuccess) => archiveAsgMutation.mutate(input, { onSuccess })}
          onDeleteAssignment={(id, onSuccess) => deleteAsgMutation.mutate(id, { onSuccess })}
          onSubmitAssignment={(input, onSuccess) => submitAsgMutation.mutate(input, { onSuccess })}
        />
      ),
    },
  ];

  if (activeClassId) {
    tabs.push({
      value: 'logbook',
      label: isVi ? 'Nhật ký & BTVN' : 'Logbook & Homework',
      icon: <BookMarked className="h-4 w-4" />,
      content: (
        <WorkspaceLogbookTab
          entries={logbookQuery.data}
          isLoading={logbookQuery.isLoading}
          isStaff={isStaff}
          intlLocale={intlLocale}
        />
      ),
    });
  }

  if (isStaff) {
    tabs.push({
      value: 'gradebook',
      label: t('workspace.gradebookTab'),
      icon: <Table2 className="h-4 w-4" />,
      content: (
        <WorkspaceGradebookTab
          gradebook={gradebookQuery.data}
          isLoading={gradebookQuery.isLoading}
          onExportCsv={() => void handleExportGradebookCsv()}
        />
      ),
    });
  }

  if (isStudent) {
    if (activeClassId) {
      tabs.push({
        value: 'syllabus',
        label: t('studentResults.syllabusTab'),
        icon: <ListChecks className="h-4 w-4" />,
        content: <StudentClassSyllabusTab classGroupId={activeClassId} />,
      });
      tabs.push({
        value: 'self-study-groups',
        label: t('studentPhase9.selfStudyTab'),
        icon: <Users className="h-4 w-4" />,
        content: <StudentSelfStudyGroupsTab classGroupId={activeClassId} />,
      });
    }

    tabs.push({
      value: 'contact-book',
      label: t('studentWorkspace.contactBookTab'),
      icon: <MessageSquareText className="h-4 w-4" />,
      content: (
        <WorkspaceContactBookTab
          entries={contactBookQuery.data}
          isLoading={contactBookQuery.isLoading}
          intlLocale={intlLocale}
          acknowledgingEntryId={
            acknowledgeContactBookMutation.isPending ? acknowledgeContactBookMutation.variables : undefined
          }
          onAcknowledge={(entryId) => acknowledgeContactBookMutation.mutate(entryId)}
        />
      ),
    });
  }

  if (isStaff && activeClassId && activeClass) {
    tabs.push({
      value: 'certificates',
      label: t('center.certificate.tab'),
      icon: <Award className="h-4 w-4" />,
      content: <ClassCertificates classId={activeClassId} courseId={activeClass.courseId} />,
    });
  }

  if (activeClassId) {
    tabs.push({
      value: 'discussions',
      label: t('studentLms.discussionsTab'),
      icon: <MessageCircle className="h-4 w-4" />,
      content: <ClassDiscussionsPanel classId={activeClassId} isStaff={isStaff} />,
    });
  }

  if (isStudent && activeClassId) {
    tabs.push({
      value: 'self-service',
      label: t('studentLms.selfServiceTab'),
      icon: <CalendarOff className="h-4 w-4" />,
      content: <ClassSelfServicePanel classId={activeClassId} />,
    });
  }

  const sessionProgress = sessionProgressQuery.data;
  const progressPercent =
    sessionProgress && sessionProgress.plannedTotalSessions > 0
      ? Math.min(100, Math.round((sessionProgress.completedCount / sessionProgress.plannedTotalSessions) * 100))
      : 0;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb items={[{ label: t('nav.dashboard'), to: to('/') }, { label: activeClass?.code ?? t('workspace.title') }]} />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{activeClass?.name ?? t('workspace.title')}</h1>
          {activeClass && <p className="mt-1 text-ds-sm text-fg-secondary">{activeClass.code}</p>}
        </div>

        <div className="flex w-full flex-wrap items-end gap-2 sm:w-auto">
          {isStaff && activeClassId && (
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Copy className="h-4 w-4" />}
              disabled={otherClasses.length === 0}
              onClick={openCloneDialog}
            >
              {isVi ? 'Sao chép từ lớp khác' : 'Clone Content from Another Class'}
            </Button>
          )}
          <div className="w-full sm:w-72">
            <Select
              label={t('lms.classLabel')}
              value={activeClassId}
              onValueChange={(id) => navigate(to(`/classes/${id}`))}
              options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
            />
          </div>
        </div>
      </div>

      {sessionProgress && (
        <Card padding="sm" className="space-y-2.5">
          <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs">
            <span className="font-semibold text-fg">{t('studentWorkspace.sessionProgressTitle')}</span>
            <span className="tabular-nums text-fg-secondary">
              {t('studentWorkspace.sessionProgressCount', {
                completed: sessionProgress.completedCount,
                total: sessionProgress.plannedTotalSessions,
              })}
            </span>
          </div>
          <Progress value={progressPercent} />
          <div className="flex flex-wrap gap-x-4 gap-y-1 text-[11px] text-fg-secondary tabular-nums">
            <span>{t('studentWorkspace.remainingSessions', { count: sessionProgress.remainingSessions })}</span>
            <span>{t('studentWorkspace.scheduledSessions', { count: sessionProgress.scheduledCount })}</span>
            {sessionProgress.makeupCount > 0 && (
              <span>{t('studentWorkspace.makeupSessions', { count: sessionProgress.makeupCount })}</span>
            )}
            {sessionProgress.cancelledCount > 0 && (
              <span className="text-danger">
                {t('studentWorkspace.cancelledSessions', { count: sessionProgress.cancelledCount })}
              </span>
            )}
          </div>
        </Card>
      )}

      {classesQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : !activeClassId ? (
        <EmptyState title={t('common.noData')} />
      ) : (
        <Tabs
          items={tabs}
          value={tabs.some((x) => x.value === params.get('tab')) ? params.get('tab')! : 'content'}
          onValueChange={(tab) => setParams(tab === 'content' ? {} : { tab })}
        />
      )}

      {/* Clone Content from Another Class Dialog */}
      <Dialog
        open={cloneOpen}
        onOpenChange={setCloneOpen}
        title={isVi ? 'Sao chép nội dung từ lớp khác' : 'Clone Content from Another Class'}
        description={
          isVi
            ? 'Chọn lớp nguồn và các mục nội dung muốn sao chép sang lớp hiện tại.'
            : 'Choose a source class and select which content items to copy into the current class.'
        }
        size="md"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!effectiveSourceClassId) return;
            cloneContentMutation.mutate(
              {
                sourceClassGroupId: effectiveSourceClassId,
                includeAnnouncements,
                includeMaterials,
                includeAssignments,
                includeLessonPlan,
              },
              {
                onSuccess: () => setCloneOpen(false),
              },
            );
          }}
          className="space-y-4"
        >
          <Select
            label={isVi ? 'Lớp nguồn' : 'Source class'}
            value={effectiveSourceClassId}
            onValueChange={setSourceClassId}
            options={otherClasses.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
          <div className="space-y-2.5">
            <div className="text-ds-xs font-medium text-fg-secondary">
              {isVi ? 'Nội dung cần sao chép' : 'Content to copy'}
            </div>
            <Checkbox
              checked={includeAnnouncements}
              onCheckedChange={setIncludeAnnouncements}
              label={t('workspace.announcementsTab')}
            />
            <Checkbox
              checked={includeMaterials}
              onCheckedChange={setIncludeMaterials}
              label={t('workspace.materialsTab')}
            />
            <Checkbox
              checked={includeAssignments}
              onCheckedChange={setIncludeAssignments}
              label={t('workspace.assignmentsTab')}
            />
            <Checkbox
              checked={includeLessonPlan}
              onCheckedChange={setIncludeLessonPlan}
              label={isVi ? 'Kế hoạch bài giảng (Lesson plan)' : 'Lesson plan'}
            />
          </div>
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setCloneOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button
              type="submit"
              loading={cloneContentMutation.isPending}
              disabled={
                !effectiveSourceClassId ||
                (!includeAnnouncements && !includeMaterials && !includeAssignments && !includeLessonPlan)
              }
            >
              {isVi ? 'Sao chép nội dung' : 'Clone Content'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
