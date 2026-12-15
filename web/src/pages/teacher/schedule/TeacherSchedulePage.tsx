import { useQuery } from '@tanstack/react-query';
import {
  BookOpen,
  CalendarClock,
  CalendarDays,
  CheckSquare,
  Clock,
  Copy,
  Download,
  MapPin,
  User,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { ScheduleCalendar } from '../../../components/ScheduleCalendar';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassSessionDto, TenantHolidayDto } from '../../../lib/types';

export function TeacherSchedulePage() {
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';

  const [selectedSession, setSelectedSession] = useState<ClassSessionDto | null>(null);
  const [downloadingIcal, setDownloadingIcal] = useState(false);

  const sessionsQuery = useQuery({
    queryKey: ['teacher-schedule-sessions'],
    queryFn: async () => (await api.get<ClassSessionDto[]>('/sessions')).data,
  });

  const holidaysQuery = useQuery({
    queryKey: ['teacher-schedule-holidays'],
    queryFn: async () => (await api.get<TenantHolidayDto[]>('/holidays')).data,
  });

  const sessions = sessionsQuery.data ?? [];

  const nextSession = useMemo(() => {
    const now = Date.now();
    return (
      [...sessions]
        .filter((s) => s.status !== 'Cancelled' && new Date(s.endsAt).getTime() > now)
        .sort((a, b) => new Date(a.startsAt).getTime() - new Date(b.startsAt).getTime())[0] ?? null
    );
  }, [sessions]);

  const icalUrl = useMemo(() => `${window.location.origin}/api/v1/sessions/ical`, []);

  async function handleDownloadIcal() {
    setDownloadingIcal(true);
    try {
      const response = await api.get<Blob>('/sessions/ical', { responseType: 'blob' });
      const url = URL.createObjectURL(response.data);
      const link = document.createElement('a');
      link.href = url;
      link.download = 'teaching-schedule.ics';
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(url);
      toast({
        tone: 'success',
        title: isVi ? 'Đã tải lịch dạy (.ics)' : 'Teaching schedule (.ics) downloaded',
      });
    } catch (err) {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể xuất lịch iCal' : 'Could not export iCal',
        description: extractErrorMessage(err),
      });
    } finally {
      setDownloadingIcal(false);
    }
  }

  async function handleCopyIcalUrl() {
    try {
      await navigator.clipboard.writeText(icalUrl);
      toast({
        tone: 'info',
        title: isVi ? 'Đã sao chép liên kết iCal' : 'iCal URL copied',
        description: isVi
          ? 'Dán liên kết này vào Google Calendar hoặc Apple Calendar để đăng ký lịch tự động.'
          : 'Paste this URL into Google Calendar or Apple Calendar to subscribe.',
      });
    } catch {
      toast({
        tone: 'warning',
        title: isVi ? 'Không thể sao chép tự động' : 'Could not copy automatically',
        description: icalUrl,
      });
    }
  }

  function renderStatusBadges(session: ClassSessionDto) {
    return (
      <>
        {session.status === 'Cancelled' && (
          <Badge tone="danger">{isVi ? 'Đã hủy' : 'Cancelled'}</Badge>
        )}
        {session.status === 'Rescheduled' && (
          <Badge tone="warning">{isVi ? 'Đổi lịch' : 'Rescheduled'}</Badge>
        )}
        {session.status === 'Completed' && (
          <Badge tone="success">{isVi ? 'Hoàn thành' : 'Completed'}</Badge>
        )}
        {session.status === 'Scheduled' && (
          <Badge tone="info">{isVi ? 'Đã lên lịch' : 'Scheduled'}</Badge>
        )}
        {session.isMakeup && (
          <Badge tone="info">{isVi ? 'Buổi dạy bù' : 'Makeup'}</Badge>
        )}
        {session.hasSubstituteTeacher && (
          <Badge tone="warning">{isVi ? 'Dạy thay' : 'Substitute'}</Badge>
        )}
      </>
    );
  }

  return (
    <div className="space-y-6">
      {/* Page Header */}
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div className="min-w-0">
          <Breadcrumb
            items={[
              { label: isVi ? 'Tổng quan' : 'Dashboard', to: to('/teacher') },
              { label: isVi ? 'Lịch giảng dạy' : 'Teaching Schedule' },
            ]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">
            {isVi ? 'Lịch giảng dạy' : 'Teaching Schedule'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isVi
              ? 'Theo dõi các buổi dạy sắp tới, ngày nghỉ lễ và điểm danh nhanh cho từng lớp.'
              : 'Track your upcoming teaching sessions, holidays, and jump straight into attendance.'}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="secondary"
            size="sm"
            loading={downloadingIcal}
            leftIcon={<Download className="h-4 w-4" aria-hidden="true" />}
            onClick={() => void handleDownloadIcal()}
          >
            {isVi ? 'Xuất iCal (.ics)' : 'Export iCal (.ics)'}
          </Button>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Copy className="h-4 w-4" aria-hidden="true" />}
            onClick={() => void handleCopyIcalUrl()}
          >
            {isVi ? 'Sao chép URL iCal' : 'Copy iCal URL'}
          </Button>
        </div>
      </div>

      {/* Next Teaching Session Card */}
      <Card>
        <CardHeader
          title={
            <span className="inline-flex items-center gap-2">
              <CalendarClock className="h-4 w-4 text-accent" aria-hidden="true" />
              {isVi ? 'Buổi dạy tiếp theo' : 'Next Teaching Session'}
            </span>
          }
        />

        {sessionsQuery.isLoading ? (
          <div className="mt-3">
            <CardSkeleton rows={2} />
          </div>
        ) : nextSession ? (
          <div className="mt-3 flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="min-w-0 space-y-2">
              <div className="flex flex-wrap items-center gap-1.5">
                <span className="text-ds-base font-semibold text-fg">{nextSession.className}</span>
                {nextSession.status === 'Rescheduled' && (
                  <Badge tone="warning">{isVi ? 'Đổi lịch' : 'Rescheduled'}</Badge>
                )}
                {nextSession.isMakeup && (
                  <Badge tone="info">{isVi ? 'Buổi dạy bù' : 'Makeup'}</Badge>
                )}
                {nextSession.hasSubstituteTeacher && (
                  <Badge tone="warning">{isVi ? 'Dạy thay' : 'Substitute'}</Badge>
                )}
              </div>

              {nextSession.topicTitle && (
                <p className="text-ds-xs text-fg-secondary">{nextSession.topicTitle}</p>
              )}

              <div className="flex flex-wrap gap-x-4 gap-y-1.5 text-ds-xs text-fg-secondary tabular-nums">
                <span className="inline-flex items-center gap-1.5">
                  <CalendarDays className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                  {new Date(nextSession.startsAt).toLocaleDateString(intlLocale, {
                    weekday: 'short',
                    day: '2-digit',
                    month: '2-digit',
                    year: 'numeric',
                  })}
                </span>
                <span className="inline-flex items-center gap-1.5">
                  <Clock className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                  {new Date(nextSession.startsAt).toLocaleTimeString(intlLocale, {
                    hour: '2-digit',
                    minute: '2-digit',
                  })}{' '}
                  -{' '}
                  {new Date(nextSession.endsAt).toLocaleTimeString(intlLocale, {
                    hour: '2-digit',
                    minute: '2-digit',
                  })}
                </span>
                <span className="inline-flex items-center gap-1.5">
                  <MapPin className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                  {nextSession.classroomName}
                </span>
                {nextSession.teacherName && (
                  <span className="inline-flex items-center gap-1.5">
                    <User className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                    {nextSession.teacherName}
                  </span>
                )}
              </div>
            </div>

            <div className="shrink-0">
              <Link to={to(`/teacher/attendance?sessionId=${encodeURIComponent(nextSession.id)}`)}>
                <Button
                  variant="accent"
                  size="md"
                  className="w-full sm:w-auto"
                  leftIcon={<CheckSquare className="h-4 w-4" aria-hidden="true" />}
                >
                  {isVi ? 'Điểm danh buổi này' : 'Take Attendance'}
                </Button>
              </Link>
            </div>
          </div>
        ) : (
          <p className="mt-3 text-ds-sm text-fg-secondary">
            {isVi
              ? 'Hiện chưa có buổi dạy nào sắp diễn ra.'
              : 'No upcoming teaching sessions scheduled.'}
          </p>
        )}
      </Card>

      {/* Calendar */}
      {sessionsQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải lịch giảng dạy' : 'Failed to load teaching schedule'}
          description={extractErrorMessage(sessionsQuery.error)}
          onRetry={() => void sessionsQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : sessionsQuery.isLoading ? (
        <CardSkeleton rows={6} />
      ) : sessions.length === 0 ? (
        <Card>
          <EmptyState
            icon={<CalendarDays className="h-5 w-5" />}
            title={isVi ? 'Chưa có buổi dạy nào' : 'No teaching sessions yet'}
            description={
              isVi
                ? 'Khi quản trị viên xếp lịch cho lớp bạn phụ trách, các buổi học sẽ hiển thị tại đây.'
                : 'Once sessions are scheduled for your classes, they will appear on this calendar.'
            }
            action={
              <Link to={to('/classes/workspace')}>
                <Button variant="secondary" size="sm">
                  {isVi ? 'Mở không gian lớp học' : 'Open Class Workspace'}
                </Button>
              </Link>
            }
          />
        </Card>
      ) : (
        <ScheduleCalendar
          sessions={sessions}
          holidays={holidaysQuery.data}
          onSessionClick={(session) => setSelectedSession(session)}
        />
      )}

      {/* Session Detail Dialog */}
      <Dialog
        open={Boolean(selectedSession)}
        onOpenChange={(open) => !open && setSelectedSession(null)}
        title={selectedSession?.className ?? ''}
        description={selectedSession?.topicTitle ?? undefined}
        size="sm"
      >
        {selectedSession && (
          <div className="space-y-4 text-ds-sm">
            <div className="flex flex-wrap gap-1.5">{renderStatusBadges(selectedSession)}</div>

            <dl className="space-y-2 text-ds-xs">
              <div className="flex justify-between gap-2">
                <dt className="text-fg-secondary">{isVi ? 'Ngày học' : 'Date'}</dt>
                <dd className="font-medium text-fg tabular-nums text-right">
                  {new Date(selectedSession.startsAt).toLocaleDateString(intlLocale, {
                    weekday: 'long',
                    day: '2-digit',
                    month: '2-digit',
                    year: 'numeric',
                  })}
                </dd>
              </div>
              <div className="flex justify-between gap-2">
                <dt className="text-fg-secondary">{isVi ? 'Thời gian' : 'Time'}</dt>
                <dd className="font-mono font-medium text-fg tabular-nums">
                  {new Date(selectedSession.startsAt).toLocaleTimeString(intlLocale, {
                    hour: '2-digit',
                    minute: '2-digit',
                  })}{' '}
                  -{' '}
                  {new Date(selectedSession.endsAt).toLocaleTimeString(intlLocale, {
                    hour: '2-digit',
                    minute: '2-digit',
                  })}
                </dd>
              </div>
              <div className="flex justify-between gap-2">
                <dt className="text-fg-secondary">{isVi ? 'Phòng học' : 'Classroom'}</dt>
                <dd className="font-medium text-fg text-right">{selectedSession.classroomName}</dd>
              </div>
              {selectedSession.teacherName && (
                <div className="flex justify-between gap-2">
                  <dt className="text-fg-secondary">{isVi ? 'Giáo viên' : 'Teacher'}</dt>
                  <dd className="font-medium text-fg text-right">{selectedSession.teacherName}</dd>
                </div>
              )}
              {selectedSession.cancelReason && (
                <div className="rounded-control border border-danger/30 bg-danger-bg/40 p-2.5 text-danger">
                  <span className="font-semibold">{isVi ? 'Lý do hủy: ' : 'Cancel reason: '}</span>
                  {selectedSession.cancelReason}
                </div>
              )}
            </dl>

            <div className="flex flex-wrap justify-end gap-2 pt-2">
              <Link to={to('/classes/workspace')}>
                <Button
                  variant="secondary"
                  size="sm"
                  leftIcon={<BookOpen className="h-3.5 w-3.5" aria-hidden="true" />}
                >
                  {isVi ? 'Không gian lớp' : 'Class Workspace'}
                </Button>
              </Link>
              {selectedSession.status !== 'Cancelled' && (
                <Link
                  to={to(`/teacher/attendance?sessionId=${encodeURIComponent(selectedSession.id)}`)}
                >
                  <Button
                    variant="primary"
                    size="sm"
                    leftIcon={<CheckSquare className="h-3.5 w-3.5" aria-hidden="true" />}
                  >
                    {isVi ? 'Điểm danh' : 'Take Attendance'}
                  </Button>
                </Link>
              )}
            </div>
          </div>
        )}
      </Dialog>
    </div>
  );
}
