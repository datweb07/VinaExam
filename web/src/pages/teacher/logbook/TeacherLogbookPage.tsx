import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  BookOpen,
  CalendarClock,
  CalendarDays,
  CheckCircle2,
  ClipboardList,
  Clock,
  Crown,
  Edit3,
  Eye,
  EyeOff,
  FileText,
  ListChecks,
  Lock,
  Plus,
  Printer,
  Send,
  Trash2,
  UserCheck,
  Users,
} from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Checkbox,
  ConfirmDialog,
  DataTable,
  Dialog,
  EmptyState,
  ErrorState,
  IconButton,
  Input,
  Progress,
  RadioGroup,
  Select,
  StatCard,
  Switch,
  Tabs,
  Textarea,
  useToast,
  type BadgeTone,
  type ColumnDef,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { cn } from '../../../lib/cn';
import type { ClassGroupDto, ClassSessionDto } from '../../../lib/types';

// --- Local DTOs matching backend endpoints ---

interface SessionLogbookEntryDto {
  logbookId?: string | null;
  classSessionId: string;
  classGroupId: string;
  className: string;
  startsAt: string;
  endsAt: string;
  sessionStatus: string;
  sessionTopicTitle?: string | null;
  topicTaught?: string | null;
  lessonSummary?: string | null;
  homeworkAssigned?: string | null;
  generalRemarks?: string | null;
  shareHomeworkWithStudents: boolean;
  loggedAt?: string | null;
  absentStudentNames: string[];
  presentCount: number;
  absentCount: number;
}

interface LessonPlanItemDto {
  id: string;
  classGroupId: string;
  orderIndex: number;
  sessionNumber: number;
  title: string;
  objectives?: string | null;
  linkedMaterialId?: string | null;
  linkedAssignmentId?: string | null;
  isCompleted: boolean;
  completedAt?: string | null;
}

interface ClassLessonPlanDto {
  classGroupId: string;
  className: string;
  totalItems: number;
  completedItems: number;
  taughtSessionsCount: number;
  plannedSessionsCount: number;
  items: LessonPlanItemDto[];
  shareLessonPlanWithStudents?: boolean;
}

type ScheduleRequestType = 'Leave' | 'Reschedule';
type ScheduleRequestStatus = 'Pending' | 'Approved' | 'Rejected';

interface TeacherScheduleRequestDto {
  id: string;
  teacherId: string;
  teacherName: string;
  classSessionId: string;
  classGroupId: string;
  className: string;
  sessionStartsAt: string;
  sessionEndsAt: string;
  requestType: ScheduleRequestType;
  reason: string;
  proposedSubstituteTeacherId?: string | null;
  proposedSubstituteTeacherName?: string | null;
  proposedMakeupStartsAt?: string | null;
  proposedMakeupEndsAt?: string | null;
  status: ScheduleRequestStatus;
  adminNote?: string | null;
  createdAt: string;
  reviewedAt?: string | null;
}

interface TeachingHoursSessionDto {
  sessionId: string;
  classGroupId: string;
  className: string;
  classroomName: string;
  startsAt: string;
  endsAt: string;
  durationHours: number;
  topicTitle?: string | null;
  isMakeup: boolean;
  isSubstitute: boolean;
}

interface TeacherMonthlyTeachingHoursDto {
  year: number;
  month: number;
  regularSessionsCount: number;
  substituteSessionsCount: number;
  makeupSessionsCount: number;
  totalSessionsCount: number;
  totalHours: number;
  sessions: TeachingHoursSessionDto[];
}

// --- Formatting helpers ---

function formatDateTime(iso: string, locale: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(locale === 'vi' ? 'vi-VN' : 'en-US', {
    weekday: 'short',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  }).format(date);
}

function formatDateRange(startsAt: string, endsAt: string, locale: string): string {
  const start = new Date(startsAt);
  const end = new Date(endsAt);
  if (Number.isNaN(start.getTime()) || Number.isNaN(end.getTime())) {
    return `${startsAt} - ${endsAt}`;
  }
  const loc = locale === 'vi' ? 'vi-VN' : 'en-US';
  const datePart = new Intl.DateTimeFormat(loc, {
    weekday: 'short',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(start);
  const timeFmt = new Intl.DateTimeFormat(loc, {
    hour: '2-digit',
    minute: '2-digit',
  });
  return `${datePart} · ${timeFmt.format(start)}–${timeFmt.format(end)}`;
}

function formatHours(hours: number, isVi: boolean): string {
  const rounded = Math.round(hours * 100) / 100;
  return isVi ? `${rounded} giờ` : `${rounded}h`;
}

function statusBadgeTone(status: ScheduleRequestStatus): BadgeTone {
  switch (status) {
    case 'Approved':
      return 'success';
    case 'Rejected':
      return 'danger';
    default:
      return 'warning';
  }
}

function sessionStatusTone(status: string): BadgeTone {
  switch (status) {
    case 'Completed':
      return 'success';
    case 'Cancelled':
      return 'danger';
    case 'Rescheduled':
      return 'warning';
    default:
      return 'info';
  }
}

// --- Main Page Component ---

export function TeacherLogbookPage() {
  const { locale, to } = useLocale();
  const isVi = locale === 'vi';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [activeTab, setActiveTab] = useState('logbook');
  const [selectedClassId, setSelectedClassId] = useState('');

  // Tab 1: Logbook dialog state
  const [editingLogbookSession, setEditingLogbookSession] = useState<SessionLogbookEntryDto | null>(null);
  const [topicTaught, setTopicTaught] = useState('');
  const [lessonSummary, setLessonSummary] = useState('');
  const [homeworkAssigned, setHomeworkAssigned] = useState('');
  const [generalRemarks, setGeneralRemarks] = useState('');
  const [shareHomeworkWithStudents, setShareHomeworkWithStudents] = useState(true);

  // Tab 2: Lesson Plan dialog & delete confirm state
  const [lessonPlanDialogOpen, setLessonPlanDialogOpen] = useState(false);
  const [editingPlanItem, setEditingPlanItem] = useState<LessonPlanItemDto | null>(null);
  const [planSessionNumber, setPlanSessionNumber] = useState('1');
  const [planOrderIndex, setPlanOrderIndex] = useState('1');
  const [planTitle, setPlanTitle] = useState('');
  const [planObjectives, setPlanObjectives] = useState('');
  const [deletingPlanItem, setDeletingPlanItem] = useState<LessonPlanItemDto | null>(null);

  // Tab 3: Schedule Request state
  const [requestStatusFilter, setRequestStatusFilter] = useState<string>('ALL');
  const [requestDialogOpen, setRequestDialogOpen] = useState(false);
  const [reqSessionId, setReqSessionId] = useState('');
  const [reqType, setReqType] = useState<ScheduleRequestType>('Leave');
  const [reqReason, setReqReason] = useState('');
  const [reqMakeupStart, setReqMakeupStart] = useState('');
  const [reqMakeupEnd, setReqMakeupEnd] = useState('');

  // Tab 4: Teaching Hours state
  const now = useMemo(() => new Date(), []);
  const [hoursYear, setHoursYear] = useState<number>(now.getFullYear());
  const [hoursMonth, setHoursMonth] = useState<number>(now.getMonth() + 1);

  // --- Shared Queries ---

  const classesQuery = useQuery({
    queryKey: ['teacher-logbook-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];

  useEffect(() => {
    if (!selectedClassId && classes.length > 0) {
      setSelectedClassId(classes[0].id);
    }
  }, [classes, selectedClassId]);

  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements-logbook'],
    queryFn: async () => (await api.get<{ features?: string[] }>('/tenants/entitlements')).data,
    staleTime: 60_000,
  });

  const hasLessonPlanFeature = useMemo(
    () =>
      (entitlementsQuery.data?.features ?? []).some(
        (feature) => feature.toLowerCase() === 'lms.lesson_plans'
      ),
    [entitlementsQuery.data]
  );

  // --- Tab 1 Queries & Mutations (Session Logbook) ---

  const logbookQuery = useQuery({
    queryKey: ['class-logbook', selectedClassId],
    queryFn: async () =>
      (await api.get<SessionLogbookEntryDto[]>(`/classes/${selectedClassId}/logbook`)).data,
    enabled: Boolean(selectedClassId),
  });

  const saveLogbookMutation = useMutation({
    mutationFn: async (payload: {
      sessionId: string;
      topicTaught: string;
      lessonSummary: string;
      homeworkAssigned: string | null;
      generalRemarks: string | null;
      shareHomeworkWithStudents: boolean;
    }) => {
      await api.put(`/sessions/${payload.sessionId}/logbook`, {
        topicTaught: payload.topicTaught,
        lessonSummary: payload.lessonSummary,
        homeworkAssigned: payload.homeworkAssigned,
        generalRemarks: payload.generalRemarks,
        shareHomeworkWithStudents: payload.shareHomeworkWithStudents,
      });
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isVi ? 'Đã lưu sổ đầu bài' : 'Session logbook saved',
      });
      setEditingLogbookSession(null);
      void queryClient.invalidateQueries({ queryKey: ['class-logbook', selectedClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể lưu sổ đầu bài' : 'Could not save logbook',
        description: extractErrorMessage(err),
      });
    },
  });

  function openLogbookDialog(entry: SessionLogbookEntryDto) {
    setEditingLogbookSession(entry);
    setTopicTaught(entry.topicTaught ?? entry.sessionTopicTitle ?? '');
    setLessonSummary(entry.lessonSummary ?? '');
    setHomeworkAssigned(entry.homeworkAssigned ?? '');
    setGeneralRemarks(entry.generalRemarks ?? '');
    setShareHomeworkWithStudents(entry.shareHomeworkWithStudents ?? true);
  }

  function handleSaveLogbook() {
    if (!editingLogbookSession) return;
    if (!topicTaught.trim() || !lessonSummary.trim()) {
      toast({
        tone: 'warning',
        title: isVi
          ? 'Vui lòng nhập chủ đề đã dạy và tóm tắt bài học'
          : 'Please enter the topic taught and lesson summary',
      });
      return;
    }
    saveLogbookMutation.mutate({
      sessionId: editingLogbookSession.classSessionId,
      topicTaught: topicTaught.trim(),
      lessonSummary: lessonSummary.trim(),
      homeworkAssigned: homeworkAssigned.trim() || null,
      generalRemarks: generalRemarks.trim() || null,
      shareHomeworkWithStudents,
    });
  }

  // --- Tab 2 Queries & Mutations (Lesson Plan - Pro) ---

  const lessonPlanQuery = useQuery({
    queryKey: ['class-lesson-plan', selectedClassId],
    queryFn: async () =>
      (await api.get<ClassLessonPlanDto>(`/classes/${selectedClassId}/lesson-plan`)).data,
    enabled: Boolean(selectedClassId) && hasLessonPlanFeature && activeTab === 'lesson-plan',
  });

  const upsertLessonPlanMutation = useMutation({
    mutationFn: async (payload: {
      itemId?: string;
      classId: string;
      orderIndex: number;
      sessionNumber: number;
      title: string;
      objectives: string | null;
    }) => {
      const body = {
        orderIndex: payload.orderIndex,
        sessionNumber: payload.sessionNumber,
        title: payload.title,
        objectives: payload.objectives,
      };
      if (payload.itemId) {
        await api.put(`/classes/${payload.classId}/lesson-plan/${payload.itemId}`, body);
      } else {
        await api.post(`/classes/${payload.classId}/lesson-plan`, body);
      }
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: editingPlanItem
          ? isVi
            ? 'Đã cập nhật mục bài giảng'
            : 'Lesson plan item updated'
          : isVi
            ? 'Đã thêm mục bài giảng'
            : 'Lesson plan item added',
      });
      setLessonPlanDialogOpen(false);
      setEditingPlanItem(null);
      void queryClient.invalidateQueries({ queryKey: ['class-lesson-plan', selectedClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể lưu kế hoạch bài giảng' : 'Could not save lesson plan item',
        description: extractErrorMessage(err),
      });
    },
  });

  const toggleLessonPlanMutation = useMutation({
    mutationFn: async ({ itemId, completed }: { itemId: string; completed: boolean }) => {
      await api.post(`/lesson-plan/${itemId}/toggle-completed`, { completed });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-lesson-plan', selectedClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể cập nhật trạng thái hoàn thành' : 'Could not update completion status',
        description: extractErrorMessage(err),
      });
    },
  });

  const toggleShareLessonPlanMutation = useMutation({
    mutationFn: async (shareWithStudents: boolean) => {
      await api.put(`/classes/${selectedClassId}/lesson-plan/sharing`, { shareWithStudents });
    },
    onSuccess: (_, shareWithStudents) => {
      void queryClient.invalidateQueries({ queryKey: ['class-lesson-plan', selectedClassId] });
      toast({
        tone: 'success',
        title: shareWithStudents
          ? isVi
            ? 'Đã bật chia sẻ lộ trình khóa học cho học sinh'
            : 'Course roadmap shared with students'
          : isVi
            ? 'Đã tắt chia sẻ lộ trình khóa học'
            : 'Course roadmap sharing disabled',
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể cập nhật cài đặt chia sẻ' : 'Could not update sharing setting',
        description: extractErrorMessage(err),
      });
    },
  });

  const deleteLessonPlanMutation = useMutation({
    mutationFn: async (itemId: string) => {
      await api.delete(`/lesson-plan/${itemId}`);
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isVi ? 'Đã xóa mục bài giảng' : 'Lesson plan item deleted',
      });
      setDeletingPlanItem(null);
      void queryClient.invalidateQueries({ queryKey: ['class-lesson-plan', selectedClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể xóa mục bài giảng' : 'Could not delete lesson plan item',
        description: extractErrorMessage(err),
      });
    },
  });

  function openCreateLessonPlanDialog() {
    const existingCount = lessonPlanQuery.data?.items.length ?? 0;
    const nextNumber = existingCount + 1;
    setEditingPlanItem(null);
    setPlanSessionNumber(String(nextNumber));
    setPlanOrderIndex(String(nextNumber));
    setPlanTitle('');
    setPlanObjectives('');
    setLessonPlanDialogOpen(true);
  }

  function openEditLessonPlanDialog(item: LessonPlanItemDto) {
    setEditingPlanItem(item);
    setPlanSessionNumber(String(item.sessionNumber));
    setPlanOrderIndex(String(item.orderIndex));
    setPlanTitle(item.title);
    setPlanObjectives(item.objectives ?? '');
    setLessonPlanDialogOpen(true);
  }

  function handleSaveLessonPlanItem() {
    if (!selectedClassId) return;
    if (!planTitle.trim()) {
      toast({
        tone: 'warning',
        title: isVi ? 'Vui lòng nhập tiêu đề bài giảng' : 'Please enter a lesson title',
      });
      return;
    }
    const parsedSession = Math.max(1, Number.parseInt(planSessionNumber, 10) || 1);
    const parsedOrder = Math.max(0, Number.parseInt(planOrderIndex, 10) || parsedSession);
    upsertLessonPlanMutation.mutate({
      itemId: editingPlanItem?.id,
      classId: selectedClassId,
      orderIndex: parsedOrder,
      sessionNumber: parsedSession,
      title: planTitle.trim(),
      objectives: planObjectives.trim() || null,
    });
  }

  // --- Tab 3 Queries & Mutations (Schedule Requests) ---

  const scheduleRequestsQuery = useQuery({
    queryKey: ['teacher-schedule-requests'],
    queryFn: async () =>
      (await api.get<TeacherScheduleRequestDto[]>('/teachers/me/schedule-requests')).data,
    enabled: activeTab === 'requests',
  });

  const sessionsQuery = useQuery({
    queryKey: ['teacher-sessions-for-requests'],
    queryFn: async () => (await api.get<ClassSessionDto[]>('/sessions')).data,
    enabled: activeTab === 'requests' || requestDialogOpen,
  });

  const upcomingSessions = useMemo(() => {
    const list = sessionsQuery.data ?? [];
    const cutoff = Date.now() - 24 * 60 * 60 * 1000;
    const eligible = list.filter(
      (s) => s.status !== 'Cancelled' && new Date(s.startsAt).getTime() >= cutoff
    );
    return [...eligible].sort(
      (a, b) => new Date(a.startsAt).getTime() - new Date(b.startsAt).getTime()
    );
  }, [sessionsQuery.data]);

  const createRequestMutation = useMutation({
    mutationFn: async (payload: {
      classSessionId: string;
      requestType: ScheduleRequestType;
      reason: string;
      proposedMakeupStartsAt?: string;
      proposedMakeupEndsAt?: string;
    }) => {
      await api.post('/teachers/me/schedule-requests', payload);
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isVi ? 'Đã gửi yêu cầu thành công' : 'Schedule request submitted',
      });
      setRequestDialogOpen(false);
      setReqSessionId('');
      setReqType('Leave');
      setReqReason('');
      setReqMakeupStart('');
      setReqMakeupEnd('');
      void queryClient.invalidateQueries({ queryKey: ['teacher-schedule-requests'] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể gửi yêu cầu' : 'Could not submit request',
        description: extractErrorMessage(err),
      });
    },
  });

  function openNewRequestDialog() {
    setReqSessionId(upcomingSessions[0]?.id ?? '');
    setReqType('Leave');
    setReqReason('');
    setReqMakeupStart('');
    setReqMakeupEnd('');
    setRequestDialogOpen(true);
  }

  function handleSubmitScheduleRequest() {
    if (!reqSessionId) {
      toast({
        tone: 'warning',
        title: isVi ? 'Vui lòng chọn buổi dạy' : 'Please select a session',
      });
      return;
    }
    if (!reqReason.trim()) {
      toast({
        tone: 'warning',
        title: isVi ? 'Vui lòng nhập lý do' : 'Please enter a reason',
      });
      return;
    }

    let makeupStartIso: string | undefined;
    let makeupEndIso: string | undefined;

    if (reqMakeupStart) {
      const startDate = new Date(reqMakeupStart);
      if (!Number.isNaN(startDate.getTime())) {
        makeupStartIso = startDate.toISOString();
      }
    }
    if (reqMakeupEnd) {
      const endDate = new Date(reqMakeupEnd);
      if (!Number.isNaN(endDate.getTime())) {
        makeupEndIso = endDate.toISOString();
      }
    }
    if (makeupStartIso && makeupEndIso && new Date(makeupEndIso) <= new Date(makeupStartIso)) {
      toast({
        tone: 'warning',
        title: isVi
          ? 'Thời gian kết thúc buổi dạy bù phải sau thời gian bắt đầu'
          : 'Proposed makeup end time must be after start time',
      });
      return;
    }

    createRequestMutation.mutate({
      classSessionId: reqSessionId,
      requestType: reqType,
      reason: reqReason.trim(),
      proposedMakeupStartsAt: makeupStartIso,
      proposedMakeupEndsAt: makeupEndIso,
    });
  }

  // --- Tab 4 Queries (Teaching Hours - ADR-053 read-only) ---

  const teachingHoursQuery = useQuery({
    queryKey: ['teacher-teaching-hours', hoursYear, hoursMonth],
    queryFn: async () =>
      (
        await api.get<TeacherMonthlyTeachingHoursDto>('/teachers/me/teaching-hours', {
          params: { year: hoursYear, month: hoursMonth },
        })
      ).data,
    enabled: activeTab === 'teaching-hours',
  });

  // --- Derived Options & Table Columns ---

  const classOptions = useMemo(
    () =>
      classes.map((c) => ({
        value: c.id,
        label: `${c.name}${c.code ? ` (${c.code})` : ''}`,
      })),
    [classes]
  );

  const selectedClass = useMemo(
    () => classes.find((c) => c.id === selectedClassId) ?? null,
    [classes, selectedClassId]
  );

  const logbookEntries = logbookQuery.data ?? [];
  const loggedSessionsCount = useMemo(
    () => logbookEntries.filter((e) => Boolean(e.logbookId)).length,
    [logbookEntries]
  );

  const sortedPlanItems = useMemo(() => {
    const items = lessonPlanQuery.data?.items ?? [];
    return [...items].sort((a, b) => a.orderIndex - b.orderIndex || a.sessionNumber - b.sessionNumber);
  }, [lessonPlanQuery.data]);

  const filteredRequests = useMemo(() => {
    const list = scheduleRequestsQuery.data ?? [];
    if (requestStatusFilter === 'ALL') return list;
    return list.filter((r) => r.status === requestStatusFilter);
  }, [scheduleRequestsQuery.data, requestStatusFilter]);

  const yearOptions = useMemo(() => {
    const currentYear = now.getFullYear();
    return [currentYear - 2, currentYear - 1, currentYear, currentYear + 1].map((y) => ({
      value: String(y),
      label: String(y),
    }));
  }, [now]);

  const monthOptions = useMemo(
    () =>
      Array.from({ length: 12 }, (_, idx) => {
        const m = idx + 1;
        return {
          value: String(m),
          label: isVi ? `Tháng ${m}` : new Intl.DateTimeFormat('en-US', { month: 'long' }).format(new Date(2025, idx, 1)),
        };
      }),
    [isVi]
  );

  const teachingHoursColumns: ColumnDef<TeachingHoursSessionDto>[] = useMemo(
    () => [
      {
        key: 'startsAt',
        header: isVi ? 'Thời gian' : 'Date & Time',
        sortValue: (row) => new Date(row.startsAt).getTime(),
        cell: (row) => (
          <div className="text-ds-sm text-fg font-medium">
            {formatDateRange(row.startsAt, row.endsAt, locale)}
          </div>
        ),
      },
      {
        key: 'className',
        header: isVi ? 'Lớp học' : 'Class',
        sortValue: (row) => row.className,
        cell: (row) => <span className="font-medium text-fg">{row.className}</span>,
      },
      {
        key: 'classroomName',
        header: isVi ? 'Phòng học' : 'Classroom',
        sortValue: (row) => row.classroomName,
        cell: (row) => <span className="text-fg-secondary">{row.classroomName || '-'}</span>,
      },
      {
        key: 'topicTitle',
        header: isVi ? 'Chủ đề' : 'Topic',
        cell: (row) => (
          <span className="text-fg-secondary line-clamp-1">{row.topicTitle || '-'}</span>
        ),
      },
      {
        key: 'type',
        header: isVi ? 'Loại buổi' : 'Session Type',
        cell: (row) => (
          <div className="flex flex-wrap gap-1">
            {!row.isSubstitute && !row.isMakeup && (
              <Badge tone="neutral">{isVi ? 'Chính thức' : 'Regular'}</Badge>
            )}
            {row.isSubstitute && (
              <Badge tone="info">{isVi ? 'Dạy thay' : 'Substitute'}</Badge>
            )}
            {row.isMakeup && (
              <Badge tone="warning">{isVi ? 'Dạy bù' : 'Makeup'}</Badge>
            )}
          </div>
        ),
      },
      {
        key: 'durationHours',
        header: isVi ? 'Thời lượng' : 'Duration',
        align: 'right',
        sortValue: (row) => row.durationHours,
        cell: (row) => (
          <span className="font-semibold tabular-nums text-fg">
            {formatHours(row.durationHours, isVi)}
          </span>
        ),
      },
    ],
    [isVi, locale]
  );

  // --- Tab 1 Content: Session Logbook ---

  const logbookTabContent = (
    <div className="space-y-4">
      <Card padding="md" className="print:hidden">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
          <div className="w-full sm:max-w-sm">
            <Select
              label={isVi ? 'Chọn lớp học' : 'Select class'}
              placeholder={isVi ? 'Chọn lớp...' : 'Choose a class...'}
              value={selectedClassId}
              onValueChange={setSelectedClassId}
              options={classOptions}
              disabled={classesQuery.isLoading || classes.length === 0}
            />
          </div>
          <div className="flex flex-wrap items-center gap-2">
            {selectedClassId && !logbookQuery.isLoading && (
              <Badge tone={loggedSessionsCount === logbookEntries.length && logbookEntries.length > 0 ? 'success' : 'neutral'}>
                {isVi
                  ? `Đã ghi: ${loggedSessionsCount}/${logbookEntries.length} buổi`
                  : `Logged: ${loggedSessionsCount}/${logbookEntries.length} sessions`}
              </Badge>
            )}
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Printer className="h-4 w-4" />}
              onClick={() => window.print()}
              disabled={logbookEntries.length === 0}
            >
              {isVi ? 'In / Xuất PDF' : 'Print / Export PDF'}
            </Button>
          </div>
        </div>
      </Card>

      {/* Print-only header */}
      {selectedClass && (
        <div className="hidden print:block pb-3 border-b border-border">
          <h2 className="text-ds-lg font-semibold text-fg">
            {isVi ? 'Sổ đầu bài lớp' : 'Class Session Logbook'}: {selectedClass.name}
          </h2>
          <p className="text-ds-xs text-fg-secondary">
            {isVi ? 'Mã lớp' : 'Class code'}: {selectedClass.code} · {isVi ? 'Giáo viên' : 'Teacher'}:{' '}
            {selectedClass.teacherName}
          </p>
        </div>
      )}

      {classesQuery.isLoading || logbookQuery.isLoading ? (
        <div className="space-y-3">
          <CardSkeleton rows={3} />
          <CardSkeleton rows={3} />
        </div>
      ) : classesQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải danh sách lớp' : 'Failed to load classes'}
          description={extractErrorMessage(classesQuery.error)}
          onRetry={() => void classesQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : classes.length === 0 ? (
        <EmptyState
          icon={<BookOpen className="h-5 w-5" />}
          title={isVi ? 'Bạn chưa được phân công lớp nào' : 'No classes assigned yet'}
          description={
            isVi
              ? 'Khi quản trị viên phân công lớp giảng dạy, sổ đầu bài của từng buổi học sẽ hiển thị tại đây.'
              : 'Once classes are assigned to you, session logbook entries will appear here.'
          }
        />
      ) : logbookQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải sổ đầu bài' : 'Failed to load session logbook'}
          description={extractErrorMessage(logbookQuery.error)}
          onRetry={() => void logbookQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : logbookEntries.length === 0 ? (
        <EmptyState
          icon={<FileText className="h-5 w-5" />}
          title={isVi ? 'Chưa có buổi học nào' : 'No sessions scheduled yet'}
          description={
            isVi
              ? 'Lớp học này chưa có lịch buổi học để ghi sổ đầu bài.'
              : 'This class does not have any scheduled sessions to log yet.'
          }
        />
      ) : (
        <div className="space-y-3">
          {logbookEntries.map((entry) => {
            const isLogged = Boolean(entry.logbookId);
            return (
              <Card key={entry.classSessionId} padding="md" className="print:break-inside-avoid">
                <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
                  <div className="space-y-1.5 min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="inline-flex items-center gap-1.5 text-ds-sm font-semibold text-fg">
                        <CalendarDays className="h-4 w-4 text-fg-secondary shrink-0" />
                        {formatDateRange(entry.startsAt, entry.endsAt, locale)}
                      </span>
                      <Badge tone={isLogged ? 'success' : 'warning'}>
                        {isLogged
                          ? isVi
                            ? 'Đã ghi sổ'
                            : 'Logged'
                          : isVi
                            ? 'Chưa ghi sổ'
                            : 'Unlogged'}
                      </Badge>
                      <Badge tone={sessionStatusTone(entry.sessionStatus)}>
                        {entry.sessionStatus}
                      </Badge>
                      {isLogged && (
                        <Badge
                          tone={entry.shareHomeworkWithStudents ? 'info' : 'neutral'}
                          icon={
                            entry.shareHomeworkWithStudents ? (
                              <Eye className="h-3 w-3" />
                            ) : (
                              <EyeOff className="h-3 w-3" />
                            )
                          }
                        >
                          {entry.shareHomeworkWithStudents
                            ? isVi
                              ? 'Chia sẻ BTVN với học viên'
                              : 'Homework shared with students'
                            : isVi
                              ? 'BTVN chỉ nội bộ'
                              : 'Homework internal only'}
                        </Badge>
                      )}
                    </div>

                    <h3 className="text-ds-base font-semibold text-fg">
                      {entry.topicTaught ||
                        entry.sessionTopicTitle ||
                        (isVi ? 'Chưa đặt chủ đề buổi học' : 'Untitled session topic')}
                    </h3>
                  </div>

                  <div className="shrink-0 print:hidden">
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<Edit3 className="h-3.5 w-3.5" />}
                      onClick={() => openLogbookDialog(entry)}
                    >
                      {isLogged
                        ? isVi
                          ? 'Chỉnh sửa sổ'
                          : 'Edit Logbook'
                        : isVi
                          ? 'Ghi sổ đầu bài'
                          : 'Record Logbook'}
                    </Button>
                  </div>
                </div>

                {isLogged ? (
                  <div className="mt-4 grid gap-3 sm:grid-cols-2 border-t border-border-subtle pt-3 text-ds-sm">
                    <div className="space-y-1">
                      <div className="text-ds-xs font-medium text-fg-secondary uppercase tracking-wide">
                        {isVi ? 'Tóm tắt nội dung đã dạy' : 'Lesson Summary'}
                      </div>
                      <p className="text-fg whitespace-pre-wrap">{entry.lessonSummary || '-'}</p>
                    </div>

                    <div className="space-y-1">
                      <div className="text-ds-xs font-medium text-fg-secondary uppercase tracking-wide">
                        {isVi ? 'Bài tập về nhà' : 'Homework Assigned'}
                      </div>
                      <p className="text-fg whitespace-pre-wrap">
                        {entry.homeworkAssigned || (isVi ? 'Không có' : 'None')}
                      </p>
                    </div>

                    {entry.generalRemarks && (
                      <div className="space-y-1 sm:col-span-2">
                        <div className="text-ds-xs font-medium text-fg-secondary uppercase tracking-wide">
                          {isVi ? 'Nhận xét chung' : 'General Remarks'}
                        </div>
                        <p className="text-fg whitespace-pre-wrap">{entry.generalRemarks}</p>
                      </div>
                    )}
                  </div>
                ) : (
                  <p className="mt-3 text-ds-sm text-fg-secondary italic">
                    {isVi
                      ? 'Chưa có ghi chép sổ đầu bài cho buổi học này.'
                      : 'No logbook record entered for this session yet.'}
                  </p>
                )}

                <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-border-subtle pt-3 text-ds-xs text-fg-secondary">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="inline-flex items-center gap-1 font-medium text-fg">
                      <Users className="h-3.5 w-3.5 text-fg-secondary" />
                      {isVi
                        ? `Có mặt: ${entry.presentCount} · Vắng: ${entry.absentCount}`
                        : `Present: ${entry.presentCount} · Absent: ${entry.absentCount}`}
                    </span>
                    {entry.absentStudentNames.length > 0 && (
                      <div className="flex flex-wrap items-center gap-1">
                        {entry.absentStudentNames.map((name, idx) => (
                          <Badge key={`${entry.classSessionId}-abs-${idx}`} tone="danger">
                            {name}
                          </Badge>
                        ))}
                      </div>
                    )}
                  </div>
                  {entry.loggedAt && (
                    <span>
                      {isVi ? 'Cập nhật:' : 'Logged:'} {formatDateTime(entry.loggedAt, locale)}
                    </span>
                  )}
                </div>
              </Card>
            );
          })}
        </div>
      )}
    </div>
  );

  // --- Tab 2 Content: Lesson Plan (Pro) ---

  const lessonPlanData = lessonPlanQuery.data;
  const lessonPlanTabContent = (
    <div className="space-y-4">
      {entitlementsQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : !hasLessonPlanFeature ? (
        <Card padding="lg" className="border-accent/30 bg-surface/40">
          <div className="flex flex-col items-center text-center max-w-lg mx-auto py-4 space-y-3">
            <div className="flex h-12 w-12 items-center justify-center rounded-full bg-accent-bg text-accent">
              <Crown className="h-6 w-6" />
            </div>
            <Badge tone="accent" icon={<Lock className="h-3 w-3" />}>
              {isVi ? 'Tính năng gói Pro' : 'Pro Plan Feature'}
            </Badge>
            <h3 className="text-ds-lg font-semibold text-fg">
              {isVi
                ? 'Kế hoạch bài giảng (Lesson Plan)'
                : 'Structured Lesson Plans'}
            </h3>
            <p className="text-ds-sm text-fg-secondary">
              {isVi
                ? 'Xây dựng lộ trình từng buổi học, theo dõi tiến độ hoàn thành giáo án so với số buổi đã dạy thực tế và liên kết tài liệu/bài tập. Nâng cấp lên gói Pro để mở khóa tính năng này cho trung tâm của bạn.'
                : 'Plan session-by-session syllabi, track completion against actual taught sessions, and link materials or assignments. Upgrade to the Pro plan to unlock Lesson Plans for your center.'}
            </p>
          </div>
        </Card>
      ) : (
        <>
          <Card padding="md">
            <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
              <div className="w-full sm:max-w-sm">
                <Select
                  label={isVi ? 'Chọn lớp học' : 'Select class'}
                  placeholder={isVi ? 'Chọn lớp...' : 'Choose a class...'}
                  value={selectedClassId}
                  onValueChange={setSelectedClassId}
                  options={classOptions}
                  disabled={classesQuery.isLoading || classes.length === 0}
                />
              </div>
              <Button
                variant="accent"
                size="sm"
                leftIcon={<Plus className="h-4 w-4" />}
                onClick={openCreateLessonPlanDialog}
                disabled={!selectedClassId}
              >
                {isVi ? 'Thêm mục bài giảng' : 'Add Lesson Item'}
              </Button>
            </div>
          </Card>

          {lessonPlanQuery.isLoading ? (
            <CardSkeleton rows={4} />
          ) : lessonPlanQuery.isError ? (
            <ErrorState
              title={isVi ? 'Không thể tải kế hoạch bài giảng' : 'Failed to load lesson plan'}
              description={extractErrorMessage(lessonPlanQuery.error)}
              onRetry={() => void lessonPlanQuery.refetch()}
              retryLabel={isVi ? 'Thử lại' : 'Retry'}
            />
          ) : !lessonPlanData ? (
            <EmptyState
              icon={<ListChecks className="h-5 w-5" />}
              title={isVi ? 'Chọn một lớp để xem giáo án' : 'Select a class to view its lesson plan'}
            />
          ) : (
            <>
              {/* Progress Overview */}
              <Card padding="md">
                <CardHeader
                  title={isVi ? 'Tiến độ giảng dạy' : 'Teaching Progress'}
                  description={lessonPlanData.className}
                  action={
                    <label className="inline-flex cursor-pointer items-center gap-2 text-ds-xs font-medium text-fg">
                      <input
                        type="checkbox"
                        className="h-4 w-4 rounded border-border-subtle accent-accent"
                        checked={Boolean(lessonPlanData.shareLessonPlanWithStudents)}
                        disabled={toggleShareLessonPlanMutation.isPending}
                        onChange={(e) => toggleShareLessonPlanMutation.mutate(e.target.checked)}
                      />
                      <span>
                        {isVi ? 'Chia sẻ kế hoạch bài giảng với học sinh' : 'Share lesson plan with students'}
                      </span>
                    </label>
                  }
                />
                <div className="mt-4 grid gap-4 sm:grid-cols-2">
                  <div className="space-y-2">
                    <Progress
                      value={lessonPlanData.completedItems}
                      max={Math.max(1, lessonPlanData.totalItems)}
                      tone="success"
                      label={
                        isVi
                          ? `Mục giáo án hoàn thành (${lessonPlanData.completedItems}/${lessonPlanData.totalItems})`
                          : `Plan items completed (${lessonPlanData.completedItems}/${lessonPlanData.totalItems})`
                      }
                    />
                  </div>
                  <div className="space-y-2">
                    <Progress
                      value={lessonPlanData.taughtSessionsCount}
                      max={Math.max(1, lessonPlanData.plannedSessionsCount)}
                      tone="accent"
                      label={
                        isVi
                          ? `Số buổi đã dạy thực tế (${lessonPlanData.taughtSessionsCount}/${lessonPlanData.plannedSessionsCount})`
                          : `Actual sessions taught (${lessonPlanData.taughtSessionsCount}/${lessonPlanData.plannedSessionsCount})`
                      }
                    />
                  </div>
                </div>
              </Card>

              {/* Checklist */}
              {sortedPlanItems.length === 0 ? (
                <EmptyState
                  icon={<ListChecks className="h-5 w-5" />}
                  title={isVi ? 'Chưa có mục bài giảng nào' : 'No lesson plan items yet'}
                  description={
                    isVi
                      ? 'Thêm từng buổi học vào kế hoạch để theo dõi tiến độ giảng dạy cho lớp này.'
                      : 'Add session topics to build a structured syllabus checklist for this class.'
                  }
                />
              ) : (
                <Card padding="none">
                  <ul className="divide-y divide-border-subtle">
                    {sortedPlanItems.map((item) => (
                      <li
                        key={item.id}
                        className={cn(
                          'flex items-start justify-between gap-3 p-4 transition-colors',
                          item.isCompleted && 'bg-surface/50'
                        )}
                      >
                        <div className="flex items-start gap-3 min-w-0">
                          <Checkbox
                            checked={item.isCompleted}
                            disabled={toggleLessonPlanMutation.isPending}
                            onCheckedChange={(checked) =>
                              toggleLessonPlanMutation.mutate({
                                itemId: item.id,
                                completed: checked,
                              })
                            }
                            className="mt-0.5"
                          />
                          <div className="min-w-0 space-y-1">
                            <div className="flex flex-wrap items-center gap-2">
                              <Badge tone={item.isCompleted ? 'success' : 'neutral'}>
                                {isVi ? `Buổi ${item.sessionNumber}` : `Session ${item.sessionNumber}`}
                              </Badge>
                              <span
                                className={cn(
                                  'text-ds-sm font-semibold text-fg',
                                  item.isCompleted && 'line-through text-fg-secondary'
                                )}
                              >
                                {item.title}
                              </span>
                            </div>
                            {item.objectives && (
                              <p className="text-ds-xs text-fg-secondary whitespace-pre-wrap">
                                {item.objectives}
                              </p>
                            )}
                            {item.isCompleted && item.completedAt && (
                              <p className="text-ds-xs text-success inline-flex items-center gap-1">
                                <CheckCircle2 className="h-3.5 w-3.5" />
                                {isVi ? 'Hoàn thành lúc' : 'Completed'}{' '}
                                {formatDateTime(item.completedAt, locale)}
                              </p>
                            )}
                          </div>
                        </div>

                        <div className="flex items-center gap-1 shrink-0">
                          <IconButton
                            aria-label={isVi ? 'Sửa mục bài giảng' : 'Edit lesson plan item'}
                            size="sm"
                            onClick={() => openEditLessonPlanDialog(item)}
                          >
                            <Edit3 className="h-4 w-4" />
                          </IconButton>
                          <IconButton
                            aria-label={isVi ? 'Xóa mục bài giảng' : 'Delete lesson plan item'}
                            variant="danger"
                            size="sm"
                            onClick={() => setDeletingPlanItem(item)}
                          >
                            <Trash2 className="h-4 w-4" />
                          </IconButton>
                        </div>
                      </li>
                    ))}
                  </ul>
                </Card>
              )}
            </>
          )}
        </>
      )}
    </div>
  );

  // --- Tab 3 Content: Schedule Requests (Leave / Reschedule) ---

  const requestsTabContent = (
    <div className="space-y-4">
      <Card padding="md">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
          <div className="w-full sm:max-w-xs">
            <Select
              label={isVi ? 'Lọc theo trạng thái' : 'Filter by status'}
              value={requestStatusFilter}
              onValueChange={setRequestStatusFilter}
              options={[
                { value: 'ALL', label: isVi ? 'Tất cả trạng thái' : 'All statuses' },
                { value: 'Pending', label: isVi ? 'Chờ duyệt' : 'Pending' },
                { value: 'Approved', label: isVi ? 'Đã duyệt' : 'Approved' },
                { value: 'Rejected', label: isVi ? 'Từ chối' : 'Rejected' },
              ]}
            />
          </div>
          <Button
            variant="accent"
            size="sm"
            leftIcon={<Send className="h-4 w-4" />}
            onClick={openNewRequestDialog}
          >
            {isVi ? 'Tạo yêu cầu mới' : 'New Request'}
          </Button>
        </div>
      </Card>

      {scheduleRequestsQuery.isLoading ? (
        <div className="space-y-3">
          <CardSkeleton rows={3} />
          <CardSkeleton rows={3} />
        </div>
      ) : scheduleRequestsQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải danh sách yêu cầu' : 'Failed to load schedule requests'}
          description={extractErrorMessage(scheduleRequestsQuery.error)}
          onRetry={() => void scheduleRequestsQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : filteredRequests.length === 0 ? (
        <EmptyState
          icon={<CalendarClock className="h-5 w-5" />}
          title={isVi ? 'Chưa có yêu cầu xin nghỉ / đổi lịch' : 'No schedule requests found'}
          description={
            isVi
              ? 'Khi bạn cần xin nghỉ dạy hoặc đề xuất dời lịch buổi học, hãy gửi yêu cầu để quản trị viên duyệt.'
              : 'Submit a leave or reschedule request when you need a substitute or makeup session.'
          }
        />
      ) : (
        <div className="space-y-3">
          {filteredRequests.map((req) => (
            <Card key={req.id} padding="md">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge tone={req.requestType === 'Leave' ? 'info' : 'accent'}>
                      {req.requestType === 'Leave'
                        ? isVi
                          ? 'Xin nghỉ dạy'
                          : 'Leave'
                        : isVi
                          ? 'Đề xuất đổi lịch'
                          : 'Reschedule'}
                    </Badge>
                    <Badge tone={statusBadgeTone(req.status)}>
                      {req.status === 'Pending'
                        ? isVi
                          ? 'Chờ duyệt'
                          : 'Pending'
                        : req.status === 'Approved'
                          ? isVi
                            ? 'Đã duyệt'
                            : 'Approved'
                          : isVi
                            ? 'Từ chối'
                            : 'Rejected'}
                    </Badge>
                    <span className="text-ds-xs text-fg-secondary">
                      {isVi ? 'Gửi lúc' : 'Submitted'}: {formatDateTime(req.createdAt, locale)}
                    </span>
                  </div>
                  <h3 className="text-ds-base font-semibold text-fg">{req.className}</h3>
                  <p className="text-ds-sm text-fg-secondary">
                    {isVi ? 'Buổi gốc' : 'Original session'}:{' '}
                    {formatDateRange(req.sessionStartsAt, req.sessionEndsAt, locale)}
                  </p>
                </div>
              </div>

              <div className="mt-3 space-y-2 border-t border-border-subtle pt-3 text-ds-sm">
                <div>
                  <span className="font-medium text-fg">{isVi ? 'Lý do:' : 'Reason:'} </span>
                  <span className="text-fg-secondary whitespace-pre-wrap">{req.reason}</span>
                </div>

                {req.proposedMakeupStartsAt && req.proposedMakeupEndsAt && (
                  <div className="text-ds-sm text-fg-secondary">
                    <span className="font-medium text-fg">
                      {isVi ? 'Lịch dạy bù đề xuất:' : 'Proposed makeup:'}{' '}
                    </span>
                    {formatDateRange(req.proposedMakeupStartsAt, req.proposedMakeupEndsAt, locale)}
                  </div>
                )}

                {req.proposedSubstituteTeacherName && (
                  <div className="text-ds-sm text-fg-secondary">
                    <span className="font-medium text-fg">
                      {isVi ? 'Giáo viên dạy thay đề xuất:' : 'Proposed substitute:'}{' '}
                    </span>
                    {req.proposedSubstituteTeacherName}
                  </div>
                )}

                {req.adminNote && (
                  <div className="rounded-control border border-border bg-surface p-3 text-ds-sm">
                    <div className="text-ds-xs font-semibold text-fg uppercase tracking-wide">
                      {isVi ? 'Phản hồi từ quản trị viên' : 'Admin Note'}
                    </div>
                    <p className="mt-1 text-fg-secondary whitespace-pre-wrap">{req.adminNote}</p>
                    {req.reviewedAt && (
                      <p className="mt-1 text-ds-xs text-fg-secondary">
                        {isVi ? 'Duyệt lúc' : 'Reviewed'}: {formatDateTime(req.reviewedAt, locale)}
                      </p>
                    )}
                  </div>
                )}
              </div>
            </Card>
          ))}
        </div>
      )}
    </div>
  );

  // --- Tab 4 Content: My Teaching Hours (ADR-053 Read-Only) ---

  const hoursData = teachingHoursQuery.data;
  const subAndMakeupCount =
    (hoursData?.substituteSessionsCount ?? 0) + (hoursData?.makeupSessionsCount ?? 0);

  const teachingHoursTabContent = (
    <div className="space-y-4">
      <Card padding="md">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
          <div className="grid grid-cols-2 gap-3 w-full sm:max-w-sm">
            <Select
              label={isVi ? 'Tháng' : 'Month'}
              value={String(hoursMonth)}
              onValueChange={(v) => setHoursMonth(Number(v))}
              options={monthOptions}
            />
            <Select
              label={isVi ? 'Năm' : 'Year'}
              value={String(hoursYear)}
              onValueChange={(v) => setHoursYear(Number(v))}
              options={yearOptions}
            />
          </div>
          <Badge tone="neutral" icon={<Clock className="h-3.5 w-3.5" />}>
            {isVi
              ? 'Thống kê giờ dạy chỉ đọc (không bao gồm đơn giá)'
              : 'Read-only teaching hours summary'}
          </Badge>
        </div>
      </Card>

      {teachingHoursQuery.isLoading ? (
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <CardSkeleton rows={2} />
          <CardSkeleton rows={2} />
          <CardSkeleton rows={2} />
          <CardSkeleton rows={2} />
        </div>
      ) : teachingHoursQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải thống kê giờ dạy' : 'Failed to load teaching hours'}
          description={extractErrorMessage(teachingHoursQuery.error)}
          onRetry={() => void teachingHoursQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : (
        <>
          <div className="grid gap-3 grid-cols-1 sm:grid-cols-2 lg:grid-cols-4">
            <StatCard
              label={isVi ? 'Tổng số buổi dạy' : 'Total Sessions'}
              value={hoursData?.totalSessionsCount ?? 0}
              icon={<CalendarDays className="h-4 w-4" />}
            />
            <StatCard
              label={isVi ? 'Tổng số giờ dạy' : 'Total Hours'}
              value={formatHours(hoursData?.totalHours ?? 0, isVi)}
              tone="info"
              icon={<Clock className="h-4 w-4" />}
            />
            <StatCard
              label={isVi ? 'Buổi chính thức' : 'Regular Sessions'}
              value={hoursData?.regularSessionsCount ?? 0}
              tone="success"
              icon={<UserCheck className="h-4 w-4" />}
            />
            <StatCard
              label={isVi ? 'Dạy thay / Dạy bù' : 'Substitute / Makeup'}
              value={subAndMakeupCount}
              hint={
                isVi
                  ? `${hoursData?.substituteSessionsCount ?? 0} dạy thay · ${hoursData?.makeupSessionsCount ?? 0} dạy bù`
                  : `${hoursData?.substituteSessionsCount ?? 0} substitute · ${hoursData?.makeupSessionsCount ?? 0} makeup`
              }
              tone="warning"
              icon={<AlertTriangle className="h-4 w-4" />}
            />
          </div>

          <Card padding="md">
            <CardHeader
              title={isVi ? 'Chi tiết các buổi dạy trong tháng' : 'Monthly Session Breakdown'}
              description={
                isVi
                  ? `Tháng ${hoursMonth}/${hoursYear}`
                  : `${monthOptions[hoursMonth - 1]?.label ?? hoursMonth} ${hoursYear}`
              }
              className="mb-4"
            />
            <DataTable
              data={hoursData?.sessions ?? []}
              columns={teachingHoursColumns}
              getRowId={(row) => row.sessionId}
              searchable
              searchPlaceholder={isVi ? 'Tìm lớp, phòng hoặc chủ đề...' : 'Search class, room, or topic...'}
              pageSize={15}
              emptyTitle={isVi ? 'Không có buổi dạy nào trong tháng này' : 'No teaching sessions in this month'}
              emptyDescription={
                isVi
                  ? 'Các buổi học đã hoàn thành hoặc có mặt giảng dạy trong tháng sẽ hiển thị tại đây.'
                  : 'Completed or taught sessions for the selected month will appear here.'
              }
            />
          </Card>
        </>
      )}
    </div>
  );

  // --- Main Render ---

  return (
    <div className="space-y-5">
      <div className="space-y-2 print:hidden">
        <Breadcrumb
          items={[
            { label: isVi ? 'Giáo viên' : 'Teacher', to: to('/teacher') },
            { label: isVi ? 'Sổ đầu bài & Giờ dạy' : 'Logbook & Teaching' },
          ]}
        />
        <div>
          <h1 className="text-ds-xl font-semibold tracking-tight text-fg">
            {isVi ? 'Sổ đầu bài & Kế hoạch giảng dạy' : 'Session Logbook & Teaching Operations'}
          </h1>
          <p className="text-ds-sm text-fg-secondary mt-1">
            {isVi
              ? 'Ghi nhận nội dung giảng dạy, theo dõi giáo án, gửi yêu cầu xin nghỉ/đổi lịch và tra cứu giờ dạy hàng tháng.'
              : 'Record session logbooks, track lesson plans, manage leave or reschedule requests, and review monthly teaching hours.'}
          </p>
        </div>
      </div>

      <Tabs
        value={activeTab}
        onValueChange={setActiveTab}
        items={[
          {
            value: 'logbook',
            label: isVi ? 'Sổ đầu bài' : 'Session Logbook',
            icon: <ClipboardList className="h-4 w-4" />,
            content: logbookTabContent,
          },
          {
            value: 'lesson-plan',
            label: isVi ? 'Kế hoạch bài giảng' : 'Lesson Plan',
            icon: <ListChecks className="h-4 w-4" />,
            content: lessonPlanTabContent,
          },
          {
            value: 'requests',
            label: isVi ? 'Xin nghỉ / Đổi lịch' : 'Schedule Requests',
            icon: <CalendarClock className="h-4 w-4" />,
            content: requestsTabContent,
          },
          {
            value: 'teaching-hours',
            label: isVi ? 'Giờ dạy của tôi' : 'My Teaching Hours',
            icon: <Clock className="h-4 w-4" />,
            content: teachingHoursTabContent,
          },
        ]}
      />

      {/* Dialog 1: Record / Edit Session Logbook */}
      <Dialog
        open={Boolean(editingLogbookSession)}
        onOpenChange={(open) => {
          if (!open) setEditingLogbookSession(null);
        }}
        size="lg"
        title={
          editingLogbookSession?.logbookId
            ? isVi
              ? 'Chỉnh sửa sổ đầu bài'
              : 'Edit Session Logbook'
            : isVi
              ? 'Ghi sổ đầu bài'
              : 'Record Session Logbook'
        }
        description={
          editingLogbookSession
            ? `${editingLogbookSession.className} · ${formatDateRange(
                editingLogbookSession.startsAt,
                editingLogbookSession.endsAt,
                locale
              )}`
            : undefined
        }
        footer={
          <>
            <Button variant="secondary" onClick={() => setEditingLogbookSession(null)}>
              {isVi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              variant="accent"
              loading={saveLogbookMutation.isPending}
              onClick={handleSaveLogbook}
            >
              {isVi ? 'Lưu sổ đầu bài' : 'Save Logbook'}
            </Button>
          </>
        }
      >
        <div className="space-y-4">
          <Input
            label={isVi ? 'Chủ đề đã dạy' : 'Topic Taught'}
            required
            value={topicTaught}
            onChange={(e) => setTopicTaught(e.target.value)}
            placeholder={isVi ? 'VD: Chương 3 - Đạo hàm và ứng dụng' : 'e.g., Unit 3 - Derivatives & Applications'}
          />
          <Textarea
            label={isVi ? 'Tóm tắt nội dung bài học' : 'Lesson Summary'}
            required
            rows={4}
            value={lessonSummary}
            onChange={(e) => setLessonSummary(e.target.value)}
            placeholder={
              isVi
                ? 'Ghi tóm tắt kiến thức trọng tâm, tiến độ hoàn thành trong buổi...'
                : 'Summarize key concepts covered and class progress...'
            }
          />
          <Textarea
            label={isVi ? 'Bài tập về nhà' : 'Homework Assigned'}
            rows={3}
            value={homeworkAssigned}
            onChange={(e) => setHomeworkAssigned(e.target.value)}
            placeholder={
              isVi ? 'Ghi rõ bài tập, trang sách hoặc hạn nộp (nếu có)...' : 'Specify exercises, pages, or due date (optional)...'
            }
          />
          <Textarea
            label={isVi ? 'Nhận xét chung' : 'General Remarks'}
            rows={2}
            value={generalRemarks}
            onChange={(e) => setGeneralRemarks(e.target.value)}
            placeholder={
              isVi ? 'Tình hình nề nếp, mức độ tiếp thu của lớp...' : 'Class engagement, discipline, or follow-up notes...'
            }
          />
          <Switch
            checked={shareHomeworkWithStudents}
            onCheckedChange={setShareHomeworkWithStudents}
            label={isVi ? 'Chia sẻ bài tập về nhà với học viên' : 'Share homework with students'}
            description={
              isVi
                ? 'Học viên và phụ huynh có thể xem mục bài tập về nhà trên cổng học tập.'
                : 'Students and parents can view the assigned homework in their portal.'
            }
          />
        </div>
      </Dialog>

      {/* Dialog 2: Create / Edit Lesson Plan Item */}
      <Dialog
        open={lessonPlanDialogOpen}
        onOpenChange={(open) => {
          setLessonPlanDialogOpen(open);
          if (!open) setEditingPlanItem(null);
        }}
        title={
          editingPlanItem
            ? isVi
              ? 'Chỉnh sửa mục bài giảng'
              : 'Edit Lesson Plan Item'
            : isVi
              ? 'Thêm mục bài giảng'
              : 'Add Lesson Plan Item'
        }
        footer={
          <>
            <Button variant="secondary" onClick={() => setLessonPlanDialogOpen(false)}>
              {isVi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              variant="accent"
              loading={upsertLessonPlanMutation.isPending}
              onClick={handleSaveLessonPlanItem}
            >
              {isVi ? 'Lưu' : 'Save'}
            </Button>
          </>
        }
      >
        <div className="space-y-4">
          <div className="grid grid-cols-2 gap-3">
            <Input
              type="number"
              min={1}
              required
              label={isVi ? 'Buổi số' : 'Session #'}
              value={planSessionNumber}
              onChange={(e) => setPlanSessionNumber(e.target.value)}
            />
            <Input
              type="number"
              min={0}
              required
              label={isVi ? 'Thứ tự hiển thị' : 'Order Index'}
              value={planOrderIndex}
              onChange={(e) => setPlanOrderIndex(e.target.value)}
            />
          </div>
          <Input
            label={isVi ? 'Tiêu đề bài giảng' : 'Lesson Title'}
            required
            value={planTitle}
            onChange={(e) => setPlanTitle(e.target.value)}
            placeholder={isVi ? 'VD: Ôn tập ngữ pháp thì hiện tại hoàn thành' : 'e.g., Present Perfect Review'}
          />
          <Textarea
            label={isVi ? 'Mục tiêu bài học' : 'Learning Objectives'}
            rows={3}
            value={planObjectives}
            onChange={(e) => setPlanObjectives(e.target.value)}
            placeholder={
              isVi
                ? 'Học viên nắm được cấu trúc, thực hành 20 câu bài tập...'
                : 'Key outcomes, activities, or skills to master...'
            }
          />
        </div>
      </Dialog>

      {/* Confirm Delete Lesson Plan Item */}
      <ConfirmDialog
        open={Boolean(deletingPlanItem)}
        onOpenChange={(open) => {
          if (!open) setDeletingPlanItem(null);
        }}
        title={isVi ? 'Xóa mục bài giảng?' : 'Delete lesson plan item?'}
        description={
          deletingPlanItem
            ? isVi
              ? `Bạn có chắc muốn xóa "${deletingPlanItem.title}" khỏi kế hoạch bài giảng?`
              : `Are you sure you want to remove "${deletingPlanItem.title}" from the lesson plan?`
            : ''
        }
        confirmLabel={isVi ? 'Xóa' : 'Delete'}
        cancelLabel={isVi ? 'Hủy' : 'Cancel'}
        destructive
        loading={deleteLessonPlanMutation.isPending}
        onConfirm={() => {
          if (deletingPlanItem) {
            deleteLessonPlanMutation.mutate(deletingPlanItem.id);
          }
        }}
      />

      {/* Dialog 3: New Schedule Request */}
      <Dialog
        open={requestDialogOpen}
        onOpenChange={setRequestDialogOpen}
        size="lg"
        title={isVi ? 'Tạo yêu cầu xin nghỉ / đổi lịch' : 'New Schedule Request'}
        description={
          isVi
            ? 'Yêu cầu sẽ được gửi tới quản trị viên để phê duyệt và sắp xếp dạy thay hoặc dạy bù.'
            : 'Your request will be sent to the administrator for review and approval.'
        }
        footer={
          <>
            <Button variant="secondary" onClick={() => setRequestDialogOpen(false)}>
              {isVi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              variant="accent"
              loading={createRequestMutation.isPending}
              onClick={handleSubmitScheduleRequest}
            >
              {isVi ? 'Gửi yêu cầu' : 'Submit Request'}
            </Button>
          </>
        }
      >
        <div className="space-y-4">
          <Select
            label={isVi ? 'Chọn buổi dạy' : 'Select session'}
            required
            placeholder={
              upcomingSessions.length === 0
                ? isVi
                  ? 'Không có buổi dạy sắp tới'
                  : 'No upcoming sessions available'
                : isVi
                  ? 'Chọn buổi dạy...'
                  : 'Choose a session...'
            }
            value={reqSessionId}
            onValueChange={setReqSessionId}
            options={upcomingSessions.map((s) => ({
              value: s.id,
              label: `${s.className} · ${formatDateRange(s.startsAt, s.endsAt, locale)}${
                s.topicTitle ? ` (${s.topicTitle})` : ''
              }`,
            }))}
            disabled={upcomingSessions.length === 0}
          />

          <div className="space-y-1.5">
            <div className="text-ds-sm font-medium text-fg">
              {isVi ? 'Loại yêu cầu' : 'Request Type'}
            </div>
            <RadioGroup
              orientation="horizontal"
              value={reqType}
              onValueChange={(v) => setReqType(v as ScheduleRequestType)}
              options={[
                {
                  value: 'Leave',
                  label: isVi ? 'Xin nghỉ dạy (Leave)' : 'Leave',
                  description: isVi ? 'Cần sắp xếp giáo viên dạy thay' : 'Request a substitute teacher',
                },
                {
                  value: 'Reschedule',
                  label: isVi ? 'Đổi lịch / Dạy bù (Reschedule)' : 'Reschedule',
                  description: isVi ? 'Đề xuất thời gian dạy bù khác' : 'Propose a makeup time slot',
                },
              ]}
            />
          </div>

          <Textarea
            label={isVi ? 'Lý do' : 'Reason'}
            required
            rows={3}
            value={reqReason}
            onChange={(e) => setReqReason(e.target.value)}
            placeholder={
              isVi ? 'Nêu rõ lý do xin nghỉ hoặc cần đổi lịch...' : 'Explain the reason for your request...'
            }
          />

          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              type="datetime-local"
              label={
                isVi
                  ? 'Bắt đầu dạy bù đề xuất (tùy chọn)'
                  : 'Proposed Makeup Start (optional)'
              }
              value={reqMakeupStart}
              onChange={(e) => setReqMakeupStart(e.target.value)}
            />
            <Input
              type="datetime-local"
              label={
                isVi
                  ? 'Kết thúc dạy bù đề xuất (tùy chọn)'
                  : 'Proposed Makeup End (optional)'
              }
              value={reqMakeupEnd}
              onChange={(e) => setReqMakeupEnd(e.target.value)}
            />
          </div>
        </div>
      </Dialog>
    </div>
  );
}
