import { useMutation, useQuery } from '@tanstack/react-query';
import {
  ArrowRight,
  CalendarClock,
  CalendarDays,
  CalendarPlus,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  Copy,
  Download,
  ExternalLink,
  MapPin,
  QrCode,
  User,
  Video,
  WifiOff,
} from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router-dom';
import { ScheduleCalendar } from '../../components/ScheduleCalendar';
import { StudentGoogleCalendarCard } from '../../components/student/StudentGoogleCalendarCard';
import { StudentSessionNoteEditor } from '../../components/student/StudentSessionNoteEditor';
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
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { readStudentOfflineCache, saveStudentOfflineCache } from '../../lib/studentOfflineCache';
import type {
  ClassGroupDto,
  ClassSessionDto,
  ExamSummaryDto,
  PagedResult,
  StudentSessionHomeworkDto,
  TenantHolidayDto,
} from '../../lib/types';

interface StudentQrCheckInResultDto {
  sessionId: string;
  className: string;
  attendanceStatus: string;
  alreadyMarked: boolean;
}

interface StudentOnlineJoinResultDto {
  sessionId: string;
  onlineMeetingUrl: string;
  provider?: string | null;
  attendanceStatus: string;
  autoMarkedNow: boolean;
}

export function StudentSchedulePage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { user } = useAuth();
  const { toast } = useToast();
  const [searchParams] = useSearchParams();

  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';

  const [classFilter, setClassFilter] = useState<string>('');
  const [selectedSession, setSelectedSession] = useState<ClassSessionDto | null>(null);
  const [icalDialogOpen, setIcalDialogOpen] = useState(false);
  const [downloadingIcal, setDownloadingIcal] = useState(false);
  const [qrToken, setQrToken] = useState<string>(() => searchParams.get('qr') ?? '');
  const [qrResult, setQrResult] = useState<StudentQrCheckInResultDto | null>(null);
  const [joiningSessionId, setJoiningSessionId] = useState<string | null>(null);

  const qrQueryParam = searchParams.get('qr') ?? '';
  useEffect(() => {
    if (qrQueryParam) {
      setQrToken(qrQueryParam);
    }
  }, [qrQueryParam]);

  const qrCheckInMutation = useMutation({
    mutationFn: async (token: string) =>
      (await api.post<StudentQrCheckInResultDto>('/sessions/qr-check-in', { token })).data,
    onSuccess: (data) => {
      setQrResult(data);
      toast({
        tone: 'success',
        title: data.alreadyMarked
          ? isVi
            ? 'Bạn đã điểm danh buổi học này trước đó'
            : 'Attendance already recorded for this session'
          : isVi
            ? 'Điểm danh QR thành công'
            : 'QR check-in successful',
        description: `${data.className} · ${data.attendanceStatus}`,
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Điểm danh QR thất bại' : 'QR check-in failed',
        description: extractErrorMessage(err),
      });
    },
  });

  const onlineJoinMutation = useMutation({
    mutationFn: async (sessionId: string) => {
      setJoiningSessionId(sessionId);
      return (await api.post<StudentOnlineJoinResultDto>(`/sessions/${sessionId}/online-join`)).data;
    },
    onSuccess: (data) => {
      if (data.onlineMeetingUrl) {
        window.open(data.onlineMeetingUrl, '_blank', 'noopener,noreferrer');
      }
      toast({
        tone: 'success',
        title: isVi ? 'Đang mở lớp học trực tuyến' : 'Opening online classroom',
        description: data.autoMarkedNow
          ? isVi
            ? `Đã tự động điểm danh: ${data.attendanceStatus}`
            : `Attendance auto-marked: ${data.attendanceStatus}`
          : data.provider ?? undefined,
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể vào lớp trực tuyến' : 'Unable to join online session',
        description: extractErrorMessage(err),
      });
    },
    onSettled: () => {
      setJoiningSessionId(null);
    },
  });

  const classesQuery = useQuery({
    queryKey: ['student-schedule-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const sessionsQuery = useQuery({
    queryKey: ['student-schedule-sessions', classFilter],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (classFilter) params.set('classGroupId', classFilter);
      const qs = params.toString();
      return (await api.get<ClassSessionDto[]>(`/sessions${qs ? `?${qs}` : ''}`)).data;
    },
  });

  const holidaysQuery = useQuery({
    queryKey: ['student-schedule-holidays'],
    queryFn: async () => (await api.get<TenantHolidayDto[]>('/holidays')).data,
  });

  const selectedSessionHasStarted = Boolean(
    selectedSession && new Date(selectedSession.startsAt).getTime() <= Date.now()
  );

  const sessionHomeworkQuery = useQuery({
    queryKey: ['student-session-homework', selectedSession?.id],
    enabled: Boolean(selectedSession?.id && selectedSessionHasStarted),
    queryFn: async () => {
      const list = (
        await api.get<StudentSessionHomeworkDto[]>(
          `/students/me/homework?sessionId=${selectedSession!.id}&limit=1`
        )
      ).data;
      return list[0] ?? null;
    },
  });

  const examsQuery = useQuery({
    queryKey: ['student-schedule-upcoming-exams'],
    queryFn: async () => (await api.get<PagedResult<ExamSummaryDto>>('/exams?page=1&pageSize=12')).data,
  });

  const classes = classesQuery.data ?? [];

  // Save full schedule to safe offline cache when loaded (ADR-064)
  useEffect(() => {
    if (!classFilter && sessionsQuery.data && user?.id) {
      saveStudentOfflineCache(user.tenantId, user.id, 'schedule', sessionsQuery.data);
    }
  }, [classFilter, sessionsQuery.data, user?.id, user?.tenantId]);

  const offlineScheduleFallback = useMemo(() => {
    if (!sessionsQuery.isError || !user?.id) return null;
    const cached = readStudentOfflineCache<ClassSessionDto[]>(user.tenantId, user.id, 'schedule');
    if (!cached) return null;
    const filtered = classFilter
      ? cached.data.filter((s) => s.classGroupId === classFilter)
      : cached.data;
    return { savedAt: cached.savedAt, data: filtered };
  }, [sessionsQuery.isError, user?.id, user?.tenantId, classFilter]);

  const sessions = sessionsQuery.data ?? offlineScheduleFallback?.data ?? [];

  const nextSession = useMemo(() => {
    const now = Date.now();
    return [...sessions]
      .filter((s) => s.status !== 'Cancelled' && new Date(s.endsAt).getTime() > now)
      .sort((a, b) => new Date(a.startsAt).getTime() - new Date(b.startsAt).getTime())[0] ?? null;
  }, [sessions]);

  const upcomingExam = useMemo(() => {
    const now = Date.now();
    const exams = examsQuery.data?.items ?? [];
    return [...exams]
      .filter((e) => !e.endsAt || new Date(e.endsAt).getTime() > now)
      .sort((a, b) => {
        const aTime = a.startsAt ? new Date(a.startsAt).getTime() : now;
        const bTime = b.startsAt ? new Date(b.startsAt).getTime() : now;
        return aTime - bTime;
      })[0] ?? null;
  }, [examsQuery.data?.items]);

  const icalUrl = useMemo(() => {
    const base = `${window.location.origin}/api/v1/sessions/ical`;
    return classFilter ? `${base}?classGroupId=${encodeURIComponent(classFilter)}` : base;
  }, [classFilter]);

  async function handleDownloadIcal() {
    setDownloadingIcal(true);
    try {
      const qs = classFilter ? `?classGroupId=${encodeURIComponent(classFilter)}` : '';
      const response = await api.get<Blob>(`/sessions/ical${qs}`, { responseType: 'blob' });
      const url = URL.createObjectURL(response.data);
      const link = document.createElement('a');
      link.href = url;
      link.download = 'vinaexam-schedule.ics';
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(url);
      toast({ tone: 'success', title: t('studentSchedule.icalDownloaded') });
    } catch (err) {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    } finally {
      setDownloadingIcal(false);
    }
  }

  function copyIcalLink() {
    void navigator.clipboard?.writeText(icalUrl);
    toast({ tone: 'info', title: t('common.copied'), description: icalUrl });
  }

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[
              { label: t('nav.dashboard'), to: to('/student') },
              { label: t('nav.student.schedule') },
            ]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('studentPortal.modules.schedule.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {t('studentPortal.modules.schedule.description')}
          </p>
        </div>

        <Button
          variant="secondary"
          size="sm"
          leftIcon={<CalendarPlus className="h-4 w-4" />}
          onClick={() => setIcalDialogOpen(true)}
        >
          {t('studentSchedule.addToCalendar')}
        </Button>
      </div>

      {/* ADR-059: Compact QR Attendance Check-in */}
      <Card padding="sm">
        <form
          className="flex flex-col gap-3 sm:flex-row sm:items-end"
          onSubmit={(e) => {
            e.preventDefault();
            if (qrToken.trim()) {
              qrCheckInMutation.mutate(qrToken.trim());
            }
          }}
        >
          <div className="flex-1 min-w-0">
            <Input
              label={isVi ? 'Điểm danh bằng mã QR' : 'QR Check-in'}
              placeholder={isVi ? 'Dán mã QR từ giáo viên...' : 'Paste QR token from teacher...'}
              value={qrToken}
              onChange={(e) => setQrToken(e.target.value)}
            />
          </div>
          <Button
            type="submit"
            variant="primary"
            size="md"
            className="min-h-[40px] shrink-0"
            disabled={!qrToken.trim()}
            loading={qrCheckInMutation.isPending}
            leftIcon={<QrCode className="h-4 w-4" aria-hidden="true" />}
          >
            {isVi ? 'Điểm danh' : 'Check in'}
          </Button>
        </form>
        {qrResult && (
          <div className="mt-2.5 flex flex-wrap items-center gap-2 text-ds-xs">
            <Badge tone="success" icon={<CheckCircle2 className="h-3.5 w-3.5" />}>
              {qrResult.attendanceStatus}
            </Badge>
            <span className="font-medium text-fg">{qrResult.className}</span>
            {qrResult.alreadyMarked && (
              <span className="text-fg-secondary">
                ({isVi ? 'Đã ghi nhận trước đó' : 'Already marked'})
              </span>
            )}
          </div>
        )}
      </Card>

      {/* Highlights: Next Session & Upcoming Exam */}
      <StudentGoogleCalendarCard />

      <div className="grid gap-4 md:grid-cols-2">
        <Card>
          <CardHeader
            title={
              <span className="inline-flex items-center gap-2">
                <CalendarClock className="h-4 w-4 text-accent" aria-hidden="true" />
                {t('studentSchedule.nextSessionTitle')}
              </span>
            }
          />
          {sessionsQuery.isLoading ? (
            <div className="mt-3">
              <CardSkeleton rows={2} />
            </div>
          ) : nextSession ? (
            <div className="mt-3 space-y-2">
              <div className="flex flex-wrap items-center gap-1.5">
                <span className="text-ds-base font-semibold text-fg">{nextSession.className}</span>
                {nextSession.isMakeup && <Badge tone="info">{t('studentSchedule.makeupBadge')}</Badge>}
                {nextSession.hasSubstituteTeacher && (
                  <Badge tone="warning">{t('studentSchedule.substituteBadge')}</Badge>
                )}
                {nextSession.status === 'Rescheduled' && (
                  <Badge tone="warning">{t('studentSchedule.statusRescheduled')}</Badge>
                )}
              </div>
              {nextSession.topicTitle && (
                <p className="text-ds-xs text-fg-secondary">{nextSession.topicTitle}</p>
              )}
              <div className="flex flex-wrap gap-x-4 gap-y-1.5 text-ds-xs text-fg-secondary tabular-nums">
                <span className="inline-flex items-center gap-1.5">
                  <CalendarDays className="h-3.5 w-3.5" aria-hidden="true" />
                  {new Date(nextSession.startsAt).toLocaleDateString(intlLocale, {
                    weekday: 'short',
                    day: '2-digit',
                    month: '2-digit',
                    year: 'numeric',
                  })}
                </span>
                <span className="inline-flex items-center gap-1.5">
                  <Clock className="h-3.5 w-3.5" aria-hidden="true" />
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
                  <MapPin className="h-3.5 w-3.5" aria-hidden="true" />
                  {nextSession.classroomName}
                </span>
                {nextSession.teacherName && (
                  <span className="inline-flex items-center gap-1.5">
                    <User className="h-3.5 w-3.5" aria-hidden="true" />
                    {nextSession.teacherName}
                  </span>
                )}
              </div>
              <div className="pt-1">
                <Button
                  variant="secondary"
                  size="sm"
                  loading={joiningSessionId === nextSession.id}
                  leftIcon={<Video className="h-4 w-4" aria-hidden="true" />}
                  rightIcon={<ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />}
                  onClick={() => onlineJoinMutation.mutate(nextSession.id)}
                >
                  {isVi ? 'Vào lớp trực tuyến' : 'Join online'}
                </Button>
              </div>
            </div>
          ) : (
            <p className="mt-3 text-ds-sm text-fg-secondary">{t('studentSchedule.noUpcomingSession')}</p>
          )}
        </Card>

        <Card>
          <CardHeader
            title={
              <span className="inline-flex items-center gap-2">
                <ClipboardCheck className="h-4 w-4 text-accent" aria-hidden="true" />
                {t('studentSchedule.upcomingExamTitle')}
              </span>
            }
            action={
              <Link
                to={to('/student/exams')}
                className="inline-flex items-center gap-1 text-ds-xs font-medium text-accent hover:underline"
              >
                {t('common.viewAll')}
                <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
              </Link>
            }
          />
          {examsQuery.isLoading ? (
            <div className="mt-3">
              <CardSkeleton rows={2} />
            </div>
          ) : upcomingExam ? (
            <div className="mt-3 space-y-2">
              <div className="flex flex-wrap items-center gap-2">
                <Badge tone="info">{upcomingExam.subjectName}</Badge>
                <span className="text-ds-base font-semibold text-fg">{upcomingExam.title}</span>
              </div>
              <div className="flex flex-wrap gap-x-4 gap-y-1 text-ds-xs text-fg-secondary tabular-nums">
                <span className="inline-flex items-center gap-1.5">
                  <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                  {upcomingExam.durationMinutes} {t('dashboard.student.minutes')}
                </span>
                {upcomingExam.startsAt && (
                  <span>
                    {t('studentSchedule.examOpensAt')}:{' '}
                    {new Date(upcomingExam.startsAt).toLocaleString(intlLocale)}
                  </span>
                )}
                {upcomingExam.endsAt && (
                  <span>
                    {t('studentSchedule.examClosesAt')}:{' '}
                    {new Date(upcomingExam.endsAt).toLocaleString(intlLocale)}
                  </span>
                )}
              </div>
            </div>
          ) : (
            <p className="mt-3 text-ds-sm text-fg-secondary">{t('studentSchedule.noUpcomingExam')}</p>
          )}
        </Card>
      </div>

      {/* Class Filter Chips */}
      {classes.length > 0 && (
        <div className="flex flex-wrap items-center gap-1.5">
          <Chip
            label={t('studentSchedule.allClasses')}
            selected={classFilter === ''}
            onClick={() => setClassFilter('')}
          />
          {classes.map((cls) => (
            <Chip
              key={cls.id}
              label={`${cls.name} (${cls.code})`}
              selected={classFilter === cls.id}
              onClick={() => setClassFilter(cls.id)}
            />
          ))}
        </div>
      )}

      {/* Calendar View */}
      {offlineScheduleFallback && (
        <div
          role="status"
          className="flex items-center gap-2 rounded-control border border-warning/30 bg-warning/10 px-3.5 py-2.5 text-ds-xs text-fg"
        >
          <WifiOff className="h-4 w-4 text-warning shrink-0" aria-hidden="true" />
          <span>
            {t('studentPwa.offlineScheduleBanner', {
              time: new Date(offlineScheduleFallback.savedAt).toLocaleString(intlLocale),
            })}
          </span>
        </div>
      )}

      {sessionsQuery.isError && !offlineScheduleFallback ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(sessionsQuery.error)}
          onRetry={() => void sessionsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : sessionsQuery.isLoading ? (
        <CardSkeleton rows={6} />
      ) : classes.length === 0 && sessions.length === 0 ? (
        <Card>
          <EmptyState
            icon={<CalendarDays className="h-5 w-5" />}
            title={t('studentSchedule.emptyTitle')}
            description={t('studentSchedule.emptyDescription')}
            action={
              <Link to={to('/student')}>
                <Button variant="secondary" size="sm">
                  {t('studentSchedule.joinClassAction')}
                </Button>
              </Link>
            }
          />
        </Card>
      ) : (
        <ScheduleCalendar
          sessions={sessions}
          holidays={holidaysQuery.data}
          onSessionClick={(s) => setSelectedSession(s)}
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
            <div className="flex flex-wrap gap-1.5">
              {selectedSession.status === 'Cancelled' && (
                <Badge tone="danger">{t('studentSchedule.statusCancelled')}</Badge>
              )}
              {selectedSession.status === 'Rescheduled' && (
                <Badge tone="warning">{t('studentSchedule.statusRescheduled')}</Badge>
              )}
              {selectedSession.status === 'Completed' && (
                <Badge tone="success">{t('studentSchedule.statusCompleted')}</Badge>
              )}
              {selectedSession.isMakeup && <Badge tone="info">{t('studentSchedule.makeupBadge')}</Badge>}
              {selectedSession.hasSubstituteTeacher && (
                <Badge tone="warning">{t('studentSchedule.substituteBadge')}</Badge>
              )}
            </div>

            <dl className="space-y-2 text-ds-xs">
              <div className="flex justify-between gap-2">
                <dt className="text-fg-secondary">{t('studentSchedule.dateLabel')}</dt>
                <dd className="font-medium text-fg tabular-nums">
                  {new Date(selectedSession.startsAt).toLocaleDateString(intlLocale, {
                    weekday: 'long',
                    day: '2-digit',
                    month: '2-digit',
                    year: 'numeric',
                  })}
                </dd>
              </div>
              <div className="flex justify-between gap-2">
                <dt className="text-fg-secondary">{t('studentSchedule.timeLabel')}</dt>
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
                <dt className="text-fg-secondary">{t('studentSchedule.roomLabel')}</dt>
                <dd className="font-medium text-fg">{selectedSession.classroomName}</dd>
              </div>
              {selectedSession.teacherName && (
                <div className="flex justify-between gap-2">
                  <dt className="text-fg-secondary">{t('studentSchedule.teacherLabel')}</dt>
                  <dd className="font-medium text-fg">{selectedSession.teacherName}</dd>
                </div>
              )}
              {selectedSession.cancelReason && (
                <div className="rounded-control border border-danger/30 bg-danger-bg/40 p-2.5 text-danger">
                  <span className="font-semibold">{t('studentSchedule.reasonLabel')}: </span>
                  {selectedSession.cancelReason}
                </div>
              )}
            </dl>

            {selectedSessionHasStarted && selectedSession.status !== 'Cancelled' && (
              <div className="space-y-2.5 border-t border-border-subtle pt-3">
                {sessionHomeworkQuery.isLoading ? (
                  <CardSkeleton rows={2} />
                ) : sessionHomeworkQuery.data ? (
                  <>
                    <div className="rounded-control border border-border-subtle bg-surface/50 p-3 space-y-1">
                      <div className="text-ds-xs font-semibold text-fg">
                        {t('studentSchedule.lessonContentTitle')}
                      </div>
                      <div className="text-ds-xs font-medium text-accent">
                        {sessionHomeworkQuery.data.topicTaught}
                      </div>
                      <p className="text-ds-xs text-fg-secondary whitespace-pre-wrap">
                        {sessionHomeworkQuery.data.lessonSummary}
                      </p>
                    </div>
                    {sessionHomeworkQuery.data.homeworkAssigned && (
                      <div className="rounded-control border border-accent/30 bg-accent/5 p-3 space-y-1">
                        <div className="text-ds-xs font-semibold text-fg">
                          {t('studentSchedule.homeworkAssignedTitle')}
                        </div>
                        <p className="text-ds-xs text-fg-secondary whitespace-pre-wrap">
                          {sessionHomeworkQuery.data.homeworkAssigned}
                        </p>
                      </div>
                    )}
                  </>
                ) : (
                  <p className="text-ds-xs text-fg-secondary">{t('studentSchedule.noLogbookYet')}</p>
                )}
              </div>
            )}

            <StudentSessionNoteEditor sessionId={selectedSession.id} />

            <div className="flex flex-wrap justify-end gap-2 pt-2">
              {selectedSession.status !== 'Cancelled' && (
                <Button
                  variant="secondary"
                  size="sm"
                  loading={joiningSessionId === selectedSession.id}
                  leftIcon={<Video className="h-4 w-4" aria-hidden="true" />}
                  rightIcon={<ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />}
                  onClick={() => onlineJoinMutation.mutate(selectedSession.id)}
                >
                  {isVi ? 'Vào lớp trực tuyến' : 'Join online'}
                </Button>
              )}
              <Link to={to('/classes/workspace')}>
                <Button variant="secondary" size="sm">
                  {t('nav.student.classes')}
                </Button>
              </Link>
              <Button size="sm" onClick={() => setSelectedSession(null)}>
                {t('common.close')}
              </Button>
            </div>
          </div>
        )}
      </Dialog>

      {/* iCal Export & Subscription Guide Dialog */}
      <Dialog
        open={icalDialogOpen}
        onOpenChange={setIcalDialogOpen}
        title={t('studentSchedule.addToCalendar')}
        description={t('studentSchedule.icalDescription')}
        size="md"
      >
        <div className="space-y-4">
          <div className="flex flex-wrap gap-2">
            <Button
              variant="accent"
              size="sm"
              loading={downloadingIcal}
              leftIcon={<Download className="h-4 w-4" />}
              onClick={() => void handleDownloadIcal()}
            >
              {t('studentSchedule.downloadIcs')}
            </Button>
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Copy className="h-4 w-4" />}
              onClick={copyIcalLink}
            >
              {t('studentSchedule.copyIcalUrl')}
            </Button>
          </div>

          <div className="rounded-control border border-border bg-surface p-3 font-mono text-ds-xs text-fg-secondary break-all">
            {icalUrl}
          </div>

          <div className="space-y-2.5 text-ds-xs text-fg-secondary">
            <div>
              <h3 className="font-semibold text-fg">{t('studentSchedule.googleCalendarTitle')}</h3>
              <p className="mt-0.5">{t('studentSchedule.googleCalendarGuide')}</p>
            </div>
            <div>
              <h3 className="font-semibold text-fg">{t('studentSchedule.appleCalendarTitle')}</h3>
              <p className="mt-0.5">{t('studentSchedule.appleCalendarGuide')}</p>
            </div>
          </div>
        </div>
      </Dialog>
    </div>
  );
}
