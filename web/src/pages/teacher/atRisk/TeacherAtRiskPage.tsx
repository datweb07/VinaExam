import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  BookOpen,
  CalendarX2,
  CheckCircle2,
  Edit3,
  EyeOff,
  FileWarning,
  Lock,
  MessageSquareWarning,
  Plus,
  Search,
  Settings2,
  ShieldAlert,
  SlidersHorizontal,
  Tag,
  Trash2,
  TrendingDown,
  UserCheck,
  UserCircle2,
  UserX,
} from 'lucide-react';
import { FormEvent, useMemo, useState } from 'react';
import {
  Avatar,
  Badge,
  Button,
  Card,
  CardSkeleton,
  Chip,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  IconButton,
  Input,
  Select,
  StatCard,
  Tabs,
  Textarea,
  useToast,
  type BadgeTone,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassEnrollmentDetailDto, ClassGroupDto } from '../../../lib/types';
import { StudentProfileDrawer } from '../../admin/students/StudentProfileDrawer';

type Severity = 'High' | 'Medium' | 'Low';
type SeverityFilter = 'All' | Severity;

interface ClassThresholdDto {
  classGroupId: string;
  className: string;
  absenceThreshold: number;
  minScore10: number;
}

interface AtRiskStudentDto {
  studentId: string;
  studentName: string;
  studentEmail: string;
  classGroupId: string;
  classCode: string;
  className: string;
  severity: Severity;
  riskScore: number;
  absencesLast30Days: number;
  consecutiveAbsences: number;
  missingAssignmentsCount: number;
  recentAverageScore10?: number | null;
  hasLinkedParent: boolean;
  reasons: string[];
}

interface AtRiskOverviewDto {
  thresholds: ClassThresholdDto[];
  students: AtRiskStudentDto[];
}

interface TeacherPrivateNoteDto {
  id: string;
  studentId: string;
  studentName: string;
  classGroupId?: string | null;
  classSessionId?: string | null;
  content: string;
  tagsCsv?: string | null;
  createdAt: string;
  updatedAt?: string | null;
}

const ALL_CLASSES_VALUE = '__all__';
const SEVERITY_FILTERS: SeverityFilter[] = ['All', 'High', 'Medium', 'Low'];

function severityTone(severity: Severity): BadgeTone {
  switch (severity) {
    case 'High':
      return 'danger';
    case 'Medium':
      return 'warning';
    case 'Low':
    default:
      return 'info';
  }
}

function severityLabel(severity: SeverityFilter, vi: boolean): string {
  switch (severity) {
    case 'All':
      return vi ? 'Tất cả' : 'All';
    case 'High':
      return vi ? 'Mức cao' : 'High';
    case 'Medium':
      return vi ? 'Trung bình' : 'Medium';
    case 'Low':
      return vi ? 'Thấp' : 'Low';
  }
}

function parseTags(tagsCsv?: string | null): string[] {
  if (!tagsCsv) return [];
  return tagsCsv
    .split(',')
    .map((tag) => tag.trim())
    .filter(Boolean);
}

function formatDateTime(iso: string, intlLocale: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(intlLocale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(date);
}

export function TeacherAtRiskPage() {
  const { locale } = useLocale();
  const vi = locale === 'vi';
  const intlLocale = vi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [activeTab, setActiveTab] = useState<'at-risk' | 'private-notes'>('at-risk');

  // Tab 1: At-Risk state
  const [atRiskClassFilter, setAtRiskClassFilter] = useState<string>(ALL_CLASSES_VALUE);
  const [severityFilter, setSeverityFilter] = useState<SeverityFilter>('All');

  // Tab 2: Private Notes state
  const [notesClassFilter, setNotesClassFilter] = useState<string>(ALL_CLASSES_VALUE);
  const [notesSearch, setNotesSearch] = useState('');

  // 360° Student Profile Drawer
  const [profileStudentId, setProfileStudentId] = useState<string | null>(null);

  // Alert Thresholds Dialog
  const [thresholdDialogOpen, setThresholdDialogOpen] = useState(false);
  const [thresholdClassId, setThresholdClassId] = useState('');
  const [absenceThresholdInput, setAbsenceThresholdInput] = useState('3');
  const [minScoreInput, setMinScoreInput] = useState('5.0');

  // Private Note Dialog (create / quick-create / edit)
  const [noteDialogOpen, setNoteDialogOpen] = useState(false);
  const [editingNote, setEditingNote] = useState<TeacherPrivateNoteDto | null>(null);
  const [lockedStudent, setLockedStudent] = useState<{
    studentId: string;
    studentName: string;
    classGroupId?: string | null;
    className?: string;
  } | null>(null);
  const [noteClassId, setNoteClassId] = useState('');
  const [noteStudentId, setNoteStudentId] = useState('');
  const [noteContent, setNoteContent] = useState('');
  const [noteTagsCsv, setNoteTagsCsv] = useState('');

  // Delete Private Note ConfirmDialog
  const [deleteNoteTarget, setDeleteNoteTarget] = useState<TeacherPrivateNoteDto | null>(null);

  // Quick Contact Book Dialog
  const [contactTarget, setContactTarget] = useState<AtRiskStudentDto | null>(null);
  const [contactContent, setContactContent] = useState('');

  // Queries
  const classesQuery = useQuery({
    queryKey: ['teacher-at-risk-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];
  const classMap = useMemo(() => {
    const map = new Map<string, ClassGroupDto>();
    for (const c of classes) map.set(c.id, c);
    return map;
  }, [classes]);

  const atRiskQuery = useQuery({
    queryKey: ['teacher-at-risk-students', atRiskClassFilter],
    queryFn: async () => {
      const params =
        atRiskClassFilter !== ALL_CLASSES_VALUE ? { classGroupId: atRiskClassFilter } : undefined;
      return (await api.get<AtRiskOverviewDto>('/teachers/me/at-risk-students', { params })).data;
    },
  });

  const privateNotesQuery = useQuery({
    queryKey: ['teacher-private-notes', notesClassFilter],
    queryFn: async () => {
      const params =
        notesClassFilter !== ALL_CLASSES_VALUE ? { classGroupId: notesClassFilter } : undefined;
      return (await api.get<TeacherPrivateNoteDto[]>('/teachers/me/private-notes', { params })).data;
    },
  });

  // Enrolled students for "New Private Note" dialog
  const enrollmentsQuery = useQuery({
    queryKey: ['class-enrollments', noteClassId],
    queryFn: async () =>
      (await api.get<ClassEnrollmentDetailDto[]>(`/classes/${noteClassId}/enrollments`)).data,
    enabled: noteDialogOpen && !editingNote && !lockedStudent && Boolean(noteClassId),
  });

  const thresholds = atRiskQuery.data?.thresholds ?? [];
  const allFlaggedStudents = atRiskQuery.data?.students ?? [];

  const thresholdMap = useMemo(() => {
    const map = new Map<string, ClassThresholdDto>();
    for (const item of thresholds) map.set(item.classGroupId, item);
    return map;
  }, [thresholds]);

  const severityCounts = useMemo(() => {
    const counts: Record<SeverityFilter, number> = {
      All: allFlaggedStudents.length,
      High: 0,
      Medium: 0,
      Low: 0,
    };
    for (const s of allFlaggedStudents) {
      counts[s.severity] += 1;
    }
    return counts;
  }, [allFlaggedStudents]);

  const stats = useMemo(() => {
    let consecutiveAbsencesCount = 0;
    let lowScoreCount = 0;
    for (const s of allFlaggedStudents) {
      if (s.consecutiveAbsences >= 2) {
        consecutiveAbsencesCount += 1;
      }
      const minScore = thresholdMap.get(s.classGroupId)?.minScore10 ?? 5.5;
      if (s.recentAverageScore10 != null && s.recentAverageScore10 < minScore) {
        lowScoreCount += 1;
      }
    }
    return {
      total: allFlaggedStudents.length,
      high: severityCounts.High,
      consecutiveAbsences: consecutiveAbsencesCount,
      lowScores: lowScoreCount,
    };
  }, [allFlaggedStudents, severityCounts.High, thresholdMap]);

  const filteredStudents = useMemo(() => {
    if (severityFilter === 'All') return allFlaggedStudents;
    return allFlaggedStudents.filter((s) => s.severity === severityFilter);
  }, [allFlaggedStudents, severityFilter]);

  const filteredNotes = useMemo(() => {
    const notes = privateNotesQuery.data ?? [];
    const q = notesSearch.trim().toLowerCase();
    if (!q) return notes;
    return notes.filter((n) => {
      const className = n.classGroupId ? (classMap.get(n.classGroupId)?.name ?? '') : '';
      return (
        n.studentName.toLowerCase().includes(q) ||
        n.content.toLowerCase().includes(q) ||
        (n.tagsCsv ?? '').toLowerCase().includes(q) ||
        className.toLowerCase().includes(q)
      );
    });
  }, [privateNotesQuery.data, notesSearch, classMap]);

  // Mutations
  const updateThresholdMutation = useMutation({
    mutationFn: async (payload: {
      classGroupId: string;
      absenceThreshold: number;
      minScore10: number;
    }) => {
      await api.put(`/teachers/me/classes/${payload.classGroupId}/at-risk-thresholds`, {
        absenceThreshold: payload.absenceThreshold,
        minScore10: payload.minScore10,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-at-risk-students'] });
      toast({
        tone: 'success',
        title: vi ? 'Đã cập nhật ngưỡng cảnh báo' : 'Alert thresholds updated',
      });
      setThresholdDialogOpen(false);
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể lưu ngưỡng cảnh báo' : 'Failed to update thresholds',
        description: extractErrorMessage(err),
      });
    },
  });

  const createNoteMutation = useMutation({
    mutationFn: async (payload: {
      studentId: string;
      content: string;
      classGroupId?: string;
      tagsCsv?: string;
    }) => {
      return (await api.post<TeacherPrivateNoteDto>('/teachers/me/private-notes', payload)).data;
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-private-notes'] });
      toast({
        tone: 'success',
        title: vi ? 'Đã lưu ghi chú riêng' : 'Private note saved',
        description: vi
          ? 'Chỉ mình bạn có thể xem ghi chú này.'
          : 'Only you can view this note.',
      });
      setNoteDialogOpen(false);
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể tạo ghi chú riêng' : 'Failed to create private note',
        description: extractErrorMessage(err),
      });
    },
  });

  const updateNoteMutation = useMutation({
    mutationFn: async (payload: { noteId: string; content: string; tagsCsv?: string }) => {
      await api.put(`/teachers/me/private-notes/${payload.noteId}`, {
        content: payload.content,
        tagsCsv: payload.tagsCsv,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-private-notes'] });
      toast({
        tone: 'success',
        title: vi ? 'Đã cập nhật ghi chú riêng' : 'Private note updated',
      });
      setNoteDialogOpen(false);
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể cập nhật ghi chú' : 'Failed to update private note',
        description: extractErrorMessage(err),
      });
    },
  });

  const deleteNoteMutation = useMutation({
    mutationFn: async (noteId: string) => {
      await api.delete(`/teachers/me/private-notes/${noteId}`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['teacher-private-notes'] });
      toast({
        tone: 'success',
        title: vi ? 'Đã xóa ghi chú riêng' : 'Private note deleted',
      });
      setDeleteNoteTarget(null);
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể xóa ghi chú' : 'Failed to delete private note',
        description: extractErrorMessage(err),
      });
    },
  });

  const contactBookMutation = useMutation({
    mutationFn: async (payload: { classGroupId: string; studentId: string; content: string }) => {
      await api.post(`/classes/${payload.classGroupId}/contact-book`, {
        studentId: payload.studentId,
        category: 'Warning',
        content: payload.content,
        visibleToParent: true,
      });
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã gửi sổ liên lạc cho phụ huynh' : 'Contact book warning sent',
      });
      setContactTarget(null);
      setContactContent('');
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: vi ? 'Không thể gửi sổ liên lạc' : 'Failed to send contact book entry',
        description: extractErrorMessage(err),
      });
    },
  });

  // Handlers
  const syncThresholdFields = (classId: string) => {
    setThresholdClassId(classId);
    const existing = thresholdMap.get(classId);
    setAbsenceThresholdInput(String(existing?.absenceThreshold ?? 3));
    setMinScoreInput(String(existing?.minScore10 ?? 5.0));
  };

  const openThresholdDialog = () => {
    const initialClassId =
      atRiskClassFilter !== ALL_CLASSES_VALUE
        ? atRiskClassFilter
        : thresholds[0]?.classGroupId || classes[0]?.id || '';
    syncThresholdFields(initialClassId);
    setThresholdDialogOpen(true);
  };

  const handleThresholdSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (!thresholdClassId) return;
    const absenceThreshold = Number.parseInt(absenceThresholdInput, 10);
    const minScore10 = Number.parseFloat(minScoreInput);
    if (Number.isNaN(absenceThreshold) || absenceThreshold < 1) {
      toast({
        tone: 'warning',
        title: vi ? 'Ngưỡng số buổi vắng phải lớn hơn hoặc bằng 1' : 'Absence threshold must be at least 1',
      });
      return;
    }
    if (Number.isNaN(minScore10) || minScore10 < 0 || minScore10 > 10) {
      toast({
        tone: 'warning',
        title: vi ? 'Điểm tối thiểu phải nằm trong khoảng 0 - 10' : 'Minimum score must be between 0 and 10',
      });
      return;
    }
    updateThresholdMutation.mutate({
      classGroupId: thresholdClassId,
      absenceThreshold,
      minScore10,
    });
  };

  const openQuickPrivateNote = (student: AtRiskStudentDto) => {
    setEditingNote(null);
    setLockedStudent({
      studentId: student.studentId,
      studentName: student.studentName,
      classGroupId: student.classGroupId,
      className: `${student.classCode} · ${student.className}`,
    });
    setNoteClassId(student.classGroupId);
    setNoteStudentId(student.studentId);
    setNoteContent('');
    setNoteTagsCsv('');
    setNoteDialogOpen(true);
  };

  const openNewPrivateNote = () => {
    setEditingNote(null);
    setLockedStudent(null);
    const defaultClassId =
      notesClassFilter !== ALL_CLASSES_VALUE ? notesClassFilter : classes[0]?.id || '';
    setNoteClassId(defaultClassId);
    setNoteStudentId('');
    setNoteContent('');
    setNoteTagsCsv('');
    setNoteDialogOpen(true);
  };

  const openEditPrivateNote = (note: TeacherPrivateNoteDto) => {
    setEditingNote(note);
    const cls = note.classGroupId ? classMap.get(note.classGroupId) : undefined;
    setLockedStudent({
      studentId: note.studentId,
      studentName: note.studentName,
      classGroupId: note.classGroupId,
      className: cls ? `${cls.code} · ${cls.name}` : undefined,
    });
    setNoteClassId(note.classGroupId ?? '');
    setNoteStudentId(note.studentId);
    setNoteContent(note.content);
    setNoteTagsCsv(note.tagsCsv ?? '');
    setNoteDialogOpen(true);
  };

  const handleNoteSubmit = (e: FormEvent) => {
    e.preventDefault();
    const trimmedContent = noteContent.trim();
    if (!trimmedContent) {
      toast({
        tone: 'warning',
        title: vi ? 'Vui lòng nhập nội dung ghi chú' : 'Please enter note content',
      });
      return;
    }
    const cleanedTags = noteTagsCsv
      .split(',')
      .map((t) => t.trim())
      .filter(Boolean)
      .join(', ');

    if (editingNote) {
      updateNoteMutation.mutate({
        noteId: editingNote.id,
        content: trimmedContent,
        tagsCsv: cleanedTags || undefined,
      });
      return;
    }

    const targetStudentId = lockedStudent?.studentId || noteStudentId;
    if (!targetStudentId) {
      toast({
        tone: 'warning',
        title: vi ? 'Vui lòng chọn học viên' : 'Please select a student',
      });
      return;
    }

    createNoteMutation.mutate({
      studentId: targetStudentId,
      content: trimmedContent,
      classGroupId: lockedStudent?.classGroupId || noteClassId || undefined,
      tagsCsv: cleanedTags || undefined,
    });
  };

  const openQuickContactBook = (student: AtRiskStudentDto) => {
    setContactTarget(student);
    const reasonsText =
      student.reasons.length > 0
        ? student.reasons.map((r) => `- ${r}`).join('\n')
        : '';
    const defaultDraft = vi
      ? `Kính gửi phụ huynh em ${student.studentName} (lớp ${student.className}),\nGiáo viên xin trao đổi một số điểm cần lưu ý gần đây của em:\n${reasonsText}\nRất mong phụ huynh cùng phối hợp hỗ trợ em trong thời gian tới.`
      : `Dear parent/guardian of ${student.studentName} (${student.className}),\nI would like to share a few recent learning updates that need attention:\n${reasonsText}\nPlease let us partner together to support ${student.studentName}'s progress.`;
    setContactContent(defaultDraft);
  };

  const handleContactSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (!contactTarget) return;
    const trimmed = contactContent.trim();
    if (!trimmed) {
      toast({
        tone: 'warning',
        title: vi ? 'Vui lòng nhập nội dung sổ liên lạc' : 'Please enter contact book message',
      });
      return;
    }
    contactBookMutation.mutate({
      classGroupId: contactTarget.classGroupId,
      studentId: contactTarget.studentId,
      content: trimmed,
    });
  };

  const classFilterOptions = useMemo(
    () => [
      { value: ALL_CLASSES_VALUE, label: vi ? 'Tất cả lớp phụ trách' : 'All my classes' },
      ...classes.map((c) => ({
        value: c.id,
        label: `${c.code} · ${c.name}`,
      })),
    ],
    [classes, vi]
  );

  const classOnlyOptions = useMemo(
    () =>
      classes.map((c) => ({
        value: c.id,
        label: `${c.code} · ${c.name}`,
      })),
    [classes]
  );

  const enrolledStudentOptions = useMemo(() => {
    const items = enrollmentsQuery.data ?? [];
    return items.map((en) => ({
      value: en.studentId,
      label: `${en.studentName} (${en.studentEmail})`,
    }));
  }, [enrollmentsQuery.data]);

  const activeThreshold =
    atRiskClassFilter !== ALL_CLASSES_VALUE ? thresholdMap.get(atRiskClassFilter) : undefined;

  const isSavingNote = createNoteMutation.isPending || updateNoteMutation.isPending;

  return (
    <div className="space-y-6">
      {/* Page Header */}
      <div className="flex flex-col gap-2 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-ds-2xl font-semibold tracking-tight text-fg">
            {vi ? 'Học viên cần chú ý & Ghi chú riêng' : 'At-Risk Students & Private Notes'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {vi
              ? 'Phát hiện sớm học viên có dấu hiệu sa sút để hỗ trợ kịp thời và lưu ghi chú sư phạm bảo mật.'
              : 'Identify students needing early intervention and maintain author-only pedagogical notes.'}
          </p>
        </div>
      </div>

      {/* Main Tabs */}
      <Tabs
        value={activeTab}
        onValueChange={(v) => setActiveTab(v as 'at-risk' | 'private-notes')}
        items={[
          {
            value: 'at-risk',
            label: vi
              ? `Học viên cần chú ý (${allFlaggedStudents.length})`
              : `Needs Attention (${allFlaggedStudents.length})`,
            icon: <AlertTriangle className="h-4 w-4" aria-hidden="true" />,
            content: (
              <div className="space-y-5">
                {/* Toolbar: Class Filter + Alert Thresholds */}
                <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
                  <div className="w-full sm:max-w-xs">
                    <Select
                      label={vi ? 'Lọc theo lớp' : 'Filter by class'}
                      value={atRiskClassFilter}
                      onValueChange={setAtRiskClassFilter}
                      options={classFilterOptions}
                      disabled={classesQuery.isLoading}
                    />
                  </div>
                  <div className="flex flex-wrap items-center gap-2">
                    {activeThreshold && (
                      <Badge tone="neutral" icon={<SlidersHorizontal className="h-3.5 w-3.5" />}>
                        {vi
                          ? `Ngưỡng: ≥${activeThreshold.absenceThreshold} vắng · <${activeThreshold.minScore10}/10`
                          : `Thresholds: ≥${activeThreshold.absenceThreshold} absences · <${activeThreshold.minScore10}/10`}
                      </Badge>
                    )}
                    <Button
                      variant="accent"
                      size="md"
                      leftIcon={<Settings2 className="h-4 w-4" />}
                      onClick={openThresholdDialog}
                      disabled={classes.length === 0}
                    >
                      {vi ? 'Ngưỡng cảnh báo' : 'Alert Thresholds'}
                    </Button>
                  </div>
                </div>

                {/* Summary StatCards */}
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  <StatCard
                    label={vi ? 'Tổng học viên cần chú ý' : 'Total Flagged'}
                    value={stats.total}
                    hint={
                      atRiskClassFilter === ALL_CLASSES_VALUE
                        ? vi
                          ? 'Trên tất cả lớp của bạn'
                          : 'Across all your classes'
                        : classMap.get(atRiskClassFilter)?.name
                    }
                    icon={<ShieldAlert className="h-4 w-4" />}
                    tone={stats.total > 0 ? 'default' : 'success'}
                  />
                  <StatCard
                    label={vi ? 'Ưu tiên cao' : 'High Priority'}
                    value={stats.high}
                    hint={vi ? 'Cần liên hệ và hỗ trợ ngay' : 'Needs immediate follow-up'}
                    icon={<AlertTriangle className="h-4 w-4" />}
                    tone={stats.high > 0 ? 'danger' : 'default'}
                  />
                  <StatCard
                    label={vi ? 'Vắng liên tiếp' : 'Consecutive Absences'}
                    value={stats.consecutiveAbsences}
                    hint={vi ? 'Nghỉ từ 2 buổi liên tiếp trở lên' : '2+ consecutive sessions missed'}
                    icon={<CalendarX2 className="h-4 w-4" />}
                    tone={stats.consecutiveAbsences > 0 ? 'warning' : 'default'}
                  />
                  <StatCard
                    label={vi ? 'Điểm trung bình thấp' : 'Low Scores'}
                    value={stats.lowScores}
                    hint={vi ? 'Dưới ngưỡng điểm của lớp' : 'Below class minimum score'}
                    icon={<TrendingDown className="h-4 w-4" />}
                    tone={stats.lowScores > 0 ? 'info' : 'default'}
                  />
                </div>

                {/* Severity Filter Chips */}
                <div className="flex flex-wrap items-center gap-2">
                  {SEVERITY_FILTERS.map((sev) => (
                    <Chip
                      key={sev}
                      label={`${severityLabel(sev, vi)} (${severityCounts[sev]})`}
                      selected={severityFilter === sev}
                      onClick={() => setSeverityFilter(sev)}
                    />
                  ))}
                </div>

                {/* Ranked Student List */}
                {atRiskQuery.isLoading ? (
                  <div className="space-y-3">
                    <CardSkeleton rows={3} />
                    <CardSkeleton rows={3} />
                  </div>
                ) : atRiskQuery.isError ? (
                  <ErrorState
                    title={
                      vi ? 'Không thể tải danh sách học viên cần chú ý' : 'Could not load at-risk students'
                    }
                    description={extractErrorMessage(atRiskQuery.error)}
                    onRetry={() => void atRiskQuery.refetch()}
                    retryLabel={vi ? 'Thử lại' : 'Retry'}
                  />
                ) : filteredStudents.length === 0 ? (
                  <EmptyState
                    icon={<CheckCircle2 className="h-5 w-5 text-success" />}
                    title={
                      allFlaggedStudents.length === 0
                        ? vi
                          ? 'Không có học viên nào bị gắn cờ cảnh báo'
                          : 'No students are currently flagged'
                        : vi
                          ? 'Không có học viên ở mức độ này'
                          : 'No students match this severity filter'
                    }
                    description={
                      allFlaggedStudents.length === 0
                        ? vi
                          ? 'Tất cả học viên trong phạm vi lọc đang duy trì chuyên cần và kết quả học tập ổn định theo ngưỡng đã cấu hình.'
                          : 'All students in the selected scope are currently within your configured attendance and score thresholds.'
                        : vi
                          ? 'Thử chọn bộ lọc mức độ khác hoặc xem tất cả học viên.'
                          : 'Try selecting another severity level or view all flagged students.'
                    }
                    action={
                      severityFilter !== 'All' ? (
                        <Button
                          variant="secondary"
                          size="sm"
                          onClick={() => setSeverityFilter('All')}
                        >
                          {vi ? 'Xem tất cả mức độ' : 'Show all severities'}
                        </Button>
                      ) : undefined
                    }
                  />
                ) : (
                  <div className="space-y-3">
                    {filteredStudents.map((student, index) => (
                      <Card
                        key={`${student.classGroupId}-${student.studentId}`}
                        padding="md"
                        className="space-y-4"
                      >
                        {/* Top row: identity + severity + parent link */}
                        <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
                          <div className="flex items-start gap-3 min-w-0">
                            <Avatar name={student.studentName} size="md" />
                            <div className="min-w-0 space-y-1">
                              <div className="flex flex-wrap items-center gap-2">
                                <span className="text-ds-xs font-mono text-fg-secondary">
                                  #{index + 1}
                                </span>
                                <h3 className="text-ds-base font-semibold text-fg truncate">
                                  {student.studentName}
                                </h3>
                                <Badge tone={severityTone(student.severity)}>
                                  {severityLabel(student.severity, vi)}
                                </Badge>
                                <Badge tone="neutral">
                                  {vi ? `Điểm rủi ro: ${student.riskScore}` : `Risk: ${student.riskScore}`}
                                </Badge>
                              </div>
                              <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-ds-xs text-fg-secondary">
                                <span className="truncate">{student.studentEmail}</span>
                                <span className="inline-flex items-center gap-1 font-medium text-fg">
                                  <BookOpen className="h-3.5 w-3.5 text-fg-secondary" />
                                  <span className="font-mono">{student.classCode}</span>
                                  <span>·</span>
                                  <span>{student.className}</span>
                                </span>
                              </div>
                            </div>
                          </div>

                          <div className="shrink-0">
                            {student.hasLinkedParent ? (
                              <Badge tone="success" icon={<UserCheck className="h-3.5 w-3.5" />}>
                                {vi ? 'Đã liên kết phụ huynh' : 'Parent linked'}
                              </Badge>
                            ) : (
                              <Badge tone="neutral" icon={<UserX className="h-3.5 w-3.5" />}>
                                {vi ? 'Chưa liên kết phụ huynh' : 'No linked parent'}
                              </Badge>
                            )}
                          </div>
                        </div>

                        {/* Metrics grid */}
                        <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-4">
                          <div className="rounded-control border border-border bg-surface/50 px-3 py-2">
                            <div className="text-[11px] font-medium text-fg-secondary">
                              {vi ? 'Vắng 30 ngày' : 'Absences (30d)'}
                            </div>
                            <div className="mt-0.5 text-ds-base font-semibold tabular-nums text-fg">
                              {student.absencesLast30Days}
                            </div>
                          </div>
                          <div className="rounded-control border border-border bg-surface/50 px-3 py-2">
                            <div className="text-[11px] font-medium text-fg-secondary">
                              {vi ? 'Vắng liên tiếp' : 'Consecutive'}
                            </div>
                            <div
                              className={`mt-0.5 text-ds-base font-semibold tabular-nums ${
                                student.consecutiveAbsences >= 2 ? 'text-danger' : 'text-fg'
                              }`}
                            >
                              {student.consecutiveAbsences}
                            </div>
                          </div>
                          <div className="rounded-control border border-border bg-surface/50 px-3 py-2">
                            <div className="text-[11px] font-medium text-fg-secondary">
                              {vi ? 'Thiếu bài tập' : 'Missing Tasks'}
                            </div>
                            <div
                              className={`mt-0.5 text-ds-base font-semibold tabular-nums ${
                                student.missingAssignmentsCount > 0 ? 'text-warning' : 'text-fg'
                              }`}
                            >
                              {student.missingAssignmentsCount}
                            </div>
                          </div>
                          <div className="rounded-control border border-border bg-surface/50 px-3 py-2">
                            <div className="text-[11px] font-medium text-fg-secondary">
                              {vi ? 'ĐTB gần đây (/10)' : 'Recent Avg (/10)'}
                            </div>
                            <div className="mt-0.5 text-ds-base font-semibold tabular-nums text-fg">
                              {student.recentAverageScore10 != null
                                ? student.recentAverageScore10.toFixed(1)
                                : '—'}
                            </div>
                          </div>
                        </div>

                        {/* Explicit Reasons */}
                        {student.reasons.length > 0 && (
                          <div className="rounded-control border border-border-subtle bg-surface/40 px-3.5 py-2.5">
                            <div className="text-ds-xs font-medium text-fg-secondary mb-1.5 flex items-center gap-1.5">
                              <FileWarning className="h-3.5 w-3.5 text-warning" />
                              {vi ? 'Lý do cần chú ý' : 'Flagged reasons'}
                            </div>
                            <ul className="list-disc pl-5 space-y-1 text-ds-sm text-fg">
                              {student.reasons.map((reason, idx) => (
                                <li key={idx}>{reason}</li>
                              ))}
                            </ul>
                          </div>
                        )}

                        {/* Quick Actions */}
                        <div className="flex flex-wrap items-center gap-2 pt-1 border-t border-border-subtle">
                          <Button
                            variant="secondary"
                            size="sm"
                            leftIcon={<UserCircle2 className="h-4 w-4" />}
                            onClick={() => setProfileStudentId(student.studentId)}
                          >
                            {vi ? 'Hồ sơ 360°' : '360° Profile'}
                          </Button>
                          <Button
                            variant="secondary"
                            size="sm"
                            leftIcon={<Lock className="h-4 w-4" />}
                            onClick={() => openQuickPrivateNote(student)}
                          >
                            {vi ? 'Ghi chú riêng' : 'Private Note'}
                          </Button>
                          <Button
                            variant="secondary"
                            size="sm"
                            leftIcon={<MessageSquareWarning className="h-4 w-4" />}
                            onClick={() => openQuickContactBook(student)}
                          >
                            {vi ? 'Sổ liên lạc nhanh' : 'Quick Contact Book'}
                          </Button>
                        </div>
                      </Card>
                    ))}
                  </div>
                )}
              </div>
            ),
          },
          {
            value: 'private-notes',
            label: vi
              ? `Ghi chú riêng của tôi (${privateNotesQuery.data?.length ?? 0})`
              : `My Private Notes (${privateNotesQuery.data?.length ?? 0})`,
            icon: <Lock className="h-4 w-4" aria-hidden="true" />,
            content: (
              <div className="space-y-5">
                {/* ADR-056 Privacy Banner */}
                <div className="flex items-start gap-3 rounded-card border border-info/30 bg-info-bg/50 p-4">
                  <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-info-bg text-info">
                    <EyeOff className="h-4 w-4" aria-hidden="true" />
                  </div>
                  <div className="min-w-0 space-y-0.5">
                    <div className="flex flex-wrap items-center gap-2">
                      <h2 className="text-ds-sm font-semibold text-fg">
                        {vi ? 'Ghi chú sư phạm bảo mật tuyệt đối' : 'Strictly Author-Only Private Notes'}
                      </h2>
                      <Badge tone="info" icon={<Lock className="h-3 w-3" />}>
                        {vi ? 'Chỉ mình bạn xem được' : 'Only visible to you'}
                      </Badge>
                    </div>
                    <p className="text-ds-xs text-fg-secondary">
                      {vi
                        ? 'Các ghi chú tại đây chỉ hiển thị duy nhất cho chính bạn — hoàn toàn ẩn với Học viên, Phụ huynh, Giáo viên khác và Quản trị viên.'
                        : 'Notes created here are strictly visible ONLY to you — completely hidden from Students, Parents, other Teachers, and Administrators.'}
                    </p>
                  </div>
                </div>

                {/* Toolbar: Search + Class Filter + New Note */}
                <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
                  <div className="flex flex-1 flex-col gap-3 sm:flex-row sm:items-end">
                    <div className="w-full sm:max-w-xs">
                      <Input
                        label={vi ? 'Tìm kiếm ghi chú' : 'Search notes'}
                        placeholder={
                          vi
                            ? 'Tên học viên, nội dung, thẻ...'
                            : 'Student name, content, tags...'
                        }
                        value={notesSearch}
                        onChange={(e) => setNotesSearch(e.target.value)}
                        leftIcon={<Search className="h-4 w-4" />}
                      />
                    </div>
                    <div className="w-full sm:max-w-xs">
                      <Select
                        label={vi ? 'Lọc theo lớp' : 'Filter by class'}
                        value={notesClassFilter}
                        onValueChange={setNotesClassFilter}
                        options={classFilterOptions}
                        disabled={classesQuery.isLoading}
                      />
                    </div>
                  </div>
                  <div className="shrink-0">
                    <Button
                      variant="accent"
                      size="md"
                      leftIcon={<Plus className="h-4 w-4" />}
                      onClick={openNewPrivateNote}
                      disabled={classes.length === 0}
                    >
                      {vi ? 'Tạo ghi chú riêng' : 'New Private Note'}
                    </Button>
                  </div>
                </div>

                {/* Notes List */}
                {privateNotesQuery.isLoading ? (
                  <div className="space-y-3">
                    <CardSkeleton rows={3} />
                    <CardSkeleton rows={3} />
                  </div>
                ) : privateNotesQuery.isError ? (
                  <ErrorState
                    title={vi ? 'Không thể tải ghi chú riêng' : 'Could not load private notes'}
                    description={extractErrorMessage(privateNotesQuery.error)}
                    onRetry={() => void privateNotesQuery.refetch()}
                    retryLabel={vi ? 'Thử lại' : 'Retry'}
                  />
                ) : filteredNotes.length === 0 ? (
                  <EmptyState
                    icon={<Lock className="h-5 w-5" />}
                    title={
                      notesSearch.trim()
                        ? vi
                          ? 'Không tìm thấy ghi chú phù hợp'
                          : 'No matching private notes'
                        : vi
                          ? 'Chưa có ghi chú riêng nào'
                          : 'No private notes yet'
                    }
                    description={
                      notesSearch.trim()
                        ? vi
                          ? 'Thử thay đổi từ khóa tìm kiếm hoặc chọn lớp khác.'
                          : 'Try adjusting your search query or class filter.'
                        : vi
                          ? 'Ghi lại quan sát cá nhân về học viên để theo dõi sát sao tiến độ mà không chia sẻ ra bên ngoài.'
                          : 'Record personal pedagogical observations to track student progress privately.'
                    }
                    action={
                      !notesSearch.trim() && classes.length > 0 ? (
                        <Button
                          variant="secondary"
                          size="sm"
                          leftIcon={<Plus className="h-4 w-4" />}
                          onClick={openNewPrivateNote}
                        >
                          {vi ? 'Tạo ghi chú đầu tiên' : 'Create your first note'}
                        </Button>
                      ) : undefined
                    }
                  />
                ) : (
                  <div className="space-y-3">
                    {filteredNotes.map((note) => {
                      const cls = note.classGroupId ? classMap.get(note.classGroupId) : undefined;
                      const tags = parseTags(note.tagsCsv);
                      return (
                        <Card key={note.id} padding="md" className="space-y-3">
                          <div className="flex flex-col gap-2 sm:flex-row sm:items-start sm:justify-between">
                            <div className="flex items-start gap-3 min-w-0">
                              <Avatar name={note.studentName} size="sm" />
                              <div className="min-w-0">
                                <div className="flex flex-wrap items-center gap-2">
                                  <span className="text-ds-sm font-semibold text-fg truncate">
                                    {note.studentName}
                                  </span>
                                  {cls && (
                                    <Badge tone="neutral">
                                      {cls.code} · {cls.name}
                                    </Badge>
                                  )}
                                  <Badge tone="info" icon={<Lock className="h-3 w-3" />}>
                                    {vi ? 'Chỉ mình bạn xem được' : 'Only visible to you'}
                                  </Badge>
                                </div>
                                <div className="mt-0.5 text-ds-xs text-fg-secondary">
                                  {formatDateTime(note.createdAt, intlLocale)}
                                  {note.updatedAt && (
                                    <span>
                                      {' · '}
                                      {vi ? 'Đã chỉnh sửa' : 'Edited'}{' '}
                                      {formatDateTime(note.updatedAt, intlLocale)}
                                    </span>
                                  )}
                                </div>
                              </div>
                            </div>

                            <div className="flex items-center gap-1 shrink-0">
                              <IconButton
                                aria-label={vi ? 'Chỉnh sửa ghi chú' : 'Edit note'}
                                size="sm"
                                onClick={() => openEditPrivateNote(note)}
                              >
                                <Edit3 className="h-4 w-4" />
                              </IconButton>
                              <IconButton
                                aria-label={vi ? 'Xóa ghi chú' : 'Delete note'}
                                variant="danger"
                                size="sm"
                                onClick={() => setDeleteNoteTarget(note)}
                              >
                                <Trash2 className="h-4 w-4" />
                              </IconButton>
                            </div>
                          </div>

                          <p className="text-ds-sm text-fg whitespace-pre-wrap leading-relaxed">
                            {note.content}
                          </p>

                          {tags.length > 0 && (
                            <div className="flex flex-wrap items-center gap-1.5 pt-1">
                              {tags.map((tag) => (
                                <Badge
                                  key={tag}
                                  tone="neutral"
                                  icon={<Tag className="h-3 w-3" />}
                                >
                                  {tag}
                                </Badge>
                              ))}
                            </div>
                          )}
                        </Card>
                      );
                    })}
                  </div>
                )}
              </div>
            ),
          },
        ]}
      />

      {/* 360° Student Profile Drawer */}
      <StudentProfileDrawer
        studentId={profileStudentId}
        onClose={() => setProfileStudentId(null)}
        hideInvoices
      />

      {/* Alert Thresholds Dialog */}
      <Dialog
        open={thresholdDialogOpen}
        onOpenChange={setThresholdDialogOpen}
        title={vi ? 'Cấu hình ngưỡng cảnh báo' : 'Alert Thresholds'}
        description={
          vi
            ? 'Thiết lập số buổi vắng và điểm tối thiểu (/10) để hệ thống tự động đánh dấu học viên cần chú ý cho từng lớp.'
            : 'Configure absence count and minimum score (/10) to automatically flag students needing attention per class.'
        }
        size="sm"
        footer={
          <>
            <Button
              variant="secondary"
              onClick={() => setThresholdDialogOpen(false)}
              disabled={updateThresholdMutation.isPending}
            >
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              type="submit"
              form="at-risk-threshold-form"
              loading={updateThresholdMutation.isPending}
              disabled={!thresholdClassId}
            >
              {vi ? 'Lưu ngưỡng' : 'Save Thresholds'}
            </Button>
          </>
        }
      >
        <form id="at-risk-threshold-form" onSubmit={handleThresholdSubmit} className="space-y-4">
          <Select
            label={vi ? 'Chọn lớp học' : 'Class'}
            required
            value={thresholdClassId}
            onValueChange={syncThresholdFields}
            options={classOnlyOptions}
            placeholder={vi ? 'Chọn lớp...' : 'Select a class...'}
          />
          <Input
            label={vi ? 'Ngưỡng số buổi vắng (30 ngày)' : 'Absence threshold (last 30 days)'}
            type="number"
            min={1}
            max={30}
            step={1}
            required
            value={absenceThresholdInput}
            onChange={(e) => setAbsenceThresholdInput(e.target.value)}
            hint={
              vi
                ? 'Học viên vắng từ ngưỡng này trở lên sẽ bị gắn cờ.'
                : 'Students with this many absences or more will be flagged.'
            }
          />
          <Input
            label={vi ? 'Điểm trung bình tối thiểu (/10)' : 'Minimum average score (/10)'}
            type="number"
            min={0}
            max={10}
            step={0.5}
            required
            value={minScoreInput}
            onChange={(e) => setMinScoreInput(e.target.value)}
            hint={
              vi
                ? 'Học viên có điểm trung bình gần đây thấp hơn ngưỡng này sẽ bị gắn cờ.'
                : 'Students with a recent average below this score will be flagged.'
            }
          />
        </form>
      </Dialog>

      {/* Private Note Dialog (ADR-056) */}
      <Dialog
        open={noteDialogOpen}
        onOpenChange={setNoteDialogOpen}
        title={
          editingNote
            ? vi
              ? 'Chỉnh sửa ghi chú riêng'
              : 'Edit Private Note'
            : vi
              ? 'Tạo ghi chú riêng'
              : 'New Private Note'
        }
        size="md"
        footer={
          <>
            <Button
              variant="secondary"
              onClick={() => setNoteDialogOpen(false)}
              disabled={isSavingNote}
            >
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              type="submit"
              form="teacher-private-note-form"
              loading={isSavingNote}
            >
              {editingNote ? (vi ? 'Lưu thay đổi' : 'Save Changes') : vi ? 'Lưu ghi chú' : 'Save Note'}
            </Button>
          </>
        }
      >
        <form id="teacher-private-note-form" onSubmit={handleNoteSubmit} className="space-y-4">
          {/* Lock Privacy Badge */}
          <div className="flex items-center gap-2 rounded-control border border-info/30 bg-info-bg/50 px-3 py-2 text-ds-xs text-fg">
            <Lock className="h-4 w-4 shrink-0 text-info" aria-hidden="true" />
            <span>
              <strong className="font-semibold">
                {vi ? 'Chỉ mình bạn xem được' : 'Only visible to you'}
              </strong>
              {' — '}
              {vi
                ? 'Ẩn hoàn toàn với Học viên, Phụ huynh, Giáo viên khác và Quản trị viên.'
                : 'Hidden from Students, Parents, other Teachers, and Admin.'}
            </span>
          </div>

          {lockedStudent ? (
            <div className="rounded-control border border-border bg-surface/50 px-3.5 py-2.5">
              <div className="text-ds-xs text-fg-secondary">{vi ? 'Học viên' : 'Student'}</div>
              <div className="mt-0.5 text-ds-sm font-semibold text-fg">
                {lockedStudent.studentName}
              </div>
              {lockedStudent.className && (
                <div className="text-ds-xs text-fg-secondary">{lockedStudent.className}</div>
              )}
            </div>
          ) : (
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              <Select
                label={vi ? 'Lớp học' : 'Class'}
                required
                value={noteClassId}
                onValueChange={(val) => {
                  setNoteClassId(val);
                  setNoteStudentId('');
                }}
                options={classOnlyOptions}
                placeholder={vi ? 'Chọn lớp...' : 'Select class...'}
              />
              <Select
                label={vi ? 'Học viên' : 'Student'}
                required
                value={noteStudentId}
                onValueChange={setNoteStudentId}
                options={enrolledStudentOptions}
                disabled={!noteClassId || enrollmentsQuery.isLoading}
                placeholder={
                  enrollmentsQuery.isLoading
                    ? vi
                      ? 'Đang tải danh sách...'
                      : 'Loading students...'
                    : vi
                      ? 'Chọn học viên...'
                      : 'Select student...'
                }
              />
            </div>
          )}

          <Textarea
            label={vi ? 'Nội dung ghi chú' : 'Note content'}
            required
            rows={4}
            value={noteContent}
            onChange={(e) => setNoteContent(e.target.value)}
            placeholder={
              vi
                ? 'Ghi lại quan sát về thái độ học tập, khó khăn gặp phải hoặc kế hoạch hỗ trợ riêng...'
                : 'Write observations about engagement, learning gaps, or follow-up plans...'
            }
          />

          <Input
            label={vi ? 'Thẻ phân loại (không bắt buộc)' : 'Tags (optional)'}
            value={noteTagsCsv}
            onChange={(e) => setNoteTagsCsv(e.target.value)}
            placeholder={vi ? 'VD: chuyên cần, cần kèm thêm, tâm lý' : 'e.g. attendance, tutoring, follow-up'}
            hint={vi ? 'Phân cách các thẻ bằng dấu phẩy.' : 'Separate multiple tags with commas.'}
            leftIcon={<Tag className="h-4 w-4" />}
          />
        </form>
      </Dialog>

      {/* Delete Private Note ConfirmDialog */}
      <ConfirmDialog
        open={Boolean(deleteNoteTarget)}
        onOpenChange={(open) => {
          if (!open) setDeleteNoteTarget(null);
        }}
        title={vi ? 'Xóa ghi chú riêng?' : 'Delete private note?'}
        description={
          deleteNoteTarget
            ? vi
              ? `Bạn có chắc muốn xóa ghi chú riêng về em ${deleteNoteTarget.studentName}? Thao tác này không thể hoàn tác.`
              : `Are you sure you want to delete your private note about ${deleteNoteTarget.studentName}? This cannot be undone.`
            : ''
        }
        confirmLabel={vi ? 'Xóa ghi chú' : 'Delete'}
        cancelLabel={vi ? 'Hủy' : 'Cancel'}
        destructive
        loading={deleteNoteMutation.isPending}
        onConfirm={() => {
          if (deleteNoteTarget) {
            deleteNoteMutation.mutate(deleteNoteTarget.id);
          }
        }}
      />

      {/* Quick Contact Book Dialog */}
      <Dialog
        open={Boolean(contactTarget)}
        onOpenChange={(open) => {
          if (!open) {
            setContactTarget(null);
            setContactContent('');
          }
        }}
        title={vi ? 'Gửi sổ liên lạc nhanh' : 'Quick Contact Book'}
        description={
          contactTarget
            ? vi
              ? `Gửi thông báo lưu ý cho phụ huynh của em ${contactTarget.studentName} (${contactTarget.classCode} · ${contactTarget.className}).`
              : `Send a warning update to the parent/guardian of ${contactTarget.studentName} (${contactTarget.classCode} · ${contactTarget.className}).`
            : undefined
        }
        size="md"
        footer={
          <>
            <Button
              variant="secondary"
              onClick={() => {
                setContactTarget(null);
                setContactContent('');
              }}
              disabled={contactBookMutation.isPending}
            >
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              type="submit"
              form="quick-contact-book-form"
              loading={contactBookMutation.isPending}
            >
              {vi ? 'Gửi sổ liên lạc' : 'Send Contact Book'}
            </Button>
          </>
        }
      >
        {contactTarget && (
          <form id="quick-contact-book-form" onSubmit={handleContactSubmit} className="space-y-4">
            <div className="flex flex-wrap items-center gap-2">
              <Badge tone="warning" icon={<MessageSquareWarning className="h-3.5 w-3.5" />}>
                {vi ? 'Phân loại: Lưu ý (Warning)' : 'Category: Warning'}
              </Badge>
              <Badge tone="info">
                {vi ? 'Hiển thị với phụ huynh' : 'Visible to parent'}
              </Badge>
            </div>

            {!contactTarget.hasLinkedParent && (
              <div className="rounded-control border border-warning/30 bg-warning-bg/50 px-3 py-2 text-ds-xs text-fg">
                {vi
                  ? 'Học viên này chưa có tài khoản phụ huynh liên kết. Ghi chú vẫn được lưu vào sổ liên lạc để phụ huynh xem ngay khi liên kết.'
                  : 'This student does not have a linked parent account yet. The entry will still be recorded in the contact book for when a parent links.'}
              </div>
            )}

            <Textarea
              label={vi ? 'Nội dung gửi phụ huynh' : 'Message to parent'}
              required
              rows={5}
              value={contactContent}
              onChange={(e) => setContactContent(e.target.value)}
            />
          </form>
        )}
      </Dialog>
    </div>
  );
}
