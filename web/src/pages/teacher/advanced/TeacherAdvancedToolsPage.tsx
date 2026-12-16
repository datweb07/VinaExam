import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Award,
  BookOpenCheck,
  CalendarClock,
  CheckCircle2,
  Crown,
  ExternalLink,
  Link2,
  Lock,
  Plus,
  Sparkles,
  Target,
  Trash2,
  UserCheck,
  UserPlus,
  Users,
  XCircle,
} from 'lucide-react';
import { type FormEvent, useMemo, useState } from 'react';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Checkbox,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Progress,
  Select,
  Switch,
  Tabs,
  Textarea,
  useToast,
  type BadgeTone,
  type TabItem,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  ClassEnrollmentDetailDto,
  ClassGroupDto,
  PagedResult,
  QuestionDto,
} from '../../../lib/types';

// --- Local DTO Types matching Phase8ClassroomFeatures.cs ---

interface ClassTeachingAssistantDto {
  id: string;
  classGroupId: string;
  userId: string;
  fullName: string;
  email: string;
  canTakeAttendance: boolean;
  canGradeAssignments: boolean;
  canManageMaterials: boolean;
  canViewRoster: boolean;
  canModerateDiscussions: boolean;
  canEditGradebook: boolean;
  isActive: boolean;
  createdAt: string;
}

interface TaCandidateDto {
  userId: string;
  fullName: string;
  email: string;
}

interface ClassTeachingAssistantOverviewDto {
  hasProFeature: boolean;
  assistants: ClassTeachingAssistantDto[];
  candidates: TaCandidateDto[];
}

interface ConferenceSlotDto {
  id: string;
  teacherId: string;
  teacherName: string;
  classGroupId?: string | null;
  className?: string | null;
  startsAt: string;
  endsAt: string;
  locationOrMeetingUrl?: string | null;
  notes?: string | null;
  status: 'Open' | 'Booked' | 'Completed' | 'Cancelled' | string;
  bookedByParentUserId?: string | null;
  parentName?: string | null;
  studentId?: string | null;
  studentName?: string | null;
  bookedAt?: string | null;
  parentNote?: string | null;
  teacherSummary?: string | null;
}

interface StudyGroupMemberDto {
  studentId: string;
  studentName: string;
  isLeader: boolean;
}

interface ClassStudyGroupDto {
  id: string;
  classGroupId: string;
  name: string;
  description?: string | null;
  members: StudyGroupMemberDto[];
}

interface ClassAssignmentLiteDto {
  id: string;
  classGroupId: string;
  title: string;
  dueAt: string;
  maxScore: number;
  submissionCount: number;
  isGroupAssignment?: boolean;
}

interface GradeGroupAssignmentResultDto {
  updatedStudentCount: number;
  appliedScore: number;
}

interface LearningOutcomeMappingDto {
  id: string;
  learningOutcomeId: string;
  targetType: 'Question' | 'Assignment' | string;
  targetId: string;
  targetLabel: string;
  weight: number;
}

interface LearningOutcomeSummaryDto {
  id: string;
  courseId: string;
  code: string;
  title: string;
  description?: string | null;
  displayOrder: number;
  mappedQuestionCount: number;
  mappedAssignmentCount: number;
  attainmentPercent?: number | null;
  sampleCount: number;
  mappings: LearningOutcomeMappingDto[];
}

interface CourseLearningOutcomesOverviewDto {
  hasProFeature: boolean;
  courseId: string;
  outcomes: LearningOutcomeSummaryDto[];
}

const NONE_VALUE = '__none__';

function formatDateTime(iso: string, intlLocale: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(intlLocale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(date);
}

function formatShortDate(iso: string, intlLocale: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(intlLocale, {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(date);
}

function defaultDateTimeLocal(offsetHours: number): string {
  const d = new Date(Date.now() + offsetHours * 3600_000);
  d.setMinutes(0, 0, 0);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

function conferenceStatusTone(status: string): BadgeTone {
  switch (status) {
    case 'Open':
      return 'info';
    case 'Booked':
      return 'accent';
    case 'Completed':
      return 'success';
    case 'Cancelled':
      return 'danger';
    default:
      return 'neutral';
  }
}

function conferenceStatusLabel(status: string, vi: boolean): string {
  switch (status) {
    case 'Open':
      return vi ? 'Đang mở' : 'Open';
    case 'Booked':
      return vi ? 'Đã đặt' : 'Booked';
    case 'Completed':
      return vi ? 'Hoàn tất' : 'Completed';
    case 'Cancelled':
      return vi ? 'Đã hủy' : 'Cancelled';
    default:
      return status;
  }
}

function attainmentTone(pct: number | null | undefined): 'success' | 'warning' | 'danger' | 'accent' {
  if (pct === null || pct === undefined) return 'accent';
  if (pct >= 80) return 'success';
  if (pct >= 60) return 'warning';
  return 'danger';
}

function isHttpUrl(value: string | null | undefined): boolean {
  if (!value) return false;
  return /^https?:\/\//i.test(value.trim());
}

function ProUpgradeCard({
  title,
  description,
  featureCode,
  vi,
}: {
  title: string;
  description: string;
  featureCode: string;
  vi: boolean;
}) {
  return (
    <Card padding="lg" className="border-accent/30 bg-accent-bg/25">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
        <div className="flex items-start gap-3">
          <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-card bg-accent-bg text-accent">
            <Lock className="h-5 w-5" aria-hidden="true" />
          </div>
          <div className="space-y-1.5">
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="text-ds-base font-semibold text-fg">{title}</h2>
              <Badge tone="accent" icon={<Sparkles className="h-3 w-3" aria-hidden="true" />}>
                Pro
              </Badge>
            </div>
            <p className="text-ds-sm text-fg-secondary max-w-2xl">{description}</p>
            <p className="text-ds-xs text-fg-secondary">
              {vi
                ? `Liên hệ quản trị viên trung tâm để nâng cấp gói dịch vụ mở khóa tính năng (${featureCode}).`
                : `Contact your organization administrator to upgrade your plan and unlock this feature (${featureCode}).`}
            </p>
          </div>
        </div>
      </div>
    </Card>
  );
}

export function TeacherAdvancedToolsPage() {
  const { locale } = useLocale();
  const vi = locale === 'vi';
  const intlLocale = vi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [activeTab, setActiveTab] = useState<string>('ta');
  const [selectedClassId, setSelectedClassId] = useState<string>('');

  // --- Shared Classes Query ---
  const classesQuery = useQuery({
    queryKey: ['teacher-advanced-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];
  const activeClassId = selectedClassId || classes[0]?.id || '';
  const activeClass = useMemo(
    () => classes.find((c) => c.id === activeClassId) ?? null,
    [classes, activeClassId]
  );

  const classOptions = useMemo(
    () =>
      classes.map((cls) => ({
        value: cls.id,
        label: `${cls.code} — ${cls.name}`,
      })),
    [classes]
  );

  // =========================================================================
  // TAB 1: TEACHING ASSISTANTS (TA) — Pro (lms.teaching_assistants)
  // =========================================================================
  const [taUserId, setTaUserId] = useState<string>('');
  const [taCanTakeAttendance, setTaCanTakeAttendance] = useState(true);
  const [taCanGradeAssignments, setTaCanGradeAssignments] = useState(false);
  const [taCanManageMaterials, setTaCanManageMaterials] = useState(true);
  const [taCanViewRoster, setTaCanViewRoster] = useState(true);
  const [taCanModerateDiscussions, setTaCanModerateDiscussions] = useState(true);
  const [taCanEditGradebook, setTaCanEditGradebook] = useState(false);
  const [removingTa, setRemovingTa] = useState<ClassTeachingAssistantDto | null>(null);

  const taQuery = useQuery({
    queryKey: ['teacher-class-tas', activeClassId],
    queryFn: async () =>
      (await api.get<ClassTeachingAssistantOverviewDto>(`/teachers/me/classes/${activeClassId}/teaching-assistants`))
        .data,
    enabled: Boolean(activeClassId) && activeTab === 'ta',
  });

  const upsertTaMutation = useMutation({
    mutationFn: async () => {
      if (!activeClassId || !taUserId) throw new Error(vi ? 'Vui lòng chọn trợ giảng.' : 'Please select a TA.');
      return (
        await api.put<ClassTeachingAssistantDto>(`/teachers/me/classes/${activeClassId}/teaching-assistants`, {
          userId: taUserId,
          canTakeAttendance: taCanTakeAttendance,
          canGradeAssignments: taCanGradeAssignments,
          canManageMaterials: taCanManageMaterials,
          canViewRoster: taCanViewRoster,
          canModerateDiscussions: taCanModerateDiscussions,
          canEditGradebook: taCanEditGradebook,
          isActive: true,
        })
      ).data;
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã lưu phân quyền trợ giảng' : 'Teaching assistant saved',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-class-tas', activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể lưu trợ giảng' : 'Failed to save teaching assistant',
        description: extractErrorMessage(err),
      });
    },
  });

  const removeTaMutation = useMutation({
    mutationFn: async (taId: string) => {
      await api.delete(`/teachers/me/classes/${activeClassId}/teaching-assistants/${taId}`);
    },
    onSuccess: () => {
      setRemovingTa(null);
      toast({
        tone: 'success',
        title: vi ? 'Đã gỡ trợ giảng khỏi lớp' : 'Teaching assistant removed',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-class-tas', activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Gỡ trợ giảng thất bại' : 'Failed to remove teaching assistant',
        description: extractErrorMessage(err),
      });
    },
  });

  function loadTaIntoForm(ta: ClassTeachingAssistantDto) {
    setTaUserId(ta.userId);
    setTaCanTakeAttendance(ta.canTakeAttendance);
    setTaCanGradeAssignments(ta.canGradeAssignments);
    setTaCanManageMaterials(ta.canManageMaterials);
    setTaCanViewRoster(ta.canViewRoster);
    setTaCanModerateDiscussions(ta.canModerateDiscussions);
    setTaCanEditGradebook(ta.canEditGradebook);
  }

  function handleTaSubmit(e: FormEvent) {
    e.preventDefault();
    if (!taUserId) {
      toast({ tone: 'warning', title: vi ? 'Hãy chọn giảng viên để gán trợ giảng' : 'Please select a teacher candidate' });
      return;
    }
    upsertTaMutation.mutate();
  }

  // =========================================================================
  // TAB 2: PARENT-TEACHER CONFERENCES (Free)
  // =========================================================================
  const [confClassId, setConfClassId] = useState<string>(NONE_VALUE);
  const [confStartsAt, setConfStartsAt] = useState<string>(() => defaultDateTimeLocal(24));
  const [confEndsAt, setConfEndsAt] = useState<string>(() => defaultDateTimeLocal(25));
  const [confLocation, setConfLocation] = useState<string>('');
  const [confNotes, setConfNotes] = useState<string>('');
  const [confActionTarget, setConfActionTarget] = useState<{
    slot: ConferenceSlotDto;
    action: 'Complete' | 'Cancel';
  } | null>(null);
  const [confSummaryOrReason, setConfSummaryOrReason] = useState<string>('');

  const conferencesQuery = useQuery({
    queryKey: ['teacher-conferences'],
    queryFn: async () => (await api.get<ConferenceSlotDto[]>('/teachers/me/conferences')).data,
    enabled: activeTab === 'conferences',
  });

  const createConferenceMutation = useMutation({
    mutationFn: async () => {
      const startIso = new Date(confStartsAt).toISOString();
      const endIso = new Date(confEndsAt).toISOString();
      return (
        await api.post<ConferenceSlotDto>('/teachers/me/conferences', {
          classGroupId: confClassId === NONE_VALUE ? null : confClassId,
          startsAt: startIso,
          endsAt: endIso,
          locationOrMeetingUrl: confLocation.trim() || null,
          notes: confNotes.trim() || null,
        })
      ).data;
    },
    onSuccess: () => {
      setConfLocation('');
      setConfNotes('');
      toast({
        tone: 'success',
        title: vi ? 'Đã tạo khung giờ họp phụ huynh' : 'Conference slot created',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-conferences'] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể tạo khung giờ họp' : 'Failed to create conference slot',
        description: extractErrorMessage(err),
      });
    },
  });

  const updateConferenceStatusMutation = useMutation({
    mutationFn: async ({
      slotId,
      action,
      summaryOrReason,
    }: {
      slotId: string;
      action: 'Complete' | 'Cancel';
      summaryOrReason: string;
    }) =>
      (
        await api.post<ConferenceSlotDto>(`/teachers/me/conferences/${slotId}/status`, {
          action,
          summaryOrReason: summaryOrReason.trim() || null,
        })
      ).data,
    onSuccess: (_data, vars) => {
      setConfActionTarget(null);
      setConfSummaryOrReason('');
      toast({
        tone: 'success',
        title:
          vars.action === 'Complete'
            ? vi
              ? 'Đã hoàn tất buổi họp & lưu biên bản'
              : 'Conference marked completed'
            : vi
              ? 'Đã hủy khung giờ họp'
              : 'Conference slot cancelled',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-conferences'] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Cập nhật trạng thái họp thất bại' : 'Failed to update conference slot',
        description: extractErrorMessage(err),
      });
    },
  });

  function handleCreateConference(e: FormEvent) {
    e.preventDefault();
    if (!confStartsAt || !confEndsAt) {
      toast({ tone: 'warning', title: vi ? 'Vui lòng nhập thời gian bắt đầu và kết thúc' : 'Enter start and end time' });
      return;
    }
    if (new Date(confEndsAt).getTime() <= new Date(confStartsAt).getTime()) {
      toast({ tone: 'warning', title: vi ? 'Thời gian kết thúc phải sau thời gian bắt đầu' : 'End time must be after start time' });
      return;
    }
    createConferenceMutation.mutate();
  }

  // =========================================================================
  // TAB 3: GROUP ASSIGNMENTS (Free)
  // =========================================================================
  const [groupName, setGroupName] = useState('');
  const [groupDescription, setGroupDescription] = useState('');
  const [selectedStudentIds, setSelectedStudentIds] = useState<string[]>([]);
  const [leaderStudentId, setLeaderStudentId] = useState<string>(NONE_VALUE);
  const [deletingGroup, setDeletingGroup] = useState<ClassStudyGroupDto | null>(null);
  const [groupModeOverrides, setGroupModeOverrides] = useState<Record<string, boolean>>({});

  // Quick Grade Group form
  const [gradeAssignmentId, setGradeAssignmentId] = useState<string>('');
  const [gradeGroupId, setGradeGroupId] = useState<string>('');
  const [gradeScore, setGradeScore] = useState<string>('');
  const [gradeFeedback, setGradeFeedback] = useState<string>('');
  const [gradeReason, setGradeReason] = useState<string>('');

  const studyGroupsQuery = useQuery({
    queryKey: ['teacher-study-groups', activeClassId],
    queryFn: async () =>
      (await api.get<ClassStudyGroupDto[]>(`/teachers/me/classes/${activeClassId}/study-groups`)).data,
    enabled: Boolean(activeClassId) && activeTab === 'groups',
  });

  const enrollmentsQuery = useQuery({
    queryKey: ['teacher-advanced-enrollments', activeClassId],
    queryFn: async () =>
      (await api.get<ClassEnrollmentDetailDto[]>(`/classes/${activeClassId}/enrollments`)).data,
    enabled: Boolean(activeClassId) && activeTab === 'groups',
  });

  const assignmentsQuery = useQuery({
    queryKey: ['teacher-advanced-assignments', activeClassId],
    queryFn: async () =>
      (await api.get<ClassAssignmentLiteDto[]>(`/classes/${activeClassId}/assignments`)).data,
    enabled: Boolean(activeClassId) && (activeTab === 'groups' || activeTab === 'clo'),
  });

  const activeStudents = useMemo(
    () => (enrollmentsQuery.data ?? []).filter((e) => e.status === 'Active'),
    [enrollmentsQuery.data]
  );

  const studyGroups = studyGroupsQuery.data ?? [];
  const classAssignments = assignmentsQuery.data ?? [];

  const createGroupMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<ClassStudyGroupDto>(`/teachers/me/classes/${activeClassId}/study-groups`, {
          name: groupName.trim(),
          description: groupDescription.trim() || null,
          studentIds: selectedStudentIds,
          leaderStudentId:
            leaderStudentId !== NONE_VALUE && selectedStudentIds.includes(leaderStudentId)
              ? leaderStudentId
              : null,
        })
      ).data,
    onSuccess: () => {
      setGroupName('');
      setGroupDescription('');
      setSelectedStudentIds([]);
      setLeaderStudentId(NONE_VALUE);
      toast({
        tone: 'success',
        title: vi ? 'Đã tạo nhóm học tập' : 'Study group created',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-study-groups', activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Tạo nhóm học tập thất bại' : 'Failed to create study group',
        description: extractErrorMessage(err),
      });
    },
  });

  const deleteGroupMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/teachers/me/study-groups/${id}`);
    },
    onSuccess: () => {
      setDeletingGroup(null);
      toast({
        tone: 'success',
        title: vi ? 'Đã xóa nhóm học tập' : 'Study group deleted',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-study-groups', activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Xóa nhóm thất bại' : 'Failed to delete study group',
        description: extractErrorMessage(err),
      });
    },
  });

  const toggleGroupModeMutation = useMutation({
    mutationFn: async ({ assignmentId, isGroupAssignment }: { assignmentId: string; isGroupAssignment: boolean }) => {
      await api.put(`/teachers/me/assignments/${assignmentId}/group-mode`, { isGroupAssignment });
    },
    onSuccess: (_data, vars) => {
      setGroupModeOverrides((prev) => ({ ...prev, [vars.assignmentId]: vars.isGroupAssignment }));
      toast({
        tone: 'success',
        title: vars.isGroupAssignment
          ? vi
            ? 'Đã bật chế độ bài tập nhóm'
            : 'Group mode enabled'
          : vi
            ? 'Đã tắt chế độ bài tập nhóm'
            : 'Group mode disabled',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-advanced-assignments', activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể đổi chế độ bài tập nhóm' : 'Failed to toggle group mode',
        description: extractErrorMessage(err),
      });
    },
  });

  const gradeGroupMutation = useMutation({
    mutationFn: async () => {
      const numericScore = Number(gradeScore);
      return (
        await api.post<GradeGroupAssignmentResultDto>(`/teachers/me/assignments/${gradeAssignmentId}/grade-group`, {
          studyGroupId: gradeGroupId,
          score: numericScore,
          feedback: gradeFeedback.trim() || null,
          reason: gradeReason.trim() || null,
        })
      ).data;
    },
    onSuccess: (res) => {
      setGradeFeedback('');
      setGradeReason('');
      toast({
        tone: 'success',
        title: vi ? 'Đã chấm điểm cho cả nhóm' : 'Group grade applied',
        description: vi
          ? `Đã cập nhật điểm ${res.appliedScore} cho ${res.updatedStudentCount} học viên.`
          : `Applied score ${res.appliedScore} to ${res.updatedStudentCount} students.`,
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-advanced-assignments', activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Chấm điểm nhóm thất bại' : 'Failed to grade study group',
        description: extractErrorMessage(err),
      });
    },
  });

  function toggleStudentSelection(studentId: string, checked: boolean) {
    setSelectedStudentIds((prev) => {
      const next = checked ? [...prev, studentId] : prev.filter((id) => id !== studentId);
      if (!checked && leaderStudentId === studentId) {
        setLeaderStudentId(NONE_VALUE);
      }
      return next;
    });
  }

  function handleCreateGroup(e: FormEvent) {
    e.preventDefault();
    if (!groupName.trim()) {
      toast({ tone: 'warning', title: vi ? 'Vui lòng nhập tên nhóm' : 'Please enter a group name' });
      return;
    }
    if (selectedStudentIds.length === 0) {
      toast({ tone: 'warning', title: vi ? 'Hãy chọn ít nhất 1 học viên' : 'Select at least one student' });
      return;
    }
    createGroupMutation.mutate();
  }

  function handleGradeGroup(e: FormEvent) {
    e.preventDefault();
    if (!gradeAssignmentId || !gradeGroupId) {
      toast({ tone: 'warning', title: vi ? 'Chọn bài tập và nhóm để chấm điểm' : 'Select an assignment and a study group' });
      return;
    }
    const parsed = Number(gradeScore);
    if (!Number.isFinite(parsed) || parsed < 0) {
      toast({ tone: 'warning', title: vi ? 'Vui lòng nhập điểm hợp lệ' : 'Please enter a valid score' });
      return;
    }
    gradeGroupMutation.mutate();
  }

  // =========================================================================
  // TAB 4: LEARNING OUTCOMES (CLO/LO) — Pro (analytics.clo_mapping)
  // =========================================================================
  const [cloCode, setCloCode] = useState('');
  const [cloTitle, setCloTitle] = useState('');
  const [cloDescription, setCloDescription] = useState('');
  const [cloOrder, setCloOrder] = useState('1');
  const [deletingClo, setDeletingClo] = useState<LearningOutcomeSummaryDto | null>(null);

  // Mapping form
  const [mapOutcomeId, setMapOutcomeId] = useState<string>('');
  const [mapTargetType, setMapTargetType] = useState<'Assignment' | 'Question'>('Assignment');
  const [mapTargetId, setMapTargetId] = useState<string>('');
  const [mapWeight, setMapWeight] = useState<string>('1');

  const courseId = activeClass?.courseId ?? '';

  const cloQuery = useQuery({
    queryKey: ['teacher-course-clos', courseId, activeClassId],
    queryFn: async () =>
      (
        await api.get<CourseLearningOutcomesOverviewDto>(
          `/teachers/me/courses/${courseId}/learning-outcomes`,
          { params: activeClassId ? { classGroupId: activeClassId } : undefined }
        )
      ).data,
    enabled: Boolean(courseId) && activeTab === 'clo',
  });

  const teacherQuestionsQuery = useQuery({
    queryKey: ['teacher-advanced-questions-picker'],
    queryFn: async () =>
      (await api.get<PagedResult<QuestionDto>>('/questions?page=1&pageSize=100')).data,
    enabled: activeTab === 'clo' && Boolean(cloQuery.data?.hasProFeature),
  });

  const createCloMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<LearningOutcomeSummaryDto>(`/teachers/me/courses/${courseId}/learning-outcomes`, {
          code: cloCode.trim().toUpperCase(),
          title: cloTitle.trim(),
          description: cloDescription.trim() || null,
          displayOrder: Number.isFinite(Number(cloOrder)) ? Number(cloOrder) : 0,
        })
      ).data,
    onSuccess: () => {
      setCloCode('');
      setCloTitle('');
      setCloDescription('');
      toast({
        tone: 'success',
        title: vi ? 'Đã thêm chuẩn đầu ra (CLO)' : 'Learning outcome created',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-course-clos', courseId, activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể tạo chuẩn đầu ra' : 'Failed to create learning outcome',
        description: extractErrorMessage(err),
      });
    },
  });

  const deleteCloMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/teachers/me/learning-outcomes/${id}`);
    },
    onSuccess: () => {
      setDeletingClo(null);
      toast({
        tone: 'success',
        title: vi ? 'Đã xóa chuẩn đầu ra' : 'Learning outcome deleted',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-course-clos', courseId, activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Xóa chuẩn đầu ra thất bại' : 'Failed to delete learning outcome',
        description: extractErrorMessage(err),
      });
    },
  });

  const mapCloMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<LearningOutcomeMappingDto>(`/teachers/me/learning-outcomes/${mapOutcomeId}/mappings`, {
          targetType: mapTargetType,
          targetId: mapTargetId,
          weight: Number.isFinite(Number(mapWeight)) && Number(mapWeight) > 0 ? Number(mapWeight) : 1,
        })
      ).data,
    onSuccess: () => {
      setMapTargetId('');
      setMapWeight('1');
      toast({
        tone: 'success',
        title: vi ? 'Đã gắn liên kết chuẩn đầu ra' : 'Outcome mapping saved',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-course-clos', courseId, activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Gắn liên kết thất bại' : 'Failed to map learning outcome',
        description: extractErrorMessage(err),
      });
    },
  });

  const unmapCloMutation = useMutation({
    mutationFn: async (mappingId: string) => {
      await api.delete(`/teachers/me/learning-outcomes/mappings/${mappingId}`);
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã gỡ liên kết chuẩn đầu ra' : 'Mapping removed',
      });
      void queryClient.invalidateQueries({ queryKey: ['teacher-course-clos', courseId, activeClassId] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Gỡ liên kết thất bại' : 'Failed to remove mapping',
        description: extractErrorMessage(err),
      });
    },
  });

  function handleCreateClo(e: FormEvent) {
    e.preventDefault();
    if (!cloCode.trim() || !cloTitle.trim()) {
      toast({ tone: 'warning', title: vi ? 'Vui lòng nhập mã và tiêu đề CLO' : 'Enter CLO code and title' });
      return;
    }
    createCloMutation.mutate();
  }

  function handleMapClo(e: FormEvent) {
    e.preventDefault();
    if (!mapOutcomeId || !mapTargetId) {
      toast({ tone: 'warning', title: vi ? 'Hãy chọn CLO và mục tiêu cần gắn' : 'Select an outcome and target' });
      return;
    }
    mapCloMutation.mutate();
  }

  // --- Shared Class Selector Block ---
  const classSelector = (
    <div className="w-full sm:w-80">
      <Select
        label={vi ? 'Chọn lớp học' : 'Select class'}
        placeholder={vi ? 'Chọn lớp...' : 'Select a class...'}
        value={activeClassId}
        onValueChange={(next) => {
          setSelectedClassId(next);
          setSelectedStudentIds([]);
          setLeaderStudentId(NONE_VALUE);
          setGradeAssignmentId('');
          setGradeGroupId('');
          setTaUserId('');
        }}
        options={classOptions}
        disabled={classesQuery.isLoading || classes.length === 0}
      />
    </div>
  );

  // =========================================================================
  // RENDER TAB CONTENTS
  // =========================================================================

  const taTabContent = (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        {classSelector}
        {activeClass && (
          <Badge tone="neutral" className="self-start sm:self-end">
            {activeClass.courseName}
          </Badge>
        )}
      </div>

      {!activeClassId ? (
        <EmptyState
          icon={<UserCheck className="h-5 w-5" aria-hidden="true" />}
          title={vi ? 'Chưa có lớp học nào' : 'No classes available'}
          description={vi ? 'Bạn cần phụ trách ít nhất một lớp học để quản lý trợ giảng.' : 'You need at least one class to manage teaching assistants.'}
        />
      ) : taQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : taQuery.isError ? (
        <ErrorState
          title={vi ? 'Không thể tải danh sách trợ giảng' : 'Failed to load teaching assistants'}
          description={extractErrorMessage(taQuery.error)}
          onRetry={() => void taQuery.refetch()}
          retryLabel={vi ? 'Thử lại' : 'Retry'}
        />
      ) : taQuery.data && !taQuery.data.hasProFeature ? (
        <ProUpgradeCard
          title={vi ? 'Quản lý Trợ giảng (TA) theo phân quyền lớp' : 'Per-Class Teaching Assistant Management'}
          description={
            vi
              ? 'Phân công trợ giảng phụ trách điểm danh, chấm bài tập, quản lý tài liệu hoặc điều phối thảo luận mà vẫn kiểm soát chặt chẽ quyền truy cập sổ điểm.'
              : 'Assign teaching assistants to take attendance, grade assignments, manage materials, or moderate discussions with granular gradebook controls.'
          }
          featureCode="lms.teaching_assistants"
          vi={vi}
        />
      ) : (
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-5">
          {/* Assign / Update TA Form */}
          <Card padding="md" className="space-y-4 lg:col-span-2">
            <CardHeader
              title={
                <span className="inline-flex items-center gap-2">
                  <UserPlus className="h-4 w-4 text-accent" aria-hidden="true" />
                  {vi ? 'Phân công / Cập nhật trợ giảng' : 'Assign / Update TA'}
                </span>
              }
              description={
                vi
                  ? 'Chọn giảng viên ứng viên và cấp quyền chi tiết trong lớp này.'
                  : 'Select a teacher candidate and configure granular permissions for this class.'
              }
            />

            <form onSubmit={handleTaSubmit} className="space-y-4">
              <Select
                label={vi ? 'Ứng viên trợ giảng' : 'TA Candidate'}
                placeholder={vi ? 'Chọn giảng viên...' : 'Select teacher...'}
                value={taUserId}
                onValueChange={setTaUserId}
                options={(taQuery.data?.candidates ?? []).map((c) => ({
                  value: c.userId,
                  label: `${c.fullName} (${c.email})`,
                }))}
                required
              />

              <div className="space-y-2.5 rounded-card border border-border bg-surface/50 p-3.5">
                <p className="text-ds-xs font-semibold uppercase tracking-wider text-fg-secondary">
                  {vi ? 'Quyền hạn chi tiết' : 'Granular Permissions'}
                </p>
                <Checkbox
                  checked={taCanTakeAttendance}
                  onCheckedChange={setTaCanTakeAttendance}
                  label={vi ? 'Điểm danh buổi học' : 'Take Attendance'}
                />
                <Checkbox
                  checked={taCanGradeAssignments}
                  onCheckedChange={setTaCanGradeAssignments}
                  label={vi ? 'Chấm bài tập' : 'Grade Assignments'}
                />
                <Checkbox
                  checked={taCanManageMaterials}
                  onCheckedChange={setTaCanManageMaterials}
                  label={vi ? 'Quản lý tài liệu & nhóm học tập' : 'Manage Materials & Groups'}
                />
                <Checkbox
                  checked={taCanViewRoster}
                  onCheckedChange={setTaCanViewRoster}
                  label={vi ? 'Xem danh sách học viên' : 'View Student Roster'}
                />
                <Checkbox
                  checked={taCanModerateDiscussions}
                  onCheckedChange={setTaCanModerateDiscussions}
                  label={vi ? 'Điều phối thảo luận' : 'Moderate Discussions'}
                />
                <Checkbox
                  checked={taCanEditGradebook}
                  onCheckedChange={setTaCanEditGradebook}
                  label={vi ? 'Chỉnh sửa sổ điểm' : 'Edit Gradebook'}
                />
              </div>

              <Button
                type="submit"
                variant="accent"
                className="w-full"
                loading={upsertTaMutation.isPending}
                disabled={(taQuery.data?.candidates ?? []).length === 0}
              >
                {vi ? 'Lưu phân quyền trợ giảng' : 'Save TA Permissions'}
              </Button>
            </form>
          </Card>

          {/* Current TAs List */}
          <Card padding="md" className="space-y-4 lg:col-span-3">
            <CardHeader
              title={
                <span className="inline-flex items-center gap-2">
                  <UserCheck className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                  {vi ? 'Trợ giảng hiện tại' : 'Assigned Teaching Assistants'}
                </span>
              }
              action={
                <Badge tone="neutral">
                  {(taQuery.data?.assistants ?? []).length}
                </Badge>
              }
            />

            {(taQuery.data?.assistants ?? []).length === 0 ? (
              <EmptyState
                icon={<UserCheck className="h-5 w-5" aria-hidden="true" />}
                title={vi ? 'Chưa có trợ giảng nào' : 'No teaching assistants assigned'}
                description={
                  vi
                    ? 'Sử dụng biểu mẫu bên cạnh để gán trợ giảng đầu tiên cho lớp học này.'
                    : 'Use the form to assign the first teaching assistant for this class.'
                }
              />
            ) : (
              <div className="space-y-3">
                {(taQuery.data?.assistants ?? []).map((ta) => {
                  const perms: Array<{ active: boolean; label: string }> = [
                    { active: ta.canTakeAttendance, label: vi ? 'Điểm danh' : 'Attendance' },
                    { active: ta.canGradeAssignments, label: vi ? 'Chấm bài tập' : 'Grading' },
                    { active: ta.canManageMaterials, label: vi ? 'Tài liệu' : 'Materials' },
                    { active: ta.canViewRoster, label: vi ? 'Danh sách' : 'Roster' },
                    { active: ta.canModerateDiscussions, label: vi ? 'Thảo luận' : 'Discussions' },
                    { active: ta.canEditGradebook, label: vi ? 'Sổ điểm' : 'Gradebook' },
                  ];
                  return (
                    <div
                      key={ta.id}
                      className="flex flex-col gap-3 rounded-card border border-border bg-surface/40 p-4"
                    >
                      <div className="flex flex-wrap items-start justify-between gap-2">
                        <div className="min-w-0">
                          <div className="flex flex-wrap items-center gap-2">
                            <p className="text-ds-sm font-semibold text-fg">{ta.fullName}</p>
                            <Badge tone={ta.isActive ? 'success' : 'neutral'}>
                              {ta.isActive ? (vi ? 'Đang hoạt động' : 'Active') : vi ? 'Tạm ngưng' : 'Inactive'}
                            </Badge>
                          </div>
                          <p className="text-ds-xs text-fg-secondary truncate">{ta.email}</p>
                        </div>
                        <div className="flex items-center gap-2">
                          <Button
                            type="button"
                            variant="secondary"
                            size="sm"
                            onClick={() => loadTaIntoForm(ta)}
                          >
                            {vi ? 'Sửa quyền' : 'Edit'}
                          </Button>
                          <Button
                            type="button"
                            variant="danger"
                            size="sm"
                            leftIcon={<Trash2 className="h-3.5 w-3.5" aria-hidden="true" />}
                            onClick={() => setRemovingTa(ta)}
                          >
                            {vi ? 'Gỡ' : 'Remove'}
                          </Button>
                        </div>
                      </div>
                      <div className="flex flex-wrap gap-1.5">
                        {perms
                          .filter((p) => p.active)
                          .map((p) => (
                            <Badge key={p.label} tone="info">
                              {p.label}
                            </Badge>
                          ))}
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </Card>
        </div>
      )}
    </div>
  );

  const conferencesTabContent = (
    <div className="grid grid-cols-1 gap-6 lg:grid-cols-5">
      {/* Create Conference Slot Form */}
      <Card padding="md" className="space-y-4 lg:col-span-2">
        <CardHeader
          title={
            <span className="inline-flex items-center gap-2">
              <CalendarClock className="h-4 w-4 text-accent" aria-hidden="true" />
              {vi ? 'Mở khung giờ họp phụ huynh' : 'Create Conference Slot'}
            </span>
          }
          description={
            vi
              ? 'Phụ huynh của học viên trong lớp có thể chọn đặt lịch từ cổng Phụ huynh.'
              : 'Parents of enrolled students can book open slots from the Parent Portal.'
          }
        />

        <form onSubmit={handleCreateConference} className="space-y-4">
          <Select
            label={vi ? 'Phạm vi lớp (tùy chọn)' : 'Class scope (optional)'}
            value={confClassId}
            onValueChange={setConfClassId}
            options={[
              { value: NONE_VALUE, label: vi ? 'Tất cả lớp tôi dạy' : 'All my classes' },
              ...classOptions,
            ]}
          />

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Input
              type="datetime-local"
              label={vi ? 'Bắt đầu' : 'Starts at'}
              value={confStartsAt}
              onChange={(e) => setConfStartsAt(e.target.value)}
              required
            />
            <Input
              type="datetime-local"
              label={vi ? 'Kết thúc' : 'Ends at'}
              value={confEndsAt}
              onChange={(e) => setConfEndsAt(e.target.value)}
              required
            />
          </div>

          <Input
            label={vi ? 'Địa điểm hoặc link Zoom / Meet' : 'Location or Zoom / Meet URL'}
            placeholder={vi ? 'VD: Phòng 204 hoặc https://meet.google.com/...' : 'e.g. Room 204 or https://meet.google.com/...'}
            value={confLocation}
            onChange={(e) => setConfLocation(e.target.value)}
          />

          <Textarea
            label={vi ? 'Ghi chú trước buổi họp' : 'Pre-meeting notes'}
            placeholder={vi ? 'Nội dung dự kiến trao đổi...' : 'Topics to discuss...'}
            value={confNotes}
            onChange={(e) => setConfNotes(e.target.value)}
            rows={3}
          />

          <Button
            type="submit"
            variant="accent"
            className="w-full"
            leftIcon={<Plus className="h-4 w-4" aria-hidden="true" />}
            loading={createConferenceMutation.isPending}
          >
            {vi ? 'Tạo khung giờ họp' : 'Create Conference Slot'}
          </Button>
        </form>
      </Card>

      {/* Conference Slots List */}
      <Card padding="md" className="space-y-4 lg:col-span-3">
        <CardHeader
          title={
            <span className="inline-flex items-center gap-2">
              <CalendarClock className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
              {vi ? 'Danh sách lịch họp phụ huynh' : 'Conference Slots'}
            </span>
          }
          action={
            <Badge tone="neutral">{(conferencesQuery.data ?? []).length}</Badge>
          }
        />

        {conferencesQuery.isLoading ? (
          <CardSkeleton rows={4} />
        ) : conferencesQuery.isError ? (
          <ErrorState
            title={vi ? 'Không thể tải lịch họp phụ huynh' : 'Failed to load conference slots'}
            description={extractErrorMessage(conferencesQuery.error)}
            onRetry={() => void conferencesQuery.refetch()}
            retryLabel={vi ? 'Thử lại' : 'Retry'}
          />
        ) : (conferencesQuery.data ?? []).length === 0 ? (
          <EmptyState
            icon={<CalendarClock className="h-5 w-5" aria-hidden="true" />}
            title={vi ? 'Chưa có khung giờ họp nào' : 'No conference slots yet'}
            description={
              vi
                ? 'Tạo khung giờ đầu tiên để phụ huynh có thể đặt lịch trao đổi 1-1.'
                : 'Create your first slot so parents can book a 1-on-1 conference.'
            }
          />
        ) : (
          <div className="space-y-3">
            {(conferencesQuery.data ?? []).map((slot) => {
              const canAct = slot.status === 'Open' || slot.status === 'Booked';
              return (
                <div
                  key={slot.id}
                  className="space-y-3 rounded-card border border-border bg-surface/40 p-4"
                >
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <div className="space-y-1 min-w-0">
                      <div className="flex flex-wrap items-center gap-2">
                        <Badge tone={conferenceStatusTone(slot.status)}>
                          {conferenceStatusLabel(slot.status, vi)}
                        </Badge>
                        {slot.className && <Badge tone="neutral">{slot.className}</Badge>}
                      </div>
                      <p className="text-ds-sm font-semibold text-fg tabular-nums">
                        {formatDateTime(slot.startsAt, intlLocale)} — {formatDateTime(slot.endsAt, intlLocale)}
                      </p>
                      {slot.locationOrMeetingUrl && (
                        <p className="text-ds-xs text-fg-secondary break-all">
                          {isHttpUrl(slot.locationOrMeetingUrl) ? (
                            <a
                              href={slot.locationOrMeetingUrl}
                              target="_blank"
                              rel="noopener noreferrer"
                              className="inline-flex items-center gap-1 text-accent hover:underline"
                            >
                              <span>{slot.locationOrMeetingUrl}</span>
                              <ExternalLink className="h-3 w-3 shrink-0" aria-hidden="true" />
                            </a>
                          ) : (
                            slot.locationOrMeetingUrl
                          )}
                        </p>
                      )}
                    </div>

                    {canAct && (
                      <div className="flex flex-wrap items-center gap-2">
                        <Button
                          type="button"
                          variant="primary"
                          size="sm"
                          leftIcon={<CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" />}
                          onClick={() => {
                            setConfActionTarget({ slot, action: 'Complete' });
                            setConfSummaryOrReason(slot.teacherSummary ?? '');
                          }}
                        >
                          {vi ? 'Hoàn tất + ghi biên bản' : 'Complete + Notes'}
                        </Button>
                        <Button
                          type="button"
                          variant="danger"
                          size="sm"
                          leftIcon={<XCircle className="h-3.5 w-3.5" aria-hidden="true" />}
                          onClick={() => {
                            setConfActionTarget({ slot, action: 'Cancel' });
                            setConfSummaryOrReason('');
                          }}
                        >
                          {vi ? 'Hủy lịch' : 'Cancel'}
                        </Button>
                      </div>
                    )}
                  </div>

                  {slot.notes && (
                    <p className="text-ds-xs text-fg-secondary">
                      <span className="font-medium text-fg">{vi ? 'Ghi chú:' : 'Notes:'}</span> {slot.notes}
                    </p>
                  )}

                  {(slot.parentName || slot.studentName) && (
                    <div className="rounded-md border border-border-subtle bg-bg p-3 space-y-1">
                      <p className="text-ds-xs font-medium text-fg">
                        {vi ? 'Phụ huynh đặt lịch:' : 'Booked by:'} {slot.parentName || '—'}
                        {slot.studentName ? ` · ${vi ? 'Học viên:' : 'Student:'} ${slot.studentName}` : ''}
                      </p>
                      {slot.parentNote && (
                        <p className="text-ds-xs text-fg-secondary">
                          <span className="font-medium text-fg">{vi ? 'Lời nhắn phụ huynh:' : 'Parent note:'}</span>{' '}
                          {slot.parentNote}
                        </p>
                      )}
                    </div>
                  )}

                  {slot.teacherSummary && (
                    <div className="rounded-md border border-border-subtle bg-surface p-3">
                      <p className="text-ds-xs text-fg-secondary">
                        <span className="font-medium text-fg">
                          {slot.status === 'Cancelled'
                            ? vi
                              ? 'Lý do hủy:'
                              : 'Cancellation reason:'
                            : vi
                              ? 'Biên bản buổi họp:'
                              : 'Meeting summary:'}
                        </span>{' '}
                        {slot.teacherSummary}
                      </p>
                    </div>
                  )}
                </div>
              );
            })}
          </div>
        )}
      </Card>
    </div>
  );

  const groupsTabContent = (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        {classSelector}
        {activeClass && (
          <Badge tone="neutral" className="self-start sm:self-end">
            {vi
              ? `${activeStudents.length} học viên đang học`
              : `${activeStudents.length} active students`}
          </Badge>
        )}
      </div>

      {!activeClassId ? (
        <EmptyState
          icon={<Users className="h-5 w-5" aria-hidden="true" />}
          title={vi ? 'Chưa có lớp học nào' : 'No classes available'}
          description={vi ? 'Chọn một lớp học để quản lý nhóm học tập và chấm điểm bài tập nhóm.' : 'Select a class to manage study groups and group assignments.'}
        />
      ) : (
        <div className="space-y-6">
          {/* Top Row: Create Study Group + Existing Study Groups */}
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-5">
            <Card padding="md" className="space-y-4 lg:col-span-2">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <Users className="h-4 w-4 text-accent" aria-hidden="true" />
                    {vi ? 'Tạo nhóm học tập' : 'Create Study Group'}
                  </span>
                }
                description={
                  vi
                    ? 'Chia nhóm học viên trong lớp để giao và chấm bài tập theo nhóm.'
                    : 'Organize active students into groups for collaborative assignments.'
                }
              />

              <form onSubmit={handleCreateGroup} className="space-y-4">
                <Input
                  label={vi ? 'Tên nhóm' : 'Group name'}
                  placeholder={vi ? 'VD: Nhóm 1 — Dự án cuối kỳ' : 'e.g. Group 1 — Capstone'}
                  value={groupName}
                  onChange={(e) => setGroupName(e.target.value)}
                  required
                />

                <Input
                  label={vi ? 'Mô tả (tùy chọn)' : 'Description (optional)'}
                  placeholder={vi ? 'Chủ đề hoặc ghi chú nhóm...' : 'Topic or group note...'}
                  value={groupDescription}
                  onChange={(e) => setGroupDescription(e.target.value)}
                />

                <div className="space-y-2">
                  <div className="flex items-center justify-between">
                    <span className="text-ds-sm font-medium text-fg">
                      {vi ? 'Thành viên nhóm' : 'Group Members'}{' '}
                      <span className="text-fg-secondary font-normal">({selectedStudentIds.length})</span>
                    </span>
                    {activeStudents.length > 0 && (
                      <button
                        type="button"
                        className="text-ds-xs font-medium text-accent hover:underline"
                        onClick={() => {
                          if (selectedStudentIds.length === activeStudents.length) {
                            setSelectedStudentIds([]);
                            setLeaderStudentId(NONE_VALUE);
                          } else {
                            setSelectedStudentIds(activeStudents.map((s) => s.studentId));
                          }
                        }}
                      >
                        {selectedStudentIds.length === activeStudents.length
                          ? vi
                            ? 'Bỏ chọn hết'
                            : 'Clear all'
                          : vi
                            ? 'Chọn tất cả'
                            : 'Select all'}
                      </button>
                    )}
                  </div>

                  {enrollmentsQuery.isLoading ? (
                    <CardSkeleton rows={3} />
                  ) : activeStudents.length === 0 ? (
                    <p className="text-ds-xs text-fg-secondary rounded-card border border-border p-3">
                      {vi ? 'Lớp chưa có học viên đang hoạt động.' : 'No active students enrolled in this class.'}
                    </p>
                  ) : (
                    <div className="max-h-48 space-y-2 overflow-y-auto rounded-card border border-border bg-surface/40 p-3">
                      {activeStudents.map((st) => (
                        <Checkbox
                          key={st.studentId}
                          checked={selectedStudentIds.includes(st.studentId)}
                          onCheckedChange={(checked) => toggleStudentSelection(st.studentId, checked)}
                          label={st.studentName}
                          description={st.studentEmail}
                        />
                      ))}
                    </div>
                  )}
                </div>

                <Select
                  label={vi ? 'Nhóm trưởng (tùy chọn)' : 'Group leader (optional)'}
                  value={leaderStudentId}
                  onValueChange={setLeaderStudentId}
                  options={[
                    { value: NONE_VALUE, label: vi ? 'Không chỉ định' : 'No leader designated' },
                    ...activeStudents
                      .filter((s) => selectedStudentIds.includes(s.studentId))
                      .map((s) => ({ value: s.studentId, label: s.studentName })),
                  ]}
                  disabled={selectedStudentIds.length === 0}
                />

                <Button
                  type="submit"
                  variant="primary"
                  className="w-full"
                  leftIcon={<Plus className="h-4 w-4" aria-hidden="true" />}
                  loading={createGroupMutation.isPending}
                >
                  {vi ? 'Tạo nhóm học tập' : 'Create Study Group'}
                </Button>
              </form>
            </Card>

            <Card padding="md" className="space-y-4 lg:col-span-3">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <Users className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {vi ? 'Các nhóm hiện tại' : 'Study Groups'}
                  </span>
                }
                action={<Badge tone="neutral">{studyGroups.length}</Badge>}
              />

              {studyGroupsQuery.isLoading ? (
                <CardSkeleton rows={4} />
              ) : studyGroupsQuery.isError ? (
                <ErrorState
                  title={vi ? 'Không thể tải danh sách nhóm' : 'Failed to load study groups'}
                  description={extractErrorMessage(studyGroupsQuery.error)}
                  onRetry={() => void studyGroupsQuery.refetch()}
                  retryLabel={vi ? 'Thử lại' : 'Retry'}
                />
              ) : studyGroups.length === 0 ? (
                <EmptyState
                  icon={<Users className="h-5 w-5" aria-hidden="true" />}
                  title={vi ? 'Chưa có nhóm học tập nào' : 'No study groups yet'}
                  description={vi ? 'Tạo nhóm học tập ở biểu mẫu bên cạnh để bắt đầu.' : 'Create a study group using the form.'}
                />
              ) : (
                <div className="space-y-3">
                  {studyGroups.map((g) => (
                    <div
                      key={g.id}
                      className="space-y-2.5 rounded-card border border-border bg-surface/40 p-4"
                    >
                      <div className="flex flex-wrap items-start justify-between gap-2">
                        <div className="min-w-0">
                          <h3 className="text-ds-sm font-semibold text-fg">{g.name}</h3>
                          {g.description && (
                            <p className="text-ds-xs text-fg-secondary">{g.description}</p>
                          )}
                        </div>
                        <Button
                          type="button"
                          variant="danger"
                          size="sm"
                          leftIcon={<Trash2 className="h-3.5 w-3.5" aria-hidden="true" />}
                          onClick={() => setDeletingGroup(g)}
                        >
                          {vi ? 'Xóa' : 'Delete'}
                        </Button>
                      </div>
                      <div className="flex flex-wrap gap-1.5">
                        {g.members.map((m) => (
                          <Badge
                            key={m.studentId}
                            tone={m.isLeader ? 'accent' : 'neutral'}
                            icon={m.isLeader ? <Crown className="h-3 w-3" aria-hidden="true" /> : undefined}
                          >
                            {m.studentName}
                          </Badge>
                        ))}
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </Card>
          </div>

          {/* Bottom Row: Assignments Group Mode + Quick Grade Group */}
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-5">
            <Card padding="md" className="space-y-4 lg:col-span-3">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <BookOpenCheck className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {vi ? 'Chế độ bài tập nhóm' : 'Assignment Group Mode'}
                  </span>
                }
                description={
                  vi
                    ? 'Bật chế độ làm việc nhóm cho các bài tập của lớp này.'
                    : 'Enable or disable group submission mode for class assignments.'
                }
              />

              {assignmentsQuery.isLoading ? (
                <CardSkeleton rows={3} />
              ) : classAssignments.length === 0 ? (
                <EmptyState
                  icon={<BookOpenCheck className="h-5 w-5" aria-hidden="true" />}
                  title={vi ? 'Lớp chưa có bài tập nào' : 'No assignments in this class'}
                  description={
                    vi
                      ? 'Hãy tạo bài tập trong mục Bài tập trước khi bật chế độ nhóm.'
                      : 'Create an assignment in the Assignments page first.'
                  }
                />
              ) : (
                <div className="divide-y divide-border-subtle rounded-card border border-border">
                  {classAssignments.map((a) => {
                    const isGroup = groupModeOverrides[a.id] ?? Boolean(a.isGroupAssignment);
                    return (
                      <div
                        key={a.id}
                        className="flex flex-col gap-3 p-3.5 sm:flex-row sm:items-center sm:justify-between"
                      >
                        <div className="min-w-0 space-y-0.5">
                          <p className="text-ds-sm font-medium text-fg truncate">{a.title}</p>
                          <p className="text-ds-xs text-fg-secondary tabular-nums">
                            {vi ? 'Hạn nộp:' : 'Due:'} {formatShortDate(a.dueAt, intlLocale)} ·{' '}
                            {vi ? 'Điểm tối đa:' : 'Max:'} {a.maxScore} ·{' '}
                            {a.submissionCount} {vi ? 'bài nộp' : 'submissions'}
                          </p>
                        </div>
                        <Switch
                          checked={isGroup}
                          onCheckedChange={(checked) =>
                            toggleGroupModeMutation.mutate({ assignmentId: a.id, isGroupAssignment: checked })
                          }
                          disabled={toggleGroupModeMutation.isPending}
                          label={vi ? 'Bài tập nhóm' : 'Group mode'}
                        />
                      </div>
                    );
                  })}
                </div>
              )}
            </Card>

            {/* Quick Grade Group Form */}
            <Card padding="md" className="space-y-4 lg:col-span-2">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <Award className="h-4 w-4 text-accent" aria-hidden="true" />
                    {vi ? 'Chấm điểm cả nhóm' : 'Grade Study Group'}
                  </span>
                }
                description={
                  vi
                    ? 'Áp dụng cùng một mức điểm và nhận xét cho tất cả thành viên trong nhóm (có lưu nhật ký điểm).'
                    : 'Apply a score and feedback to all group members at once with grade audit logging.'
                }
              />

              <form onSubmit={handleGradeGroup} className="space-y-3.5">
                <Select
                  label={vi ? 'Bài tập' : 'Assignment'}
                  placeholder={vi ? 'Chọn bài tập...' : 'Select assignment...'}
                  value={gradeAssignmentId}
                  onValueChange={setGradeAssignmentId}
                  options={classAssignments.map((a) => ({
                    value: a.id,
                    label: `${a.title} (/${a.maxScore})`,
                  }))}
                  required
                />

                <Select
                  label={vi ? 'Nhóm học tập' : 'Study Group'}
                  placeholder={vi ? 'Chọn nhóm...' : 'Select study group...'}
                  value={gradeGroupId}
                  onValueChange={setGradeGroupId}
                  options={studyGroups.map((g) => ({
                    value: g.id,
                    label: `${g.name} (${g.members.length})`,
                  }))}
                  required
                />

                <Input
                  type="number"
                  step="0.25"
                  min="0"
                  label={vi ? 'Điểm số' : 'Score'}
                  placeholder="8.5"
                  value={gradeScore}
                  onChange={(e) => setGradeScore(e.target.value)}
                  required
                />

                <Textarea
                  label={vi ? 'Nhận xét cho nhóm' : 'Group feedback'}
                  placeholder={vi ? 'Trình bày rõ ràng, phân công hợp lý...' : 'Clear presentation, well organized...'}
                  value={gradeFeedback}
                  onChange={(e) => setGradeFeedback(e.target.value)}
                  rows={2}
                />

                <Input
                  label={vi ? 'Lý do ghi nhật ký (tùy chọn)' : 'Audit log reason (optional)'}
                  placeholder={vi ? 'VD: Chấm bài thuyết trình nhóm' : 'e.g. Group presentation grading'}
                  value={gradeReason}
                  onChange={(e) => setGradeReason(e.target.value)}
                />

                <Button
                  type="submit"
                  variant="accent"
                  className="w-full"
                  loading={gradeGroupMutation.isPending}
                  disabled={classAssignments.length === 0 || studyGroups.length === 0}
                >
                  {vi ? 'Áp dụng điểm cho cả nhóm' : 'Apply Group Grade'}
                </Button>
              </form>
            </Card>
          </div>
        </div>
      )}
    </div>
  );

  const cloOutcomes = cloQuery.data?.outcomes ?? [];
  const teacherQuestions = teacherQuestionsQuery.data?.items ?? [];

  const cloTabContent = (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        {classSelector}
        {activeClass && (
          <Badge tone="neutral" className="self-start sm:self-end">
            {vi ? 'Khóa học:' : 'Course:'} {activeClass.courseName}
          </Badge>
        )}
      </div>

      {!activeClassId || !courseId ? (
        <EmptyState
          icon={<Target className="h-5 w-5" aria-hidden="true" />}
          title={vi ? 'Chưa có lớp học nào' : 'No classes available'}
          description={vi ? 'Chọn một lớp học để xem và thiết lập chuẩn đầu ra (CLO/LO) cho khóa học.' : 'Select a class to configure Learning Outcomes (CLO/LO) for its course.'}
        />
      ) : cloQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : cloQuery.isError ? (
        <ErrorState
          title={vi ? 'Không thể tải chuẩn đầu ra (CLO)' : 'Failed to load learning outcomes'}
          description={extractErrorMessage(cloQuery.error)}
          onRetry={() => void cloQuery.refetch()}
          retryLabel={vi ? 'Thử lại' : 'Retry'}
        />
      ) : cloQuery.data && !cloQuery.data.hasProFeature ? (
        <ProUpgradeCard
          title={vi ? 'Ánh xạ Chuẩn đầu ra (CLO / LO) & Đo lường đạt chuẩn' : 'Learning Outcome (CLO/LO) Mapping & Attainment'}
          description={
            vi
              ? 'Liên kết từng câu hỏi và bài tập với Chuẩn đầu ra của khóa học, tự động tổng hợp tỷ lệ đạt chuẩn (%) theo trọng số.'
              : 'Map exam questions and assignments to Course Learning Outcomes and automatically compute weighted attainment percentages.'
          }
          featureCode="analytics.clo_mapping"
          vi={vi}
        />
      ) : (
        <div className="space-y-6">
          {/* Forms row: Create CLO + Map Target */}
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
            <Card padding="md" className="space-y-4">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <Target className="h-4 w-4 text-accent" aria-hidden="true" />
                    {vi ? 'Thêm chuẩn đầu ra (CLO)' : 'Create Learning Outcome'}
                  </span>
                }
                description={
                  vi
                    ? 'Định nghĩa các mục tiêu học tập cốt lõi cho khóa học này.'
                    : 'Define core learning objectives for this course.'
                }
              />

              <form onSubmit={handleCreateClo} className="space-y-3.5">
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
                  <Input
                    label={vi ? 'Mã CLO' : 'Code'}
                    placeholder="CLO1"
                    value={cloCode}
                    onChange={(e) => setCloCode(e.target.value)}
                    required
                  />
                  <div className="sm:col-span-2">
                    <Input
                      label={vi ? 'Tiêu đề' : 'Title'}
                      placeholder={vi ? 'Vận dụng công thức giải phương trình...' : 'Apply formulas to solve equations...'}
                      value={cloTitle}
                      onChange={(e) => setCloTitle(e.target.value)}
                      required
                    />
                  </div>
                </div>

                <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
                  <div className="sm:col-span-2">
                    <Input
                      label={vi ? 'Mô tả (tùy chọn)' : 'Description (optional)'}
                      value={cloDescription}
                      onChange={(e) => setCloDescription(e.target.value)}
                    />
                  </div>
                  <Input
                    type="number"
                    min="0"
                    label={vi ? 'Thứ tự hiển thị' : 'Display order'}
                    value={cloOrder}
                    onChange={(e) => setCloOrder(e.target.value)}
                  />
                </div>

                <Button
                  type="submit"
                  variant="accent"
                  leftIcon={<Plus className="h-4 w-4" aria-hidden="true" />}
                  loading={createCloMutation.isPending}
                >
                  {vi ? 'Thêm chuẩn đầu ra' : 'Add Learning Outcome'}
                </Button>
              </form>
            </Card>

            <Card padding="md" className="space-y-4">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <Link2 className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {vi ? 'Ánh xạ Bài tập / Câu hỏi vào CLO' : 'Map Assignment or Question'}
                  </span>
                }
                description={
                  vi
                    ? 'Gắn bài tập hoặc câu hỏi ngân hàng vào CLO với trọng số tương ứng.'
                    : 'Link a class assignment or bank question to a CLO with a custom weight.'
                }
              />

              <form onSubmit={handleMapClo} className="space-y-3.5">
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                  <Select
                    label={vi ? 'Chuẩn đầu ra (CLO)' : 'Learning Outcome'}
                    placeholder={vi ? 'Chọn CLO...' : 'Select CLO...'}
                    value={mapOutcomeId}
                    onValueChange={setMapOutcomeId}
                    options={cloOutcomes.map((o) => ({
                      value: o.id,
                      label: `${o.code} — ${o.title}`,
                    }))}
                    disabled={cloOutcomes.length === 0}
                    required
                  />
                  <Select
                    label={vi ? 'Loại mục tiêu' : 'Target type'}
                    value={mapTargetType}
                    onValueChange={(v) => {
                      setMapTargetType(v as 'Assignment' | 'Question');
                      setMapTargetId('');
                    }}
                    options={[
                      { value: 'Assignment', label: vi ? 'Bài tập (Assignment)' : 'Assignment' },
                      { value: 'Question', label: vi ? 'Câu hỏi (Question)' : 'Question' },
                    ]}
                  />
                </div>

                <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
                  <div className="sm:col-span-2">
                    <Select
                      label={mapTargetType === 'Assignment' ? (vi ? 'Chọn bài tập' : 'Select assignment') : vi ? 'Chọn câu hỏi' : 'Select question'}
                      placeholder={vi ? 'Chọn mục tiêu...' : 'Select target...'}
                      value={mapTargetId}
                      onValueChange={setMapTargetId}
                      options={
                        mapTargetType === 'Assignment'
                          ? classAssignments.map((a) => ({
                              value: a.id,
                              label: a.title,
                            }))
                          : teacherQuestions.map((q) => ({
                              value: q.id,
                              label: q.content.length > 75 ? `${q.content.slice(0, 75)}...` : q.content,
                            }))
                      }
                      required
                    />
                  </div>
                  <Input
                    type="number"
                    step="0.1"
                    min="0.1"
                    label={vi ? 'Trọng số' : 'Weight'}
                    value={mapWeight}
                    onChange={(e) => setMapWeight(e.target.value)}
                    required
                  />
                </div>

                <Button
                  type="submit"
                  variant="primary"
                  leftIcon={<Link2 className="h-4 w-4" aria-hidden="true" />}
                  loading={mapCloMutation.isPending}
                  disabled={cloOutcomes.length === 0}
                >
                  {vi ? 'Gắn liên kết CLO' : 'Save Mapping'}
                </Button>
              </form>
            </Card>
          </div>

          {/* CLO Attainment Progress Bars + Accessible Breakdown Table */}
          <Card padding="md" className="space-y-5">
            <CardHeader
              title={
                <span className="inline-flex items-center gap-2">
                  <Target className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                  {vi ? 'Mức độ đạt chuẩn đầu ra (CLO Attainment)' : 'CLO Attainment Overview'}
                </span>
              }
              action={<Badge tone="neutral">{cloOutcomes.length} CLO</Badge>}
            />

            {cloOutcomes.length === 0 ? (
              <EmptyState
                icon={<Target className="h-5 w-5" aria-hidden="true" />}
                title={vi ? 'Chưa có chuẩn đầu ra nào' : 'No learning outcomes yet'}
                description={
                  vi
                    ? 'Tạo chuẩn đầu ra đầu tiên và ánh xạ bài tập/câu hỏi để theo dõi tỷ lệ đạt chuẩn.'
                    : 'Create your first learning outcome and map assignments or questions to track attainment.'
                }
              />
            ) : (
              <div className="space-y-6">
                {/* Progress bars */}
                <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                  {cloOutcomes.map((o) => (
                    <div
                      key={o.id}
                      className="space-y-2.5 rounded-card border border-border bg-surface/40 p-4"
                    >
                      <div className="flex items-start justify-between gap-2">
                        <div className="min-w-0">
                          <div className="flex flex-wrap items-center gap-2">
                            <Badge tone="accent">{o.code}</Badge>
                            <span className="text-ds-sm font-semibold text-fg">{o.title}</span>
                          </div>
                          {o.description && (
                            <p className="mt-1 text-ds-xs text-fg-secondary">{o.description}</p>
                          )}
                        </div>
                        <Button
                          type="button"
                          variant="text"
                          size="sm"
                          onClick={() => setDeletingClo(o)}
                          aria-label={vi ? `Xóa ${o.code}` : `Delete ${o.code}`}
                        >
                          <Trash2 className="h-4 w-4 text-danger" aria-hidden="true" />
                        </Button>
                      </div>

                      <Progress
                        value={o.attainmentPercent ?? 0}
                        max={100}
                        tone={attainmentTone(o.attainmentPercent)}
                        label={
                          o.attainmentPercent !== null && o.attainmentPercent !== undefined
                            ? vi
                              ? `Đạt chuẩn: ${o.attainmentPercent}% (${o.sampleCount} mẫu)`
                              : `Attainment: ${o.attainmentPercent}% (${o.sampleCount} samples)`
                            : vi
                              ? 'Chưa có dữ liệu chấm điểm'
                              : 'No graded samples yet'
                        }
                      />

                      {o.mappings.length > 0 && (
                        <div className="flex flex-wrap gap-1.5 pt-1">
                          {o.mappings.map((m) => (
                            <span
                              key={m.id}
                              className="inline-flex items-center gap-1.5 rounded-pill border border-border bg-bg px-2.5 py-1 text-[11px] text-fg"
                            >
                              <span className="font-semibold text-accent">
                                {m.targetType === 'Assignment'
                                  ? vi
                                    ? 'BT'
                                    : 'A'
                                  : vi
                                    ? 'CH'
                                    : 'Q'}
                              </span>
                              <span className="max-w-[160px] truncate">{m.targetLabel}</span>
                              <span className="text-fg-secondary tabular-nums">×{m.weight}</span>
                              <button
                                type="button"
                                className="ml-0.5 text-fg-secondary hover:text-danger"
                                onClick={() => unmapCloMutation.mutate(m.id)}
                                disabled={unmapCloMutation.isPending}
                                aria-label={vi ? `Gỡ liên kết ${m.targetLabel}` : `Unmap ${m.targetLabel}`}
                              >
                                <XCircle className="h-3.5 w-3.5" aria-hidden="true" />
                              </button>
                            </span>
                          ))}
                        </div>
                      )}
                    </div>
                  ))}
                </div>

                {/* Accessible breakdown table */}
                <div className="overflow-x-auto rounded-card border border-border">
                  <table className="w-full border-collapse text-left text-ds-xs">
                    <caption className="sr-only">
                      {vi ? 'Bảng tổng hợp mức độ đạt chuẩn đầu ra CLO' : 'Course learning outcomes attainment breakdown table'}
                    </caption>
                    <thead>
                      <tr className="border-b border-border bg-surface text-fg-secondary">
                        <th scope="col" className="px-3 py-2.5 font-medium">
                          {vi ? 'Mã' : 'Code'}
                        </th>
                        <th scope="col" className="px-3 py-2.5 font-medium">
                          {vi ? 'Chuẩn đầu ra' : 'Learning Outcome'}
                        </th>
                        <th scope="col" className="px-3 py-2.5 text-right font-medium">
                          {vi ? 'Bài tập' : 'Assignments'}
                        </th>
                        <th scope="col" className="px-3 py-2.5 text-right font-medium">
                          {vi ? 'Câu hỏi' : 'Questions'}
                        </th>
                        <th scope="col" className="px-3 py-2.5 text-right font-medium">
                          {vi ? 'Số mẫu' : 'Samples'}
                        </th>
                        <th scope="col" className="px-3 py-2.5 text-right font-medium">
                          {vi ? 'Đạt chuẩn' : 'Attainment'}
                        </th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-border-subtle">
                      {cloOutcomes.map((o) => (
                        <tr key={o.id} className="hover:bg-surface/50">
                          <th scope="row" className="whitespace-nowrap px-3 py-2.5 font-semibold text-fg">
                            {o.code}
                          </th>
                          <td className="px-3 py-2.5 text-fg">{o.title}</td>
                          <td className="px-3 py-2.5 text-right tabular-nums text-fg-secondary">
                            {o.mappedAssignmentCount}
                          </td>
                          <td className="px-3 py-2.5 text-right tabular-nums text-fg-secondary">
                            {o.mappedQuestionCount}
                          </td>
                          <td className="px-3 py-2.5 text-right tabular-nums text-fg-secondary">
                            {o.sampleCount}
                          </td>
                          <td className="whitespace-nowrap px-3 py-2.5 text-right font-semibold tabular-nums text-fg">
                            {o.attainmentPercent !== null && o.attainmentPercent !== undefined
                              ? `${o.attainmentPercent}%`
                              : '—'}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            )}
          </Card>
        </div>
      )}
    </div>
  );

  const tabItems: TabItem[] = [
    {
      value: 'ta',
      label: vi ? 'Trợ giảng (TA)' : 'Teaching Assistants',
      icon: <UserCheck className="h-4 w-4" aria-hidden="true" />,
      content: taTabContent,
    },
    {
      value: 'conferences',
      label: vi ? 'Họp phụ huynh' : 'Parent Conferences',
      icon: <CalendarClock className="h-4 w-4" aria-hidden="true" />,
      content: conferencesTabContent,
    },
    {
      value: 'groups',
      label: vi ? 'Bài tập nhóm' : 'Group Assignments',
      icon: <Users className="h-4 w-4" aria-hidden="true" />,
      content: groupsTabContent,
    },
    {
      value: 'clo',
      label: vi ? 'Chuẩn đầu ra (CLO)' : 'Learning Outcomes (CLO)',
      icon: <Target className="h-4 w-4" aria-hidden="true" />,
      content: cloTabContent,
    },
  ];

  return (
    <div className="space-y-6 pb-8">
      {/* Page Header */}
      <div className="space-y-1">
        <h1 className="text-ds-2xl font-semibold tracking-tight text-fg">
          {vi ? 'Công cụ lớp học nâng cao' : 'Advanced Classroom Tools'}
        </h1>
        <p className="text-ds-sm text-fg-secondary">
          {vi
            ? 'Phân quyền trợ giảng, đặt lịch họp phụ huynh, quản lý bài tập nhóm và ánh xạ chuẩn đầu ra (CLO/LO).'
            : 'Manage teaching assistants, parent-teacher conferences, study group assignments, and CLO/LO attainment.'}
        </p>
      </div>

      <Tabs value={activeTab} onValueChange={setActiveTab} items={tabItems} />

      {/* Confirm Remove TA */}
      <ConfirmDialog
        open={Boolean(removingTa)}
        onOpenChange={(open) => {
          if (!open) setRemovingTa(null);
        }}
        title={vi ? 'Gỡ trợ giảng khỏi lớp?' : 'Remove teaching assistant?'}
        description={
          removingTa
            ? vi
              ? `Bạn có chắc muốn gỡ ${removingTa.fullName} khỏi vai trò trợ giảng của lớp này?`
              : `Are you sure you want to remove ${removingTa.fullName} as a teaching assistant for this class?`
            : ''
        }
        confirmLabel={vi ? 'Gỡ trợ giảng' : 'Remove'}
        cancelLabel={vi ? 'Hủy' : 'Cancel'}
        destructive
        loading={removeTaMutation.isPending}
        onConfirm={() => {
          if (removingTa) removeTaMutation.mutate(removingTa.id);
        }}
      />

      {/* Conference Complete / Cancel Dialog */}
      <Dialog
        open={Boolean(confActionTarget)}
        onOpenChange={(open) => {
          if (!open) {
            setConfActionTarget(null);
            setConfSummaryOrReason('');
          }
        }}
        title={
          confActionTarget?.action === 'Complete'
            ? vi
              ? 'Hoàn tất buổi họp & ghi biên bản'
              : 'Complete Conference & Record Notes'
            : vi
              ? 'Hủy khung giờ họp phụ huynh'
              : 'Cancel Conference Slot'
        }
        description={
          confActionTarget
            ? `${formatDateTime(confActionTarget.slot.startsAt, intlLocale)} — ${formatDateTime(confActionTarget.slot.endsAt, intlLocale)}`
            : undefined
        }
        footer={
          <div className="flex justify-end gap-2">
            <Button
              type="button"
              variant="secondary"
              onClick={() => {
                setConfActionTarget(null);
                setConfSummaryOrReason('');
              }}
            >
              {vi ? 'Đóng' : 'Close'}
            </Button>
            <Button
              type="button"
              variant={confActionTarget?.action === 'Cancel' ? 'danger' : 'primary'}
              loading={updateConferenceStatusMutation.isPending}
              onClick={() => {
                if (!confActionTarget) return;
                updateConferenceStatusMutation.mutate({
                  slotId: confActionTarget.slot.id,
                  action: confActionTarget.action,
                  summaryOrReason: confSummaryOrReason,
                });
              }}
            >
              {confActionTarget?.action === 'Complete'
                ? vi
                  ? 'Lưu & Hoàn tất'
                  : 'Save & Complete'
                : vi
                  ? 'Xác nhận hủy'
                  : 'Confirm Cancel'}
            </Button>
          </div>
        }
      >
        <Textarea
          label={
            confActionTarget?.action === 'Complete'
              ? vi
                ? 'Biên bản / nội dung đã thống nhất'
                : 'Meeting summary / action items'
              : vi
                ? 'Lý do hủy (sẽ gửi thông báo tới phụ huynh nếu đã đặt)'
                : 'Cancellation reason (notifies booked parent)'
          }
          value={confSummaryOrReason}
          onChange={(e) => setConfSummaryOrReason(e.target.value)}
          rows={4}
        />
      </Dialog>

      {/* Confirm Delete Study Group */}
      <ConfirmDialog
        open={Boolean(deletingGroup)}
        onOpenChange={(open) => {
          if (!open) setDeletingGroup(null);
        }}
        title={vi ? 'Xóa nhóm học tập?' : 'Delete study group?'}
        description={
          deletingGroup
            ? vi
              ? `Nhóm "${deletingGroup.name}" sẽ bị xóa khỏi lớp này.`
              : `Study group "${deletingGroup.name}" will be removed from this class.`
            : ''
        }
        confirmLabel={vi ? 'Xóa nhóm' : 'Delete'}
        cancelLabel={vi ? 'Hủy' : 'Cancel'}
        destructive
        loading={deleteGroupMutation.isPending}
        onConfirm={() => {
          if (deletingGroup) deleteGroupMutation.mutate(deletingGroup.id);
        }}
      />

      {/* Confirm Delete CLO */}
      <ConfirmDialog
        open={Boolean(deletingClo)}
        onOpenChange={(open) => {
          if (!open) setDeletingClo(null);
        }}
        title={vi ? 'Xóa chuẩn đầu ra (CLO)?' : 'Delete learning outcome?'}
        description={
          deletingClo
            ? vi
              ? `Chuẩn đầu ra ${deletingClo.code} (${deletingClo.title}) cùng toàn bộ ánh xạ sẽ bị xóa.`
              : `Learning outcome ${deletingClo.code} (${deletingClo.title}) and all its mappings will be deleted.`
            : ''
        }
        confirmLabel={vi ? 'Xóa CLO' : 'Delete'}
        cancelLabel={vi ? 'Hủy' : 'Cancel'}
        destructive
        loading={deleteCloMutation.isPending}
        onConfirm={() => {
          if (deletingClo) deleteCloMutation.mutate(deletingClo.id);
        }}
      />
    </div>
  );
}
