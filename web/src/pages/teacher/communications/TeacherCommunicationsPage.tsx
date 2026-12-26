import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Award,
  Bell,
  BookOpen,
  CalendarClock,
  Check,
  CheckCircle2,
  Edit3,
  Eye,
  EyeOff,
  FileText,
  Lock,
  MessageSquare,
  MessageSquarePlus,
  Paperclip,
  Printer,
  Send,
  Sparkles,
  Users,
  X,
} from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Checkbox,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Select,
  Switch,
  Tabs,
  Textarea,
  useToast,
  type BadgeTone,
} from '../../../components/ui';
import { MessageThreads, useMessageThreads } from '../../../features/messages/MessageThreads';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { useAuth } from '../../../lib/auth';
import type {
  ClassEnrollmentDetailDto,
  ClassGroupDto,
  ContactBookCategory,
  ContactBookEntryDto,
  StudentLeaveRequestDto,
  StudentRequestStatus,
} from '../../../lib/types';
import { ResourceLink } from '../../../features/center/ResourceLink';

type LeaveStatusFilter = 'All' | StudentRequestStatus;
type TargetedAudienceGroup = 'All' | 'AbsentLastSession' | 'MissingAssignments' | 'LowScore';

interface BatchContactBookResultDto {
  entriesCreated: number;
  parentNotificationsSent: number;
}

interface TargetedNotificationRecipientDto {
  studentId: string;
  studentName: string;
  hasLinkedParent: boolean;
}

interface TargetedNotificationSendResultDto {
  studentNotificationsSent: number;
  parentNotificationsSent: number;
}

interface StudentReportCardDto {
  id: string;
  classGroupId: string;
  className: string;
  studentId: string;
  studentName: string;
  studentEmail: string;
  periodLabel: string;
  attendanceScore10: number;
  assignmentScore10: number;
  examScore10: number;
  progressScore10: number;
  finalScore10: number;
  attendanceRatePercent: number;
  teacherRemark?: string | null;
  status: 'Draft' | 'Published';
  publishedAt?: string | null;
}

interface GenerateReportCardsResultDto {
  generatedCount: number;
}

interface PublishReportCardsResultDto {
  publishedCount: number;
}

interface TenantEntitlementsDto {
  tenantStatus?: 'Active' | 'Suspended' | 'Locked';
  planCode?: string;
  planName?: string;
  features?: string[];
}

interface PublicTenantBrandDto {
  name: string;
  logoUrl?: string | null;
  accentColor?: string | null;
}

const CONTACT_BOOK_CATEGORIES: ContactBookCategory[] = [
  'General',
  'Praise',
  'Warning',
  'Homework',
  'Attendance',
];

const TARGETED_AUDIENCE_GROUPS: TargetedAudienceGroup[] = [
  'All',
  'AbsentLastSession',
  'MissingAssignments',
  'LowScore',
];

function getDefaultPeriodLabel(): string {
  const now = new Date();
  return `Tháng ${now.getMonth() + 1}/${now.getFullYear()}`;
}

function statusTone(status: StudentRequestStatus): BadgeTone {
  if (status === 'Approved') return 'success';
  if (status === 'Rejected') return 'danger';
  return 'warning';
}

function categoryTone(category: ContactBookCategory): BadgeTone {
  switch (category) {
    case 'Praise':
      return 'success';
    case 'Warning':
      return 'warning';
    case 'Attendance':
      return 'danger';
    case 'Homework':
      return 'info';
    default:
      return 'neutral';
  }
}

function scoreTone(score: number): BadgeTone {
  if (score >= 8) return 'success';
  if (score >= 6.5) return 'info';
  if (score >= 5) return 'warning';
  return 'danger';
}

function formatScore(value: number): string {
  return Number.isFinite(value) ? value.toFixed(1) : '0.0';
}

function renderTemplatePreview(
  template: string,
  studentName: string,
  className: string
): string {
  return template
    .replace(/\{\{\s*studentName\s*\}\}/g, studentName)
    .replace(/\{\{\s*className\s*\}\}/g, className);
}

export function TeacherCommunicationsPage() {
  const { t } = useTranslation();
  const [searchParams, setSearchParams] = useSearchParams();
  const unreadMessages = (useMessageThreads().data ?? []).reduce((sum, th) => sum + th.unreadCount, 0);
  const tab = searchParams.get('tab') ?? (searchParams.has('thread') ? 'messages' : 'leave-requests');
  const { locale } = useLocale();
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const { user } = useAuth();

  // --- Tab 1: Leave Requests Queue state ---
  const [statusFilter, setStatusFilter] = useState<LeaveStatusFilter>('Pending');
  const [resolveTarget, setResolveTarget] = useState<{
    request: StudentLeaveRequestDto;
    approve: boolean;
  } | null>(null);
  const [reviewNote, setReviewNote] = useState('');

  // --- Tab 2: Contact Book state ---
  const [selectedClassId, setSelectedClassId] = useState<string>('');
  const [selectedStudentId, setSelectedStudentId] = useState<string>('');
  const [category, setCategory] = useState<ContactBookCategory>('General');
  const [content, setContent] = useState('');
  const [visibleToParent, setVisibleToParent] = useState(true);

  // --- Tab 2 Enhancement: Batch Contact Book Dialog state ---
  const [batchOpen, setBatchOpen] = useState(false);
  const [batchStudentIds, setBatchStudentIds] = useState<string[]>([]);
  const [batchCategory, setBatchCategory] = useState<ContactBookCategory>('General');
  const [batchTemplate, setBatchTemplate] = useState(
    'Kính gửi phụ huynh học viên {{studentName}} lớp {{className}}, ...'
  );
  const [batchVisibleToParent, setBatchVisibleToParent] = useState(true);

  // --- Tab 3: Targeted Class Notifications state ---
  const [audienceGroup, setAudienceGroup] = useState<TargetedAudienceGroup>('All');
  const [scoreThresholdInput, setScoreThresholdInput] = useState<string>('5');
  const [alertTitle, setAlertTitle] = useState('');
  const [alertMessage, setAlertMessage] = useState('');
  const [includeParents, setIncludeParents] = useState(true);

  // --- Tab 4: Student Report Cards state ---
  const [periodLabel, setPeriodLabel] = useState<string>(() => getDefaultPeriodLabel());
  const [generateDialogOpen, setGenerateDialogOpen] = useState(false);
  const [defaultRemark, setDefaultRemark] = useState('');
  const [editRemarkTarget, setEditRemarkTarget] = useState<StudentReportCardDto | null>(null);
  const [editRemarkText, setEditRemarkText] = useState('');
  const [printPreviewCard, setPrintPreviewCard] = useState<StudentReportCardDto | null>(null);

  // --- Entitlements & Tenant Branding ---
  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements', user?.tenantSlug ?? 'default'],
    queryFn: async () => (await api.get<TenantEntitlementsDto>('/tenants/entitlements')).data,
    enabled: Boolean(user),
    staleTime: 60_000,
  });

  const tenantBrandQuery = useQuery({
    queryKey: ['public-tenant', user?.tenantSlug ?? 'default'],
    queryFn: async () =>
      (await api.get<PublicTenantBrandDto>(`/tenants/public/${user?.tenantSlug || 'default'}`))
        .data,
    enabled: Boolean(user),
    staleTime: 60_000,
  });

  const hasReportCardsFeature = useMemo(() => {
    const features = entitlementsQuery.data?.features ?? [];
    return features.some((f) => f.toLowerCase() === 'certificates.pdf');
  }, [entitlementsQuery.data?.features]);

  // --- Tab 1 Queries & Mutations ---
  const leaveRequestsQuery = useQuery({
    queryKey: ['teacher-leave-requests', statusFilter],
    queryFn: async () => {
      const params = statusFilter === 'All' ? undefined : { status: statusFilter };
      return (await api.get<StudentLeaveRequestDto[]>('/classes/leave-requests', { params })).data;
    },
  });

  const resolveLeaveMutation = useMutation({
    mutationFn: async ({
      id,
      approve,
      note,
    }: {
      id: string;
      approve: boolean;
      note: string;
    }) => {
      await api.post(`/classes/leave-requests/${id}/resolve`, {
        approve,
        reviewNote: note.trim() || null,
      });
    },
    onSuccess: (_, variables) => {
      toast({
        tone: 'success',
        title: variables.approve
          ? isVi
            ? 'Đã duyệt đơn xin nghỉ'
            : 'Leave request approved'
          : isVi
            ? 'Đã từ chối đơn xin nghỉ'
            : 'Leave request rejected',
      });
      setResolveTarget(null);
      setReviewNote('');
      void queryClient.invalidateQueries({ queryKey: ['teacher-leave-requests'] });
      void queryClient.invalidateQueries({ queryKey: ['teacher-nav-badges'] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể xử lý đơn xin nghỉ' : 'Failed to resolve leave request',
        description: extractErrorMessage(err),
      });
    },
  });

  // --- Shared Classes & Enrollments Queries ---
  const classesQuery = useQuery({
    queryKey: ['teacher-comm-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  useEffect(() => {
    if (!selectedClassId && classesQuery.data && classesQuery.data.length > 0) {
      setSelectedClassId(classesQuery.data[0].id);
    }
  }, [classesQuery.data, selectedClassId]);

  const enrollmentsQuery = useQuery({
    queryKey: ['teacher-comm-enrollments', selectedClassId],
    queryFn: async () =>
      (await api.get<ClassEnrollmentDetailDto[]>(`/classes/${selectedClassId}/enrollments`)).data,
    enabled: Boolean(selectedClassId),
  });

  const contactBookQuery = useQuery({
    queryKey: ['teacher-comm-contact-book', selectedClassId],
    queryFn: async () =>
      (await api.get<ContactBookEntryDto[]>(`/classes/${selectedClassId}/contact-book`)).data,
    enabled: Boolean(selectedClassId),
  });

  useEffect(() => {
    setSelectedStudentId('');
    setBatchStudentIds([]);
  }, [selectedClassId]);

  // --- Tab 2 Mutations ---
  const createContactEntryMutation = useMutation({
    mutationFn: async () => {
      if (!selectedClassId || !selectedStudentId || !content.trim()) return null;
      return (
        await api.post<ContactBookEntryDto>(`/classes/${selectedClassId}/contact-book`, {
          studentId: selectedStudentId,
          category,
          content: content.trim(),
          visibleToParent,
        })
      ).data;
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isVi ? 'Đã gửi ghi chú sổ liên lạc' : 'Contact book entry created',
      });
      setContent('');
      void queryClient.invalidateQueries({
        queryKey: ['teacher-comm-contact-book', selectedClassId],
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể tạo ghi chú sổ liên lạc' : 'Failed to create contact book entry',
        description: extractErrorMessage(err),
      });
    },
  });

  const batchContactBookMutation = useMutation({
    mutationFn: async () => {
      if (!selectedClassId || batchStudentIds.length === 0 || !batchTemplate.trim()) return null;
      return (
        await api.post<BatchContactBookResultDto>(
          `/teachers/me/classes/${selectedClassId}/contact-book/batch`,
          {
            studentIds: batchStudentIds,
            category: batchCategory,
            templateContent: batchTemplate.trim(),
            visibleToParent: batchVisibleToParent,
          }
        )
      ).data;
    },
    onSuccess: (res) => {
      if (!res) return;
      toast({
        tone: 'success',
        title: isVi
          ? `Đã tạo ${res.entriesCreated} ghi chú sổ liên lạc`
          : `Created ${res.entriesCreated} contact book entries`,
        description: isVi
          ? `Đã gửi ${res.parentNotificationsSent} thông báo đến phụ huynh.`
          : `Sent ${res.parentNotificationsSent} parent notification(s).`,
      });
      setBatchOpen(false);
      setBatchStudentIds([]);
      void queryClient.invalidateQueries({
        queryKey: ['teacher-comm-contact-book', selectedClassId],
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể gửi sổ liên lạc hàng loạt' : 'Failed to send batch contact book',
        description: extractErrorMessage(err),
      });
    },
  });

  // --- Tab 3: Targeted Notifications Query & Mutation ---
  const parsedScoreThreshold = useMemo(() => {
    if (audienceGroup !== 'LowScore') return undefined;
    const n = Number(scoreThresholdInput);
    return Number.isFinite(n) && scoreThresholdInput.trim() !== '' ? n : undefined;
  }, [audienceGroup, scoreThresholdInput]);

  const targetedPreviewQuery = useQuery({
    queryKey: [
      'teacher-targeted-preview',
      selectedClassId,
      audienceGroup,
      parsedScoreThreshold ?? 'none',
    ],
    queryFn: async () => {
      const params: Record<string, string | number> = { audienceGroup };
      if (parsedScoreThreshold !== undefined) {
        params.scoreThreshold = parsedScoreThreshold;
      }
      return (
        await api.get<TargetedNotificationRecipientDto[]>(
          `/teachers/me/classes/${selectedClassId}/targeted-notifications/preview`,
          { params }
        )
      ).data;
    },
    enabled: Boolean(selectedClassId),
  });

  const sendTargetedNotificationMutation = useMutation({
    mutationFn: async () => {
      if (!selectedClassId || !alertTitle.trim() || !alertMessage.trim()) return null;
      return (
        await api.post<TargetedNotificationSendResultDto>(
          `/teachers/me/classes/${selectedClassId}/targeted-notifications`,
          {
            audienceGroup,
            title: alertTitle.trim(),
            message: alertMessage.trim(),
            includeParents,
            ...(parsedScoreThreshold !== undefined
              ? { scoreThreshold: parsedScoreThreshold }
              : {}),
          }
        )
      ).data;
    },
    onSuccess: (res) => {
      if (!res) return;
      toast({
        tone: 'success',
        title: isVi ? 'Đã gửi thông báo theo nhóm' : 'Targeted alert sent',
        description: isVi
          ? `Học viên: ${res.studentNotificationsSent} · Phụ huynh: ${res.parentNotificationsSent}`
          : `Students notified: ${res.studentNotificationsSent} · Parents notified: ${res.parentNotificationsSent}`,
      });
      setAlertTitle('');
      setAlertMessage('');
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể gửi thông báo theo nhóm' : 'Failed to send targeted alert',
        description: extractErrorMessage(err),
      });
    },
  });

  // --- Tab 4: Student Report Cards Query & Mutations ---
  const trimmedPeriodLabel = periodLabel.trim();

  const reportCardsQuery = useQuery({
    queryKey: ['teacher-report-cards', selectedClassId, trimmedPeriodLabel],
    queryFn: async () =>
      (
        await api.get<StudentReportCardDto[]>(
          `/teachers/me/classes/${selectedClassId}/report-cards`,
          {
            params: trimmedPeriodLabel ? { periodLabel: trimmedPeriodLabel } : undefined,
          }
        )
      ).data,
    enabled: Boolean(selectedClassId) && hasReportCardsFeature && Boolean(trimmedPeriodLabel),
  });

  const generateReportCardsMutation = useMutation({
    mutationFn: async () => {
      if (!selectedClassId || !trimmedPeriodLabel) return null;
      return (
        await api.post<GenerateReportCardsResultDto>(
          `/teachers/me/classes/${selectedClassId}/report-cards/generate`,
          {
            periodLabel: trimmedPeriodLabel,
            ...(defaultRemark.trim() ? { defaultRemark: defaultRemark.trim() } : {}),
          }
        )
      ).data;
    },
    onSuccess: (res) => {
      if (!res) return;
      toast({
        tone: 'success',
        title: isVi
          ? `Đã tạo ${res.generatedCount} bản nháp phiếu điểm`
          : `Generated ${res.generatedCount} draft report card(s)`,
      });
      setGenerateDialogOpen(false);
      setDefaultRemark('');
      void queryClient.invalidateQueries({
        queryKey: ['teacher-report-cards', selectedClassId, trimmedPeriodLabel],
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể tạo bản nháp phiếu điểm' : 'Failed to generate report cards',
        description: extractErrorMessage(err),
      });
    },
  });

  const updateRemarkMutation = useMutation({
    mutationFn: async ({ reportCardId, remark }: { reportCardId: string; remark: string }) => {
      await api.put(`/teachers/me/report-cards/${reportCardId}/remark`, {
        teacherRemark: remark.trim(),
      });
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isVi ? 'Đã cập nhật nhận xét giáo viên' : 'Teacher remark updated',
      });
      setEditRemarkTarget(null);
      setEditRemarkText('');
      void queryClient.invalidateQueries({
        queryKey: ['teacher-report-cards', selectedClassId, trimmedPeriodLabel],
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể cập nhật nhận xét' : 'Failed to update remark',
        description: extractErrorMessage(err),
      });
    },
  });

  const publishReportCardsMutation = useMutation({
    mutationFn: async (reportCardIds?: string[]) => {
      if (!selectedClassId || !trimmedPeriodLabel) return null;
      return (
        await api.post<PublishReportCardsResultDto>(
          `/teachers/me/classes/${selectedClassId}/report-cards/publish`,
          {
            periodLabel: trimmedPeriodLabel,
            ...(reportCardIds && reportCardIds.length > 0 ? { reportCardIds } : {}),
          }
        )
      ).data;
    },
    onSuccess: (res) => {
      if (!res) return;
      toast({
        tone: 'success',
        title: isVi
          ? `Đã xuất bản ${res.publishedCount} phiếu điểm`
          : `Published ${res.publishedCount} report card(s)`,
      });
      void queryClient.invalidateQueries({
        queryKey: ['teacher-report-cards', selectedClassId, trimmedPeriodLabel],
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể xuất bản phiếu điểm' : 'Failed to publish report cards',
        description: extractErrorMessage(err),
      });
    },
  });

  // --- Helpers ---
  function statusLabel(status: LeaveStatusFilter) {
    if (status === 'All') return isVi ? 'Tất cả' : 'All';
    if (status === 'Pending') return isVi ? 'Chờ duyệt' : 'Pending';
    if (status === 'Approved') return isVi ? 'Đã duyệt' : 'Approved';
    return isVi ? 'Từ chối' : 'Rejected';
  }

  function categoryLabel(cat: ContactBookCategory) {
    switch (cat) {
      case 'General':
        return isVi ? 'Chung' : 'General';
      case 'Praise':
        return isVi ? 'Khen ngợi' : 'Praise';
      case 'Warning':
        return isVi ? 'Nhắc nhở' : 'Warning';
      case 'Homework':
        return isVi ? 'Bài tập' : 'Homework';
      case 'Attendance':
        return isVi ? 'Chuyên cần' : 'Attendance';
    }
  }

  function audienceLabel(group: TargetedAudienceGroup) {
    switch (group) {
      case 'All':
        return isVi ? 'Tất cả học viên trong lớp' : 'All students in class';
      case 'AbsentLastSession':
        return isVi ? 'Vắng buổi học gần nhất' : 'Absent last session';
      case 'MissingAssignments':
        return isVi ? 'Thiếu bài tập chưa nộp' : 'Missing assignments';
      case 'LowScore':
        return isVi ? 'Điểm dưới ngưỡng' : 'Low score (below threshold)';
    }
  }

  function toggleBatchStudent(studentId: string) {
    setBatchStudentIds((prev) =>
      prev.includes(studentId) ? prev.filter((id) => id !== studentId) : [...prev, studentId]
    );
  }

  function insertTemplateToken(token: string) {
    setBatchTemplate((prev) => (prev.endsWith(' ') || prev === '' ? `${prev}${token}` : `${prev} ${token}`));
  }

  const leaveRequests = leaveRequestsQuery.data ?? [];
  const classes = classesQuery.data ?? [];
  const enrollments = enrollmentsQuery.data ?? [];
  const contactEntries = contactBookQuery.data ?? [];
  const targetedRecipients = targetedPreviewQuery.data ?? [];
  const reportCards = reportCardsQuery.data ?? [];

  const selectedClass = useMemo(
    () => classes.find((c) => c.id === selectedClassId) ?? null,
    [classes, selectedClassId]
  );

  const classOptions = useMemo(
    () =>
      classes.map((c) => ({
        value: c.id,
        label: `${c.code} - ${c.name}`,
      })),
    [classes]
  );

  const linkedParentCount = useMemo(
    () => targetedRecipients.filter((r) => r.hasLinkedParent).length,
    [targetedRecipients]
  );

  const draftReportCardsCount = useMemo(
    () => reportCards.filter((rc) => rc.status === 'Draft').length,
    [reportCards]
  );

  const publishedReportCardsCount = useMemo(
    () => reportCards.filter((rc) => rc.status === 'Published').length,
    [reportCards]
  );

  const averageFinalScore = useMemo(() => {
    if (reportCards.length === 0) return 0;
    const sum = reportCards.reduce((acc, rc) => acc + rc.finalScore10, 0);
    return sum / reportCards.length;
  }, [reportCards]);

  const sampleBatchStudentName = useMemo(() => {
    const firstSelected = enrollments.find((e) => batchStudentIds.includes(e.studentId));
    if (firstSelected) return firstSelected.studentName;
    if (enrollments.length > 0) return enrollments[0].studentName;
    return isVi ? 'Nguyễn Văn A' : 'Alex Nguyen';
  }, [batchStudentIds, enrollments, isVi]);

  const rejectNoteMissing = Boolean(resolveTarget && !resolveTarget.approve && !reviewNote.trim());

  // =========================================================================
  // TAB 1: LEAVE REQUESTS QUEUE (Preserved 100%)
  // =========================================================================
  const leaveRequestsTab = (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2">
          {(['Pending', 'Approved', 'Rejected', 'All'] as LeaveStatusFilter[]).map((st) => (
            <Button
              key={st}
              size="sm"
              variant={statusFilter === st ? 'primary' : 'secondary'}
              onClick={() => setStatusFilter(st)}
            >
              {statusLabel(st)}
            </Button>
          ))}
        </div>
        <span className="text-ds-xs text-fg-secondary tabular-nums">
          {isVi ? `${leaveRequests.length} đơn` : `${leaveRequests.length} requests`}
        </span>
      </div>

      {leaveRequestsQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : leaveRequestsQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải danh sách đơn xin nghỉ' : 'Failed to load leave requests'}
          description={extractErrorMessage(leaveRequestsQuery.error)}
          onRetry={() => void leaveRequestsQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : leaveRequests.length === 0 ? (
        <EmptyState
          icon={<CalendarClock className="h-5 w-5" />}
          title={isVi ? 'Không có đơn xin nghỉ nào' : 'No leave requests found'}
          description={
            isVi
              ? 'Chưa có đơn xin nghỉ phù hợp với bộ lọc trạng thái hiện tại.'
              : 'There are no leave requests matching the selected status filter.'
          }
        />
      ) : (
        <div className="space-y-3">
          {leaveRequests.map((req) => (
            <Card key={req.id} padding="md" className="space-y-3">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="text-ds-sm font-semibold text-fg">{req.studentName}</span>
                    <Badge tone="info">{req.className}</Badge>
                    <Badge tone={statusTone(req.status)}>{statusLabel(req.status)}</Badge>
                  </div>
                  <p className="text-ds-xs text-fg-secondary">
                    {isVi ? 'Gửi lúc: ' : 'Submitted: '}
                    {new Date(req.createdAt).toLocaleString(intlLocale)}
                  </p>
                </div>

                {req.status === 'Pending' && (
                  <div className="flex items-center gap-2">
                    <Button
                      size="sm"
                      variant="primary"
                      leftIcon={<Check className="h-3.5 w-3.5" />}
                      onClick={() => {
                        setReviewNote('');
                        setResolveTarget({ request: req, approve: true });
                      }}
                    >
                      {isVi ? 'Duyệt' : 'Approve'}
                    </Button>
                    <Button
                      size="sm"
                      variant="danger"
                      leftIcon={<X className="h-3.5 w-3.5" />}
                      onClick={() => {
                        setReviewNote('');
                        setResolveTarget({ request: req, approve: false });
                      }}
                    >
                      {isVi ? 'Từ chối' : 'Reject'}
                    </Button>
                  </div>
                )}
              </div>

              <div className="space-y-2 text-ds-sm">
                <div>
                  <span className="text-ds-xs font-medium text-fg-secondary block mb-0.5">
                    {isVi ? 'Lý do xin nghỉ' : 'Reason'}
                  </span>
                  <p className="text-fg whitespace-pre-wrap break-words">{req.reason}</p>
                </div>

                {req.makeupPreference && (
                  <div>
                    <span className="text-ds-xs font-medium text-fg-secondary block mb-0.5">
                      {isVi ? 'Nguyện vọng học bù' : 'Makeup preference'}
                    </span>
                    <p className="text-fg-secondary">{req.makeupPreference}</p>
                  </div>
                )}

                {req.attachmentUrl && (
                  <div className="pt-0.5">
                    <ResourceLink
                      url={req.attachmentUrl}
                      name={`${req.studentName}`}
                      className="inline-flex items-center gap-1.5 text-ds-xs font-medium text-accent hover:underline"
                    >
                      <Paperclip className="h-3.5 w-3.5" />
                      {isVi ? 'Xem tệp đính kèm' : 'View attachment'}
                    </ResourceLink>
                  </div>
                )}

                {req.reviewNote && (
                  <div className="rounded-control border border-border-subtle bg-surface px-3 py-2 text-ds-xs">
                    <span className="font-medium text-fg">
                      {isVi ? 'Ghi chú xử lý: ' : 'Review note: '}
                    </span>
                    <span className="text-fg-secondary">{req.reviewNote}</span>
                    {req.reviewedAt && (
                      <span className="text-fg-tertiary ml-2">
                        ({new Date(req.reviewedAt).toLocaleString(intlLocale)})
                      </span>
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

  // =========================================================================
  // TAB 2: CONTACT BOOK (Preserved 100% + Batch Template Dialog)
  // =========================================================================
  const contactBookTab = (
    <div className="space-y-5">
      <Card padding="md">
        <div className="flex flex-wrap items-end justify-between gap-4">
          <div className="w-full max-w-md">
            <Select
              label={isVi ? 'Chọn lớp học' : 'Select class'}
              value={selectedClassId}
              onValueChange={setSelectedClassId}
              placeholder={isVi ? 'Chọn một lớp...' : 'Choose a class...'}
              options={classOptions}
            />
          </div>

          {selectedClassId && enrollments.length > 0 && (
            <Button
              variant="secondary"
              leftIcon={<Users className="h-4 w-4" />}
              onClick={() => {
                setBatchStudentIds(enrollments.map((e) => e.studentId));
                setBatchCategory('General');
                setBatchTemplate(
                  isVi
                    ? 'Kính gửi phụ huynh học viên {{studentName}} lớp {{className}}, '
                    : 'Dear parent of {{studentName}} ({{className}}), '
                );
                setBatchVisibleToParent(true);
                setBatchOpen(true);
              }}
            >
              {isVi ? 'Gửi sổ liên lạc hàng loạt (Mẫu)' : 'Batch Contact Book (Template)'}
            </Button>
          )}
        </div>
      </Card>

      {classesQuery.isLoading ? (
        <CardSkeleton rows={3} />
      ) : classes.length === 0 ? (
        <EmptyState
          icon={<BookOpen className="h-5 w-5" />}
          title={isVi ? 'Chưa có lớp học nào' : 'No classes available'}
          description={
            isVi
              ? 'Bạn chưa được phân công lớp học nào để ghi sổ liên lạc.'
              : 'You have no classes assigned for contact book entries.'
          }
        />
      ) : (
        <div className="grid gap-5 lg:grid-cols-12">
          <Card padding="lg" className="lg:col-span-5 h-fit space-y-4">
            <CardHeader
              title={isVi ? 'Ghi sổ liên lạc mới' : 'New Contact Book Entry'}
              description={
                isVi
                  ? 'Gửi nhận xét học tập, chuyên cần hoặc khen ngợi đến học viên và phụ huynh.'
                  : 'Send academic, attendance, or praise notes to students and parents.'
              }
            />
            <form
              onSubmit={(e) => {
                e.preventDefault();
                if (selectedClassId && selectedStudentId && content.trim()) {
                  createContactEntryMutation.mutate();
                }
              }}
              className="space-y-4"
            >
              <Select
                label={isVi ? 'Học viên' : 'Student'}
                value={selectedStudentId}
                onValueChange={setSelectedStudentId}
                placeholder={
                  enrollmentsQuery.isLoading
                    ? isVi
                      ? 'Đang tải danh sách...'
                      : 'Loading roster...'
                    : isVi
                      ? 'Chọn học viên...'
                      : 'Select student...'
                }
                options={enrollments.map((enr) => ({
                  value: enr.studentId,
                  label: `${enr.studentName} (${enr.studentEmail})`,
                }))}
              />

              <Select
                label={isVi ? 'Phân loại' : 'Category'}
                value={category}
                onValueChange={(v) => setCategory(v as ContactBookCategory)}
                options={CONTACT_BOOK_CATEGORIES.map((cat) => ({
                  value: cat,
                  label: categoryLabel(cat),
                }))}
              />

              <Textarea
                label={isVi ? 'Nội dung nhận xét' : 'Message content'}
                required
                rows={4}
                value={content}
                onChange={(e) => setContent(e.target.value)}
                placeholder={
                  isVi
                    ? 'Nhập nhận xét về tình hình học tập, thái độ hoặc bài tập...'
                    : 'Write feedback on learning progress, behavior, or homework...'
                }
              />

              <Switch
                checked={visibleToParent}
                onCheckedChange={setVisibleToParent}
                label={isVi ? 'Hiển thị cho phụ huynh' : 'Visible to parent'}
                description={
                  isVi
                    ? 'Phụ huynh liên kết sẽ nhận được thông báo và có thể xác nhận đã đọc.'
                    : 'Linked parents will be notified and can acknowledge this note.'
                }
              />

              <div className="flex justify-end pt-1">
                <Button
                  type="submit"
                  variant="accent"
                  loading={createContactEntryMutation.isPending}
                  disabled={!selectedClassId || !selectedStudentId || !content.trim()}
                  leftIcon={<Send className="h-4 w-4" />}
                >
                  {isVi ? 'Gửi sổ liên lạc' : 'Post Entry'}
                </Button>
              </div>
            </form>
          </Card>

          <div className="lg:col-span-7 space-y-3">
            <div className="flex items-center justify-between">
              <h2 className="text-ds-base font-semibold text-fg">
                {isVi ? 'Lịch sử sổ liên lạc' : 'Contact Book History'}
              </h2>
              <span className="text-ds-xs text-fg-secondary tabular-nums">
                {isVi ? `${contactEntries.length} ghi chú` : `${contactEntries.length} entries`}
              </span>
            </div>

            {contactBookQuery.isLoading ? (
              <CardSkeleton rows={4} />
            ) : contactBookQuery.isError ? (
              <ErrorState
                title={isVi ? 'Không thể tải sổ liên lạc' : 'Failed to load contact book'}
                description={extractErrorMessage(contactBookQuery.error)}
                onRetry={() => void contactBookQuery.refetch()}
                retryLabel={isVi ? 'Thử lại' : 'Retry'}
              />
            ) : contactEntries.length === 0 ? (
              <EmptyState
                icon={<MessageSquarePlus className="h-5 w-5" />}
                title={isVi ? 'Chưa có ghi chú nào' : 'No contact book entries yet'}
                description={
                  isVi
                    ? 'Hãy tạo ghi chú đầu tiên cho học viên trong lớp này.'
                    : 'Compose the first contact book note for a student in this class.'
                }
              />
            ) : (
              <div className="space-y-3">
                {contactEntries.map((entry) => (
                  <Card key={entry.id} padding="md" className="space-y-2.5">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="text-ds-sm font-semibold text-fg">
                          {entry.studentName}
                        </span>
                        <Badge tone={categoryTone(entry.category)}>
                          {categoryLabel(entry.category)}
                        </Badge>
                        {entry.visibleToParent ? (
                          <Badge tone="info" icon={<Eye className="h-3 w-3" />}>
                            {isVi ? 'Phụ huynh xem được' : 'Parent visible'}
                          </Badge>
                        ) : (
                          <Badge tone="neutral" icon={<EyeOff className="h-3 w-3" />}>
                            {isVi ? 'Nội bộ' : 'Internal only'}
                          </Badge>
                        )}
                      </div>

                      {entry.parentAcknowledgedAt && (
                        <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                          {isVi ? 'PH đã xem: ' : 'Parent ack: '}
                          {new Date(entry.parentAcknowledgedAt).toLocaleString(intlLocale)}
                        </Badge>
                      )}
                    </div>

                    <p className="text-ds-sm text-fg whitespace-pre-wrap break-words">
                      {entry.content}
                    </p>

                    <p className="text-ds-xs text-fg-secondary">
                      {entry.authorName} · {new Date(entry.createdAt).toLocaleString(intlLocale)}
                    </p>
                  </Card>
                ))}
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );

  // =========================================================================
  // TAB 3: TARGETED CLASS ALERTS (Phase 6)
  // =========================================================================
  const targetedAlertsTab = (
    <div className="space-y-5">
      <Card padding="md">
        <div className="grid gap-4 md:grid-cols-12">
          <div className="md:col-span-5">
            <Select
              label={isVi ? 'Chọn lớp học' : 'Select class'}
              value={selectedClassId}
              onValueChange={setSelectedClassId}
              placeholder={isVi ? 'Chọn một lớp...' : 'Choose a class...'}
              options={classOptions}
            />
          </div>

          <div className={audienceGroup === 'LowScore' ? 'md:col-span-4' : 'md:col-span-7'}>
            <Select
              label={isVi ? 'Nhóm đối tượng nhận tin' : 'Audience group'}
              value={audienceGroup}
              onValueChange={(v) => setAudienceGroup(v as TargetedAudienceGroup)}
              options={TARGETED_AUDIENCE_GROUPS.map((g) => ({
                value: g,
                label: audienceLabel(g),
              }))}
            />
          </div>

          {audienceGroup === 'LowScore' && (
            <div className="md:col-span-3">
              <Input
                label={isVi ? 'Ngưỡng điểm (<)' : 'Score threshold (<)'}
                type="number"
                min={0}
                max={10}
                step={0.5}
                value={scoreThresholdInput}
                onChange={(e) => setScoreThresholdInput(e.target.value)}
                placeholder="5.0"
              />
            </div>
          )}
        </div>
      </Card>

      {classesQuery.isLoading ? (
        <CardSkeleton rows={3} />
      ) : classes.length === 0 ? (
        <EmptyState
          icon={<Bell className="h-5 w-5" />}
          title={isVi ? 'Chưa có lớp học nào' : 'No classes available'}
          description={
            isVi
              ? 'Bạn chưa được phân công lớp học nào để gửi thông báo theo nhóm.'
              : 'You have no classes assigned for targeted class alerts.'
          }
        />
      ) : (
        <div className="grid gap-5 lg:grid-cols-12">
          {/* Left: Compose Targeted Alert */}
          <Card padding="lg" className="lg:col-span-6 h-fit space-y-4">
            <CardHeader
              title={isVi ? 'Soạn thông báo theo nhóm' : 'Compose Targeted Alert'}
              description={
                isVi
                  ? 'Gửi thông báo trực tiếp đến đúng nhóm học viên cần nhắc nhở và phụ huynh liên kết.'
                  : 'Send an alert directly to the filtered student segment and their linked parents.'
              }
            />
            <form
              onSubmit={(e) => {
                e.preventDefault();
                if (
                  selectedClassId &&
                  alertTitle.trim() &&
                  alertMessage.trim() &&
                  targetedRecipients.length > 0
                ) {
                  sendTargetedNotificationMutation.mutate();
                }
              }}
              className="space-y-4"
            >
              <Input
                label={isVi ? 'Tiêu đề thông báo' : 'Alert title'}
                required
                value={alertTitle}
                onChange={(e) => setAlertTitle(e.target.value)}
                placeholder={
                  isVi
                    ? 'Ví dụ: Nhắc nhở hoàn thành bài tập tuần này'
                    : 'e.g. Reminder to complete this week’s assignments'
                }
              />

              <Textarea
                label={isVi ? 'Nội dung thông báo' : 'Message'}
                required
                rows={5}
                value={alertMessage}
                onChange={(e) => setAlertMessage(e.target.value)}
                placeholder={
                  isVi
                    ? 'Nhập nội dung nhắc nhở chi tiết cho nhóm học viên đã chọn...'
                    : 'Write the detailed message for the selected audience...'
                }
              />

              <Switch
                checked={includeParents}
                onCheckedChange={setIncludeParents}
                label={isVi ? 'Gửi kèm cho phụ huynh liên kết' : 'Include linked parents'}
                description={
                  isVi
                    ? `Sẽ gửi thêm đến ${linkedParentCount} phụ huynh đã liên kết với nhóm học viên này.`
                    : `Will also notify ${linkedParentCount} linked parent(s) in this segment.`
                }
              />

              <div className="flex items-center justify-between pt-1">
                <span className="text-ds-xs text-fg-secondary tabular-nums">
                  {isVi
                    ? `Dự kiến: ${targetedRecipients.length} học viên${includeParents ? ` + ${linkedParentCount} phụ huynh` : ''}`
                    : `Estimated: ${targetedRecipients.length} student(s)${includeParents ? ` + ${linkedParentCount} parent(s)` : ''}`}
                </span>
                <Button
                  type="submit"
                  variant="accent"
                  loading={sendTargetedNotificationMutation.isPending}
                  disabled={
                    !selectedClassId ||
                    !alertTitle.trim() ||
                    !alertMessage.trim() ||
                    targetedRecipients.length === 0
                  }
                  leftIcon={<Send className="h-4 w-4" />}
                >
                  {isVi ? 'Gửi thông báo' : 'Send Alert'}
                </Button>
              </div>
            </form>
          </Card>

          {/* Right: Live Recipient Preview */}
          <Card padding="lg" className="lg:col-span-6 space-y-4">
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div>
                <h2 className="text-ds-base font-semibold text-fg">
                  {isVi ? 'Danh sách người nhận dự kiến' : 'Live Recipient Preview'}
                </h2>
                <p className="text-ds-xs text-fg-secondary mt-0.5">
                  {audienceLabel(audienceGroup)}
                  {audienceGroup === 'LowScore' && parsedScoreThreshold !== undefined
                    ? ` (< ${parsedScoreThreshold})`
                    : ''}
                </p>
              </div>
              <div className="flex items-center gap-2">
                <Badge tone="info" icon={<Users className="h-3 w-3" />}>
                  {isVi
                    ? `${targetedRecipients.length} học viên`
                    : `${targetedRecipients.length} students`}
                </Badge>
                <Badge tone="success">
                  {isVi ? `${linkedParentCount} phụ huynh` : `${linkedParentCount} parents`}
                </Badge>
              </div>
            </div>

            {targetedPreviewQuery.isLoading ? (
              <CardSkeleton rows={4} />
            ) : targetedPreviewQuery.isError ? (
              <ErrorState
                title={
                  isVi
                    ? 'Không thể tải danh sách người nhận'
                    : 'Failed to load recipient preview'
                }
                description={extractErrorMessage(targetedPreviewQuery.error)}
                onRetry={() => void targetedPreviewQuery.refetch()}
                retryLabel={isVi ? 'Thử lại' : 'Retry'}
              />
            ) : targetedRecipients.length === 0 ? (
              <EmptyState
                icon={<Users className="h-5 w-5" />}
                title={isVi ? 'Không có học viên nào khớp bộ lọc' : 'No matching recipients'}
                description={
                  isVi
                    ? 'Hãy thử chọn nhóm đối tượng khác hoặc điều chỉnh ngưỡng điểm.'
                    : 'Try another audience group or adjust the score threshold.'
                }
              />
            ) : (
              <div className="max-h-[420px] overflow-y-auto divide-y divide-border-subtle rounded-control border border-border-subtle">
                {targetedRecipients.map((rec) => (
                  <div
                    key={rec.studentId}
                    className="flex items-center justify-between gap-3 px-3.5 py-2.5 text-ds-sm bg-bg"
                  >
                    <span className="font-medium text-fg truncate">{rec.studentName}</span>
                    {rec.hasLinkedParent ? (
                      <Badge tone="success">
                        {isVi ? 'Có PH liên kết' : 'Parent linked'}
                      </Badge>
                    ) : (
                      <Badge tone="neutral">
                        {isVi ? 'Chưa liên kết PH' : 'No linked parent'}
                      </Badge>
                    )}
                  </div>
                ))}
              </div>
            )}
          </Card>
        </div>
      )}
    </div>
  );

  // =========================================================================
  // TAB 4: STUDENT REPORT CARDS (Phase 6 - Pro certificates.pdf)
  // =========================================================================
  const reportCardsTab = entitlementsQuery.isLoading ? (
    <CardSkeleton rows={4} />
  ) : !hasReportCardsFeature ? (
    <Card padding="lg" className="max-w-2xl mx-auto text-center space-y-4 py-10">
      <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-surface border border-border">
        <Lock className="h-5 w-5 text-accent" />
      </div>
      <div className="space-y-1.5">
        <div className="flex items-center justify-center gap-2">
          <h2 className="text-ds-lg font-semibold text-fg">
            {isVi ? 'Phiếu điểm học viên có thương hiệu' : 'Branded Student Report Cards'}
          </h2>
          <Badge tone="info" icon={<Sparkles className="h-3 w-3" />}>
            Pro
          </Badge>
        </div>
        <p className="text-ds-sm text-fg-secondary max-w-lg mx-auto">
          {isVi
            ? 'Tính năng tạo phiếu điểm tổng hợp theo kỳ, chỉnh sửa nhận xét giáo viên, xuất bản cho phụ huynh và in/xuất PDF mang thương hiệu trung tâm yêu cầu gói Pro (quyền certificates.pdf).'
            : 'Generating periodic student report cards, editing teacher remarks, publishing to parents, and printing branded PDF scorecards requires a Pro plan (certificates.pdf entitlement).'}
        </p>
      </div>
      <p className="text-ds-xs text-fg-tertiary">
        {isVi
          ? 'Vui lòng liên hệ quản trị viên trung tâm để nâng cấp gói dịch vụ.'
          : 'Please contact your center administrator to upgrade your subscription plan.'}
      </p>
    </Card>
  ) : (
    <div className="space-y-5">
      <Card padding="md">
        <div className="flex flex-wrap items-end justify-between gap-4">
          <div className="grid flex-1 gap-4 sm:grid-cols-2 max-w-2xl">
            <Select
              label={isVi ? 'Chọn lớp học' : 'Select class'}
              value={selectedClassId}
              onValueChange={setSelectedClassId}
              placeholder={isVi ? 'Chọn một lớp...' : 'Choose a class...'}
              options={classOptions}
            />
            <Input
              label={isVi ? 'Kỳ đánh giá' : 'Period label'}
              value={periodLabel}
              onChange={(e) => setPeriodLabel(e.target.value)}
              placeholder={isVi ? 'Ví dụ: Tháng 12/2026' : 'e.g. Tháng 12/2026'}
            />
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <Button
              variant="secondary"
              leftIcon={<Sparkles className="h-4 w-4" />}
              disabled={!selectedClassId || !trimmedPeriodLabel}
              onClick={() => {
                setDefaultRemark('');
                setGenerateDialogOpen(true);
              }}
            >
              {isVi ? 'Tạo bản nháp' : 'Generate Drafts'}
            </Button>
            <Button
              variant="accent"
              leftIcon={<CheckCircle2 className="h-4 w-4" />}
              loading={publishReportCardsMutation.isPending}
              disabled={!selectedClassId || !trimmedPeriodLabel || draftReportCardsCount === 0}
              onClick={() => publishReportCardsMutation.mutate(undefined)}
            >
              {isVi
                ? `Xuất bản tất cả bản nháp (${draftReportCardsCount})`
                : `Publish All Drafts (${draftReportCardsCount})`}
            </Button>
          </div>
        </div>
      </Card>

      {classesQuery.isLoading ? (
        <CardSkeleton rows={3} />
      ) : classes.length === 0 ? (
        <EmptyState
          icon={<Award className="h-5 w-5" />}
          title={isVi ? 'Chưa có lớp học nào' : 'No classes available'}
          description={
            isVi
              ? 'Bạn chưa được phân công lớp học nào để quản lý phiếu điểm.'
              : 'You have no classes assigned for student report cards.'
          }
        />
      ) : !trimmedPeriodLabel ? (
        <EmptyState
          icon={<Award className="h-5 w-5" />}
          title={isVi ? 'Nhập kỳ đánh giá' : 'Enter a period label'}
          description={
            isVi
              ? 'Hãy nhập nhãn kỳ đánh giá (ví dụ: Tháng 12/2026) để xem hoặc tạo phiếu điểm.'
              : 'Enter a period label (e.g. Tháng 12/2026) to view or generate report cards.'
          }
        />
      ) : reportCardsQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : reportCardsQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải danh sách phiếu điểm' : 'Failed to load report cards'}
          description={extractErrorMessage(reportCardsQuery.error)}
          onRetry={() => void reportCardsQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : reportCards.length === 0 ? (
        <EmptyState
          icon={<Award className="h-5 w-5" />}
          title={isVi ? 'Chưa có phiếu điểm cho kỳ này' : 'No report cards for this period'}
          description={
            isVi
              ? `Nhấn "Tạo bản nháp" để tự động tính điểm tổng hợp cho kỳ "${trimmedPeriodLabel}".`
              : `Click "Generate Drafts" to compute weighted scores for "${trimmedPeriodLabel}".`
          }
        />
      ) : (
        <div className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-4">
            <Card padding="md">
              <p className="text-ds-xs text-fg-secondary">
                {isVi ? 'Tổng phiếu điểm' : 'Total Report Cards'}
              </p>
              <p className="text-ds-xl font-bold text-fg tabular-nums mt-1">
                {reportCards.length}
              </p>
            </Card>
            <Card padding="md">
              <p className="text-ds-xs text-fg-secondary">{isVi ? 'Bản nháp' : 'Drafts'}</p>
              <p className="text-ds-xl font-bold text-fg tabular-nums mt-1">
                {draftReportCardsCount}
              </p>
            </Card>
            <Card padding="md">
              <p className="text-ds-xs text-fg-secondary">{isVi ? 'Đã xuất bản' : 'Published'}</p>
              <p className="text-ds-xl font-bold text-fg tabular-nums mt-1">
                {publishedReportCardsCount}
              </p>
            </Card>
            <Card padding="md">
              <p className="text-ds-xs text-fg-secondary">
                {isVi ? 'Điểm TB tổng kết' : 'Class Avg Final'}
              </p>
              <p className="text-ds-xl font-bold text-fg tabular-nums mt-1">
                {formatScore(averageFinalScore)} / 10
              </p>
            </Card>
          </div>

          <Card padding="none" className="overflow-hidden">
            <div className="overflow-x-auto">
              <table className="w-full text-left border-collapse text-ds-sm">
                <thead>
                  <tr className="border-b border-border bg-surface text-ds-xs font-semibold text-fg-secondary">
                    <th className="px-4 py-3">{isVi ? 'Học viên' : 'Student'}</th>
                    <th className="px-3 py-3 text-right">{isVi ? 'Chuyên cần' : 'Attend.'}</th>
                    <th className="px-3 py-3 text-right">{isVi ? 'Bài tập' : 'Assign.'}</th>
                    <th className="px-3 py-3 text-right">{isVi ? 'Kiểm tra' : 'Exam'}</th>
                    <th className="px-3 py-3 text-right">{isVi ? 'Tiến độ' : 'Progress'}</th>
                    <th className="px-3 py-3 text-right">{isVi ? 'Tổng kết' : 'Final'}</th>
                    <th className="px-3 py-3 text-right">{isVi ? 'Đi học %' : 'Attend %'}</th>
                    <th className="px-3 py-3">{isVi ? 'Trạng thái' : 'Status'}</th>
                    <th className="px-4 py-3">{isVi ? 'Nhận xét' : 'Remark'}</th>
                    <th className="px-4 py-3 text-right">{isVi ? 'Thao tác' : 'Actions'}</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border-subtle">
                  {reportCards.map((rc) => (
                    <tr key={rc.id} className="hover:bg-surface/50 transition-colors">
                      <td className="px-4 py-3">
                        <div className="font-medium text-fg">{rc.studentName}</div>
                        <div className="text-ds-xs text-fg-secondary">{rc.studentEmail}</div>
                      </td>
                      <td className="px-3 py-3 text-right tabular-nums text-fg">
                        {formatScore(rc.attendanceScore10)}
                      </td>
                      <td className="px-3 py-3 text-right tabular-nums text-fg">
                        {formatScore(rc.assignmentScore10)}
                      </td>
                      <td className="px-3 py-3 text-right tabular-nums text-fg">
                        {formatScore(rc.examScore10)}
                      </td>
                      <td className="px-3 py-3 text-right tabular-nums text-fg">
                        {formatScore(rc.progressScore10)}
                      </td>
                      <td className="px-3 py-3 text-right tabular-nums">
                        <Badge tone={scoreTone(rc.finalScore10)}>
                          {formatScore(rc.finalScore10)}
                        </Badge>
                      </td>
                      <td className="px-3 py-3 text-right tabular-nums text-fg-secondary">
                        {Math.round(rc.attendanceRatePercent)}%
                      </td>
                      <td className="px-3 py-3">
                        <Badge tone={rc.status === 'Published' ? 'success' : 'warning'}>
                          {rc.status === 'Published'
                            ? isVi
                              ? 'Đã xuất bản'
                              : 'Published'
                            : isVi
                              ? 'Bản nháp'
                              : 'Draft'}
                        </Badge>
                      </td>
                      <td className="px-4 py-3 max-w-[200px]">
                        <p
                          className="text-ds-xs text-fg-secondary truncate"
                          title={rc.teacherRemark ?? ''}
                        >
                          {rc.teacherRemark?.trim()
                            ? rc.teacherRemark
                            : isVi
                              ? '- Chưa có nhận xét -'
                              : '- No remark -'}
                        </p>
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex items-center justify-end gap-1.5">
                          <Button
                            size="sm"
                            variant="secondary"
                            leftIcon={<Edit3 className="h-3.5 w-3.5" />}
                            onClick={() => {
                              setEditRemarkTarget(rc);
                              setEditRemarkText(rc.teacherRemark ?? '');
                            }}
                          >
                            {isVi ? 'Nhận xét' : 'Remark'}
                          </Button>
                          {rc.status === 'Draft' && (
                            <Button
                              size="sm"
                              variant="primary"
                              loading={publishReportCardsMutation.isPending}
                              onClick={() => publishReportCardsMutation.mutate([rc.id])}
                            >
                              {isVi ? 'Xuất bản' : 'Publish'}
                            </Button>
                          )}
                          <Button
                            size="sm"
                            variant="secondary"
                            leftIcon={<Printer className="h-3.5 w-3.5" />}
                            onClick={() => setPrintPreviewCard(rc)}
                          >
                            {isVi ? 'In PDF' : 'PDF'}
                          </Button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </Card>
        </div>
      )}
    </div>
  );

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-ds-2xl font-bold tracking-tight text-fg">
          {isVi ? 'Trao đổi & Sổ liên lạc' : 'Teacher Communications'}
        </h1>
        <p className="text-ds-sm text-fg-secondary">
          {isVi
            ? 'Xử lý đơn xin nghỉ, ghi sổ liên lạc hàng loạt, gửi thông báo theo nhóm và xuất phiếu điểm học viên.'
            : 'Review leave requests, manage contact book notes, send targeted class alerts, and issue student report cards.'}
        </p>
      </div>

      <Tabs
        value={tab}
        onValueChange={(value) => setSearchParams(value === 'leave-requests' ? {} : { tab: value }, { replace: true })}
        items={[
          {
            value: 'messages',
            label: unreadMessages > 0 ? `${t('center.messages.inbox')} (${unreadMessages})` : t('center.messages.inbox'),
            icon: <MessageSquare className="h-4 w-4" />,
            content: (
              <MessageThreads
                activeId={searchParams.get('thread')}
                onSelect={(thread) => setSearchParams({ tab: 'messages', thread }, { replace: true })}
              />
            ),
          },
          {
            value: 'leave-requests',
            label: isVi ? 'Đơn xin nghỉ' : 'Leave Requests',
            icon: <FileText className="h-4 w-4" />,
            content: leaveRequestsTab,
          },
          {
            value: 'contact-book',
            label: isVi ? 'Sổ liên lạc' : 'Contact Book',
            icon: <BookOpen className="h-4 w-4" />,
            content: contactBookTab,
          },
          {
            value: 'targeted-alerts',
            label: isVi ? 'Thông báo theo nhóm' : 'Targeted Alerts',
            icon: <Bell className="h-4 w-4" />,
            content: targetedAlertsTab,
          },
          {
            value: 'report-cards',
            label: isVi ? 'Phiếu điểm' : 'Report Cards',
            icon: <Award className="h-4 w-4" />,
            content: reportCardsTab,
          },
        ]}
      />

      {/* Dialog 1: Resolve Leave Request (Preserved 100%) */}
      <Dialog
        open={Boolean(resolveTarget)}
        onOpenChange={(open) => {
          if (!open) {
            setResolveTarget(null);
            setReviewNote('');
          }
        }}
        title={
          resolveTarget?.approve
            ? isVi
              ? 'Xác nhận duyệt đơn xin nghỉ'
              : 'Approve Leave Request'
            : isVi
              ? 'Xác nhận từ chối đơn xin nghỉ'
              : 'Reject Leave Request'
        }
        size="md"
      >
        {resolveTarget && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (rejectNoteMissing) return;
              resolveLeaveMutation.mutate({
                id: resolveTarget.request.id,
                approve: resolveTarget.approve,
                note: reviewNote,
              });
            }}
            className="space-y-4"
          >
            <div className="rounded-control border border-border-subtle bg-surface p-3 text-ds-xs space-y-1">
              <div className="font-semibold text-fg">
                {resolveTarget.request.studentName} · {resolveTarget.request.className}
              </div>
              <p className="text-fg-secondary whitespace-pre-wrap">
                {resolveTarget.request.reason}
              </p>
            </div>

            <Textarea
              label={
                resolveTarget.approve
                  ? isVi
                    ? 'Ghi chú phản hồi (không bắt buộc)'
                    : 'Review note (optional)'
                  : isVi
                    ? 'Lý do từ chối (bắt buộc)'
                    : 'Rejection reason (required)'
              }
              required={!resolveTarget.approve}
              rows={3}
              value={reviewNote}
              onChange={(e) => setReviewNote(e.target.value)}
              placeholder={
                resolveTarget.approve
                  ? isVi
                    ? 'Ví dụ: Đã ghi nhận, nhớ xem lại bài giảng buổi học bù...'
                    : 'e.g. Approved, please review the makeup session materials...'
                  : isVi
                    ? 'Nhập lý do từ chối đơn xin nghỉ...'
                    : 'Enter the reason for rejecting this leave request...'
              }
            />

            <div className="flex justify-end gap-2">
              <Button
                variant="secondary"
                onClick={() => {
                  setResolveTarget(null);
                  setReviewNote('');
                }}
              >
                {isVi ? 'Hủy' : 'Cancel'}
              </Button>
              <Button
                type="submit"
                variant={resolveTarget.approve ? 'primary' : 'danger'}
                loading={resolveLeaveMutation.isPending}
                disabled={rejectNoteMissing}
              >
                {resolveTarget.approve
                  ? isVi
                    ? 'Xác nhận duyệt'
                    : 'Confirm Approve'
                  : isVi
                    ? 'Xác nhận từ chối'
                    : 'Confirm Reject'}
              </Button>
            </div>
          </form>
        )}
      </Dialog>

      {/* Dialog 2: Batch Contact Book (Template) */}
      <Dialog
        open={batchOpen}
        onOpenChange={setBatchOpen}
        title={isVi ? 'Gửi sổ liên lạc hàng loạt (Mẫu)' : 'Batch Contact Book (Template)'}
        description={
          selectedClass
            ? `${selectedClass.code} - ${selectedClass.name}`
            : undefined
        }
        size="lg"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (selectedClassId && batchStudentIds.length > 0 && batchTemplate.trim()) {
              batchContactBookMutation.mutate();
            }
          }}
          className="space-y-4"
        >
          <div className="space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-ds-sm font-medium text-fg">
                {isVi
                  ? `Chọn học viên (${batchStudentIds.length}/${enrollments.length})`
                  : `Select students (${batchStudentIds.length}/${enrollments.length})`}
              </span>
              <div className="flex items-center gap-2">
                <Button
                  type="button"
                  size="sm"
                  variant="secondary"
                  onClick={() => setBatchStudentIds(enrollments.map((e) => e.studentId))}
                >
                  {isVi ? 'Chọn tất cả' : 'Select all'}
                </Button>
                <Button
                  type="button"
                  size="sm"
                  variant="secondary"
                  onClick={() => setBatchStudentIds([])}
                >
                  {isVi ? 'Bỏ chọn' : 'Clear'}
                </Button>
              </div>
            </div>

            <div className="max-h-44 overflow-y-auto rounded-control border border-border-subtle p-3 grid gap-2 sm:grid-cols-2 bg-surface/40">
              {enrollments.map((enr) => (
                <Checkbox
                  key={enr.studentId}
                  checked={batchStudentIds.includes(enr.studentId)}
                  onCheckedChange={() => toggleBatchStudent(enr.studentId)}
                  label={enr.studentName}
                  description={enr.studentEmail}
                />
              ))}
            </div>
          </div>

          <Select
            label={isVi ? 'Phân loại' : 'Category'}
            value={batchCategory}
            onValueChange={(v) => setBatchCategory(v as ContactBookCategory)}
            options={CONTACT_BOOK_CATEGORIES.map((cat) => ({
              value: cat,
              label: categoryLabel(cat),
            }))}
          />

          <div className="space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-ds-sm font-medium text-fg">
                {isVi ? 'Nội dung mẫu' : 'Template content'}
              </span>
              <div className="flex items-center gap-1.5">
                <span className="text-ds-xs text-fg-secondary">
                  {isVi ? 'Chèn biến:' : 'Insert variable:'}
                </span>
                <Button
                  type="button"
                  size="sm"
                  variant="secondary"
                  onClick={() => insertTemplateToken('{{studentName}}')}
                >
                  {'{{studentName}}'}
                </Button>
                <Button
                  type="button"
                  size="sm"
                  variant="secondary"
                  onClick={() => insertTemplateToken('{{className}}')}
                >
                  {'{{className}}'}
                </Button>
              </div>
            </div>

            <Textarea
              required
              rows={4}
              value={batchTemplate}
              onChange={(e) => setBatchTemplate(e.target.value)}
              placeholder={
                isVi
                  ? 'Ví dụ: Kính gửi phụ huynh em {{studentName}} lớp {{className}}, ...'
                  : 'e.g. Dear parent of {{studentName}} in {{className}}, ...'
              }
            />
          </div>

          <div className="rounded-control border border-border-subtle bg-surface p-3 space-y-1">
            <div className="text-ds-xs font-semibold text-fg-secondary">
              {isVi
                ? `Xem trước (${sampleBatchStudentName})`
                : `Live preview (${sampleBatchStudentName})`}
            </div>
            <p className="text-ds-sm text-fg whitespace-pre-wrap break-words">
              {batchTemplate.trim()
                ? renderTemplatePreview(
                  batchTemplate,
                  sampleBatchStudentName,
                  selectedClass?.name ?? ''
                )
                : isVi
                  ? 'Nhập nội dung mẫu để xem trước...'
                  : 'Type template content to preview...'}
            </p>
          </div>

          <Switch
            checked={batchVisibleToParent}
            onCheckedChange={setBatchVisibleToParent}
            label={isVi ? 'Hiển thị cho phụ huynh' : 'Visible to parent'}
            description={
              isVi
                ? 'Tự động thông báo cho phụ huynh liên kết của từng học viên được chọn.'
                : 'Automatically notify linked parents for each selected student.'
            }
          />

          <div className="flex justify-end gap-2 pt-1">
            <Button type="button" variant="secondary" onClick={() => setBatchOpen(false)}>
              {isVi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              type="submit"
              variant="accent"
              loading={batchContactBookMutation.isPending}
              disabled={batchStudentIds.length === 0 || !batchTemplate.trim()}
              leftIcon={<Send className="h-4 w-4" />}
            >
              {isVi
                ? `Gửi cho ${batchStudentIds.length} học viên`
                : `Send to ${batchStudentIds.length} student(s)`}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Dialog 3: Generate Draft Report Cards */}
      <Dialog
        open={generateDialogOpen}
        onOpenChange={setGenerateDialogOpen}
        title={isVi ? 'Tạo bản nháp phiếu điểm' : 'Generate Draft Report Cards'}
        description={
          selectedClass
            ? `${selectedClass.code} - ${selectedClass.name} · ${trimmedPeriodLabel}`
            : trimmedPeriodLabel
        }
        size="md"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            generateReportCardsMutation.mutate();
          }}
          className="space-y-4"
        >
          <p className="text-ds-sm text-fg-secondary">
            {isVi
              ? 'Hệ thống sẽ tổng hợp điểm chuyên cần, bài tập, kiểm tra, tiến độ và tỉ lệ đi học cho toàn bộ học viên trong lớp ở kỳ này.'
              : 'The system will compute attendance, assignment, exam, progress scores, and attendance rate for all students in this class for the selected period.'}
          </p>

          <Textarea
            label={isVi ? 'Nhận xét mặc định (không bắt buộc)' : 'Default remark (optional)'}
            rows={3}
            value={defaultRemark}
            onChange={(e) => setDefaultRemark(e.target.value)}
            placeholder={
              isVi
                ? 'Ví dụ: Hoàn thành tốt chương trình học trong tháng, tiếp tục phát huy...'
                : 'e.g. Good overall progress this period, keep up the great work...'
            }
          />

          <div className="flex justify-end gap-2">
            <Button
              type="button"
              variant="secondary"
              onClick={() => setGenerateDialogOpen(false)}
            >
              {isVi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              type="submit"
              variant="accent"
              loading={generateReportCardsMutation.isPending}
              leftIcon={<Sparkles className="h-4 w-4" />}
            >
              {isVi ? 'Tạo bản nháp' : 'Generate Drafts'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Dialog 4: Edit Report Card Remark */}
      <Dialog
        open={Boolean(editRemarkTarget)}
        onOpenChange={(open) => {
          if (!open) {
            setEditRemarkTarget(null);
            setEditRemarkText('');
          }
        }}
        title={isVi ? 'Chỉnh sửa nhận xét giáo viên' : 'Edit Teacher Remark'}
        size="md"
      >
        {editRemarkTarget && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              updateRemarkMutation.mutate({
                reportCardId: editRemarkTarget.id,
                remark: editRemarkText,
              });
            }}
            className="space-y-4"
          >
            <div className="rounded-control border border-border-subtle bg-surface p-3 flex flex-wrap items-center justify-between gap-2 text-ds-xs">
              <div>
                <div className="font-semibold text-fg">{editRemarkTarget.studentName}</div>
                <div className="text-fg-secondary">
                  {editRemarkTarget.className} · {editRemarkTarget.periodLabel}
                </div>
              </div>
              <Badge tone={scoreTone(editRemarkTarget.finalScore10)}>
                {isVi ? 'Tổng kết: ' : 'Final: '}
                {formatScore(editRemarkTarget.finalScore10)} / 10
              </Badge>
            </div>

            <Textarea
              label={isVi ? 'Nhận xét của giáo viên' : 'Teacher remark'}
              rows={4}
              value={editRemarkText}
              onChange={(e) => setEditRemarkText(e.target.value)}
              placeholder={
                isVi
                  ? 'Nhập nhận xét cá nhân hóa cho học viên và phụ huynh...'
                  : 'Enter personalized teacher feedback for the student and parent...'
              }
            />

            <div className="flex justify-end gap-2">
              <Button
                type="button"
                variant="secondary"
                onClick={() => {
                  setEditRemarkTarget(null);
                  setEditRemarkText('');
                }}
              >
                {isVi ? 'Hủy' : 'Cancel'}
              </Button>
              <Button
                type="submit"
                variant="accent"
                loading={updateRemarkMutation.isPending}
              >
                {isVi ? 'Lưu nhận xét' : 'Save Remark'}
              </Button>
            </div>
          </form>
        )}
      </Dialog>

      {/* Dialog 5: Print / Export Branded PDF Preview */}
      <Dialog
        open={Boolean(printPreviewCard)}
        onOpenChange={(open) => {
          if (!open) setPrintPreviewCard(null);
        }}
        title={isVi ? 'Xem trước & In phiếu điểm PDF' : 'Print / Export Branded PDF'}
        size="lg"
      >
        {printPreviewCard && (
          <div className="space-y-4">
            <style>{`
              @media print {
                body * {
                  visibility: hidden !important;
                }
                #branded-report-card-print-area,
                #branded-report-card-print-area * {
                  visibility: visible !important;
                }
                #branded-report-card-print-area {
                  position: fixed !important;
                  left: 0 !important;
                  top: 0 !important;
                  width: 100% !important;
                  margin: 0 !important;
                  padding: 24px !important;
                  border: none !important;
                  box-shadow: none !important;
                  background: #ffffff !important;
                  color: #111827 !important;
                }
              }
            `}</style>

            <div
              id="branded-report-card-print-area"
              className="rounded-card border border-border bg-bg p-6 space-y-6"
            >
              {/* Branded Header */}
              <div className="flex items-center justify-between gap-4 border-b border-border pb-4">
                <div className="flex items-center gap-3">
                  {tenantBrandQuery.data?.logoUrl ? (
                    <img
                      src={tenantBrandQuery.data.logoUrl}
                      alt={tenantBrandQuery.data.name}
                      className="h-12 w-12 rounded-control object-contain border border-border-subtle bg-surface p-1"
                    />
                  ) : (
                    <div className="flex h-12 w-12 items-center justify-center rounded-control bg-accent/10 text-accent font-bold text-ds-lg">
                      {(tenantBrandQuery.data?.name ?? 'V').charAt(0).toUpperCase()}
                    </div>
                  )}
                  <div>
                    <div className="text-ds-base font-bold text-fg">
                      {tenantBrandQuery.data?.name || 'VinaExam'}
                    </div>
                    <div className="text-ds-xs text-fg-secondary">
                      {isVi ? 'PHIẾU ĐIỂM HỌC TẬP HỌC VIÊN' : 'OFFICIAL STUDENT REPORT CARD'}
                    </div>
                  </div>
                </div>
                <div className="text-right">
                  <div className="text-ds-sm font-semibold text-fg">
                    {printPreviewCard.periodLabel}
                  </div>
                  <div className="text-ds-xs text-fg-secondary">
                    {printPreviewCard.publishedAt
                      ? `${isVi ? 'Xuất bản: ' : 'Published: '}${new Date(
                        printPreviewCard.publishedAt
                      ).toLocaleDateString(intlLocale)}`
                      : isVi
                        ? 'Bản nháp'
                        : 'Draft'}
                  </div>
                </div>
              </div>

              {/* Student & Class Metadata */}
              <div className="grid gap-3 sm:grid-cols-2 rounded-control bg-surface/60 border border-border-subtle p-4 text-ds-sm">
                <div>
                  <span className="text-ds-xs text-fg-secondary block">
                    {isVi ? 'Họ và tên học viên' : 'Student Name'}
                  </span>
                  <span className="font-semibold text-fg">{printPreviewCard.studentName}</span>
                </div>
                <div>
                  <span className="text-ds-xs text-fg-secondary block">
                    {isVi ? 'Lớp học' : 'Class'}
                  </span>
                  <span className="font-semibold text-fg">{printPreviewCard.className}</span>
                </div>
                <div>
                  <span className="text-ds-xs text-fg-secondary block">Email</span>
                  <span className="text-fg">{printPreviewCard.studentEmail}</span>
                </div>
                <div>
                  <span className="text-ds-xs text-fg-secondary block">
                    {isVi ? 'Tỉ lệ chuyên cần' : 'Attendance Rate'}
                  </span>
                  <span className="font-semibold text-fg tabular-nums">
                    {Math.round(printPreviewCard.attendanceRatePercent)}%
                  </span>
                </div>
              </div>

              {/* Weighted Scorecard */}
              <div className="overflow-hidden rounded-control border border-border">
                <table className="w-full text-left border-collapse text-ds-sm">
                  <thead>
                    <tr className="bg-surface border-b border-border text-ds-xs font-semibold text-fg-secondary">
                      <th className="px-4 py-2.5">{isVi ? 'Hạng mục đánh giá' : 'Component'}</th>
                      <th className="px-4 py-2.5 text-right">{isVi ? 'Điểm (/10)' : 'Score (/10)'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border-subtle">
                    <tr>
                      <td className="px-4 py-2.5 text-fg">
                        {isVi ? 'Điểm chuyên cần' : 'Attendance Score'}
                      </td>
                      <td className="px-4 py-2.5 text-right tabular-nums font-medium text-fg">
                        {formatScore(printPreviewCard.attendanceScore10)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-4 py-2.5 text-fg">
                        {isVi ? 'Điểm bài tập' : 'Assignment Score'}
                      </td>
                      <td className="px-4 py-2.5 text-right tabular-nums font-medium text-fg">
                        {formatScore(printPreviewCard.assignmentScore10)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-4 py-2.5 text-fg">
                        {isVi ? 'Điểm kiểm tra / thi' : 'Exam Score'}
                      </td>
                      <td className="px-4 py-2.5 text-right tabular-nums font-medium text-fg">
                        {formatScore(printPreviewCard.examScore10)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-4 py-2.5 text-fg">
                        {isVi ? 'Điểm tiến độ học tập' : 'Progress Score'}
                      </td>
                      <td className="px-4 py-2.5 text-right tabular-nums font-medium text-fg">
                        {formatScore(printPreviewCard.progressScore10)}
                      </td>
                    </tr>
                    <tr className="bg-surface/80 font-semibold">
                      <td className="px-4 py-3 text-fg">
                        {isVi ? 'ĐIỂM TỔNG KẾT' : 'FINAL WEIGHTED SCORE'}
                      </td>
                      <td className="px-4 py-3 text-right tabular-nums text-ds-base text-accent">
                        {formatScore(printPreviewCard.finalScore10)} / 10
                      </td>
                    </tr>
                  </tbody>
                </table>
              </div>

              {/* Teacher Remark */}
              <div className="space-y-1.5">
                <div className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                  {isVi ? 'Nhận xét của giáo viên' : 'Teacher Remark'}
                </div>
                <div className="rounded-control border border-border-subtle bg-surface/40 p-3.5 text-ds-sm text-fg whitespace-pre-wrap min-h-[72px]">
                  {printPreviewCard.teacherRemark?.trim()
                    ? printPreviewCard.teacherRemark
                    : isVi
                      ? 'Không có nhận xét bổ sung.'
                      : 'No additional remark provided.'}
                </div>
              </div>

              {/* Footer / Signatures */}
              <div className="grid grid-cols-2 gap-6 pt-4 text-center text-ds-xs text-fg-secondary">
                <div>
                  <div className="font-medium text-fg">
                    {isVi ? 'Giáo viên phụ trách' : 'Homeroom / Subject Teacher'}
                  </div>
                  <div className="mt-8 border-t border-border-subtle pt-1">
                    {user?.fullName || (isVi ? 'Ký và ghi rõ họ tên' : 'Signature')}
                  </div>
                </div>
                <div>
                  <div className="font-medium text-fg">
                    {tenantBrandQuery.data?.name || 'VinaExam'}
                  </div>
                  <div className="mt-8 border-t border-border-subtle pt-1">
                    {isVi ? 'Xác nhận của trung tâm' : 'Academic Office'}
                  </div>
                </div>
              </div>
            </div>

            <div className="flex justify-end gap-2 print:hidden">
              <Button variant="secondary" onClick={() => setPrintPreviewCard(null)}>
                {isVi ? 'Đóng' : 'Close'}
              </Button>
              <Button
                variant="accent"
                leftIcon={<Printer className="h-4 w-4" />}
                onClick={() => window.print()}
              >
                {isVi ? 'In / Lưu PDF' : 'Print / Save PDF'}
              </Button>
            </div>
          </div>
        )}
      </Dialog>
    </div>
  );
}
