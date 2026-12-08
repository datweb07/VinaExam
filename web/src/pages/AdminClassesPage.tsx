import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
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
import { FormEvent, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ScheduleCalendar } from '../components/ScheduleCalendar';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Chip,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Select,
  Tabs,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import type {
  AttendanceStatus,
  ClassGroupDto,
  ClassroomDto,
  ClassSessionDto,
  CourseDto,
  PagedResult,
  UserDto,
} from '../lib/types';

function defaultDateTimeLocal(offsetHours: number): string {
  const d = new Date();
  d.setMinutes(0, 0, 0);
  d.setHours(d.getHours() + offsetHours);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:00`;
}

function todayIsoDate(): string {
  return new Date().toISOString().slice(0, 10);
}

const WEEK_DAYS = [
  { value: 'Monday', labelVi: 'T2', labelEn: 'Mon' },
  { value: 'Tuesday', labelVi: 'T3', labelEn: 'Tue' },
  { value: 'Wednesday', labelVi: 'T4', labelEn: 'Wed' },
  { value: 'Thursday', labelVi: 'T5', labelEn: 'Thu' },
  { value: 'Friday', labelVi: 'T6', labelEn: 'Fri' },
  { value: 'Saturday', labelVi: 'T7', labelEn: 'Sat' },
  { value: 'Sunday', labelVi: 'CN', labelEn: 'Sun' },
] as const;

export function AdminClassesPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  // Dialog states
  const [singleDialogOpen, setSingleDialogOpen] = useState(false);
  const [recurringDialogOpen, setRecurringDialogOpen] = useState(false);
  const [classDialogOpen, setClassDialogOpen] = useState(false);
  const [courseDialogOpen, setCourseDialogOpen] = useState(false);
  const [roomDialogOpen, setRoomDialogOpen] = useState(false);
  const [enrollDialogOpen, setEnrollDialogOpen] = useState(false);
  const [holidayDialogOpen, setHolidayDialogOpen] = useState(false);
  const [holidayDate, setHolidayDate] = useState(todayIsoDate);
  const [holidayName, setHolidayName] = useState('');
  const [holidayRecurring, setHolidayRecurring] = useState(false);

  const holidaysQuery = useQuery({
    queryKey: ['tenant-holidays'],
    queryFn: async () =>
      (await api.get<Array<{ id: string; date: string; name: string; isRecurringAnnual: boolean }>>('/holidays')).data,
    enabled: holidayDialogOpen,
  });

  const addHolidayMutation = useMutation({
    mutationFn: async () => {
      await api.post('/holidays', {
        date: holidayDate,
        name: holidayName.trim(),
        isRecurringAnnual: holidayRecurring,
      });
    },
    onSuccess: () => {
      setHolidayName('');
      void queryClient.invalidateQueries({ queryKey: ['tenant-holidays'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteHolidayMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/holidays/${id}`);
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['tenant-holidays'] }),
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  // Schedule single session state
  const [sClassId, setSClassId] = useState('');
  const [sRoomId, setSRoomId] = useState('');
  const [sStartsAt, setSStartsAt] = useState(() => defaultDateTimeLocal(1));
  const [sEndsAt, setSEndsAt] = useState(() => defaultDateTimeLocal(3));
  const [sTopic, setSTopic] = useState('');
  const [scheduleConflict, setScheduleConflict] = useState<string | null>(null);

  // Recurring session state
  const [rClassId, setRClassId] = useState('');
  const [rRoomId, setRRoomId] = useState('');
  const [rFirstDate, setRFirstDate] = useState(todayIsoDate);
  const [rStartTime, setRStartTime] = useState('18:30');
  const [rDuration, setRDuration] = useState(90);
  const [rDays, setRDays] = useState<string[]>(['Monday', 'Wednesday']);
  const [rTotalSessions, setRTotalSessions] = useState(4);
  const [rPrefix, setRPrefix] = useState('');
  const [recurringError, setRecurringError] = useState<string | null>(null);

  // Create class state
  const [clCourseId, setClCourseId] = useState('');
  const [clCode, setClCode] = useState('');
  const [clName, setClName] = useState('');
  const [clTeacherId, setClTeacherId] = useState('');
  const [clMaxStudents, setClMaxStudents] = useState(25);
  const [clStartDate, setClStartDate] = useState(todayIsoDate);

  // Create course state
  const [coCode, setCoCode] = useState('');
  const [coName, setCoName] = useState('');
  const [coFee, setCoFee] = useState(3000000);
  const [coSessions, setCoSessions] = useState(24);

  // Create classroom state
  const [rmCode, setRmCode] = useState('');
  const [rmName, setRmName] = useState('');
  const [rmCap, setRmCap] = useState(30);
  const [rmLocation, setRmLocation] = useState('');

  // Enroll student state
  const [enClassId, setEnClassId] = useState('');
  const [enStudentId, setEnStudentId] = useState('');

  // Attendance & Grade state
  const [attSessionId, setAttSessionId] = useState('');
  const [attStudentId, setAttStudentId] = useState('');
  const [attStatus, setAttStatus] = useState<AttendanceStatus>('Present');
  const [attNote, setAttNote] = useState('');

  const [grClassId, setGrClassId] = useState('');
  const [grStudentId, setGrStudentId] = useState('');
  const [grTitle, setGrTitle] = useState('');
  const [grScore, setGrScore] = useState(8);
  const [grMaxScore, setGrMaxScore] = useState(10);
  const [grWeight, setGrWeight] = useState(1);
  const [grComment, setGrComment] = useState('');

  // Parent link state
  const [lkParentId, setLkParentId] = useState('');
  const [lkStudentId, setLkStudentId] = useState('');
  const [lkRel, setLkRel] = useState('Parent');

  // Queries
  const classesQuery = useQuery({
    queryKey: ['classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });
  const classroomsQuery = useQuery({
    queryKey: ['classrooms'],
    queryFn: async () => (await api.get<ClassroomDto[]>('/classrooms')).data,
  });
  const coursesQuery = useQuery({
    queryKey: ['courses'],
    queryFn: async () => (await api.get<CourseDto[]>('/courses')).data,
  });
  const sessionsQuery = useQuery({
    queryKey: ['sessions'],
    queryFn: async () => (await api.get<ClassSessionDto[]>('/sessions')).data,
  });
  const usersQuery = useQuery({
    queryKey: ['lms-users'],
    queryFn: async () => (await api.get<PagedResult<UserDto>>('/users?page=1&pageSize=100')).data,
  });

  const classes = classesQuery.data ?? [];
  const classrooms = classroomsQuery.data ?? [];
  const courses = coursesQuery.data ?? [];
  const sessions = sessionsQuery.data ?? [];
  const allUsers = usersQuery.data?.items ?? [];

  const teachers = useMemo(() => allUsers.filter((u) => u.role === 'Teacher'), [allUsers]);
  const students = useMemo(() => allUsers.filter((u) => u.role === 'Student'), [allUsers]);
  const parents = useMemo(() => allUsers.filter((u) => u.role === 'Parent'), [allUsers]);

  // Mutations
  const scheduleSingleMutation = useMutation({
    mutationFn: async () => {
      const targetClassId = sClassId || classes[0]?.id;
      const targetRoomId = sRoomId || classrooms[0]?.id;
      if (!targetClassId || !targetRoomId) throw new Error('Class and classroom are required.');
      await api.post(`/classes/${targetClassId}/sessions`, {
        classroomId: targetRoomId,
        startsAt: new Date(sStartsAt).toISOString(),
        endsAt: new Date(sEndsAt).toISOString(),
        topicTitle: sTopic.trim() || null,
      });
    },
    onSuccess: () => {
      setScheduleConflict(null);
      setSTopic('');
      setSingleDialogOpen(false);
      toast({ tone: 'success', title: t('lms.sessionCreated') });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
    },
    onError: (err) => setScheduleConflict(extractErrorMessage(err)),
  });

  const scheduleRecurringMutation = useMutation({
    mutationFn: async () => {
      const targetClassId = rClassId || classes[0]?.id;
      const targetRoomId = rRoomId || classrooms[0]?.id;
      if (!targetClassId || !targetRoomId) throw new Error('Class and classroom are required.');
      const res = await api.post<ClassSessionDto[]>(`/classes/${targetClassId}/sessions/recurring`, {
        classroomId: targetRoomId,
        firstDate: rFirstDate,
        startTime: `${rStartTime}:00`,
        durationMinutes: rDuration,
        utcOffsetMinutes: -new Date().getTimezoneOffset(),
        daysOfWeek: rDays,
        totalSessions: rTotalSessions,
        topicTitlePrefix: rPrefix.trim() || null,
      });
      return res.data;
    },
    onSuccess: (created) => {
      setRecurringError(null);
      setRecurringDialogOpen(false);
      toast({ tone: 'success', title: t('lms.recurringCreated', { count: created.length }) });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
    },
    onError: (err) => setRecurringError(extractErrorMessage(err)),
  });

  const createClassMutation = useMutation({
    mutationFn: async () => {
      await api.post('/classes', {
        courseId: clCourseId || courses[0]?.id,
        code: clCode.trim(),
        name: clName.trim(),
        teacherId: clTeacherId || teachers[0]?.id,
        maxStudents: clMaxStudents,
        startDate: clStartDate,
        endDate: null,
      });
    },
    onSuccess: () => {
      setClassDialogOpen(false);
      setClCode('');
      setClName('');
      toast({ tone: 'success', title: t('lms.classCreated') });
      void queryClient.invalidateQueries({ queryKey: ['classes'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const createCourseMutation = useMutation({
    mutationFn: async () => {
      await api.post('/courses', {
        code: coCode.trim(),
        name: coName.trim(),
        tuitionFee: coFee,
        totalSessions: coSessions,
        description: null,
      });
    },
    onSuccess: () => {
      setCourseDialogOpen(false);
      setCoCode('');
      setCoName('');
      toast({ tone: 'success', title: t('lms.courseCreated') });
      void queryClient.invalidateQueries({ queryKey: ['courses'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const createRoomMutation = useMutation({
    mutationFn: async () => {
      await api.post('/classrooms', {
        code: rmCode.trim(),
        name: rmName.trim(),
        capacity: rmCap,
        location: rmLocation.trim() || null,
      });
    },
    onSuccess: () => {
      setRoomDialogOpen(false);
      setRmCode('');
      setRmName('');
      setRmLocation('');
      toast({ tone: 'success', title: t('lms.classroomCreated') });
      void queryClient.invalidateQueries({ queryKey: ['classrooms'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const enrollMutation = useMutation({
    mutationFn: async () => {
      const targetClass = enClassId || classes[0]?.id;
      const targetStudent = enStudentId || students[0]?.id;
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

  const attendanceMutation = useMutation({
    mutationFn: async () => {
      const sid = attSessionId || sessions[0]?.id;
      const stId = attStudentId || students[0]?.id;
      if (!sid || !stId) throw new Error('Session and student are required.');
      await api.put(`/sessions/${sid}/attendance`, {
        entries: [{ studentId: stId, status: attStatus, note: attNote.trim() || null }],
      });
    },
    onSuccess: () => {
      setAttNote('');
      toast({ tone: 'success', title: t('lms.attendanceSaved') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const gradeMutation = useMutation({
    mutationFn: async () => {
      const cid = grClassId || classes[0]?.id;
      const stId = grStudentId || students[0]?.id;
      if (!cid || !stId) throw new Error('Class and student are required.');
      await api.post(`/classes/${cid}/grades`, {
        studentId: stId,
        title: grTitle.trim(),
        score: grScore,
        maxScore: grMaxScore,
        weight: grWeight,
        comment: grComment.trim() || null,
      });
    },
    onSuccess: () => {
      setGrTitle('');
      setGrComment('');
      toast({ tone: 'success', title: t('lms.gradeSaved') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const linkParentMutation = useMutation({
    mutationFn: async () => {
      const pid = lkParentId || parents[0]?.id;
      const stId = lkStudentId || students[0]?.id;
      if (!pid || !stId) throw new Error('Parent and student are required.');
      await api.post('/parents/links', {
        parentId: pid,
        studentId: stId,
        relationship: lkRel.trim() || 'Parent',
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('lms.parentLinked') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const isLoading = classesQuery.isLoading || classroomsQuery.isLoading || sessionsQuery.isLoading;
  const isError = classesQuery.isError || classroomsQuery.isError || sessionsQuery.isError;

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
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Download className="h-4 w-4" />}
            onClick={async () => {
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
            }}
          >
            {t('workspace.exportICal')}
          </Button>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Repeat className="h-4 w-4" />}
            onClick={() => {
              setRecurringError(null);
              setRecurringDialogOpen(true);
            }}
          >
            {t('lms.scheduleRecurring')}
          </Button>
          <Button
            variant="primary"
            size="sm"
            leftIcon={<CalendarPlus className="h-4 w-4" />}
            onClick={() => {
              setScheduleConflict(null);
              setSingleDialogOpen(true);
            }}
          >
            {t('lms.scheduleSingle')}
          </Button>
        </div>
      </div>

      {isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(classesQuery.error ?? sessionsQuery.error)}
          onRetry={() => {
            void classesQuery.refetch();
            void sessionsQuery.refetch();
          }}
          retryLabel={t('common.retry')}
        />
      ) : isLoading ? (
        <CardSkeleton rows={5} />
      ) : (
        <Tabs
          items={[
            {
              value: 'calendar',
              label: t('lms.tabs.calendar'),
              icon: <CalendarDays className="h-4 w-4" />,
              content: <ScheduleCalendar sessions={sessions} />,
            },
            {
              value: 'classes',
              label: `${t('lms.tabs.classes')} (${classes.length})`,
              icon: <GraduationCap className="h-4 w-4" />,
              content: (
                <div className="space-y-4">
                  <div className="flex flex-wrap justify-end gap-2">
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<CalendarDays className="h-4 w-4" />}
                      onClick={() => setHolidayDialogOpen(true)}
                    >
                      {t('phase23.holidays')}
                    </Button>
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<UserPlus className="h-4 w-4" />}
                      onClick={() => setEnrollDialogOpen(true)}
                      disabled={classes.length === 0 || students.length === 0}
                    >
                      {t('lms.enrollStudent')}
                    </Button>
                    <Button
                      variant="primary"
                      size="sm"
                      leftIcon={<Plus className="h-4 w-4" />}
                      onClick={() => setClassDialogOpen(true)}
                      disabled={courses.length === 0 || teachers.length === 0}
                    >
                      {t('lms.createClass')}
                    </Button>
                  </div>

                  {classes.length === 0 ? (
                    <EmptyState icon={<GraduationCap className="h-5 w-5" />} title={t('common.noData')} />
                  ) : (
                    <div className="grid gap-4 md:grid-cols-2">
                      {classes.map((cls) => (
                        <Card key={cls.id} padding="md" className="space-y-2.5">
                          <div className="flex items-start justify-between gap-2">
                            <div>
                              <span className="font-mono text-ds-xs text-fg-secondary">{cls.code}</span>
                              <h3 className="text-ds-base font-semibold text-fg">{cls.name}</h3>
                              <p className="text-ds-xs text-fg-secondary">{cls.courseName}</p>
                            </div>
                            <Badge tone={cls.activeStudentCount >= cls.maxStudents ? 'warning' : 'success'}>
                              {t('lms.studentsEnrolled', {
                                active: cls.activeStudentCount,
                                max: cls.maxStudents,
                              })}
                            </Badge>
                          </div>
                          <div className="flex flex-wrap justify-between gap-2 pt-2 border-t border-border-subtle text-ds-xs text-fg-secondary">
                            <span>{t('lms.teacherLabel')}: <strong className="text-fg">{cls.teacherName}</strong></span>
                            <span>{t('lms.startDate')}: {cls.startDate}</span>
                          </div>
                        </Card>
                      ))}
                    </div>
                  )}
                </div>
              ),
            },
            {
              value: 'coursesRooms',
              label: t('lms.tabs.coursesRooms'),
              icon: <Building2 className="h-4 w-4" />,
              content: (
                <div className="grid gap-6 lg:grid-cols-2">
                  <Card>
                    <CardHeader
                      title={`${t('lms.courseLabel')} (${courses.length})`}
                      action={
                        <Button
                          variant="secondary"
                          size="sm"
                          leftIcon={<Plus className="h-3.5 w-3.5" />}
                          onClick={() => setCourseDialogOpen(true)}
                        >
                          {t('lms.createCourse')}
                        </Button>
                      }
                    />
                    <div className="mt-4 divide-y divide-border-subtle">
                      {courses.map((co) => (
                        <div key={co.id} className="flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                          <div>
                            <div className="text-ds-sm font-medium text-fg">{co.name}</div>
                            <div className="text-ds-xs text-fg-secondary font-mono">
                              {co.code} · {co.totalSessions} sessions
                            </div>
                          </div>
                          <span className="text-ds-sm font-semibold tabular-nums text-fg">
                            {co.tuitionFee.toLocaleString(intlLocale)} ₫
                          </span>
                        </div>
                      ))}
                    </div>
                  </Card>

                  <Card>
                    <CardHeader
                      title={`${t('lms.classroomLabel')} (${classrooms.length})`}
                      action={
                        <Button
                          variant="secondary"
                          size="sm"
                          leftIcon={<Plus className="h-3.5 w-3.5" />}
                          onClick={() => setRoomDialogOpen(true)}
                        >
                          {t('lms.createClassroom')}
                        </Button>
                      }
                    />
                    <div className="mt-4 divide-y divide-border-subtle">
                      {classrooms.map((rm) => (
                        <div key={rm.id} className="flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                          <div>
                            <div className="text-ds-sm font-medium text-fg">{rm.name}</div>
                            <div className="text-ds-xs text-fg-secondary">
                              {rm.code}
                              {rm.location ? ` · ${rm.location}` : ''}
                            </div>
                          </div>
                          <Badge tone="neutral">{rm.capacity}</Badge>
                        </div>
                      ))}
                    </div>
                  </Card>
                </div>
              ),
            },
            {
              value: 'attendanceGrades',
              label: t('lms.tabs.attendanceGrades'),
              icon: <CheckSquare className="h-4 w-4" />,
              content: (
                <div className="grid gap-6 lg:grid-cols-2">
                  {/* Record Attendance */}
                  <Card>
                    <CardHeader title={t('lms.recordAttendance')} />
                    <form
                      onSubmit={(e: FormEvent) => {
                        e.preventDefault();
                        attendanceMutation.mutate();
                      }}
                      className="mt-4 space-y-3"
                    >
                      <Select
                        label={t('lms.selectSession')}
                        value={attSessionId || sessions[0]?.id || ''}
                        onValueChange={setAttSessionId}
                        options={sessions.map((s) => ({
                          value: s.id,
                          label: `${s.className} · ${new Date(s.startsAt).toLocaleString(intlLocale)}`,
                        }))}
                      />
                      <Select
                        label={t('lms.studentLabel')}
                        value={attStudentId || students[0]?.id || ''}
                        onValueChange={setAttStudentId}
                        options={students.map((st) => ({ value: st.id, label: `${st.fullName} (${st.email})` }))}
                      />
                      <Select
                        label={t('common.status')}
                        value={attStatus}
                        onValueChange={(v) => setAttStatus(v as AttendanceStatus)}
                        options={[
                          { value: 'Present', label: t('dashboard.parent.present') },
                          { value: 'Late', label: t('dashboard.parent.late') },
                          { value: 'Absent', label: t('dashboard.parent.absent') },
                        ]}
                      />
                      <Input
                        label={t('lms.attendanceNote')}
                        value={attNote}
                        onChange={(e) => setAttNote(e.target.value)}
                      />
                      <Button type="submit" loading={attendanceMutation.isPending}>
                        {t('lms.recordAttendance')}
                      </Button>
                    </form>
                  </Card>

                  {/* Record Progress Grade */}
                  <Card>
                    <CardHeader title={t('lms.recordGrade')} />
                    <form
                      onSubmit={(e: FormEvent) => {
                        e.preventDefault();
                        gradeMutation.mutate();
                      }}
                      className="mt-4 space-y-3"
                    >
                      <Select
                        label={t('lms.classLabel')}
                        value={grClassId || classes[0]?.id || ''}
                        onValueChange={setGrClassId}
                        options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
                      />
                      <Select
                        label={t('lms.studentLabel')}
                        value={grStudentId || students[0]?.id || ''}
                        onValueChange={setGrStudentId}
                        options={students.map((st) => ({ value: st.id, label: `${st.fullName} (${st.email})` }))}
                      />
                      <Input
                        label={t('lms.gradeTitle')}
                        required
                        value={grTitle}
                        onChange={(e) => setGrTitle(e.target.value)}
                      />
                      <div className="grid grid-cols-3 gap-2">
                        <Input
                          label={t('lms.gradeScore')}
                          type="number"
                          step="0.5"
                          min={0}
                          value={grScore}
                          onChange={(e) => setGrScore(Number(e.target.value))}
                        />
                        <Input
                          label={t('lms.gradeMaxScore')}
                          type="number"
                          step="0.5"
                          min={1}
                          value={grMaxScore}
                          onChange={(e) => setGrMaxScore(Number(e.target.value))}
                        />
                        <Input
                          label={t('lms.gradeWeight')}
                          type="number"
                          step="0.1"
                          min={0.1}
                          value={grWeight}
                          onChange={(e) => setGrWeight(Number(e.target.value))}
                        />
                      </div>
                      <Input
                        label={t('lms.gradeComment')}
                        value={grComment}
                        onChange={(e) => setGrComment(e.target.value)}
                      />
                      <Button type="submit" loading={gradeMutation.isPending}>
                        {t('lms.recordGrade')}
                      </Button>
                    </form>
                  </Card>
                </div>
              ),
            },
            {
              value: 'parentLinks',
              label: t('lms.tabs.parentLinks'),
              icon: <Link2 className="h-4 w-4" />,
              content: (
                <Card className="max-w-lg">
                  <CardHeader title={t('lms.tabs.parentLinks')} />
                  <form
                    onSubmit={(e: FormEvent) => {
                      e.preventDefault();
                      linkParentMutation.mutate();
                    }}
                    className="mt-4 space-y-4"
                  >
                    <Select
                      label={t('lms.parentLabel')}
                      value={lkParentId || parents[0]?.id || ''}
                      onValueChange={setLkParentId}
                      options={parents.map((p) => ({ value: p.id, label: `${p.fullName} (${p.email})` }))}
                    />
                    <Select
                      label={t('lms.studentLabel')}
                      value={lkStudentId || students[0]?.id || ''}
                      onValueChange={setLkStudentId}
                      options={students.map((st) => ({ value: st.id, label: `${st.fullName} (${st.email})` }))}
                    />
                    <Input
                      label={t('lms.relationship')}
                      value={lkRel}
                      onChange={(e) => setLkRel(e.target.value)}
                    />
                    <Button type="submit" loading={linkParentMutation.isPending} leftIcon={<Link2 className="h-4 w-4" />}>
                      {t('lms.linkParent')}
                    </Button>
                  </form>
                </Card>
              ),
            },
          ]}
        />
      )}

      {/* Schedule Single Session Dialog */}
      <Dialog
        open={singleDialogOpen}
        onOpenChange={setSingleDialogOpen}
        title={t('lms.scheduleSingle')}
        size="md"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            scheduleSingleMutation.mutate();
          }}
          className="space-y-4"
        >
          <Select
            label={t('lms.classLabel')}
            value={sClassId || classes[0]?.id || ''}
            onValueChange={setSClassId}
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
          <Select
            label={t('lms.classroomLabel')}
            value={sRoomId || classrooms[0]?.id || ''}
            onValueChange={setSRoomId}
            options={classrooms.map((r) => ({ value: r.id, label: `${r.code} - ${r.name}` }))}
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={t('lms.startsAt')}
              type="datetime-local"
              required
              value={sStartsAt}
              onChange={(e) => setSStartsAt(e.target.value)}
            />
            <Input
              label={t('lms.endsAt')}
              type="datetime-local"
              required
              value={sEndsAt}
              onChange={(e) => setSEndsAt(e.target.value)}
            />
          </div>
          <Input
            label={t('lms.topicTitle')}
            value={sTopic}
            onChange={(e) => setSTopic(e.target.value)}
          />
          {scheduleConflict && (
            <div role="alert" className="flex items-start gap-2 rounded-control border border-warning/40 bg-warning-bg px-3.5 py-2.5 text-ds-sm text-warning">
              <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
              <div>
                <div className="font-semibold">{t('lms.conflictTitle')}</div>
                <div className="text-ds-xs mt-0.5">{scheduleConflict}</div>
              </div>
            </div>
          )}
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setSingleDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={scheduleSingleMutation.isPending}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Schedule Recurring Dialog */}
      <Dialog
        open={recurringDialogOpen}
        onOpenChange={setRecurringDialogOpen}
        title={t('lms.scheduleRecurring')}
        size="md"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            scheduleRecurringMutation.mutate();
          }}
          className="space-y-4"
        >
          <div className="grid gap-3 sm:grid-cols-2">
            <Select
              label={t('lms.classLabel')}
              value={rClassId || classes[0]?.id || ''}
              onValueChange={setRClassId}
              options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
            />
            <Select
              label={t('lms.classroomLabel')}
              value={rRoomId || classrooms[0]?.id || ''}
              onValueChange={setRRoomId}
              options={classrooms.map((r) => ({ value: r.id, label: `${r.code} - ${r.name}` }))}
            />
          </div>
          <div className="grid gap-3 sm:grid-cols-3">
            <Input
              label={t('lms.firstDate')}
              type="date"
              required
              value={rFirstDate}
              onChange={(e) => setRFirstDate(e.target.value)}
            />
            <Input
              label={t('lms.startTime')}
              type="time"
              required
              value={rStartTime}
              onChange={(e) => setRStartTime(e.target.value)}
            />
            <Input
              label={t('lms.durationMinutes')}
              type="number"
              min={30}
              value={rDuration}
              onChange={(e) => setRDuration(Number(e.target.value))}
            />
          </div>
          <div className="space-y-1.5">
            <span className="block text-ds-sm font-medium text-fg">{t('lms.daysOfWeek')}</span>
            <div className="flex flex-wrap gap-1.5">
              {WEEK_DAYS.map((d) => {
                const active = rDays.includes(d.value);
                return (
                  <Chip
                    key={d.value}
                    label={locale === 'vi' ? d.labelVi : d.labelEn}
                    selected={active}
                    onClick={() =>
                      setRDays((prev) =>
                        prev.includes(d.value) ? prev.filter((x) => x !== d.value) : [...prev, d.value]
                      )
                    }
                  />
                );
              })}
            </div>
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={t('lms.totalSessions')}
              type="number"
              min={1}
              max={60}
              value={rTotalSessions}
              onChange={(e) => setRTotalSessions(Number(e.target.value))}
            />
            <Input
              label={t('lms.topicTitle')}
              value={rPrefix}
              onChange={(e) => setRPrefix(e.target.value)}
            />
          </div>
          {recurringError && (
            <div role="alert" className="rounded-control bg-warning-bg px-3.5 py-2.5 text-ds-sm text-warning">
              {recurringError}
            </div>
          )}
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setRecurringDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={scheduleRecurringMutation.isPending} disabled={rDays.length === 0}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Create Class Dialog */}
      <Dialog open={classDialogOpen} onOpenChange={setClassDialogOpen} title={t('lms.createClass')} size="md">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            createClassMutation.mutate();
          }}
          className="space-y-3"
        >
          <Select
            label={t('lms.courseLabel')}
            value={clCourseId || courses[0]?.id || ''}
            onValueChange={setClCourseId}
            options={courses.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <Input label={t('lms.code')} required value={clCode} onChange={(e) => setClCode(e.target.value)} />
            <Input label={t('lms.name')} required value={clName} onChange={(e) => setClName(e.target.value)} />
          </div>
          <Select
            label={t('lms.teacherLabel')}
            value={clTeacherId || teachers[0]?.id || ''}
            onValueChange={setClTeacherId}
            options={teachers.map((tr) => ({ value: tr.id, label: tr.fullName }))}
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={t('lms.maxStudents')}
              type="number"
              min={1}
              value={clMaxStudents}
              onChange={(e) => setClMaxStudents(Number(e.target.value))}
            />
            <Input
              label={t('lms.startDate')}
              type="date"
              required
              value={clStartDate}
              onChange={(e) => setClStartDate(e.target.value)}
            />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setClassDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createClassMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Create Course Dialog */}
      <Dialog open={courseDialogOpen} onOpenChange={setCourseDialogOpen} title={t('lms.createCourse')} size="sm">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            createCourseMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input label={t('lms.code')} required value={coCode} onChange={(e) => setCoCode(e.target.value)} />
          <Input label={t('lms.name')} required value={coName} onChange={(e) => setCoName(e.target.value)} />
          <Input
            label={t('lms.tuitionFee')}
            type="number"
            min={0}
            step={50000}
            value={coFee}
            onChange={(e) => setCoFee(Number(e.target.value))}
          />
          <Input
            label={t('lms.totalSessions')}
            type="number"
            min={1}
            value={coSessions}
            onChange={(e) => setCoSessions(Number(e.target.value))}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCourseDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createCourseMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Create Classroom Dialog */}
      <Dialog open={roomDialogOpen} onOpenChange={setRoomDialogOpen} title={t('lms.createClassroom')} size="sm">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            createRoomMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input label={t('lms.code')} required value={rmCode} onChange={(e) => setRmCode(e.target.value)} />
          <Input label={t('lms.name')} required value={rmName} onChange={(e) => setRmName(e.target.value)} />
          <Input
            label={t('lms.capacity')}
            type="number"
            min={1}
            value={rmCap}
            onChange={(e) => setRmCap(Number(e.target.value))}
          />
          <Input label={t('lms.location')} value={rmLocation} onChange={(e) => setRmLocation(e.target.value)} />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setRoomDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createRoomMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Enroll Student Dialog */}
      <Dialog open={enrollDialogOpen} onOpenChange={setEnrollDialogOpen} title={t('lms.enrollStudent')} size="sm">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            enrollMutation.mutate();
          }}
          className="space-y-3"
        >
          <Select
            label={t('lms.classLabel')}
            value={enClassId || classes[0]?.id || ''}
            onValueChange={setEnClassId}
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
          <Select
            label={t('lms.studentLabel')}
            value={enStudentId || students[0]?.id || ''}
            onValueChange={setEnStudentId}
            options={students.map((st) => ({ value: st.id, label: `${st.fullName} (${st.email})` }))}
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
      {/* Tenant Holidays Dialog */}
      <Dialog
        open={holidayDialogOpen}
        onOpenChange={setHolidayDialogOpen}
        title={t('phase23.holidaysTitle')}
        size="md"
      >
        <div className="space-y-4">
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (holidayName.trim()) addHolidayMutation.mutate();
            }}
            className="space-y-3 border-b border-border-subtle pb-4"
          >
            <div className="grid gap-3 sm:grid-cols-2">
              <Input
                label={t('phase23.holidayDate')}
                type="date"
                required
                value={holidayDate}
                onChange={(e) => setHolidayDate(e.target.value)}
              />
              <Input
                label={t('phase23.holidayName')}
                required
                value={holidayName}
                onChange={(e) => setHolidayName(e.target.value)}
              />
            </div>
            <label className="inline-flex items-center gap-2 text-ds-xs text-fg">
              <input
                type="checkbox"
                checked={holidayRecurring}
                onChange={(e) => setHolidayRecurring(e.target.checked)}
              />
              {t('phase23.recurringAnnual')}
            </label>
            <div className="flex justify-end">
              <Button type="submit" size="sm" loading={addHolidayMutation.isPending}>
                {t('phase23.addHoliday')}
              </Button>
            </div>
          </form>

          {holidaysQuery.isLoading ? (
            <CardSkeleton rows={2} />
          ) : (holidaysQuery.data?.length ?? 0) === 0 ? (
            <p className="text-ds-sm text-fg-secondary">{t('phase23.noHolidays')}</p>
          ) : (
            <div className="space-y-2 max-h-60 overflow-y-auto">
              {holidaysQuery.data?.map((h) => (
                <div key={h.id} className="rounded-control border border-border p-2.5 flex items-center justify-between text-ds-xs">
                  <div>
                    <span className="font-mono font-medium text-fg">{h.date}</span> · {h.name}
                    {h.isRecurringAnnual && <Badge tone="info" className="ml-2">{t('phase23.recurringAnnual')}</Badge>}
                  </div>
                  <Button size="sm" variant="text" onClick={() => deleteHolidayMutation.mutate(h.id)}>
                    {t('common.delete')}
                  </Button>
                </div>
              ))}
            </div>
          )}
        </div>
      </Dialog>
    </div>
  );
}
