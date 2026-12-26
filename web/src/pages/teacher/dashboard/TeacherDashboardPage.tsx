import { useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowRight,
  BookOpen,
  CalendarClock,
  CalendarDays,
  CheckCircle2,
  ChevronRight,
  ClipboardCheck,
  Clock,
  FileCheck2,
  FileWarning,
  Flag,
  GraduationCap,
  Inbox,
  MapPin,
  MessageSquareWarning,
  Radio,
  RefreshCw,
  Scale,
  Users,
} from 'lucide-react';
import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Progress,
  StatCard,
  type BadgeTone,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { useAuth } from '../../../lib/auth';
import { cn } from '../../../lib/cn';

interface TeacherDashboardSummaryDto {
  todaySessionsCount: number;
  unmarkedSessionsCount: number;
  pendingEssayGradingCount: number;
  oldestPendingEssayAt?: string | null;
  pendingAssignmentGradingCount: number;
  oldestPendingAssignmentAt?: string | null;
  pendingAppealsCount: number;
  flaggedAttemptsCount: number;
  pendingLeaveRequestsCount: number;
  openQuestionIssuesCount: number;
  activeExamsCount: number;
  upcomingExamsCount: number;
}

interface TeacherDashboardTodaySessionDto {
  sessionId: string;
  classGroupId: string;
  className: string;
  classroomName: string;
  startsAt: string;
  endsAt: string;
  topicTitle?: string | null;
  status: string;
  isMakeup: boolean;
  hasSubstituteTeacher: boolean;
  enrolledCount: number;
  markedAttendanceCount: number;
  attendanceCompleted: boolean;
}

interface TeacherDashboardUnmarkedSessionDto {
  sessionId: string;
  classGroupId: string;
  className: string;
  startsAt: string;
  endsAt: string;
  topicTitle?: string | null;
  enrolledCount: number;
}

interface TeacherDashboardExamDto {
  examId: string;
  title: string;
  subjectName: string;
  startsAt?: string | null;
  endsAt?: string | null;
  durationMinutes: number;
  activeAttemptsCount: number;
  submittedAttemptsCount: number;
  isLive: boolean;
}

interface TeacherDashboardClassSnapshotDto {
  classGroupId: string;
  code: string;
  name: string;
  courseName: string;
  activeStudentCount: number;
  recentAverageScore10?: number | null;
  attendanceRatePercent?: number | null;
  assignmentSubmissionRatePercent?: number | null;
  studentsNeedingAttentionCount: number;
}

interface TeacherDashboardDto {
  generatedAtUtc: string;
  summary: TeacherDashboardSummaryDto;
  todaySessions: TeacherDashboardTodaySessionDto[];
  unmarkedSessions: TeacherDashboardUnmarkedSessionDto[];
  liveExams: TeacherDashboardExamDto[];
  upcomingExams: TeacherDashboardExamDto[];
  classSnapshots: TeacherDashboardClassSnapshotDto[];
}

function formatTime(iso: string, locale: 'vi' | 'en'): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '-';
  return new Intl.DateTimeFormat(locale === 'vi' ? 'vi-VN' : 'en-US', {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date);
}

function formatShortDateTime(iso: string | null | undefined, locale: 'vi' | 'en'): string {
  if (!iso) return '-';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '-';
  return new Intl.DateTimeFormat(locale === 'vi' ? 'vi-VN' : 'en-US', {
    day: '2-digit',
    month: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date);
}

function formatWaitingDuration(iso: string | null | undefined, locale: 'vi' | 'en'): string | null {
  if (!iso) return null;
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return null;
  const diffMs = Date.now() - date.getTime();
  const formatted = formatShortDateTime(iso, locale);
  if (diffMs < 60_000) {
    return locale === 'vi' ? `Mới nhất (${formatted})` : `Just now (${formatted})`;
  }
  const diffHours = Math.floor(diffMs / 3_600_000);
  if (diffHours < 24) {
    const h = Math.max(1, diffHours);
    return locale === 'vi'
      ? `Chờ lâu nhất: ${h} giờ trước (${formatted})`
      : `Oldest waiting: ${h}h ago (${formatted})`;
  }
  const diffDays = Math.floor(diffHours / 24);
  return locale === 'vi'
    ? `Chờ lâu nhất: ${diffDays} ngày trước (${formatted})`
    : `Oldest waiting: ${diffDays}d ago (${formatted})`;
}

function pickOldestIso(a?: string | null, b?: string | null): string | null {
  const timeA = a ? new Date(a).getTime() : Number.NaN;
  const timeB = b ? new Date(b).getTime() : Number.NaN;
  const validA = !Number.isNaN(timeA);
  const validB = !Number.isNaN(timeB);
  if (validA && validB) return timeA <= timeB ? (a ?? null) : (b ?? null);
  if (validA) return a ?? null;
  if (validB) return b ?? null;
  return null;
}

function isSessionHappeningNow(startsAt: string, endsAt: string, status: string): boolean {
  if (status.toLowerCase() === 'cancelled') return false;
  const now = Date.now();
  const start = new Date(startsAt).getTime();
  const end = new Date(endsAt).getTime();
  return !Number.isNaN(start) && !Number.isNaN(end) && now >= start && now <= end;
}

function getSessionStatusMeta(
  status: string,
  locale: 'vi' | 'en'
): { label: string; tone: BadgeTone } | null {
  const normalized = status.trim().toLowerCase();
  if (normalized === 'cancelled' || normalized === 'canceled') {
    return { label: locale === 'vi' ? 'Đã hủy' : 'Cancelled', tone: 'danger' };
  }
  if (normalized === 'rescheduled') {
    return { label: locale === 'vi' ? 'Đổi lịch' : 'Rescheduled', tone: 'warning' };
  }
  if (normalized === 'completed') {
    return { label: locale === 'vi' ? 'Đã hoàn thành' : 'Completed', tone: 'success' };
  }
  if (normalized === 'inprogress' || normalized === 'in_progress') {
    return { label: locale === 'vi' ? 'Đang diễn ra' : 'In Progress', tone: 'info' };
  }
  return null;
}

interface ActionQueueItem {
  key: string;
  label: string;
  count: number;
  subtext?: string | null;
  href: string;
  tone: BadgeTone;
  icon: ReactNode;
}

export function TeacherDashboardPage() {
  const { user } = useAuth();
  const { locale, to } = useLocale();
  const isVi = locale === 'vi';

  const dashboardQuery = useQuery({
    queryKey: ['teacher-dashboard'],
    queryFn: async () => (await api.get<TeacherDashboardDto>('/teachers/me/dashboard')).data,
  });

  const data = dashboardQuery.data;
  const summary = data?.summary;

  const todayDateLabel = new Intl.DateTimeFormat(isVi ? 'vi-VN' : 'en-US', {
    weekday: 'long',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(new Date());

  const pendingGradingTotal =
    (summary?.pendingEssayGradingCount ?? 0) + (summary?.pendingAssignmentGradingCount ?? 0);
  const oldestPendingGradingAt = pickOldestIso(
    summary?.oldestPendingEssayAt,
    summary?.oldestPendingAssignmentAt
  );
  const oldestPendingGradingLabel = formatWaitingDuration(oldestPendingGradingAt, locale);

  const needsActionTotal =
    (summary?.pendingAppealsCount ?? 0) +
    (summary?.flaggedAttemptsCount ?? 0) +
    (summary?.pendingLeaveRequestsCount ?? 0) +
    (summary?.openQuestionIssuesCount ?? 0);

  // Use at most 1 variant="accent" button on the entire screen:
  // prioritize the first non-cancelled unmarked session today.
  const primaryUnmarkedTodaySessionId =
    data?.todaySessions.find(
      (s) => !s.attendanceCompleted && s.status.trim().toLowerCase() !== 'cancelled'
    )?.sessionId ?? null;

  const actionQueueItems: ActionQueueItem[] = summary
    ? [
        {
          key: 'essays',
          label: isVi ? 'Bài tự luận chờ chấm' : 'Pending Essay Grading',
          count: summary.pendingEssayGradingCount,
          subtext:
            summary.pendingEssayGradingCount > 0
              ? formatWaitingDuration(summary.oldestPendingEssayAt, locale)
              : isVi
                ? 'Không có bài chờ'
                : 'No essays waiting',
          href: to('/teacher/grading'),
          tone: summary.pendingEssayGradingCount > 0 ? 'warning' : 'neutral',
          icon: <FileCheck2 className="h-4 w-4" aria-hidden="true" />,
        },
        {
          key: 'assignments',
          label: isVi ? 'Bài tập lớp chờ chấm' : 'Pending Assignment Grading',
          count: summary.pendingAssignmentGradingCount,
          subtext:
            summary.pendingAssignmentGradingCount > 0
              ? formatWaitingDuration(summary.oldestPendingAssignmentAt, locale)
              : isVi
                ? 'Không có bài nộp chờ'
                : 'No submissions waiting',
          href: to('/classes/workspace'),
          tone: summary.pendingAssignmentGradingCount > 0 ? 'warning' : 'neutral',
          icon: <BookOpen className="h-4 w-4" aria-hidden="true" />,
        },
        {
          key: 'appeals',
          label: isVi ? 'Yêu cầu phúc khảo' : 'Grade Appeals',
          count: summary.pendingAppealsCount,
          subtext:
            summary.pendingAppealsCount > 0
              ? isVi
                ? 'Cần xem xét và phản hồi'
                : 'Needs review and response'
              : isVi
                ? 'Không có phúc khảo mới'
                : 'No pending appeals',
          href: to('/teacher/grading'),
          tone: summary.pendingAppealsCount > 0 ? 'danger' : 'neutral',
          icon: <Scale className="h-4 w-4" aria-hidden="true" />,
        },
        {
          key: 'flagged',
          label: isVi ? 'Bài thi bị gắn cờ' : 'Flagged Attempts',
          count: summary.flaggedAttemptsCount,
          subtext:
            summary.flaggedAttemptsCount > 0
              ? isVi
                ? 'Cần kiểm tra giám sát thi'
                : 'Needs proctoring review'
              : isVi
                ? 'Không có cảnh báo bất thường'
                : 'No flagged attempts',
          href: to('/teacher/grading'),
          tone: summary.flaggedAttemptsCount > 0 ? 'danger' : 'neutral',
          icon: <Flag className="h-4 w-4" aria-hidden="true" />,
        },
        {
          key: 'leaves',
          label: isVi ? 'Đơn xin nghỉ phép' : 'Pending Leave Requests',
          count: summary.pendingLeaveRequestsCount,
          subtext:
            summary.pendingLeaveRequestsCount > 0
              ? isVi
                ? 'Chờ duyệt từ học viên / phụ huynh'
                : 'Awaiting approval'
              : isVi
                ? 'Đã xử lý hết đơn nghỉ'
                : 'All leave requests handled',
          href: to('/teacher/communications'),
          tone: summary.pendingLeaveRequestsCount > 0 ? 'info' : 'neutral',
          icon: <MessageSquareWarning className="h-4 w-4" aria-hidden="true" />,
        },
        {
          key: 'issues',
          label: isVi ? 'Báo lỗi câu hỏi mở' : 'Open Question Issues',
          count: summary.openQuestionIssuesCount,
          subtext:
            summary.openQuestionIssuesCount > 0
              ? isVi
                ? 'Cần kiểm tra ngân hàng câu hỏi'
                : 'Needs question bank review'
              : isVi
                ? 'Không có báo lỗi mở'
                : 'No open issues',
          href: to('/teacher/questions'),
          tone: summary.openQuestionIssuesCount > 0 ? 'warning' : 'neutral',
          icon: <FileWarning className="h-4 w-4" aria-hidden="true" />,
        },
      ]
    : [];

  return (
    <div className="space-y-6">
      {/* Page Header */}
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div className="min-w-0">
          <p className="text-ds-xs font-medium uppercase tracking-wide text-fg-secondary">
            {todayDateLabel}
          </p>
          <h1 className="mt-0.5 text-ds-xl font-semibold text-fg">
            {isVi
              ? `Xin chào${user?.fullName ? `, ${user.fullName}` : ''}`
              : `Good day${user?.fullName ? `, ${user.fullName}` : ''}`}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isVi
              ? 'Bảng điều phối giảng dạy hôm nay: lịch dạy, điểm danh, chấm bài và kỳ thi.'
              : "Today's teaching operations: schedule, attendance, grading queue, and live exams."}
            {data?.generatedAtUtc && (
              <span className="ml-2 inline-block text-ds-xs text-fg-secondary">
                · {isVi ? 'Cập nhật lúc' : 'Updated at'} {formatTime(data.generatedAtUtc, locale)}
              </span>
            )}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="secondary"
            size="sm"
            loading={dashboardQuery.isFetching && !dashboardQuery.isLoading}
            leftIcon={<RefreshCw className="h-3.5 w-3.5" aria-hidden="true" />}
            onClick={() => void dashboardQuery.refetch()}
          >
            {isVi ? 'Làm mới' : 'Refresh'}
          </Button>
          <Link to={to('/teacher/schedule')}>
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<CalendarDays className="h-3.5 w-3.5" aria-hidden="true" />}
            >
              {isVi ? 'Lịch dạy' : 'Schedule'}
            </Button>
          </Link>
          <Link to={to('/teacher/exams')}>
            <Button
              variant={primaryUnmarkedTodaySessionId ? 'secondary' : 'accent'}
              size="sm"
              leftIcon={<ClipboardCheck className="h-3.5 w-3.5" aria-hidden="true" />}
            >
              {isVi ? 'Quản lý kỳ thi' : 'Exam Manager'}
            </Button>
          </Link>
        </div>
      </div>

      {/* Error / Loading / Content */}
      {dashboardQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải bảng điều khiển hôm nay' : 'Could not load today dashboard'}
          description={extractErrorMessage(dashboardQuery.error)}
          onRetry={() => void dashboardQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : dashboardQuery.isLoading || !data || !summary ? (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            {Array.from({ length: 4 }).map((_, i) => (
              <CardSkeleton key={i} rows={1} />
            ))}
          </div>
          <div className="grid gap-6 lg:grid-cols-12">
            <div className="space-y-6 lg:col-span-7 xl:col-span-8">
              <CardSkeleton rows={4} />
              <CardSkeleton rows={3} />
            </div>
            <div className="lg:col-span-5 xl:col-span-4">
              <CardSkeleton rows={6} />
            </div>
          </div>
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
            {Array.from({ length: 3 }).map((_, i) => (
              <CardSkeleton key={i} rows={3} />
            ))}
          </div>
        </div>
      ) : (
        <>
          {/* 1. Operational KPI Strip */}
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <StatCard
              label={isVi ? 'Buổi dạy hôm nay' : "Today's Sessions"}
              value={summary.todaySessionsCount}
              tone={summary.unmarkedSessionsCount > 0 ? 'warning' : 'default'}
              icon={<CalendarClock className="h-4 w-4" aria-hidden="true" />}
              hint={
                summary.unmarkedSessionsCount > 0
                  ? isVi
                    ? `${summary.unmarkedSessionsCount} buổi chưa điểm danh`
                    : `${summary.unmarkedSessionsCount} unmarked attendance`
                  : summary.todaySessionsCount > 0
                    ? isVi
                      ? 'Đã điểm danh đầy đủ'
                      : 'All attendance marked'
                    : isVi
                      ? 'Không có buổi dạy hôm nay'
                      : 'No classes scheduled today'
              }
            />

            <StatCard
              label={isVi ? 'Bài chờ chấm' : 'Pending Grading'}
              value={pendingGradingTotal}
              tone={pendingGradingTotal > 0 ? 'warning' : 'success'}
              icon={<FileCheck2 className="h-4 w-4" aria-hidden="true" />}
              hint={
                pendingGradingTotal > 0
                  ? oldestPendingGradingLabel ??
                    (isVi
                      ? `${summary.pendingEssayGradingCount} tự luận · ${summary.pendingAssignmentGradingCount} bài tập`
                      : `${summary.pendingEssayGradingCount} essays · ${summary.pendingAssignmentGradingCount} assignments`)
                  : isVi
                    ? 'Không có bài nào chờ chấm'
                    : 'All grading caught up'
              }
            />

            <StatCard
              label={isVi ? 'Cần xử lý' : 'Needs Action'}
              value={needsActionTotal}
              tone={
                summary.flaggedAttemptsCount > 0 || summary.pendingAppealsCount > 0
                  ? 'danger'
                  : needsActionTotal > 0
                    ? 'warning'
                    : 'success'
              }
              icon={<AlertTriangle className="h-4 w-4" aria-hidden="true" />}
              hint={
                needsActionTotal > 0
                  ? isVi
                    ? `${summary.pendingAppealsCount} phúc khảo · ${summary.flaggedAttemptsCount} gắn cờ · ${summary.pendingLeaveRequestsCount} nghỉ phép · ${summary.openQuestionIssuesCount} lỗi câu hỏi`
                    : `${summary.pendingAppealsCount} appeals · ${summary.flaggedAttemptsCount} flagged · ${summary.pendingLeaveRequestsCount} leaves · ${summary.openQuestionIssuesCount} issues`
                  : isVi
                    ? 'Mọi hàng đợi đều ổn định'
                    : 'All action queues clear'
              }
            />

            <StatCard
              label={isVi ? 'Kỳ thi đang / sắp diễn ra' : 'Active / Upcoming Exams'}
              value={`${summary.activeExamsCount} / ${summary.upcomingExamsCount}`}
              tone={summary.activeExamsCount > 0 ? 'info' : 'default'}
              icon={<Radio className="h-4 w-4" aria-hidden="true" />}
              hint={
                isVi
                  ? `${summary.activeExamsCount} đang diễn ra · ${summary.upcomingExamsCount} trong 7 ngày tới`
                  : `${summary.activeExamsCount} live now · ${summary.upcomingExamsCount} in next 7 days`
              }
            />
          </div>

          {/* 3. Unmarked Past Sessions Alert Panel */}
          {data.unmarkedSessions.length > 0 && (
            <Card
              padding="md"
              className="border-warning/40 bg-warning-bg/25"
              role="region"
              aria-label={isVi ? 'Buổi học quá hạn chưa điểm danh' : 'Unmarked past sessions'}
            >
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="flex items-start gap-2.5 min-w-0">
                  <AlertTriangle
                    className="mt-0.5 h-5 w-5 shrink-0 text-warning"
                    aria-hidden="true"
                  />
                  <div className="min-w-0">
                    <h2 className="text-ds-base font-semibold text-fg">
                      {isVi
                        ? `${data.unmarkedSessions.length} buổi học trước đây chưa điểm danh`
                        : `${data.unmarkedSessions.length} past ${data.unmarkedSessions.length === 1 ? 'session' : 'sessions'} missing attendance`}
                    </h2>
                    <p className="mt-0.5 text-ds-xs text-fg-secondary">
                      {isVi
                        ? 'Hoàn tất điểm danh sớm để đồng bộ báo cáo chuyên cần và thông báo phụ huynh.'
                        : 'Complete attendance promptly to keep attendance records and parent notifications accurate.'}
                    </p>
                  </div>
                </div>
                <Link
                  to={to('/teacher/attendance')}
                  className="inline-flex items-center gap-1 text-ds-xs font-medium text-warning hover:underline shrink-0"
                >
                  {isVi ? 'Mở trang điểm danh' : 'Open Attendance'}
                  <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                </Link>
              </div>

              <div className="mt-4 divide-y divide-border-subtle rounded-control border border-border bg-bg">
                {data.unmarkedSessions.map((session) => (
                  <div
                    key={session.sessionId}
                    className="flex flex-wrap items-center justify-between gap-3 px-4 py-3"
                  >
                    <div className="min-w-0 flex-1">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="text-ds-sm font-medium text-fg truncate">
                          {session.className}
                        </span>
                        <Badge tone="warning">
                          {formatShortDateTime(session.startsAt, locale)} –{' '}
                          {formatTime(session.endsAt, locale)}
                        </Badge>
                      </div>
                      <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-ds-xs text-fg-secondary">
                        {session.topicTitle && <span className="truncate">{session.topicTitle}</span>}
                        <span className="inline-flex items-center gap-1">
                          <Users className="h-3.5 w-3.5" aria-hidden="true" />
                          {isVi
                            ? `${session.enrolledCount} học viên`
                            : `${session.enrolledCount} students`}
                        </span>
                      </div>
                    </div>

                    <Link to={to(`/teacher/attendance?sessionId=${session.sessionId}`)}>
                      <Button variant="secondary" size="sm">
                        {isVi ? 'Điểm danh ngay' : 'Take Attendance'}
                      </Button>
                    </Link>
                  </div>
                ))}
              </div>
            </Card>
          )}

          {/* Main Operational Grid */}
          <div className="grid gap-6 lg:grid-cols-12">
            {/* Left / Primary Column */}
            <div className="space-y-6 lg:col-span-7 xl:col-span-8">
              {/* 2. Today's Schedule & Attendance */}
              <Card>
                <CardHeader
                  title={
                    <span className="inline-flex items-center gap-2">
                      <span>{isVi ? 'Lịch dạy & Điểm danh hôm nay' : "Today's Schedule & Attendance"}</span>
                      <Badge tone="neutral">{data.todaySessions.length}</Badge>
                    </span>
                  }
                  description={
                    isVi
                      ? 'Theo dõi tiến độ điểm danh từng buổi dạy trong ngày.'
                      : 'Track session status and mark attendance for each class today.'
                  }
                  action={
                    <Link
                      to={to('/teacher/schedule')}
                      className="inline-flex items-center gap-1 text-ds-xs font-medium text-info hover:underline"
                    >
                      {isVi ? 'Xem toàn bộ lịch' : 'Full Schedule'}
                      <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                    </Link>
                  }
                />

                <div className="mt-4">
                  {data.todaySessions.length === 0 ? (
                    <EmptyState
                      icon={<CalendarDays className="h-5 w-5" aria-hidden="true" />}
                      title={isVi ? 'Hôm nay không có buổi dạy nào' : 'No sessions scheduled today'}
                      description={
                        isVi
                          ? 'Bạn có thể kiểm tra lịch dạy các ngày tới hoặc xử lý hàng đợi chấm bài.'
                          : 'Check your upcoming weekly schedule or catch up on your grading queue.'
                      }
                      action={
                        <Link to={to('/teacher/schedule')}>
                          <Button variant="secondary" size="sm">
                            {isVi ? 'Xem lịch dạy' : 'Open Schedule'}
                          </Button>
                        </Link>
                      }
                    />
                  ) : (
                    <div className="divide-y divide-border-subtle">
                      {data.todaySessions.map((session) => {
                        const statusMeta = getSessionStatusMeta(session.status, locale);
                        const isCancelled = session.status.trim().toLowerCase() === 'cancelled';
                        const isHappening = isSessionHappeningNow(
                          session.startsAt,
                          session.endsAt,
                          session.status
                        );
                        const isPrimaryCta = session.sessionId === primaryUnmarkedTodaySessionId;
                        const attendancePct =
                          session.enrolledCount > 0
                            ? Math.round((session.markedAttendanceCount / session.enrolledCount) * 100)
                            : 0;

                        return (
                          <div
                            key={session.sessionId}
                            className="flex flex-col gap-3 py-4 first:pt-0 last:pb-0 sm:flex-row sm:items-center sm:justify-between"
                          >
                            <div className="min-w-0 flex-1 space-y-2">
                              <div className="flex flex-wrap items-center gap-2">
                                <span className="inline-flex items-center gap-1 text-ds-xs font-semibold tabular-nums text-fg">
                                  <Clock className="h-3.5 w-3.5 text-fg-secondary" aria-hidden="true" />
                                  {formatTime(session.startsAt, locale)} –{' '}
                                  {formatTime(session.endsAt, locale)}
                                </span>

                                {isHappening && (
                                  <Badge tone="info">
                                    <span
                                      className="h-1.5 w-1.5 rounded-full bg-info animate-pulse"
                                      aria-hidden="true"
                                    />
                                    {isVi ? 'Đang diễn ra' : 'Now'}
                                  </Badge>
                                )}

                                {statusMeta && (
                                  <Badge tone={statusMeta.tone}>{statusMeta.label}</Badge>
                                )}

                                {session.isMakeup && (
                                  <Badge tone="info">{isVi ? 'Học bù' : 'Makeup'}</Badge>
                                )}

                                {session.hasSubstituteTeacher && (
                                  <Badge tone="warning">{isVi ? 'Dạy thay' : 'Substitute'}</Badge>
                                )}
                              </div>

                              <div className="min-w-0">
                                <p className="text-ds-sm font-semibold text-fg truncate">
                                  {session.className}
                                </p>
                                <div className="mt-0.5 flex flex-wrap items-center gap-x-3 gap-y-1 text-ds-xs text-fg-secondary">
                                  <span className="inline-flex items-center gap-1">
                                    <MapPin className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                                    {session.classroomName}
                                  </span>
                                  {session.topicTitle && (
                                    <span className="truncate">{session.topicTitle}</span>
                                  )}
                                </div>
                              </div>

                              {!isCancelled && (
                                <div className="max-w-xs space-y-1">
                                  <div className="flex items-center justify-between text-ds-xs text-fg-secondary">
                                    <span className="inline-flex items-center gap-1">
                                      {session.attendanceCompleted ? (
                                        <CheckCircle2
                                          className="h-3.5 w-3.5 text-success"
                                          aria-hidden="true"
                                        />
                                      ) : (
                                        <Users className="h-3.5 w-3.5" aria-hidden="true" />
                                      )}
                                      {isVi ? 'Điểm danh' : 'Attendance'}
                                    </span>
                                    <span className="font-medium tabular-nums text-fg">
                                      {session.markedAttendanceCount}/{session.enrolledCount} (
                                      {attendancePct}%)
                                    </span>
                                  </div>
                                  <Progress
                                    value={session.markedAttendanceCount}
                                    max={Math.max(1, session.enrolledCount)}
                                    tone={session.attendanceCompleted ? 'success' : 'accent'}
                                  />
                                </div>
                              )}
                            </div>

                            {!isCancelled && (
                              <div className="shrink-0">
                                <Link to={to(`/teacher/attendance?sessionId=${session.sessionId}`)}>
                                  <Button
                                    variant={isPrimaryCta ? 'accent' : 'secondary'}
                                    size="sm"
                                    className="w-full sm:w-auto"
                                  >
                                    {session.attendanceCompleted
                                      ? isVi
                                        ? 'Xem điểm danh'
                                        : 'View Attendance'
                                      : isVi
                                        ? 'Điểm danh'
                                        : 'Take Attendance'}
                                  </Button>
                                </Link>
                              </div>
                            )}
                          </div>
                        );
                      })}
                    </div>
                  )}
                </div>
              </Card>

              {/* 5. Live & Upcoming Exams */}
              <Card>
                <CardHeader
                  title={
                    <span className="inline-flex items-center gap-2">
                      <span>{isVi ? 'Kỳ thi trực tiếp & Sắp tới' : 'Live & Upcoming Exams'}</span>
                      {data.liveExams.length > 0 && (
                        <Badge tone="danger">
                          <span
                            className="h-1.5 w-1.5 rounded-full bg-danger animate-pulse"
                            aria-hidden="true"
                          />
                          {data.liveExams.length} {isVi ? 'đang mở' : 'live'}
                        </Badge>
                      )}
                    </span>
                  }
                  description={
                    isVi
                      ? 'Giám sát kỳ thi đang diễn ra và lịch thi trong 7 ngày tới.'
                      : 'Monitor active exam sessions and review exams scheduled in the next 7 days.'
                  }
                  action={
                    <Link
                      to={to('/teacher/exams')}
                      className="inline-flex items-center gap-1 text-ds-xs font-medium text-info hover:underline"
                    >
                      {isVi ? 'Quản lý kỳ thi' : 'All Exams'}
                      <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                    </Link>
                  }
                />

                <div className="mt-4 space-y-5">
                  {data.liveExams.length === 0 && data.upcomingExams.length === 0 ? (
                    <EmptyState
                      icon={<ClipboardCheck className="h-5 w-5" aria-hidden="true" />}
                      title={
                        isVi
                          ? 'Không có kỳ thi đang diễn ra hoặc sắp tới'
                          : 'No live or upcoming exams'
                      }
                      description={
                        isVi
                          ? 'Chưa có kỳ thi nào được lên lịch trong 7 ngày tới.'
                          : 'No exams are currently active or scheduled within the next 7 days.'
                      }
                      action={
                        <Link to={to('/teacher/exams')}>
                          <Button variant="secondary" size="sm">
                            {isVi ? 'Mở quản lý kỳ thi' : 'Open Exam Manager'}
                          </Button>
                        </Link>
                      }
                    />
                  ) : (
                    <>
                      {/* Live Exams */}
                      {data.liveExams.length > 0 && (
                        <div className="space-y-2.5">
                          <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                            {isVi ? 'Đang diễn ra' : 'Live Now'}
                          </h3>
                          <div className="space-y-2.5">
                            {data.liveExams.map((exam) => (
                              <div
                                key={exam.examId}
                                className="flex flex-col gap-3 rounded-control border border-danger/30 bg-danger-bg/20 p-3.5 sm:flex-row sm:items-center sm:justify-between"
                              >
                                <div className="min-w-0 space-y-1">
                                  <div className="flex flex-wrap items-center gap-2">
                                    <Badge tone="danger">
                                      <span
                                        className="h-1.5 w-1.5 rounded-full bg-danger animate-pulse"
                                        aria-hidden="true"
                                      />
                                      LIVE
                                    </Badge>
                                    <span className="text-ds-sm font-semibold text-fg truncate">
                                      {exam.title}
                                    </span>
                                  </div>
                                  <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-ds-xs text-fg-secondary">
                                    <span>{exam.subjectName}</span>
                                    <span>·</span>
                                    <span className="tabular-nums">
                                      {exam.durationMinutes} {isVi ? 'phút' : 'min'}
                                    </span>
                                    {exam.endsAt && (
                                      <>
                                        <span>·</span>
                                        <span>
                                          {isVi ? 'Kết thúc' : 'Ends'}{' '}
                                          {formatShortDateTime(exam.endsAt, locale)}
                                        </span>
                                      </>
                                    )}
                                  </div>
                                  <div className="flex flex-wrap items-center gap-3 text-ds-xs">
                                    <span className="font-medium text-fg tabular-nums">
                                      {exam.activeAttemptsCount}{' '}
                                      {isVi ? 'đang làm bài' : 'in progress'}
                                    </span>
                                    <span className="text-fg-secondary tabular-nums">
                                      {exam.submittedAttemptsCount}{' '}
                                      {isVi ? 'đã nộp' : 'submitted'}
                                    </span>
                                  </div>
                                </div>

                                <Link to={to('/teacher/exams')} className="shrink-0">
                                  <Button variant="secondary" size="sm" className="w-full sm:w-auto">
                                    {isVi ? 'Giám sát trực tiếp' : 'Live Monitor'}
                                  </Button>
                                </Link>
                              </div>
                            ))}
                          </div>
                        </div>
                      )}

                      {/* Upcoming Exams */}
                      {data.upcomingExams.length > 0 && (
                        <div className="space-y-2.5">
                          <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                            {isVi ? 'Sắp diễn ra (7 ngày tới)' : 'Upcoming (Next 7 Days)'}
                          </h3>
                          <div className="divide-y divide-border-subtle rounded-control border border-border">
                            {data.upcomingExams.map((exam) => (
                              <Link
                                key={exam.examId}
                                to={to('/teacher/exams')}
                                className="flex flex-wrap items-center justify-between gap-3 px-4 py-3 transition-colors hover:bg-surface"
                              >
                                <div className="min-w-0 flex-1">
                                  <p className="text-ds-sm font-medium text-fg truncate">
                                    {exam.title}
                                  </p>
                                  <div className="mt-0.5 flex flex-wrap items-center gap-x-2.5 gap-y-1 text-ds-xs text-fg-secondary">
                                    <span>{exam.subjectName}</span>
                                    <span>·</span>
                                    <span className="inline-flex items-center gap-1 tabular-nums">
                                      <Clock className="h-3 w-3" aria-hidden="true" />
                                      {exam.durationMinutes} {isVi ? 'phút' : 'min'}
                                    </span>
                                  </div>
                                </div>

                                <div className="flex items-center gap-2 shrink-0">
                                  <Badge tone="neutral">
                                    {formatShortDateTime(exam.startsAt, locale)}
                                  </Badge>
                                  <ChevronRight
                                    className="h-4 w-4 text-fg-secondary"
                                    aria-hidden="true"
                                  />
                                </div>
                              </Link>
                            ))}
                          </div>
                        </div>
                      )}
                    </>
                  )}
                </div>
              </Card>
            </div>

            {/* Right / Secondary Column: 4. Action Queue */}
            <div className="lg:col-span-5 xl:col-span-4">
              <Card>
                <CardHeader
                  title={isVi ? 'Hàng đợi cần xử lý' : 'Action Queue'}
                  description={
                    pendingGradingTotal + needsActionTotal > 0
                      ? isVi
                        ? `${pendingGradingTotal + needsActionTotal} mục đang chờ bạn xử lý.`
                        : `${pendingGradingTotal + needsActionTotal} items awaiting your attention.`
                      : isVi
                        ? 'Tất cả hàng đợi đều đã được xử lý.'
                        : 'Everything is caught up right now.'
                  }
                />

                <div className="mt-4 divide-y divide-border-subtle">
                  {actionQueueItems.map((item) => (
                    <Link
                      key={item.key}
                      to={item.href}
                      className="group flex items-center justify-between gap-3 py-3 first:pt-0 last:pb-0 transition-colors"
                    >
                      <div className="flex items-start gap-3 min-w-0">
                        <span
                          className={cn(
                            'mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-control border',
                            item.count > 0
                              ? item.tone === 'danger'
                                ? 'border-danger/30 bg-danger-bg text-danger'
                                : item.tone === 'warning'
                                  ? 'border-warning/30 bg-warning-bg text-warning'
                                  : 'border-info/30 bg-info-bg text-info'
                              : 'border-border-subtle bg-surface text-fg-secondary'
                          )}
                        >
                          {item.icon}
                        </span>
                        <div className="min-w-0">
                          <p className="text-ds-sm font-medium text-fg group-hover:text-accent transition-colors truncate">
                            {item.label}
                          </p>
                          {item.subtext && (
                            <p className="mt-0.5 text-ds-xs text-fg-secondary truncate">
                              {item.subtext}
                            </p>
                          )}
                        </div>
                      </div>

                      <div className="flex items-center gap-2 shrink-0">
                        <Badge tone={item.count > 0 ? item.tone : 'neutral'} className="tabular-nums">
                          {item.count}
                        </Badge>
                        <ChevronRight
                          className="h-4 w-4 text-fg-secondary group-hover:text-fg transition-colors"
                          aria-hidden="true"
                        />
                      </div>
                    </Link>
                  ))}
                </div>
              </Card>
            </div>
          </div>

          {/* 6. Class Snapshots */}
          <section aria-label={isVi ? 'Tổng quan lớp học' : 'Class Snapshots'} className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <h2 className="text-ds-lg font-semibold text-fg">
                  {isVi ? 'Tổng quan các lớp phụ trách' : 'Class Snapshots'}
                </h2>
                <p className="text-ds-sm text-fg-secondary">
                  {isVi
                    ? 'Sĩ số, điểm trung bình gần đây, tỷ lệ chuyên cần và nộp bài của từng lớp.'
                    : 'Active roster, recent average score, attendance, and submission rates per class.'}
                </p>
              </div>
              <Link
                to={to('/classes/workspace')}
                className="inline-flex items-center gap-1 text-ds-xs font-medium text-info hover:underline"
              >
                {isVi ? 'Mở không gian lớp học' : 'Open Class Workspace'}
                <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
              </Link>
            </div>

            {data.classSnapshots.length === 0 ? (
              <EmptyState
                icon={<Inbox className="h-5 w-5" aria-hidden="true" />}
                title={isVi ? 'Chưa có lớp học nào được phân công' : 'No assigned classes yet'}
                description={
                  isVi
                    ? 'Khi bạn được phân công giảng dạy lớp học, thống kê nhanh sẽ xuất hiện tại đây.'
                    : 'Once classes are assigned to you, live class health snapshots will appear here.'
                }
                action={
                  <Link to={to('/classes/workspace')}>
                    <Button variant="secondary" size="sm">
                      {isVi ? 'Đi tới lớp học' : 'Go to Classes'}
                    </Button>
                  </Link>
                }
              />
            ) : (
              <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
                {data.classSnapshots.map((cls) => (
                  <Card key={cls.classGroupId} padding="md" className="flex flex-col justify-between gap-4">
                    <div className="space-y-3">
                      <div className="flex items-start justify-between gap-2">
                        <div className="min-w-0">
                          <div className="flex flex-wrap items-center gap-2">
                            <Badge tone="neutral">{cls.code}</Badge>
                            {cls.studentsNeedingAttentionCount > 0 && (
                              <Badge
                                tone="warning"
                                icon={<AlertTriangle className="h-3 w-3" aria-hidden="true" />}
                              >
                                {isVi
                                  ? `${cls.studentsNeedingAttentionCount} cần chú ý`
                                  : `${cls.studentsNeedingAttentionCount} need attention`}
                              </Badge>
                            )}
                          </div>
                          <h3 className="mt-2 text-ds-base font-semibold text-fg truncate">
                            {cls.name}
                          </h3>
                          <p className="text-ds-xs text-fg-secondary truncate">{cls.courseName}</p>
                        </div>
                        <GraduationCap
                          className="h-5 w-5 shrink-0 text-fg-secondary"
                          aria-hidden="true"
                        />
                      </div>

                      {/* Metrics Grid */}
                      <div className="grid grid-cols-2 gap-3 rounded-control border border-border-subtle bg-surface/50 p-3">
                        <div>
                          <p className="text-ds-xs text-fg-secondary">
                            {isVi ? 'Học viên' : 'Students'}
                          </p>
                          <p className="mt-0.5 text-ds-base font-semibold tabular-nums text-fg">
                            {cls.activeStudentCount}
                          </p>
                        </div>

                        <div>
                          <p className="text-ds-xs text-fg-secondary">
                            {isVi ? 'Điểm TB gần đây' : 'Recent Avg'}
                          </p>
                          <p className="mt-0.5 text-ds-base font-semibold tabular-nums text-fg">
                            {cls.recentAverageScore10 != null
                              ? `${cls.recentAverageScore10.toFixed(1)}/10`
                              : '-'}
                          </p>
                        </div>

                        <div>
                          <p className="text-ds-xs text-fg-secondary">
                            {isVi ? 'Chuyên cần' : 'Attendance'}
                          </p>
                          <p className="mt-0.5 text-ds-base font-semibold tabular-nums text-fg">
                            {cls.attendanceRatePercent != null
                              ? `${Math.round(cls.attendanceRatePercent)}%`
                              : '-'}
                          </p>
                        </div>

                        <div>
                          <p className="text-ds-xs text-fg-secondary">
                            {isVi ? 'Tỷ lệ nộp bài' : 'Submissions'}
                          </p>
                          <p className="mt-0.5 text-ds-base font-semibold tabular-nums text-fg">
                            {cls.assignmentSubmissionRatePercent != null
                              ? `${Math.round(cls.assignmentSubmissionRatePercent)}%`
                              : '-'}
                          </p>
                        </div>
                      </div>
                    </div>

                    {/* Quick Links Footer */}
                    <div className="flex flex-wrap items-center gap-x-4 gap-y-2 border-t border-border-subtle pt-3 text-ds-xs font-medium">
                      <Link
                        to={to(`/classes/${cls.classGroupId}`)}
                        className="text-info hover:underline"
                      >
                        {isVi ? 'Không gian lớp' : 'Workspace'}
                      </Link>
                      <Link
                        to={to('/teacher/gradebook')}
                        className="text-info hover:underline"
                      >
                        {isVi ? 'Sổ điểm' : 'Gradebook'}
                      </Link>
                      <Link
                        to={to('/teacher/students')}
                        className="text-info hover:underline"
                      >
                        {isVi ? 'Học viên' : 'Students'}
                      </Link>
                    </div>
                  </Card>
                ))}
              </div>
            )}
          </section>
        </>
      )}
    </div>
  );
}
