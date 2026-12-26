import { useMutation, useQueryClient } from '@tanstack/react-query';
import {
  BookOpen,
  Building2,
  CalendarDays,
  CalendarPlus,
  CheckSquare,
  Download,
  GraduationCap,
  Link2,
  Plus,
  Repeat,
  UserPlus,
} from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { ScheduleCalendar } from '../components/ScheduleCalendar';
import {
  Breadcrumb,
  Button,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  Select,
  Tabs,
  useToast,
} from '../components/ui';
import { TermSelect } from '../features/center/Terms';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import type { ClassGroupDto, ClassSessionDto } from '../lib/types';
import { AttendanceGradesTab, ParentLinksTab } from './admin/classes/AttendanceGradesTab';
import { ClassCard } from './admin/classes/ClassCard';
import {
  CancelClassDialog,
  CreateClassDialog,
  CreateMakeupDialog,
  EditClassDialog,
} from './admin/classes/ClassLifecycleDialogs';
import { CoursesRoomsTab } from './admin/classes/CoursesRoomsTab';
import { ClassRosterDrawer } from './admin/classes/ClassRosterDrawer';
import {
  ScheduleRecurringDialog,
  ScheduleSingleDialog,
  SessionManageDialog,
} from './admin/classes/SessionOperationsDialogs';
import { useAdminClassesData } from './admin/classes/useAdminClassesData';
import { StudentProfileDrawer } from './admin/students/StudentProfileDrawer';

export function AdminClassesPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const data = useAdminClassesData();

  const [singleDialogOpen, setSingleDialogOpen] = useState(false);
  const [recurringDialogOpen, setRecurringDialogOpen] = useState(false);
  const [classDialogOpen, setClassDialogOpen] = useState(false);
  const [enrollDialogOpen, setEnrollDialogOpen] = useState(false);

  const [editClassTarget, setEditClassTarget] = useState<ClassGroupDto | null>(null);
  const [cancelClassTarget, setCancelClassTarget] = useState<ClassGroupDto | null>(null);
  const [makeupClassTarget, setMakeupClassTarget] = useState<ClassGroupDto | null>(null);
  const [rosterClassTarget, setRosterClassTarget] = useState<ClassGroupDto | null>(null);
  const [profileStudentId, setProfileStudentId] = useState<string | null>(null);
  const [selectedSession, setSelectedSession] = useState<ClassSessionDto | null>(null);

  const [termId, setTermId] = useState<string | null>(null);
  const shownClasses = termId ? data.classes.filter((c) => c.academicTermId === termId) : data.classes;

  const [enClassId, setEnClassId] = useState('');
  const [enStudentId, setEnStudentId] = useState('');

  const enrollMutation = useMutation({
    mutationFn: async () => {
      const targetClass = enClassId || data.classes[0]?.id;
      const targetStudent = enStudentId || data.students[0]?.id;
      if (!targetClass || !targetStudent) throw new Error('Class and student are required.');
      await api.post(`/classes/${targetClass}/enrollments`, { studentId: targetStudent });
    },
    onSuccess: () => {
      setEnrollDialogOpen(false);
      toast({ tone: 'success', title: t('lms.enrolledSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['classes'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('lms.conflictTitle'), description: extractErrorMessage(err) }),
  });

  async function handleExportICal() {
    try {
      const res = await api.get<Blob>('/sessions/ical', { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = 'vinaexam-schedule.ics';
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('lms.title') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('lms.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('lms.subtitle')}</p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button variant="secondary" size="sm" leftIcon={<Download className="h-4 w-4" />} onClick={handleExportICal}>
            {t('workspace.exportICal')}
          </Button>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Repeat className="h-4 w-4" />}
            onClick={() => setRecurringDialogOpen(true)}
            disabled={data.classes.length === 0 || data.classrooms.length === 0}
          >
            {t('lms.scheduleRecurring')}
          </Button>
          <Button
            variant="primary"
            size="sm"
            leftIcon={<CalendarPlus className="h-4 w-4" />}
            onClick={() => setSingleDialogOpen(true)}
            disabled={data.classes.length === 0 || data.classrooms.length === 0}
          >
            {t('lms.scheduleSingle')}
          </Button>
        </div>
      </div>

      {data.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(data.firstError)}
          onRetry={() => {
            void data.classesQuery.refetch();
            void data.sessionsQuery.refetch();
          }}
          retryLabel={t('common.retry')}
        />
      ) : data.isLoading ? (
        <CardSkeleton rows={5} />
      ) : (
        <Tabs
          defaultValue="classes"
          items={[
            {
              value: 'classes',
              label: `${t('lms.tabs.classes')} (${data.classes.length})`,
              icon: <GraduationCap className="h-4 w-4" />,
              content: (
                <div className="space-y-4">
                  <div className="flex flex-wrap items-end justify-end gap-2">
                    <div className="mr-auto w-full sm:w-64"><TermSelect value={termId} onChange={setTermId} /></div>
                    <Link to={to('/admin/schedule')}>
                      <Button variant="secondary" size="sm" leftIcon={<CalendarDays className="h-4 w-4" />}>
                        {t('nav.admin.schedule')}
                      </Button>
                    </Link>
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<UserPlus className="h-4 w-4" />}
                      onClick={() => setEnrollDialogOpen(true)}
                      disabled={data.classes.length === 0 || data.students.length === 0}
                    >
                      {t('lms.enrollStudent')}
                    </Button>
                    <Button
                      variant="primary"
                      size="sm"
                      leftIcon={<Plus className="h-4 w-4" />}
                      onClick={() => setClassDialogOpen(true)}
                      disabled={data.courses.length === 0 || data.teachers.length === 0}
                    >
                      {t('lms.createClass')}
                    </Button>
                  </div>

                  {shownClasses.length === 0 ? (
                    <EmptyState icon={<GraduationCap className="h-5 w-5" />} title={t('common.noData')} />
                  ) : (
                    <div className="grid gap-4 md:grid-cols-2">
                      {shownClasses.map((cls) => (
                        <ClassCard
                          key={cls.id}
                          cls={cls}
                          onEdit={setEditClassTarget}
                          onCancel={setCancelClassTarget}
                          onCreateMakeup={setMakeupClassTarget}
                          onManageClass={setRosterClassTarget}
                        />
                      ))}
                    </div>
                  )}
                </div>
              ),
            },
            {
              value: 'calendar',
              label: t('lms.tabs.calendar'),
              icon: <CalendarDays className="h-4 w-4" />,
              content: (
                <div className="space-y-2">
                  <p className="text-ds-xs text-fg-secondary">{t('lms.ops.clickSessionHint')}</p>
                  <ScheduleCalendar
                    sessions={data.sessions}
                    holidays={data.holidays}
                    onSessionClick={(s) => setSelectedSession(s)}
                  />
                </div>
              ),
            },
            {
              value: 'coursesRooms',
              label: t('lms.tabs.coursesRooms'),
              icon: <Building2 className="h-4 w-4" />,
              content: <CoursesRoomsTab courses={data.courses} classrooms={data.classrooms} />,
            },
            {
              value: 'attendanceGrades',
              label: t('lms.tabs.attendanceGrades'),
              icon: <CheckSquare className="h-4 w-4" />,
              content: (
                <AttendanceGradesTab
                  classes={data.classes}
                  sessions={data.sessions}
                  students={data.students}
                />
              ),
            },
            {
              value: 'parentLinks',
              label: t('lms.tabs.parentLinks'),
              icon: <Link2 className="h-4 w-4" />,
              content: <ParentLinksTab parents={data.parents} students={data.students} />,
            },
          ]}
        />
      )}

      {/* Dialogs */}
      <CreateClassDialog
        open={classDialogOpen}
        onOpenChange={setClassDialogOpen}
        courses={data.courses}
        teachers={data.teachers}
      />
      <EditClassDialog
        target={editClassTarget}
        onClose={() => setEditClassTarget(null)}
        teachers={data.teachers}
      />
      <CancelClassDialog
        target={cancelClassTarget}
        onClose={() => setCancelClassTarget(null)}
      />
      <CreateMakeupDialog
        targetClass={makeupClassTarget}
        onClose={() => setMakeupClassTarget(null)}
        classrooms={data.classrooms}
        teachers={data.teachers}
      />
      <ScheduleSingleDialog
        open={singleDialogOpen}
        onOpenChange={setSingleDialogOpen}
        classes={data.classes}
        classrooms={data.classrooms}
      />
      <ScheduleRecurringDialog
        open={recurringDialogOpen}
        onOpenChange={setRecurringDialogOpen}
        classes={data.classes}
        classrooms={data.classrooms}
      />
      <SessionManageDialog
        session={selectedSession}
        onClose={() => setSelectedSession(null)}
        classrooms={data.classrooms}
        teachers={data.teachers}
      />
      <ClassRosterDrawer
        targetClass={rosterClassTarget}
        onClose={() => setRosterClassTarget(null)}
        allClasses={data.classes}
        students={data.students}
        onOpenStudentProfile={(id) => setProfileStudentId(id)}
      />
      <StudentProfileDrawer
        studentId={profileStudentId}
        onClose={() => setProfileStudentId(null)}
      />

      {/* Enroll Student Dialog */}
      <Dialog open={enrollDialogOpen} onOpenChange={setEnrollDialogOpen} title={t('lms.enrollStudent')} size="sm">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            enrollMutation.mutate();
          }}
          className="space-y-3"
        >
          <Select
            label={t('lms.classLabel')}
            value={enClassId || data.classes[0]?.id || ''}
            onValueChange={setEnClassId}
            options={data.classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
          <Select
            label={t('lms.studentLabel')}
            value={enStudentId || data.students[0]?.id || ''}
            onValueChange={setEnStudentId}
            options={data.students.map((st) => ({ value: st.id, label: `${st.fullName} (${st.email})` }))}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setEnrollDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={enrollMutation.isPending} leftIcon={<BookOpen className="h-4 w-4" />}>
              {t('lms.enrollStudent')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
