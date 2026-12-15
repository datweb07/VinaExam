import { useQuery } from '@tanstack/react-query';
import { CalendarDays, CalendarOff, CalendarPlus, ClipboardCheck, Download, Repeat } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ScheduleCalendar } from '../../../components/ScheduleCalendar';
import {
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  ErrorState,
  Select,
  Tabs,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassSessionDto, TeacherScheduleRequestDto } from '../../../lib/types';
import { HolidaysPanel } from './HolidaysPanel';
import {
  ScheduleRecurringDialog,
  ScheduleSingleDialog,
  SessionManageDialog,
} from './SessionOperationsDialogs';
import { TeacherScheduleRequestsPanel } from './TeacherScheduleRequestsPanel';
import { useAdminClassesData } from './useAdminClassesData';

export function AdminSchedulePage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const isVi = locale === 'vi';

  const [teacherFilter, setTeacherFilter] = useState('__all__');
  const [roomFilter, setRoomFilter] = useState('__all__');
  const [classFilter, setClassFilter] = useState('__all__');

  const [singleOpen, setSingleOpen] = useState(false);
  const [recurringOpen, setRecurringOpen] = useState(false);
  const [selectedSession, setSelectedSession] = useState<ClassSessionDto | null>(null);

  const data = useAdminClassesData({
    teacherId: teacherFilter === '__all__' ? undefined : teacherFilter,
    classroomId: roomFilter === '__all__' ? undefined : roomFilter,
    classGroupId: classFilter === '__all__' ? undefined : classFilter,
  });

  const teacherRequestsQuery = useQuery({
    queryKey: ['admin-teacher-schedule-requests'],
    queryFn: async () =>
      (await api.get<TeacherScheduleRequestDto[]>('/teachers/me/schedule-requests/admin')).data,
  });

  const teacherRequests = teacherRequestsQuery.data ?? [];
  const pendingRequestsCount = teacherRequests.filter((r) => r.status === 'Pending').length;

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
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.schedule') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.schedule')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('lms.ops.schedulePageSubtitle')}</p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button variant="secondary" size="sm" leftIcon={<Download className="h-4 w-4" />} onClick={handleExportICal}>
            {t('workspace.exportICal')}
          </Button>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Repeat className="h-4 w-4" />}
            onClick={() => setRecurringOpen(true)}
            disabled={data.classes.length === 0 || data.classrooms.length === 0}
          >
            {t('lms.scheduleRecurring')}
          </Button>
          <Button
            variant="primary"
            size="sm"
            leftIcon={<CalendarPlus className="h-4 w-4" />}
            onClick={() => setSingleOpen(true)}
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
            void data.sessionsQuery.refetch();
            void data.holidaysQuery.refetch();
          }}
          retryLabel={t('common.retry')}
        />
      ) : data.isLoading ? (
        <CardSkeleton rows={5} />
      ) : (
        <Tabs
          items={[
            {
              value: 'calendar',
              label: `${t('lms.tabs.calendar')} (${data.sessions.length})`,
              icon: <CalendarDays className="h-4 w-4" />,
              content: (
                <div className="space-y-4">
                  <Card padding="sm">
                    <div className="grid gap-3 sm:grid-cols-3">
                      <Select
                        label={t('lms.teacherLabel')}
                        value={teacherFilter}
                        onValueChange={setTeacherFilter}
                        options={[
                          { value: '__all__', label: t('common.all') },
                          ...data.teachers.map((tr) => ({ value: tr.id, label: tr.fullName })),
                        ]}
                      />
                      <Select
                        label={t('lms.classroomLabel')}
                        value={roomFilter}
                        onValueChange={setRoomFilter}
                        options={[
                          { value: '__all__', label: t('common.all') },
                          ...data.classrooms.map((r) => ({ value: r.id, label: `${r.code} - ${r.name}` })),
                        ]}
                      />
                      <Select
                        label={t('lms.classLabel')}
                        value={classFilter}
                        onValueChange={setClassFilter}
                        options={[
                          { value: '__all__', label: t('common.all') },
                          ...data.classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` })),
                        ]}
                      />
                    </div>
                  </Card>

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
              value: 'holidays',
              label: `${t('phase23.holidays')} (${data.holidays.length})`,
              icon: <CalendarOff className="h-4 w-4" />,
              content: <HolidaysPanel holidays={data.holidays} isLoading={data.holidaysQuery.isLoading} />,
            },
            {
              value: 'teacher-requests',
              label: `${isVi ? 'Đề xuất của GV' : 'Teacher Requests'}${pendingRequestsCount > 0 ? ` (${pendingRequestsCount})` : ` (${teacherRequests.length})`}`,
              icon: <ClipboardCheck className="h-4 w-4" />,
              content: (
                <TeacherScheduleRequestsPanel
                  requests={teacherRequests}
                  isLoading={teacherRequestsQuery.isLoading}
                  teachers={data.teachers}
                />
              ),
            },
          ]}
        />
      )}

      <ScheduleSingleDialog
        open={singleOpen}
        onOpenChange={setSingleOpen}
        classes={data.classes}
        classrooms={data.classrooms}
      />
      <ScheduleRecurringDialog
        open={recurringOpen}
        onOpenChange={setRecurringOpen}
        classes={data.classes}
        classrooms={data.classrooms}
      />
      <SessionManageDialog
        session={selectedSession}
        onClose={() => setSelectedSession(null)}
        classrooms={data.classrooms}
        teachers={data.teachers}
      />
    </div>
  );
}
