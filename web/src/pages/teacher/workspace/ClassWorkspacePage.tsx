import {
  BookOpen,
  CalendarOff,
  FileText,
  Megaphone,
  MessageCircle,
  MessageSquareText,
  Table2,
} from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { ClassDiscussionsPanel, ClassSelfServicePanel } from '../../../components/student/ClassSelfServiceTabs';
import { Breadcrumb, Card, CardSkeleton, EmptyState, Progress, Select, Tabs } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { useAuth } from '../../../lib/auth';
import { useClassWorkspaceData } from './useClassWorkspaceData';
import { WorkspaceAnnouncementsTab } from './WorkspaceAnnouncementsTab';
import { WorkspaceAssignmentsTab } from './WorkspaceAssignmentsTab';
import { WorkspaceContactBookTab } from './WorkspaceContactBookTab';
import { WorkspaceGradebookTab } from './WorkspaceGradebookTab';
import { WorkspaceMaterialsTab } from './WorkspaceMaterialsTab';

export function ClassWorkspacePage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { locale, to } = useLocale();

  const isStaff = user?.role === 'Admin' || user?.role === 'Teacher';
  const isStudent = user?.role === 'Student';
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const {
    setSelectedClassId,
    classes,
    activeClassId,
    classesQuery,
    announcementsQuery,
    materialsQuery,
    assignmentsQuery,
    gradebookQuery,
    sessionProgressQuery,
    contactBookQuery,
    acknowledgeContactBookMutation,
    postAnnMutation,
    addMaterialMutation,
    createAsgMutation,
    submitAsgMutation,
    handleExportGradebookCsv,
  } = useClassWorkspaceData({ isStaff, isStudent });

  const tabs = [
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
          onCreateAnnouncement={(input, onSuccess) => postAnnMutation.mutate(input, { onSuccess })}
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
          isSubmitting={addMaterialMutation.isPending}
          onCreateMaterial={(input, onSuccess) => addMaterialMutation.mutate(input, { onSuccess })}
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
          isSubmittingWork={submitAsgMutation.isPending}
          onCreateAssignment={(input, onSuccess) => createAsgMutation.mutate(input, { onSuccess })}
          onSubmitAssignment={(input, onSuccess) => submitAsgMutation.mutate(input, { onSuccess })}
        />
      ),
    },
  ];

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
          <Breadcrumb items={[{ label: t('nav.dashboard'), to: to('/') }, { label: t('workspace.title') }]} />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('workspace.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('workspace.subtitle')}</p>
        </div>

        <div className="w-full sm:w-72">
          <Select
            label={t('lms.classLabel')}
            value={activeClassId}
            onValueChange={setSelectedClassId}
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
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
        <Tabs items={tabs} />
      )}
    </div>
  );
}
