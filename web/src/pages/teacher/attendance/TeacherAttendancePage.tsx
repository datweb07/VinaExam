import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  BellRing,
  CalendarDays,
  CheckCheck,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  FileCheck2,
  History,
  Save,
  ShieldAlert,
  Users,
  XCircle,
} from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Input,
  Progress,
  Select,
  Tabs,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { cn } from '../../../lib/cn';
import type { ClassGroupDto, ClassSessionDto } from '../../../lib/types';

type AttendanceMarkStatus = 'Present' | 'Absent' | 'Late' | 'Excused';

interface SessionAttendanceStudentDto {
  studentId: string;
  studentName: string;
  studentEmail: string;
  status: AttendanceMarkStatus | null;
  note?: string | null;
  lateEditReason?: string | null;
}

interface SessionAttendanceSheetDto {
  classSessionId: string;
  classGroupId: string;
  className: string;
  startsAt: string;
  endsAt: string;
  topicTitle?: string | null;
  isEditLocked: boolean;
  attendanceEditWindowDays: number;
  attendanceUnlockedUntil?: string | null;
  notifyParentsOnAbsence: boolean;
  students: SessionAttendanceStudentDto[];
}

interface ClassAttendanceHistorySessionDto {
  sessionId: string;
  startsAt: string;
  endsAt: string;
  topicTitle?: string | null;
  sessionStatus: string;
  presentCount: number;
  absentCount: number;
  lateCount: number;
  excusedCount: number;
  markedCount: number;
}

interface ClassAttendanceStudentRateDto {
  studentId: string;
  studentName: string;
  presentCount: number;
  lateCount: number;
  excusedCount: number;
  absentCount: number;
  totalMarked: number;
  attendanceRatePercent: number;
}

interface ClassAttendanceHistoryDto {
  classGroupId: string;
  className: string;
  sessions: ClassAttendanceHistorySessionDto[];
  studentRates: ClassAttendanceStudentRateDto[];
}

interface DraftMark {
  status: AttendanceMarkStatus;
  note: string;
}

type DraftMap = Record<string, DraftMark>;

const DRAFT_KEY_PREFIX = 'vinaexam_att_draft_';

function readDraft(sessionId: string): DraftMap | null {
  try {
    const raw = localStorage.getItem(`${DRAFT_KEY_PREFIX}${sessionId}`);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as unknown;
    if (parsed && typeof parsed === 'object') {
      return parsed as DraftMap;
    }
    return null;
  } catch {
    return null;
  }
}

function writeDraft(sessionId: string, marks: DraftMap): void {
  try {
    localStorage.setItem(`${DRAFT_KEY_PREFIX}${sessionId}`, JSON.stringify(marks));
  } catch {
    // Ignore storage quota / private-mode errors
  }
}

function clearDraft(sessionId: string): void {
  try {
    localStorage.removeItem(`${DRAFT_KEY_PREFIX}${sessionId}`);
  } catch {
    // Ignore storage errors
  }
}

function pickDefaultSession(sessions: ClassSessionDto[]): string {
  if (sessions.length === 0) return '';
  const nonCancelled = sessions.filter((s) => s.status !== 'Cancelled');
  const pool = nonCancelled.length > 0 ? nonCancelled : sessions;
  const now = Date.now();
  const sorted = [...pool].sort(
    (a, b) => Math.abs(new Date(a.startsAt).getTime() - now) - Math.abs(new Date(b.startsAt).getTime() - now)
  );
  return sorted[0]?.id ?? '';
}

function rateTone(percent: number): 'success' | 'warning' | 'danger' {
  if (percent >= 80) return 'success';
  if (percent >= 65) return 'warning';
  return 'danger';
}

export function TeacherAttendancePage() {
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const [searchParams, setSearchParams] = useSearchParams();
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';

  const initialSessionId = searchParams.get('sessionId') ?? '';

  const [activeTab, setActiveTab] = useState<string>('take');
  const [selectedClassId, setSelectedClassId] = useState<string>('');
  const [selectedSessionId, setSelectedSessionId] = useState<string>(initialSessionId);
  const [marks, setMarks] = useState<DraftMap>({});
  const [hasLocalDraft, setHasLocalDraft] = useState(false);
  const [lateEditReason, setLateEditReason] = useState('');

  // 1. Fetch teacher's classes
  const classesQuery = useQuery({
    queryKey: ['teacher-attendance-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];

  // Default class selection once classes load (unless URL ?sessionId is resolving its class)
  useEffect(() => {
    if (!selectedClassId && classes.length > 0 && !initialSessionId) {
      setSelectedClassId(classes[0].id);
    }
  }, [classes, initialSessionId, selectedClassId]);

  // 2. Fetch sessions for selected class
  const sessionsQuery = useQuery({
    queryKey: ['teacher-attendance-sessions', selectedClassId],
    queryFn: async () =>
      (await api.get<ClassSessionDto[]>(`/sessions?classGroupId=${encodeURIComponent(selectedClassId)}`)).data,
    enabled: Boolean(selectedClassId),
  });

  const sessions = sessionsQuery.data ?? [];

  // Auto-pick a session when class changes and current session isn't in this class
  useEffect(() => {
    if (!selectedClassId || sessionsQuery.isLoading) return;
    if (sessions.length === 0) {
      setSelectedSessionId('');
      return;
    }
    const existsInClass = sessions.some((s) => s.id === selectedSessionId);
    if (!existsInClass) {
      const nextId = pickDefaultSession(sessions);
      setSelectedSessionId(nextId);
      if (nextId) {
        setSearchParams({ sessionId: nextId }, { replace: true });
      }
    }
  }, [selectedClassId, selectedSessionId, sessions, sessionsQuery.isLoading, setSearchParams]);

  // 3. Fetch attendance sheet for selected session
  const sheetQuery = useQuery({
    queryKey: ['session-attendance', selectedSessionId],
    queryFn: async () =>
      (await api.get<SessionAttendanceSheetDto>(`/sessions/${selectedSessionId}/attendance`)).data,
    enabled: Boolean(selectedSessionId),
  });

  const sheet = sheetQuery.data;

  // Sync class selector if navigated directly via ?sessionId=...
  useEffect(() => {
    if (sheet?.classGroupId && sheet.classGroupId !== selectedClassId) {
      setSelectedClassId(sheet.classGroupId);
    }
  }, [selectedClassId, sheet?.classGroupId]);

  // Initialize marks from sheet + localStorage draft whenever sheet changes
  useEffect(() => {
    if (!sheet) {
      setMarks({});
      setHasLocalDraft(false);
      setLateEditReason('');
      return;
    }

    const savedDraft = readDraft(sheet.classSessionId);
    const nextMarks: DraftMap = {};
    let draftApplied = false;

    for (const student of sheet.students) {
      const draftEntry = savedDraft?.[student.studentId];
      if (draftEntry) {
        nextMarks[student.studentId] = {
          status: draftEntry.status,
          note: draftEntry.note ?? '',
        };
        draftApplied = true;
      } else {
        nextMarks[student.studentId] = {
          status: student.status ?? 'Present',
          note: student.note ?? '',
        };
      }
    }

    setMarks(nextMarks);
    setHasLocalDraft(draftApplied);
    setLateEditReason('');
  }, [sheet]);

  // 4. Fetch class attendance history & rates (Tab 2)
  const effectiveClassId = selectedClassId || sheet?.classGroupId || '';
  const historyQuery = useQuery({
    queryKey: ['class-attendance-history', effectiveClassId],
    queryFn: async () =>
      (await api.get<ClassAttendanceHistoryDto>(`/classes/${effectiveClassId}/attendance/history`)).data,
    enabled: Boolean(effectiveClassId) && activeTab === 'history',
  });

  function updateStudentMark(studentId: string, patch: Partial<DraftMark>) {
    if (!selectedSessionId) return;
    setMarks((prev) => {
      const current = prev[studentId] ?? { status: 'Present', note: '' };
      const updated: DraftMap = {
        ...prev,
        [studentId]: { ...current, ...patch },
      };
      writeDraft(selectedSessionId, updated);
      return updated;
    });
    setHasLocalDraft(true);
  }

  function handleMarkAllPresent() {
    if (!sheet || !selectedSessionId) return;
    const updated: DraftMap = {};
    for (const student of sheet.students) {
      updated[student.studentId] = {
        status: 'Present',
        note: marks[student.studentId]?.note ?? '',
      };
    }
    setMarks(updated);
    writeDraft(selectedSessionId, updated);
    setHasLocalDraft(true);
  }

  const saveMutation = useMutation({
    mutationFn: async () => {
      if (!sheet || !selectedSessionId) {
        throw new Error(isVi ? 'Chưa chọn buổi học.' : 'No session selected.');
      }
      if (sheet.isEditLocked && !lateEditReason.trim()) {
        throw new Error(
          isVi
            ? 'Vui lòng nhập lý do chỉnh sửa điểm danh sau thời hạn.'
            : 'Please enter a reason for late attendance editing.'
        );
      }
      const entries = sheet.students.map((student) => {
        const entry = marks[student.studentId];
        return {
          studentId: student.studentId,
          status: entry?.status ?? 'Present',
          note: entry?.note?.trim() || null,
        };
      });
      await api.put(`/sessions/${selectedSessionId}/attendance`, {
        entries,
        lateEditReason: sheet.isEditLocked ? lateEditReason.trim() : null,
      });
    },
    onSuccess: () => {
      if (selectedSessionId) {
        clearDraft(selectedSessionId);
      }
      setHasLocalDraft(false);
      setLateEditReason('');
      toast({
        tone: 'success',
        title: isVi ? 'Đã lưu điểm danh' : 'Attendance saved',
      });
      void queryClient.invalidateQueries({ queryKey: ['session-attendance', selectedSessionId] });
      if (effectiveClassId) {
        void queryClient.invalidateQueries({ queryKey: ['class-attendance-history', effectiveClassId] });
      }
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Lưu điểm danh thất bại' : 'Failed to save attendance',
        description: extractErrorMessage(err),
      });
    },
  });

  const summaryCounts = useMemo(() => {
    const counts = { Present: 0, Late: 0, Excused: 0, Absent: 0 };
    if (!sheet) return counts;
    for (const student of sheet.students) {
      const status = marks[student.studentId]?.status ?? 'Present';
      counts[status] += 1;
    }
    return counts;
  }, [marks, sheet]);

  const statusOptions: Array<{
    value: AttendanceMarkStatus;
    label: string;
    icon: typeof CheckCircle2;
    activeClass: string;
  }> = useMemo(
    () => [
      {
        value: 'Present',
        label: isVi ? 'Có mặt' : 'Present',
        icon: CheckCircle2,
        activeClass: 'border-success bg-success-bg text-success ring-1 ring-success/30',
      },
      {
        value: 'Absent',
        label: isVi ? 'Vắng' : 'Absent',
        icon: XCircle,
        activeClass: 'border-danger bg-danger-bg text-danger ring-1 ring-danger/30',
      },
      {
        value: 'Late',
        label: isVi ? 'Đi muộn' : 'Late',
        icon: Clock,
        activeClass: 'border-warning bg-warning-bg text-warning ring-1 ring-warning/30',
      },
      {
        value: 'Excused',
        label: isVi ? 'Có phép' : 'Excused',
        icon: FileCheck2,
        activeClass: 'border-info bg-info-bg text-info ring-1 ring-info/30',
      },
    ],
    [isVi]
  );

  function handleSelectClass(classId: string) {
    setSelectedClassId(classId);
    setSelectedSessionId('');
    setSearchParams({}, { replace: true });
  }

  function handleSelectSession(sessionId: string) {
    setSelectedSessionId(sessionId);
    setSearchParams(sessionId ? { sessionId } : {}, { replace: true });
  }

  function handleOpenSessionFromHistory(sessionId: string) {
    handleSelectSession(sessionId);
    setActiveTab('take');
  }

  const classOptions = classes.map((c) => ({
    value: c.id,
    label: `${c.code} · ${c.name}`,
  }));

  const sessionOptions = useMemo(() => {
    return [...sessions]
      .sort((a, b) => new Date(b.startsAt).getTime() - new Date(a.startsAt).getTime())
      .map((s) => {
        const dateStr = new Date(s.startsAt).toLocaleDateString(intlLocale, {
          day: '2-digit',
          month: '2-digit',
          year: 'numeric',
        });
        const timeStr = new Date(s.startsAt).toLocaleTimeString(intlLocale, {
          hour: '2-digit',
          minute: '2-digit',
        });
        const suffix = s.topicTitle ? ` — ${s.topicTitle}` : '';
        return {
          value: s.id,
          label: `${dateStr} ${timeStr}${suffix}`,
        };
      });
  }, [intlLocale, sessions]);

  const canSave =
    Boolean(sheet) &&
    (sheet?.students.length ?? 0) > 0 &&
    (!sheet?.isEditLocked || lateEditReason.trim().length > 0);

  const takeAttendanceContent = (
    <div className="space-y-4 pb-24 sm:pb-6">
      {/* Session Selector */}
      <Card padding="sm">
        <div className="grid gap-3 sm:grid-cols-2">
          <Select
            label={isVi ? 'Lớp học' : 'Class'}
            placeholder={isVi ? 'Chọn lớp...' : 'Select class...'}
            value={selectedClassId}
            onValueChange={handleSelectClass}
            options={classOptions}
            disabled={classesQuery.isLoading || classes.length === 0}
          />
          <Select
            label={isVi ? 'Buổi học' : 'Session'}
            placeholder={isVi ? 'Chọn buổi học...' : 'Select session...'}
            value={selectedSessionId}
            onValueChange={handleSelectSession}
            options={sessionOptions}
            disabled={!selectedClassId || sessionsQuery.isLoading || sessionOptions.length === 0}
          />
        </div>
      </Card>

      {sheetQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải danh sách điểm danh' : 'Failed to load attendance sheet'}
          description={extractErrorMessage(sheetQuery.error)}
          onRetry={() => void sheetQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : sheetQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : !sheet ? (
        <Card>
          <EmptyState
            icon={<ClipboardCheck className="h-5 w-5" />}
            title={isVi ? 'Chọn buổi học để điểm danh' : 'Select a session to take attendance'}
            description={
              isVi
                ? 'Hãy chọn lớp và buổi học ở trên để bắt đầu ghi nhận chuyên cần.'
                : 'Choose a class and session above to start marking attendance.'
            }
          />
        </Card>
      ) : (
        <>
          {/* Session Meta + Quick Summary */}
          <Card padding="sm" className="space-y-3">
            <div className="flex flex-wrap items-start justify-between gap-2">
              <div className="min-w-0">
                <h2 className="text-ds-base font-semibold text-fg truncate">{sheet.className}</h2>
                {sheet.topicTitle && (
                  <p className="text-ds-xs text-fg-secondary break-words">{sheet.topicTitle}</p>
                )}
                <p className="mt-1 text-ds-xs text-fg-secondary tabular-nums">
                  {new Date(sheet.startsAt).toLocaleDateString(intlLocale, {
                    weekday: 'short',
                    day: '2-digit',
                    month: '2-digit',
                    year: 'numeric',
                  })}{' '}
                  ·{' '}
                  {new Date(sheet.startsAt).toLocaleTimeString(intlLocale, {
                    hour: '2-digit',
                    minute: '2-digit',
                  })}{' '}
                  -{' '}
                  {new Date(sheet.endsAt).toLocaleTimeString(intlLocale, {
                    hour: '2-digit',
                    minute: '2-digit',
                  })}
                </p>
              </div>

              <Button
                variant="secondary"
                size="sm"
                className="min-h-[40px] shrink-0"
                leftIcon={<CheckCheck className="h-4 w-4" aria-hidden="true" />}
                onClick={handleMarkAllPresent}
                disabled={sheet.students.length === 0}
              >
                {isVi ? 'Có mặt tất cả' : 'Mark All Present'}
              </Button>
            </div>

            {/* Live Count Badges */}
            <div className="flex flex-wrap items-center gap-1.5">
              <Badge tone="success">
                {isVi ? 'Có mặt' : 'Present'}: {summaryCounts.Present}
              </Badge>
              <Badge tone="danger">
                {isVi ? 'Vắng' : 'Absent'}: {summaryCounts.Absent}
              </Badge>
              <Badge tone="warning">
                {isVi ? 'Muộn' : 'Late'}: {summaryCounts.Late}
              </Badge>
              <Badge tone="info">
                {isVi ? 'Có phép' : 'Excused'}: {summaryCounts.Excused}
              </Badge>
              {hasLocalDraft && (
                <span className="ml-auto text-[11px] font-medium text-fg-secondary">
                  {isVi ? 'Đã lưu nháp cục bộ' : 'Draft saved locally'}
                </span>
              )}
            </div>
          </Card>

          {/* ADR-052 7-day Edit Lock Banner */}
          {sheet.isEditLocked && (
            <div
              role="alert"
              className="rounded-card border border-warning/40 bg-warning-bg/50 p-4 space-y-3"
            >
              <div className="flex items-start gap-2.5 text-warning">
                <ShieldAlert className="h-5 w-5 shrink-0 mt-0.5" aria-hidden="true" />
                <div className="min-w-0 text-ds-xs">
                  <p className="font-semibold text-fg">
                    {isVi
                      ? `Buổi học đã quá thời hạn chỉnh sửa (${sheet.attendanceEditWindowDays} ngày)`
                      : `Attendance edit window (${sheet.attendanceEditWindowDays} days) has passed`}
                  </p>
                  <p className="mt-0.5 text-fg-secondary">
                    {isVi
                      ? 'Bạn cần nhập lý do chỉnh sửa muộn trước khi lưu thay đổi.'
                      : 'A late-edit reason is required before you can save changes to this session.'}
                  </p>
                </div>
              </div>
              <Input
                label={isVi ? 'Lý do chỉnh sửa muộn' : 'Late edit reason'}
                placeholder={
                  isVi
                    ? 'Ví dụ: Cập nhật theo đơn xin phép của phụ huynh...'
                    : 'e.g., Updated after parent excuse note...'
                }
                required
                value={lateEditReason}
                onChange={(e) => setLateEditReason(e.target.value)}
              />
            </div>
          )}

          {/* Parent Notification Hint */}
          {sheet.notifyParentsOnAbsence && (
            <div className="flex items-start gap-2.5 rounded-card border border-info/30 bg-info-bg/40 px-3.5 py-2.5 text-ds-xs text-fg-secondary">
              <BellRing className="h-4 w-4 shrink-0 text-info mt-0.5" aria-hidden="true" />
              <span>
                {isVi
                  ? 'Hệ thống sẽ tự động gửi thông báo cho phụ huynh khi học sinh được đánh dấu Vắng.'
                  : 'Parents will be automatically notified when a student is marked Absent.'}
              </span>
            </div>
          )}

          {/* Student List */}
          {sheet.students.length === 0 ? (
            <Card>
              <EmptyState
                icon={<Users className="h-5 w-5" />}
                title={isVi ? 'Lớp chưa có học sinh' : 'No students enrolled'}
                description={
                  isVi
                    ? 'Chưa có học sinh nào ghi danh trong lớp này để điểm danh.'
                    : 'There are no enrolled students in this class yet.'
                }
              />
            </Card>
          ) : (
            <div className="space-y-3">
              {sheet.students.map((student, index) => {
                const current = marks[student.studentId] ?? { status: 'Present' as AttendanceMarkStatus, note: '' };
                return (
                  <Card key={student.studentId} padding="sm" className="space-y-3">
                    <div className="flex items-start justify-between gap-2">
                      <div className="min-w-0">
                        <div className="flex items-center gap-2">
                          <span className="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-surface text-[11px] font-semibold text-fg-secondary tabular-nums">
                            {index + 1}
                          </span>
                          <span className="font-semibold text-ds-sm text-fg truncate">
                            {student.studentName}
                          </span>
                        </div>
                        <p className="mt-0.5 pl-8 text-ds-xs text-fg-secondary truncate">
                          {student.studentEmail}
                        </p>
                      </div>
                    </div>

                    {/* 2x2 on 375px mobile, 4-col on sm+ — large 44px+ tap targets */}
                    <div
                      role="radiogroup"
                      aria-label={student.studentName}
                      className="grid grid-cols-2 gap-2 sm:grid-cols-4"
                    >
                      {statusOptions.map((opt) => {
                        const Icon = opt.icon;
                        const active = current.status === opt.value;
                        return (
                          <button
                            key={opt.value}
                            type="button"
                            role="radio"
                            aria-checked={active}
                            onClick={() => updateStudentMark(student.studentId, { status: opt.value })}
                            className={cn(
                              'flex min-h-[44px] w-full items-center justify-center gap-1.5 rounded-control border px-2.5 py-2 text-ds-xs font-medium transition-colors select-none',
                              active
                                ? opt.activeClass
                                : 'border-border bg-bg text-fg-secondary hover:bg-surface-hover hover:text-fg'
                            )}
                          >
                            <Icon className="h-4 w-4 shrink-0" aria-hidden="true" />
                            <span className="truncate">{opt.label}</span>
                          </button>
                        );
                      })}
                    </div>

                    {/* Optional Note Input */}
                    <Input
                      aria-label={
                        isVi ? `Ghi chú cho ${student.studentName}` : `Note for ${student.studentName}`
                      }
                      placeholder={isVi ? 'Ghi chú (không bắt buộc)...' : 'Optional note...'}
                      value={current.note}
                      onChange={(e) => updateStudentMark(student.studentId, { note: e.target.value })}
                    />
                  </Card>
                );
              })}
            </div>
          )}

          {/* Sticky Mobile-Friendly Save Bar (Single Accent Button on Screen) */}
          {sheet.students.length > 0 && (
            <div className="sticky bottom-3 z-20 rounded-card border border-border bg-bg/95 p-3 shadow-card backdrop-blur-sm">
              <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
                <div className="flex items-center justify-between gap-2 text-ds-xs text-fg-secondary">
                  <span>
                    {isVi
                      ? `Tổng ${sheet.students.length} học sinh`
                      : `${sheet.students.length} students total`}
                  </span>
                  {hasLocalDraft && (
                    <span className="inline-flex items-center gap-1 text-warning font-medium">
                      <AlertTriangle className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                      {isVi ? 'Chưa lưu' : 'Unsaved draft'}
                    </span>
                  )}
                </div>

                <Button
                  variant="accent"
                  size="lg"
                  className="w-full sm:w-auto min-h-[44px]"
                  loading={saveMutation.isPending}
                  disabled={!canSave}
                  leftIcon={<Save className="h-4 w-4" aria-hidden="true" />}
                  onClick={() => saveMutation.mutate()}
                >
                  {isVi ? 'Lưu điểm danh' : 'Save Attendance'}
                </Button>
              </div>
            </div>
          )}
        </>
      )}
    </div>
  );

  const history = historyQuery.data;

  const historyContent = (
    <div className="space-y-4">
      <Card padding="sm">
        <Select
          label={isVi ? 'Lớp học' : 'Class'}
          placeholder={isVi ? 'Chọn lớp...' : 'Select class...'}
          value={effectiveClassId}
          onValueChange={handleSelectClass}
          options={classOptions}
          disabled={classesQuery.isLoading || classes.length === 0}
        />
      </Card>

      {historyQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải lịch sử điểm danh' : 'Failed to load attendance history'}
          description={extractErrorMessage(historyQuery.error)}
          onRetry={() => void historyQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : historyQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : !history ? (
        <Card>
          <EmptyState
            icon={<History className="h-5 w-5" />}
            title={isVi ? 'Chọn lớp để xem thống kê' : 'Select a class to view history'}
          />
        </Card>
      ) : (
        <>
          {/* Student Attendance Rates */}
          <Card>
            <CardHeader
              title={isVi ? 'Tỷ lệ chuyên cần theo học sinh' : 'Student Attendance Rates'}
              description={history.className}
            />

            {history.studentRates.length === 0 ? (
              <div className="mt-4">
                <EmptyState
                  icon={<Users className="h-5 w-5" />}
                  title={isVi ? 'Chưa có dữ liệu chuyên cần' : 'No attendance data yet'}
                />
              </div>
            ) : (
              <>
                {/* Mobile Cards (< md) */}
                <div className="mt-4 space-y-3 md:hidden">
                  {history.studentRates.map((sr) => (
                    <div
                      key={sr.studentId}
                      className="rounded-control border border-border-subtle bg-surface/40 p-3 space-y-2"
                    >
                      <div className="flex items-center justify-between gap-2">
                        <span className="font-medium text-ds-sm text-fg truncate">{sr.studentName}</span>
                        <span className="text-ds-xs font-semibold tabular-nums text-fg shrink-0">
                          {Math.round(sr.attendanceRatePercent)}%
                        </span>
                      </div>
                      <Progress
                        value={sr.attendanceRatePercent}
                        tone={rateTone(sr.attendanceRatePercent)}
                      />
                      <div className="flex flex-wrap gap-1.5 text-[11px]">
                        <Badge tone="success">
                          {isVi ? 'CM' : 'P'}: {sr.presentCount}
                        </Badge>
                        <Badge tone="warning">
                          {isVi ? 'M' : 'L'}: {sr.lateCount}
                        </Badge>
                        <Badge tone="info">
                          {isVi ? 'CP' : 'E'}: {sr.excusedCount}
                        </Badge>
                        <Badge tone="danger">
                          {isVi ? 'V' : 'A'}: {sr.absentCount}
                        </Badge>
                      </div>
                    </div>
                  ))}
                </div>

                {/* Desktop Table (md+) */}
                <div className="mt-4 hidden md:block overflow-x-auto">
                  <table className="w-full text-left text-ds-xs">
                    <thead>
                      <tr className="border-b border-border text-fg-secondary">
                        <th className="py-2 pr-3 font-medium">{isVi ? 'Học sinh' : 'Student'}</th>
                        <th className="py-2 px-3 font-medium w-44">{isVi ? 'Tỷ lệ' : 'Rate'}</th>
                        <th className="py-2 px-2 font-medium text-right">{isVi ? 'Có mặt' : 'Present'}</th>
                        <th className="py-2 px-2 font-medium text-right">{isVi ? 'Muộn' : 'Late'}</th>
                        <th className="py-2 px-2 font-medium text-right">{isVi ? 'Có phép' : 'Excused'}</th>
                        <th className="py-2 px-2 font-medium text-right">{isVi ? 'Vắng' : 'Absent'}</th>
                        <th className="py-2 pl-2 font-medium text-right">{isVi ? 'Tổng' : 'Total'}</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-border-subtle">
                      {history.studentRates.map((sr) => (
                        <tr key={sr.studentId} className="hover:bg-surface-hover/50">
                          <td className="py-2.5 pr-3 font-medium text-fg">{sr.studentName}</td>
                          <td className="py-2.5 px-3">
                            <div className="flex items-center gap-2">
                              <Progress
                                value={sr.attendanceRatePercent}
                                tone={rateTone(sr.attendanceRatePercent)}
                                className="flex-1"
                              />
                              <span className="w-10 text-right font-semibold tabular-nums text-fg">
                                {Math.round(sr.attendanceRatePercent)}%
                              </span>
                            </div>
                          </td>
                          <td className="py-2.5 px-2 text-right tabular-nums text-success font-medium">
                            {sr.presentCount}
                          </td>
                          <td className="py-2.5 px-2 text-right tabular-nums text-warning font-medium">
                            {sr.lateCount}
                          </td>
                          <td className="py-2.5 px-2 text-right tabular-nums text-info font-medium">
                            {sr.excusedCount}
                          </td>
                          <td className="py-2.5 px-2 text-right tabular-nums text-danger font-medium">
                            {sr.absentCount}
                          </td>
                          <td className="py-2.5 pl-2 text-right tabular-nums text-fg-secondary">
                            {sr.totalMarked}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </>
            )}
          </Card>

          {/* Session-by-Session History */}
          <Card>
            <CardHeader
              title={isVi ? 'Lịch sử theo buổi học' : 'Session History'}
              description={
                isVi
                  ? 'Chạm vào một buổi học để mở lại bảng điểm danh.'
                  : 'Tap a session to open its attendance sheet.'
              }
            />

            {history.sessions.length === 0 ? (
              <div className="mt-4">
                <EmptyState
                  icon={<CalendarDays className="h-5 w-5" />}
                  title={isVi ? 'Chưa có buổi học nào' : 'No sessions recorded yet'}
                />
              </div>
            ) : (
              <div className="mt-4 divide-y divide-border-subtle">
                {history.sessions.map((s) => (
                  <button
                    key={s.sessionId}
                    type="button"
                    onClick={() => handleOpenSessionFromHistory(s.sessionId)}
                    className="flex w-full flex-col gap-2 py-3 text-left transition-colors hover:bg-surface-hover rounded-control px-2 -mx-2 sm:flex-row sm:items-center sm:justify-between min-h-[44px]"
                  >
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <span className="text-ds-sm font-semibold text-fg tabular-nums">
                          {new Date(s.startsAt).toLocaleDateString(intlLocale, {
                            weekday: 'short',
                            day: '2-digit',
                            month: '2-digit',
                            year: 'numeric',
                          })}
                        </span>
                        <span className="text-ds-xs font-mono text-fg-secondary tabular-nums">
                          {new Date(s.startsAt).toLocaleTimeString(intlLocale, {
                            hour: '2-digit',
                            minute: '2-digit',
                          })}
                          {' - '}
                          {new Date(s.endsAt).toLocaleTimeString(intlLocale, {
                            hour: '2-digit',
                            minute: '2-digit',
                          })}
                        </span>
                        <Badge
                          tone={
                            s.sessionStatus === 'Cancelled'
                              ? 'danger'
                              : s.sessionStatus === 'Completed'
                                ? 'success'
                                : 'neutral'
                          }
                        >
                          {s.sessionStatus}
                        </Badge>
                      </div>
                      {s.topicTitle && (
                        <p className="mt-0.5 text-ds-xs text-fg-secondary truncate">{s.topicTitle}</p>
                      )}
                    </div>

                    <div className="flex flex-wrap items-center gap-1.5 shrink-0">
                      <Badge tone="success">
                        {isVi ? 'CM' : 'P'}: {s.presentCount}
                      </Badge>
                      <Badge tone="warning">
                        {isVi ? 'M' : 'L'}: {s.lateCount}
                      </Badge>
                      <Badge tone="info">
                        {isVi ? 'CP' : 'E'}: {s.excusedCount}
                      </Badge>
                      <Badge tone="danger">
                        {isVi ? 'V' : 'A'}: {s.absentCount}
                      </Badge>
                    </div>
                  </button>
                ))}
              </div>
            )}
          </Card>
        </>
      )}
    </div>
  );

  return (
    <div className="space-y-5 max-w-full overflow-x-clip">
      {/* Header */}
      <div>
        <Breadcrumb
          items={[
            { label: isVi ? 'Tổng quan' : 'Dashboard', to: to('/teacher') },
            { label: isVi ? 'Điểm danh' : 'Attendance' },
          ]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">
          {isVi ? 'Điểm danh lớp học' : 'Class Attendance'}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {isVi
            ? 'Ghi nhận chuyên cần nhanh trên điện thoại và theo dõi tỷ lệ đi học của từng học sinh.'
            : 'Take attendance quickly on mobile or desktop and track student attendance rates.'}
        </p>
      </div>

      {classesQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải danh sách lớp' : 'Failed to load classes'}
          description={extractErrorMessage(classesQuery.error)}
          onRetry={() => void classesQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : (
        <Tabs
          value={activeTab}
          onValueChange={setActiveTab}
          items={[
            {
              value: 'take',
              label: isVi ? 'Điểm danh' : 'Take Attendance',
              icon: <ClipboardCheck className="h-4 w-4" aria-hidden="true" />,
              content: takeAttendanceContent,
            },
            {
              value: 'history',
              label: isVi ? 'Lịch sử & Tỷ lệ' : 'History & Rates',
              icon: <History className="h-4 w-4" aria-hidden="true" />,
              content: historyContent,
            },
          ]}
        />
      )}
    </div>
  );
}
