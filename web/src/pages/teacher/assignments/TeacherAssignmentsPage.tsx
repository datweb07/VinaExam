import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Download,
  Settings2,
  AlertTriangle,
  ArrowLeft,
  BookOpen,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  ClipboardCheck,
  Clock,
  Copy,
  ExternalLink,
  EyeOff,
  FileText,
  History,
  Lock,
  MessageSquarePlus,
  Pencil,
  Plus,
  Search,
  Send,
  SlidersHorizontal,
  Sparkles,
  Trash2,
  Users,
} from 'lucide-react';
import { type FormEvent, useCallback, useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  IconButton,
  Input,
  Select,
  Switch,
  Tabs,
  Textarea,
  useToast,
} from '../../../components/ui';
import { TeacherExtensionRequestsPanel } from '../../../components/teacher/TeacherExtensionRequestsPanel';
import { AssignmentSetupDialog } from '../../../features/assignments/AssignmentSetup';
import { StudentWorkPanel } from '../../../features/assignments/StudentWorkPanel';
import { useAction } from '../../../features/center/shared';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { useAuth } from '../../../lib/auth';
import type { ClassGroupDto } from '../../../lib/types';

// --- Local DTO Types ---

type GradeReleasePolicy = 'Immediate' | 'ManualBatch' | 'Scheduled';

interface AssignmentDto {
  id: string;
  classGroupId: string;
  title: string;
  description?: string | null;
  dueAt: string;
  maxScore: number;
  allowLateSubmission: boolean;
  submissionCount: number;
  latePenaltyPercentPerDay: number;
  allowResubmission: boolean;
  rubricId?: string | null;
  gradeReleasePolicy: GradeReleasePolicy;
  gradesPublishedAt?: string | null;
  rubricTitle?: string | null;
  rubricCriteriaJson?: string | null;
}

interface AssignmentSubmissionDto {
  id: string;
  assignmentId: string;
  studentId: string;
  studentName: string;
  textContent?: string | null;
  fileUrl?: string | null;
  status: string;
  submittedAt: string;
  score?: number | null;
  feedback?: string | null;
  latePenaltyApplied: number;
  rubricScoresJson?: string | null;
  isGradePublished: boolean;
  gradedAt?: string | null;
}

interface PublishGradesResultDto {
  assignmentId: string;
  publishedAt: string;
  publishedSubmissionsCount: number;
}

interface GradingRubricDto {
  id: string;
  title: string;
  description?: string | null;
  subjectId?: string | null;
  maxTotalPoints: number;
  criteriaJson: string;
  createdByTeacherId: string;
  createdByTeacherName: string;
  isSharedWithTenant: boolean;
  createdAt: string;
  updatedAt?: string | null;
}

interface CommentBankEntryDto {
  id: string;
  title: string;
  content: string;
  category: string;
  tagsCsv?: string | null;
  ownerTeacherId: string;
  isSharedWithTenant: boolean;
  usageCount: number;
  createdAt: string;
}

interface GradeChangeLogDto {
  id: string;
  targetType: string;
  targetId: string;
  studentId: string;
  studentName: string;
  classGroupId?: string | null;
  examId?: string | null;
  oldScore?: number | null;
  newScore: number;
  maxScore: number;
  reason?: string | null;
  changedByUserId: string;
  changedByName: string;
  wasPublishedAtChange: boolean;
  changedAt: string;
}

interface EntitlementsResponse {
  features?: string[];
  planName?: string;
}

interface RubricLevel {
  id: string;
  label: string;
  points: number;
  description: string;
}

interface RubricCriterion {
  id: string;
  title: string;
  description: string;
  maxPoints: number;
  levels: RubricLevel[];
}

interface RubricScoreEntry {
  criterionId: string;
  levelId?: string;
  points: number;
  note?: string;
}

// --- Constants & Helpers ---

const NONE_VALUE = '__none__';
const ALL_CATEGORIES_VALUE = '__all__';

const COMMENT_CATEGORIES = ['General', 'Praise', 'Grammar', 'Logic', 'Formatting', 'Improvement'];

function makeId(prefix: string): string {
  return `${prefix}_${Math.random().toString(36).slice(2, 10)}`;
}

function round2(n: number): number {
  return Math.round(n * 100) / 100;
}

function toDatetimeLocalValue(iso?: string | null): string {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  const pad = (v: number) => String(v).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

function defaultDueAtLocal(): string {
  const d = new Date();
  d.setDate(d.getDate() + 7);
  d.setHours(23, 59, 0, 0);
  return toDatetimeLocalValue(d.toISOString());
}

function parseRubricCriteria(json?: string | null): RubricCriterion[] {
  if (!json) return [];
  try {
    const parsed = JSON.parse(json) as unknown;
    const rawList = Array.isArray(parsed)
      ? parsed
      : typeof parsed === 'object' && parsed !== null && Array.isArray((parsed as { criteria?: unknown }).criteria)
        ? (parsed as { criteria: unknown[] }).criteria
        : [];
    return rawList
      .filter((item): item is Record<string, unknown> => typeof item === 'object' && item !== null)
      .map((item, idx) => {
        const rawLevels = Array.isArray(item.levels) ? item.levels : [];
        const levels: RubricLevel[] = rawLevels
          .filter((lvl): lvl is Record<string, unknown> => typeof lvl === 'object' && lvl !== null)
          .map((lvl, lIdx) => ({
            id: typeof lvl.id === 'string' && lvl.id ? lvl.id : `lvl_${idx}_${lIdx}`,
            label: typeof lvl.label === 'string' ? lvl.label : `Level ${lIdx + 1}`,
            points: Number(lvl.points) || 0,
            description: typeof lvl.description === 'string' ? lvl.description : '',
          }));
        const levelMax = levels.reduce((acc, l) => Math.max(acc, l.points), 0);
        const maxPoints = Number(item.maxPoints) || levelMax || 0;
        return {
          id: typeof item.id === 'string' && item.id ? item.id : `crit_${idx}`,
          title: typeof item.title === 'string' ? item.title : `Criterion ${idx + 1}`,
          description: typeof item.description === 'string' ? item.description : '',
          maxPoints,
          levels,
        };
      });
  } catch {
    return [];
  }
}

function parseRubricScores(json?: string | null): Record<string, RubricScoreEntry> {
  if (!json) return {};
  try {
    const parsed = JSON.parse(json) as unknown;
    const map: Record<string, RubricScoreEntry> = {};
    if (Array.isArray(parsed)) {
      for (const item of parsed) {
        if (typeof item === 'object' && item !== null && typeof (item as { criterionId?: unknown }).criterionId === 'string') {
          const entry = item as RubricScoreEntry;
          map[entry.criterionId] = {
            criterionId: entry.criterionId,
            levelId: entry.levelId,
            points: Number(entry.points) || 0,
            note: entry.note,
          };
        }
      }
    } else if (typeof parsed === 'object' && parsed !== null) {
      for (const [k, v] of Object.entries(parsed as Record<string, unknown>)) {
        if (typeof v === 'number') {
          map[k] = { criterionId: k, points: v };
        } else if (typeof v === 'object' && v !== null) {
          const obj = v as Partial<RubricScoreEntry>;
          map[k] = {
            criterionId: k,
            levelId: obj.levelId,
            points: Number(obj.points) || 0,
            note: obj.note,
          };
        }
      }
    }
    return map;
  } catch {
    return {};
  }
}

function createEmptyCriterion(vi: boolean): RubricCriterion {
  return {
    id: makeId('crit'),
    title: vi ? 'Tiêu chí mới' : 'New criterion',
    description: '',
    maxPoints: 5,
    levels: [
      { id: makeId('lvl'), label: vi ? 'Xuất sắc' : 'Excellent', points: 5, description: '' },
      { id: makeId('lvl'), label: vi ? 'Đạt' : 'Proficient', points: 3, description: '' },
      { id: makeId('lvl'), label: vi ? 'Cần cải thiện' : 'Needs work', points: 1, description: '' },
    ],
  };
}

function draftStorageKey(submissionId: string): string {
  return `vinaexam_assign_grade_draft_${submissionId}`;
}

export function TeacherAssignmentsPage() {
  const { locale } = useLocale();
  const vi = locale === 'vi';
  const intlLocale = vi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();
  const { user } = useAuth();
  const queryClient = useQueryClient();

  const { t } = useTranslation();
  const [setupId, setSetupId] = useState<string | null>(null);
  const downloadAll = useAction(async () => {
    const { data } = await api.get<Blob>(`/assignments/${gradingAssignment!.id}/submissions.zip`, { responseType: 'blob' });
    const url = URL.createObjectURL(data);
    const link = document.createElement('a');
    link.href = url;
    link.download = `${gradingAssignment!.title}.zip`;
    link.click();
    window.setTimeout(() => URL.revokeObjectURL(url), 60_000);
  });
  const [activeTab, setActiveTab] = useState('assignments');
  const [selectedClassId, setSelectedClassId] = useState('');

  // Grading workspace state
  const [gradingAssignment, setGradingAssignment] = useState<AssignmentDto | null>(null);
  const [selectedSubmissionIdx, setSelectedSubmissionIdx] = useState(0);
  const [anonymousMode, setAnonymousMode] = useState(false);
  const [gradeScore, setGradeScore] = useState('');
  const [gradeFeedback, setGradeFeedback] = useState('');
  const [draftRestored, setDraftRestored] = useState(false);
  const [rubricScores, setRubricScores] = useState<Record<string, RubricScoreEntry>>({});
  const [changeReason, setChangeReason] = useState('');
  const [publishImmediately, setPublishImmediately] = useState(true);
  const [commentPickerOpen, setCommentPickerOpen] = useState(false);
  const [commentPickerSearch, setCommentPickerSearch] = useState('');

  // Create Assignment dialog state
  const [createAsgOpen, setCreateAsgOpen] = useState(false);
  const [asgTitle, setAsgTitle] = useState('');
  const [asgDesc, setAsgDesc] = useState('');
  const [asgDueAt, setAsgDueAt] = useState(defaultDueAtLocal);
  const [asgMaxScore, setAsgMaxScore] = useState('10');
  const [asgAllowLate, setAsgAllowLate] = useState(true);
  const [asgLatePenalty, setAsgLatePenalty] = useState('0');
  const [asgAllowResub, setAsgAllowResub] = useState(true);
  const [asgRubricId, setAsgRubricId] = useState(NONE_VALUE);
  const [asgReleasePolicy, setAsgReleasePolicy] = useState<GradeReleasePolicy>('Immediate');
  const [asgPublishAt, setAsgPublishAt] = useState('');

  // Edit Policy dialog state
  const [policyTarget, setPolicyTarget] = useState<AssignmentDto | null>(null);
  const [polDueAt, setPolDueAt] = useState('');
  const [polMaxScore, setPolMaxScore] = useState('10');
  const [polAllowLate, setPolAllowLate] = useState(true);
  const [polLatePenalty, setPolLatePenalty] = useState('0');
  const [polAllowResub, setPolAllowResub] = useState(true);
  const [polRubricId, setPolRubricId] = useState(NONE_VALUE);
  const [polReleasePolicy, setPolReleasePolicy] = useState<GradeReleasePolicy>('Immediate');
  const [polPublishAt, setPolPublishAt] = useState('');

  // Rubric Library dialog state
  const [rubricDialogOpen, setRubricDialogOpen] = useState(false);
  const [editingRubric, setEditingRubric] = useState<GradingRubricDto | null>(null);
  const [rubTitle, setRubTitle] = useState('');
  const [rubDesc, setRubDesc] = useState('');
  const [rubShared, setRubShared] = useState(false);
  const [rubCriteria, setRubCriteria] = useState<RubricCriterion[]>([]);
  const [cloneTarget, setCloneTarget] = useState<GradingRubricDto | null>(null);
  const [cloneTitle, setCloneTitle] = useState('');
  const [deleteRubricTarget, setDeleteRubricTarget] = useState<GradingRubricDto | null>(null);

  // Comment Bank state
  const [cbSearch, setCbSearch] = useState('');
  const [cbCategory, setCbCategory] = useState(ALL_CATEGORIES_VALUE);
  const [cbDialogOpen, setCbDialogOpen] = useState(false);
  const [editingComment, setEditingComment] = useState<CommentBankEntryDto | null>(null);
  const [cbTitle, setCbTitle] = useState('');
  const [cbContent, setCbContent] = useState('');
  const [cbFormCategory, setCbFormCategory] = useState('General');
  const [cbTagsCsv, setCbTagsCsv] = useState('');
  const [cbShared, setCbShared] = useState(false);
  const [deleteCommentTarget, setDeleteCommentTarget] = useState<CommentBankEntryDto | null>(null);

  // --- Queries ---

  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements', user?.tenantSlug ?? 'default'],
    queryFn: async () => (await api.get<EntitlementsResponse>('/tenants/entitlements')).data,
    staleTime: 60_000,
  });

  const hasRubricsFeature = useMemo(() => {
    const features = (entitlementsQuery.data?.features ?? []).map((f) => f.toLowerCase());
    return features.includes('grading.rubrics');
  }, [entitlementsQuery.data?.features]);

  const classesQuery = useQuery({
    queryKey: ['teacher-assignments-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];
  const activeClassId = selectedClassId || classes[0]?.id || '';

  const assignmentsQuery = useQuery({
    queryKey: ['class-assignments', activeClassId],
    queryFn: async () => (await api.get<AssignmentDto[]>(`/classes/${activeClassId}/assignments`)).data,
    enabled: Boolean(activeClassId),
  });

  const rubricsQuery = useQuery({
    queryKey: ['teacher-rubrics'],
    queryFn: async () => (await api.get<GradingRubricDto[]>('/teachers/me/rubrics')).data,
    enabled: hasRubricsFeature,
  });

  const commentBankQuery = useQuery({
    queryKey: ['teacher-comment-bank', cbSearch, cbCategory],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (cbSearch.trim()) params.set('search', cbSearch.trim());
      if (cbCategory !== ALL_CATEGORIES_VALUE) params.set('category', cbCategory);
      const qs = params.toString();
      return (await api.get<CommentBankEntryDto[]>(`/teachers/me/comment-bank${qs ? `?${qs}` : ''}`)).data;
    },
  });

  const allCommentsForPickerQuery = useQuery({
    queryKey: ['teacher-comment-bank-picker'],
    queryFn: async () => (await api.get<CommentBankEntryDto[]>('/teachers/me/comment-bank')).data,
    enabled: Boolean(gradingAssignment),
  });

  const submissionsQuery = useQuery({
    queryKey: ['assignment-submissions', gradingAssignment?.id],
    queryFn: async () =>
      (await api.get<AssignmentSubmissionDto[]>(`/assignments/${gradingAssignment!.id}/submissions`)).data,
    enabled: Boolean(gradingAssignment?.id),
  });

  const submissions = submissionsQuery.data ?? [];
  const clampedIdx = submissions.length > 0 ? Math.min(selectedSubmissionIdx, submissions.length - 1) : 0;
  const currentSubmission = submissions[clampedIdx] ?? null;

  const gradeHistoryQuery = useQuery({
    queryKey: ['submission-grade-history', currentSubmission?.id],
    queryFn: async () =>
      (
        await api.get<GradeChangeLogDto[]>(
          `/teachers/me/grade-history?targetType=AssignmentSubmission&targetId=${currentSubmission!.id}`
        )
      ).data,
    enabled: Boolean(currentSubmission?.id),
  });

  const activeRubricCriteria = useMemo(
    () => parseRubricCriteria(gradingAssignment?.rubricCriteriaJson),
    [gradingAssignment?.rubricCriteriaJson]
  );

  // Sync grading form when switching submissions
  useEffect(() => {
    if (!currentSubmission || !gradingAssignment) return;
    setGradeScore(currentSubmission.score !== null && currentSubmission.score !== undefined ? String(currentSubmission.score) : '');
    setRubricScores(parseRubricScores(currentSubmission.rubricScoresJson));
    setChangeReason('');
    setPublishImmediately(
      gradingAssignment.gradeReleasePolicy === 'Immediate' ? true : currentSubmission.isGradePublished
    );

    try {
      const savedDraft = localStorage.getItem(draftStorageKey(currentSubmission.id));
      if (savedDraft !== null && savedDraft !== (currentSubmission.feedback ?? '')) {
        setGradeFeedback(savedDraft);
        setDraftRestored(true);
      } else {
        setGradeFeedback(currentSubmission.feedback ?? '');
        setDraftRestored(false);
      }
    } catch {
      setGradeFeedback(currentSubmission.feedback ?? '');
      setDraftRestored(false);
    }
  }, [currentSubmission?.id, gradingAssignment?.id]);

  // Persist feedback auto-draft to localStorage
  const handleFeedbackChange = useCallback(
    (nextVal: string) => {
      setGradeFeedback(nextVal);
      if (!currentSubmission) return;
      try {
        if (nextVal.trim() === '' && !currentSubmission.feedback) {
          localStorage.removeItem(draftStorageKey(currentSubmission.id));
        } else {
          localStorage.setItem(draftStorageKey(currentSubmission.id), nextVal);
        }
      } catch {
        // Ignore quota errors
      }
    },
    [currentSubmission]
  );

  // Keyboard navigation in grading workspace: J/K or Alt+Up/Down
  useEffect(() => {
    if (!gradingAssignment || submissions.length === 0) return;

    function onKeyDown(e: KeyboardEvent) {
      const target = e.target as HTMLElement | null;
      const isEditable =
        target &&
        (target.tagName === 'INPUT' ||
          target.tagName === 'TEXTAREA' ||
          target.tagName === 'SELECT' ||
          target.isContentEditable);

      if (e.altKey && e.key === 'ArrowDown') {
        e.preventDefault();
        setSelectedSubmissionIdx((prev) => Math.min(submissions.length - 1, prev + 1));
        return;
      }
      if (e.altKey && e.key === 'ArrowUp') {
        e.preventDefault();
        setSelectedSubmissionIdx((prev) => Math.max(0, prev - 1));
        return;
      }
      if (!isEditable && !e.ctrlKey && !e.metaKey && !e.altKey) {
        if (e.key === 'j' || e.key === 'J') {
          e.preventDefault();
          setSelectedSubmissionIdx((prev) => Math.min(submissions.length - 1, prev + 1));
        } else if (e.key === 'k' || e.key === 'K') {
          e.preventDefault();
          setSelectedSubmissionIdx((prev) => Math.max(0, prev - 1));
        }
      }
    }

    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [gradingAssignment, submissions.length]);

  // --- Mutations ---

  const createAssignmentMutation = useMutation({
    mutationFn: async () => {
      const payload = {
        title: asgTitle.trim(),
        description: asgDesc.trim() || null,
        dueAt: new Date(asgDueAt).toISOString(),
        maxScore: Number(asgMaxScore),
        allowLateSubmission: asgAllowLate,
        latePenaltyPercentPerDay: asgAllowLate ? Number(asgLatePenalty) || 0 : 0,
        allowResubmission: asgAllowResub,
        rubricId: hasRubricsFeature && asgRubricId !== NONE_VALUE ? asgRubricId : null,
        gradeReleasePolicy: asgReleasePolicy,
        gradesPublishedAt:
          asgReleasePolicy === 'Scheduled' && asgPublishAt ? new Date(asgPublishAt).toISOString() : null,
      };
      return (await api.post<AssignmentDto>(`/classes/${activeClassId}/assignments`, payload)).data;
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã tạo bài tập' : 'Assignment created',
      });
      setCreateAsgOpen(false);
      setAsgTitle('');
      setAsgDesc('');
      setAsgDueAt(defaultDueAtLocal());
      setAsgMaxScore('10');
      setAsgAllowLate(true);
      setAsgLatePenalty('0');
      setAsgAllowResub(true);
      setAsgRubricId(NONE_VALUE);
      setAsgReleasePolicy('Immediate');
      setAsgPublishAt('');
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Không thể tạo bài tập' : 'Failed to create assignment',
        description: extractErrorMessage(err),
      }),
  });

  const updatePolicyMutation = useMutation({
    mutationFn: async () => {
      if (!policyTarget) return;
      const payload = {
        dueAt: new Date(polDueAt).toISOString(),
        maxScore: Number(polMaxScore),
        allowLateSubmission: polAllowLate,
        latePenaltyPercentPerDay: polAllowLate ? Number(polLatePenalty) || 0 : 0,
        allowResubmission: polAllowResub,
        rubricId: hasRubricsFeature && polRubricId !== NONE_VALUE ? polRubricId : null,
        gradeReleasePolicy: polReleasePolicy,
        gradesPublishedAt:
          polReleasePolicy === 'Scheduled' && polPublishAt ? new Date(polPublishAt).toISOString() : null,
      };
      await api.put(`/assignments/${policyTarget.id}/policy`, payload);
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã cập nhật chính sách bài tập' : 'Assignment policy updated',
      });
      setPolicyTarget(null);
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Cập nhật thất bại' : 'Failed to update policy',
        description: extractErrorMessage(err),
      }),
  });

  const publishGradesMutation = useMutation({
    mutationFn: async (assignmentId: string) =>
      (await api.post<PublishGradesResultDto>(`/assignments/${assignmentId}/publish-grades`)).data,
    onSuccess: (res) => {
      toast({
        tone: 'success',
        title: vi ? 'Đã công bố điểm' : 'Grades published',
        description: vi
          ? `Đã công bố ${res.publishedSubmissionsCount} bài nộp.`
          : `Published ${res.publishedSubmissionsCount} submission(s).`,
      });
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
      if (gradingAssignment) {
        void queryClient.invalidateQueries({ queryKey: ['assignment-submissions', gradingAssignment.id] });
      }
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Không thể công bố điểm' : 'Failed to publish grades',
        description: extractErrorMessage(err),
      }),
  });

  const gradeSubmissionMutation = useMutation({
    mutationFn: async () => {
      if (!currentSubmission || !gradingAssignment) return;
      const numericScore = Number(gradeScore);
      if (Number.isNaN(numericScore) || numericScore < 0 || numericScore > gradingAssignment.maxScore) {
        throw new Error(
          vi
            ? `Điểm phải nằm trong khoảng 0 - ${gradingAssignment.maxScore}.`
            : `Score must be between 0 and ${gradingAssignment.maxScore}.`
        );
      }
      const isRegradePublished =
        currentSubmission.isGradePublished &&
        currentSubmission.score !== null &&
        currentSubmission.score !== undefined;
      if (isRegradePublished && !changeReason.trim()) {
        throw new Error(
          vi
            ? 'Vui lòng nhập lý do điều chỉnh khi chấm lại bài đã công bố điểm.'
            : 'Change reason is required when re-grading a published submission.'
        );
      }
      const rubricPayload =
        activeRubricCriteria.length > 0 ? JSON.stringify(Object.values(rubricScores)) : null;

      await api.post(`/assignments/submissions/${currentSubmission.id}/grade`, {
        score: numericScore,
        feedback: gradeFeedback.trim() || null,
        rubricScoresJson: rubricPayload,
        changeReason: changeReason.trim() || null,
        publishImmediately,
      });
    },
    onSuccess: () => {
      if (currentSubmission) {
        try {
          localStorage.removeItem(draftStorageKey(currentSubmission.id));
        } catch {
          // ignore
        }
      }
      setDraftRestored(false);
      setChangeReason('');
      toast({
        tone: 'success',
        title: vi ? 'Đã lưu điểm bài nộp' : 'Submission grade saved',
      });
      if (gradingAssignment) {
        void queryClient.invalidateQueries({ queryKey: ['assignment-submissions', gradingAssignment.id] });
      }
      if (currentSubmission) {
        void queryClient.invalidateQueries({ queryKey: ['submission-grade-history', currentSubmission.id] });
      }
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Không thể lưu điểm' : 'Failed to save grade',
        description: extractErrorMessage(err),
      }),
  });

  const upsertRubricMutation = useMutation({
    mutationFn: async () => {
      const total = round2(rubCriteria.reduce((sum, c) => sum + (Number(c.maxPoints) || 0), 0));
      const payload = {
        title: rubTitle.trim(),
        description: rubDesc.trim() || null,
        subjectId: null,
        maxTotalPoints: total > 0 ? total : 10,
        criteriaJson: JSON.stringify(rubCriteria),
        isSharedWithTenant: rubShared,
      };
      if (editingRubric) {
        return (await api.put<GradingRubricDto>(`/teachers/me/rubrics/${editingRubric.id}`, payload)).data;
      }
      return (await api.post<GradingRubricDto>('/teachers/me/rubrics', payload)).data;
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: editingRubric
          ? vi
            ? 'Đã cập nhật rubric'
            : 'Rubric updated'
          : vi
            ? 'Đã tạo rubric mới'
            : 'Rubric created',
      });
      setRubricDialogOpen(false);
      setEditingRubric(null);
      void queryClient.invalidateQueries({ queryKey: ['teacher-rubrics'] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Lưu rubric thất bại' : 'Failed to save rubric',
        description: extractErrorMessage(err),
      }),
  });

  const cloneRubricMutation = useMutation({
    mutationFn: async () => {
      if (!cloneTarget) return;
      return (
        await api.post<GradingRubricDto>(`/teachers/me/rubrics/${cloneTarget.id}/clone`, {
          newTitle: cloneTitle.trim() || null,
        })
      ).data;
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã nhân bản rubric' : 'Rubric cloned',
      });
      setCloneTarget(null);
      setCloneTitle('');
      void queryClient.invalidateQueries({ queryKey: ['teacher-rubrics'] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Nhân bản thất bại' : 'Failed to clone rubric',
        description: extractErrorMessage(err),
      }),
  });

  const deleteRubricMutation = useMutation({
    mutationFn: async (rubricId: string) => {
      await api.delete(`/teachers/me/rubrics/${rubricId}`);
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã xóa rubric' : 'Rubric deleted',
      });
      setDeleteRubricTarget(null);
      void queryClient.invalidateQueries({ queryKey: ['teacher-rubrics'] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Xóa rubric thất bại' : 'Failed to delete rubric',
        description: extractErrorMessage(err),
      }),
  });

  const upsertCommentMutation = useMutation({
    mutationFn: async () => {
      const payload = {
        title: cbTitle.trim(),
        content: cbContent.trim(),
        category: cbFormCategory.trim() || 'General',
        tagsCsv: cbTagsCsv.trim() || null,
        isSharedWithTenant: cbShared,
      };
      if (editingComment) {
        return (await api.put<CommentBankEntryDto>(`/teachers/me/comment-bank/${editingComment.id}`, payload)).data;
      }
      return (await api.post<CommentBankEntryDto>('/teachers/me/comment-bank', payload)).data;
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: editingComment
          ? vi
            ? 'Đã cập nhật mẫu nhận xét'
            : 'Comment snippet updated'
          : vi
            ? 'Đã thêm mẫu nhận xét'
            : 'Comment snippet created',
      });
      setCbDialogOpen(false);
      setEditingComment(null);
      void queryClient.invalidateQueries({ queryKey: ['teacher-comment-bank'] });
      void queryClient.invalidateQueries({ queryKey: ['teacher-comment-bank-picker'] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Lưu mẫu nhận xét thất bại' : 'Failed to save comment snippet',
        description: extractErrorMessage(err),
      }),
  });

  const deleteCommentMutation = useMutation({
    mutationFn: async (entryId: string) => {
      await api.delete(`/teachers/me/comment-bank/${entryId}`);
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã xóa mẫu nhận xét' : 'Comment snippet deleted',
      });
      setDeleteCommentTarget(null);
      void queryClient.invalidateQueries({ queryKey: ['teacher-comment-bank'] });
      void queryClient.invalidateQueries({ queryKey: ['teacher-comment-bank-picker'] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Xóa thất bại' : 'Failed to delete comment snippet',
        description: extractErrorMessage(err),
      }),
  });

  // --- Helper Handlers ---

  function openEditPolicy(asg: AssignmentDto) {
    setPolicyTarget(asg);
    setPolDueAt(toDatetimeLocalValue(asg.dueAt));
    setPolMaxScore(String(asg.maxScore));
    setPolAllowLate(asg.allowLateSubmission);
    setPolLatePenalty(String(asg.latePenaltyPercentPerDay ?? 0));
    setPolAllowResub(asg.allowResubmission);
    setPolRubricId(asg.rubricId ?? NONE_VALUE);
    setPolReleasePolicy(asg.gradeReleasePolicy ?? 'Immediate');
    setPolPublishAt(toDatetimeLocalValue(asg.gradesPublishedAt));
  }

  function openCreateRubric() {
    setEditingRubric(null);
    setRubTitle('');
    setRubDesc('');
    setRubShared(false);
    setRubCriteria([createEmptyCriterion(vi)]);
    setRubricDialogOpen(true);
  }

  function openEditRubric(rubric: GradingRubricDto) {
    setEditingRubric(rubric);
    setRubTitle(rubric.title);
    setRubDesc(rubric.description ?? '');
    setRubShared(rubric.isSharedWithTenant);
    const parsed = parseRubricCriteria(rubric.criteriaJson);
    setRubCriteria(parsed.length > 0 ? parsed : [createEmptyCriterion(vi)]);
    setRubricDialogOpen(true);
  }

  function openCreateComment() {
    setEditingComment(null);
    setCbTitle('');
    setCbContent('');
    setCbFormCategory('General');
    setCbTagsCsv('');
    setCbShared(false);
    setCbDialogOpen(true);
  }

  function openEditComment(entry: CommentBankEntryDto) {
    setEditingComment(entry);
    setCbTitle(entry.title);
    setCbContent(entry.content);
    setCbFormCategory(entry.category || 'General');
    setCbTagsCsv(entry.tagsCsv ?? '');
    setCbShared(entry.isSharedWithTenant);
    setCbDialogOpen(true);
  }

  function applyRubricCriterionScore(criterionId: string, points: number, levelId?: string) {
    setRubricScores((prev) => {
      const next: Record<string, RubricScoreEntry> = {
        ...prev,
        [criterionId]: {
          ...prev[criterionId],
          criterionId,
          levelId,
          points,
        },
      };
      const sum = round2(
        activeRubricCriteria.reduce((acc, c) => acc + (Number(next[c.id]?.points) || 0), 0)
      );
      const capped = gradingAssignment ? Math.min(gradingAssignment.maxScore, Math.max(0, sum)) : sum;
      setGradeScore(String(capped));
      return next;
    });
  }

  function insertCommentSnippet(content: string) {
    const next = gradeFeedback.trim() ? `${gradeFeedback.trim()}\n${content}` : content;
    handleFeedbackChange(next);
    setCommentPickerOpen(false);
  }

  const rubricOptions = useMemo(() => {
    const base = [{ value: NONE_VALUE, label: vi ? 'Không dùng rubric' : 'No rubric' }];
    const items = (rubricsQuery.data ?? []).map((r) => ({
      value: r.id,
      label: `${r.title} (${r.maxTotalPoints} ${vi ? 'đ' : 'pts'})`,
    }));
    return [...base, ...items];
  }, [rubricsQuery.data, vi]);

  const releasePolicyOptions = useMemo(
    () => [
      { value: 'Immediate', label: vi ? 'Công bố ngay sau khi chấm' : 'Immediate after grading' },
      { value: 'ManualBatch', label: vi ? 'Công bố thủ công hàng loạt' : 'Manual batch release' },
      { value: 'Scheduled', label: vi ? 'Hẹn giờ công bố' : 'Scheduled release' },
    ],
    [vi]
  );

  const policyLabel = (policy: GradeReleasePolicy) => {
    if (policy === 'ManualBatch') return vi ? 'Công bố thủ công' : 'Manual batch';
    if (policy === 'Scheduled') return vi ? 'Hẹn giờ công bố' : 'Scheduled';
    return vi ? 'Công bố ngay' : 'Immediate';
  };

  const submissionStatusTone = (status: string): 'success' | 'warning' | 'info' | 'neutral' => {
    if (status === 'Graded') return 'success';
    if (status === 'Late') return 'warning';
    if (status === 'Submitted') return 'info';
    return 'neutral';
  };

  const rubricEditorTotalPoints = useMemo(
    () => round2(rubCriteria.reduce((sum, c) => sum + (Number(c.maxPoints) || 0), 0)),
    [rubCriteria]
  );

  const filteredPickerComments = useMemo(() => {
    const list = allCommentsForPickerQuery.data ?? [];
    const q = commentPickerSearch.trim().toLowerCase();
    if (!q) return list;
    return list.filter(
      (c) =>
        c.title.toLowerCase().includes(q) ||
        c.content.toLowerCase().includes(q) ||
        c.category.toLowerCase().includes(q) ||
        (c.tagsCsv ?? '').toLowerCase().includes(q)
    );
  }, [allCommentsForPickerQuery.data, commentPickerSearch]);

  const canManageItem = (ownerId: string) => user?.role === 'Admin' || user?.id === ownerId;

  // --- Render: Split-Screen Submission Grading Workspace ---

  const renderGradingWorkspace = () => {
    if (!gradingAssignment) return null;

    const gradedCount = submissions.filter((s) => s.score !== null && s.score !== undefined).length;
    const publishedCount = submissions.filter((s) => s.isGradePublished && s.score !== null && s.score !== undefined).length;
    const isRegradingPublished = Boolean(
      currentSubmission &&
        currentSubmission.isGradePublished &&
        currentSubmission.score !== null &&
        currentSubmission.score !== undefined
    );

    const displayStudentName = (sub: AssignmentSubmissionDto, idx: number) =>
      anonymousMode ? `${vi ? 'Học sinh' : 'Student'} #${idx + 1}` : sub.studentName;

    return (
      <div className="space-y-4">
        {/* Workspace Header */}
        <Card padding="md">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex flex-wrap items-center gap-3">
              <Button
                variant="secondary"
                size="sm"
                leftIcon={<ArrowLeft className="h-4 w-4" />}
                onClick={() => {
                  setGradingAssignment(null);
                  setSelectedSubmissionIdx(0);
                }}
              >
                {vi ? 'Danh sách bài tập' : 'Back to assignments'}
              </Button>
              <div>
                <h2 className="text-ds-lg font-semibold text-fg">{gradingAssignment.title}</h2>
                <div className="mt-0.5 flex flex-wrap items-center gap-2 text-ds-xs text-fg-secondary">
                  <span>
                    {vi ? 'Đã chấm' : 'Graded'}: <strong className="text-fg">{gradedCount}/{submissions.length}</strong>
                  </span>
                  <span>•</span>
                  <span>
                    {vi ? 'Đã công bố' : 'Published'}: <strong className="text-fg">{publishedCount}</strong>
                  </span>
                  <span>•</span>
                  <span>
                    {vi ? 'Điểm tối đa' : 'Max score'}: <strong className="text-fg">{gradingAssignment.maxScore}</strong>
                  </span>
                </div>
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-3">
              <div className="flex items-center gap-2 rounded-control border border-border bg-surface px-3 py-1.5">
                <EyeOff className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                <Switch
                  checked={anonymousMode}
                  onCheckedChange={setAnonymousMode}
                  label={vi ? 'Chấm ẩn danh' : 'Anonymous grading'}
                />
              </div>
              <Button variant="secondary" size="sm" leftIcon={<Download className="h-4 w-4" />} loading={downloadAll.isPending} disabled={submissions.length === 0} onClick={() => downloadAll.mutate()}>
                {t('center.work.downloadAll')}
              </Button>
              {gradingAssignment.gradeReleasePolicy !== 'Immediate' && (
                <Button
                  variant="secondary"
                  size="sm"
                  leftIcon={<Send className="h-4 w-4" />}
                  loading={publishGradesMutation.isPending}
                  onClick={() => publishGradesMutation.mutate(gradingAssignment.id)}
                >
                  {vi ? 'Công bố điểm' : 'Publish grades'}
                </Button>
              )}
            </div>
          </div>

          {/* Submission Navigator Bar */}
          {submissions.length > 0 && (
            <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-border pt-3">
              <div className="flex items-center gap-2">
                <Button
                  variant="secondary"
                  size="sm"
                  disabled={clampedIdx <= 0}
                  leftIcon={<ChevronLeft className="h-4 w-4" />}
                  onClick={() => setSelectedSubmissionIdx((prev) => Math.max(0, prev - 1))}
                >
                  {vi ? 'Trước' : 'Prev'}
                </Button>
                <div className="min-w-[200px] sm:min-w-[260px]">
                  <Select
                    value={String(clampedIdx)}
                    onValueChange={(v) => setSelectedSubmissionIdx(Number(v))}
                    options={submissions.map((s, idx) => ({
                      value: String(idx),
                      label: `${idx + 1}. ${displayStudentName(s, idx)} ${
                        s.score !== null && s.score !== undefined ? `(${s.score}/${gradingAssignment.maxScore})` : ''
                      }`,
                    }))}
                  />
                </div>
                <Button
                  variant="secondary"
                  size="sm"
                  disabled={clampedIdx >= submissions.length - 1}
                  rightIcon={<ChevronRight className="h-4 w-4" />}
                  onClick={() => setSelectedSubmissionIdx((prev) => Math.min(submissions.length - 1, prev + 1))}
                >
                  {vi ? 'Tiếp' : 'Next'}
                </Button>
              </div>
              <span className="text-ds-xs text-fg-secondary">
                {vi
                  ? 'Phím tắt: J / K hoặc Alt + ↑ / ↓ để chuyển bài nộp'
                  : 'Shortcuts: J / K or Alt + ↑ / ↓ to switch submissions'}
              </span>
            </div>
          )}
        </Card>

        {/* Workspace Body */}
        {submissionsQuery.isLoading ? (
          <CardSkeleton rows={5} />
        ) : submissionsQuery.isError ? (
          <ErrorState
            title={vi ? 'Không thể tải danh sách bài nộp' : 'Failed to load submissions'}
            description={extractErrorMessage(submissionsQuery.error)}
            onRetry={() => void submissionsQuery.refetch()}
          />
        ) : !currentSubmission ? (
          <EmptyState
            icon={<FileText className="h-5 w-5" />}
            title={vi ? 'Chưa có bài nộp nào' : 'No submissions yet'}
            description={
              vi
                ? 'Khi học sinh nộp bài, bạn có thể chấm điểm trực tiếp tại đây.'
                : 'Once students submit their work, you can grade them right here.'
            }
          />
        ) : (
          <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
            {/* Left Pane: Submission Content */}
            <div className="space-y-4 lg:col-span-7">
              <Card padding="md" className="space-y-4">
                <div className="flex flex-wrap items-start justify-between gap-3 border-b border-border pb-3">
                  <div>
                    <h3 className="text-ds-base font-semibold text-fg">
                      {displayStudentName(currentSubmission, clampedIdx)}
                    </h3>
                    <p className="mt-0.5 text-ds-xs text-fg-secondary">
                      {vi ? 'Nộp lúc' : 'Submitted'}: {new Date(currentSubmission.submittedAt).toLocaleString(intlLocale)}
                    </p>
                  </div>
                  <div className="flex flex-wrap items-center gap-1.5">
                    <Badge tone={submissionStatusTone(currentSubmission.status)}>{currentSubmission.status}</Badge>
                    {currentSubmission.score !== null && currentSubmission.score !== undefined && (
                      <Badge tone={currentSubmission.isGradePublished ? 'success' : 'warning'}>
                        {currentSubmission.isGradePublished
                          ? vi
                            ? 'Đã công bố'
                            : 'Published'
                          : vi
                            ? 'Nháp (chưa công bố)'
                            : 'Unpublished'}
                      </Badge>
                    )}
                    {currentSubmission.latePenaltyApplied > 0 && (
                      <Badge tone="danger">
                        {vi ? 'Phạt trễ' : 'Late penalty'}: -{currentSubmission.latePenaltyApplied}%
                      </Badge>
                    )}
                  </div>
                </div>

                {/* Submission Text */}
                <div>
                  <h4 className="mb-2 text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                    {vi ? 'Nội dung bài làm' : 'Submission Text'}
                  </h4>
                  {currentSubmission.textContent ? (
                    <div className="max-h-[460px] overflow-y-auto whitespace-pre-wrap rounded-control border border-border bg-surface p-4 text-ds-sm leading-relaxed text-fg">
                      {currentSubmission.textContent}
                    </div>
                  ) : (
                    <p className="rounded-control border border-dashed border-border bg-surface/50 p-4 text-ds-sm text-fg-secondary">
                      {vi ? 'Học sinh không nhập nội dung văn bản.' : 'No text content provided.'}
                    </p>
                  )}
                </div>

                {/* File Attachment */}
                {currentSubmission.fileUrl && (
                  <div className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-border bg-surface px-4 py-3">
                    <div className="flex items-center gap-2 text-ds-sm text-fg min-w-0">
                      <FileText className="h-4 w-4 shrink-0 text-accent" aria-hidden="true" />
                      <span className="truncate font-medium">{currentSubmission.fileUrl}</span>
                    </div>
                    <a
                      href={currentSubmission.fileUrl}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex items-center gap-1.5 text-ds-xs font-medium text-accent hover:underline shrink-0"
                    >
                      {vi ? 'Mở tệp đính kèm' : 'Open attachment'}
                      <ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />
                    </a>
                  </div>
                )}
              </Card>

              <Card padding="md">
                <StudentWorkPanel assignmentId={gradingAssignment.id} studentId={currentSubmission.studentId} isTeacher hideNames={anonymousMode} />
              </Card>

              {/* Grade History Viewer */}
              <Card padding="md" className="space-y-3">
                <div className="flex items-center justify-between">
                  <h4 className="flex items-center gap-2 text-ds-sm font-semibold text-fg">
                    <History className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {vi ? 'Lịch sử điều chỉnh điểm' : 'Grade History'}
                  </h4>
                  <Badge tone="neutral">{gradeHistoryQuery.data?.length ?? 0}</Badge>
                </div>

                {gradeHistoryQuery.isLoading ? (
                  <CardSkeleton rows={2} />
                ) : (gradeHistoryQuery.data?.length ?? 0) === 0 ? (
                  <p className="text-ds-xs text-fg-secondary">
                    {vi ? 'Chưa có lịch sử chấm hoặc điều chỉnh điểm cho bài nộp này.' : 'No grade change history recorded yet.'}
                  </p>
                ) : (
                  <div className="space-y-2 max-h-60 overflow-y-auto pr-1">
                    {gradeHistoryQuery.data!.map((log) => (
                      <div
                        key={log.id}
                        className="rounded-control border border-border bg-surface px-3 py-2 text-ds-xs space-y-1"
                      >
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <span className="font-semibold text-fg">
                            {log.oldScore !== null && log.oldScore !== undefined ? `${log.oldScore} → ` : ''}
                            {log.newScore} / {log.maxScore}
                          </span>
                          <div className="flex items-center gap-1.5">
                            {log.wasPublishedAtChange && (
                              <Badge tone="warning">
                                {vi ? 'Sau công bố' : 'Post-publish'}
                              </Badge>
                            )}
                            <span className="text-fg-secondary">
                              {new Date(log.changedAt).toLocaleString(intlLocale)}
                            </span>
                          </div>
                        </div>
                        <div className="text-fg-secondary">
                          {vi ? 'Người thực hiện' : 'By'}: <span className="text-fg">{log.changedByName || '-'}</span>
                        </div>
                        {log.reason && (
                          <p className="text-fg">
                            {vi ? 'Lý do' : 'Reason'}: {log.reason}
                          </p>
                        )}
                      </div>
                    ))}
                  </div>
                )}
              </Card>
            </div>

            {/* Right Pane: Rubric Scorer, Score, Feedback, Comment Bank, Save */}
            <div className="space-y-4 lg:col-span-5">
              <Card padding="md">
                <form
                  onSubmit={(e: FormEvent) => {
                    e.preventDefault();
                    gradeSubmissionMutation.mutate();
                  }}
                  className="space-y-4"
                >
                  {/* Interactive Rubric Scorer */}
                  {activeRubricCriteria.length > 0 && (
                    <div className="space-y-3 rounded-control border border-border bg-surface/60 p-3">
                      <div className="flex items-center justify-between">
                        <h4 className="flex items-center gap-1.5 text-ds-sm font-semibold text-fg">
                          <ClipboardCheck className="h-4 w-4 text-accent" aria-hidden="true" />
                          {gradingAssignment.rubricTitle || (vi ? 'Chấm theo Rubric' : 'Rubric Scorer')}
                        </h4>
                        <Badge tone="info">
                          {round2(
                            activeRubricCriteria.reduce(
                              (sum, c) => sum + (Number(rubricScores[c.id]?.points) || 0),
                              0
                            )
                          )}{' '}
                          /{' '}
                          {round2(activeRubricCriteria.reduce((sum, c) => sum + c.maxPoints, 0))}
                        </Badge>
                      </div>

                      <div className="space-y-3">
                        {activeRubricCriteria.map((criterion) => {
                          const currentEntry = rubricScores[criterion.id];
                          return (
                            <div
                              key={criterion.id}
                              className="rounded-control border border-border bg-bg p-2.5 space-y-2"
                            >
                              <div className="flex items-start justify-between gap-2">
                                <div>
                                  <p className="text-ds-xs font-semibold text-fg">{criterion.title}</p>
                                  {criterion.description && (
                                    <p className="text-ds-xs text-fg-secondary">{criterion.description}</p>
                                  )}
                                </div>
                                <div className="w-20 shrink-0">
                                  <Input
                                    type="number"
                                    min={0}
                                    max={criterion.maxPoints}
                                    step="0.25"
                                    aria-label={criterion.title}
                                    value={currentEntry !== undefined ? String(currentEntry.points) : ''}
                                    onChange={(e) =>
                                      applyRubricCriterionScore(
                                        criterion.id,
                                        Math.min(criterion.maxPoints, Math.max(0, Number(e.target.value) || 0))
                                      )
                                    }
                                  />
                                </div>
                              </div>
                              {criterion.levels.length > 0 && (
                                <div className="flex flex-wrap gap-1.5">
                                  {criterion.levels.map((lvl) => {
                                    const selected =
                                      currentEntry?.levelId === lvl.id ||
                                      (!currentEntry?.levelId && currentEntry?.points === lvl.points);
                                    return (
                                      <button
                                        key={lvl.id}
                                        type="button"
                                        onClick={() => applyRubricCriterionScore(criterion.id, lvl.points, lvl.id)}
                                        className={`rounded-pill border px-2.5 py-1 text-ds-xs font-medium transition-colors ${
                                          selected
                                            ? 'border-accent bg-accent-solid text-accent-solid-fg'
                                            : 'border-border bg-surface text-fg hover:bg-surface-hover'
                                        }`}
                                        title={lvl.description || undefined}
                                      >
                                        {lvl.label} ({lvl.points})
                                      </button>
                                    );
                                  })}
                                </div>
                              )}
                            </div>
                          );
                        })}
                      </div>
                    </div>
                  )}

                  {/* Score Input */}
                  <Input
                    label={`${vi ? 'Điểm số' : 'Score'} (0 - ${gradingAssignment.maxScore})`}
                    type="number"
                    required
                    min={0}
                    max={gradingAssignment.maxScore}
                    step="0.25"
                    value={gradeScore}
                    onChange={(e) => setGradeScore(e.target.value)}
                  />

                  {/* Feedback + Comment Bank Quick-Insert */}
                  <div className="space-y-1.5">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="flex items-center gap-2">
                        <span className="text-ds-sm font-medium text-fg">
                          {vi ? 'Nhận xét cho học sinh' : 'Feedback'}
                        </span>
                        {draftRestored && (
                          <Badge tone="info">{vi ? 'Đã khôi phục nháp' : 'Draft restored'}</Badge>
                        )}
                      </div>
                      <Button
                        variant="secondary"
                        size="sm"
                        leftIcon={<MessageSquarePlus className="h-3.5 w-3.5" />}
                        onClick={() => setCommentPickerOpen((v) => !v)}
                      >
                        {vi ? 'Chèn từ kho nhận xét' : 'Insert from Comment Bank'}
                      </Button>
                    </div>

                    {commentPickerOpen && (
                      <div className="rounded-control border border-border bg-surface p-2.5 space-y-2">
                        <Input
                          placeholder={vi ? 'Tìm mẫu nhận xét...' : 'Search snippets...'}
                          value={commentPickerSearch}
                          onChange={(e) => setCommentPickerSearch(e.target.value)}
                          leftIcon={<Search className="h-3.5 w-3.5" />}
                        />
                        {filteredPickerComments.length === 0 ? (
                          <p className="py-2 text-center text-ds-xs text-fg-secondary">
                            {vi ? 'Không tìm thấy mẫu nhận xét.' : 'No matching snippets.'}
                          </p>
                        ) : (
                          <div className="max-h-40 space-y-1 overflow-y-auto">
                            {filteredPickerComments.map((entry) => (
                              <button
                                key={entry.id}
                                type="button"
                                onClick={() => insertCommentSnippet(entry.content)}
                                className="w-full rounded-control border border-transparent bg-bg px-2.5 py-1.5 text-left transition-colors hover:border-border hover:bg-surface-hover"
                              >
                                <div className="flex items-center justify-between gap-2">
                                  <span className="text-ds-xs font-semibold text-fg">{entry.title}</span>
                                  <Badge tone="neutral">{entry.category}</Badge>
                                </div>
                                <p className="mt-0.5 line-clamp-2 text-ds-xs text-fg-secondary">{entry.content}</p>
                              </button>
                            ))}
                          </div>
                        )}
                      </div>
                    )}

                    <Textarea
                      rows={5}
                      placeholder={
                        vi
                          ? 'Nhập nhận xét chi tiết (tự động lưu nháp trên trình duyệt)...'
                          : 'Write constructive feedback (auto-saved locally)...'
                      }
                      value={gradeFeedback}
                      onChange={(e) => handleFeedbackChange(e.target.value)}
                    />
                  </div>

                  {/* Mandatory Change Reason when Re-grading Published Submission */}
                  {isRegradingPublished ? (
                    <div className="rounded-control border border-warning/40 bg-warning-bg/40 p-3 space-y-2">
                      <div className="flex items-center gap-2 text-ds-xs font-semibold text-warning">
                        <AlertTriangle className="h-4 w-4 shrink-0" aria-hidden="true" />
                        <span>
                          {vi
                            ? 'Bài nộp này đã công bố điểm. Bắt buộc nhập lý do khi chấm lại.'
                            : 'This submission is already published. A change reason is required.'}
                        </span>
                      </div>
                      <Input
                        label={vi ? 'Lý do điều chỉnh điểm' : 'Change reason'}
                        required
                        placeholder={
                          vi ? 'VD: Phúc khảo câu 2, cộng thêm điểm trình bày...' : 'e.g. Re-evaluation of section 2...'
                        }
                        value={changeReason}
                        onChange={(e) => setChangeReason(e.target.value)}
                      />
                    </div>
                  ) : (
                    currentSubmission.score !== null &&
                    currentSubmission.score !== undefined && (
                      <Input
                        label={vi ? 'Lý do điều chỉnh (tùy chọn)' : 'Change reason (optional)'}
                        value={changeReason}
                        onChange={(e) => setChangeReason(e.target.value)}
                      />
                    )
                  )}

                  <Switch
                    checked={publishImmediately}
                    onCheckedChange={setPublishImmediately}
                    label={vi ? 'Công bố điểm ngay cho học sinh' : 'Publish grade immediately'}
                    description={
                      vi
                        ? 'Tắt nếu muốn giữ điểm nháp và công bố hàng loạt sau.'
                        : 'Turn off to keep grade hidden until batch release.'
                    }
                  />

                  <div className="flex items-center justify-end gap-2 pt-2 border-t border-border">
                    <Button
                      type="submit"
                      variant="accent"
                      loading={gradeSubmissionMutation.isPending}
                      leftIcon={<CheckCircle2 className="h-4 w-4" />}
                    >
                      {vi ? 'Lưu điểm' : 'Save Grade'}
                    </Button>
                  </div>
                </form>
              </Card>
            </div>
          </div>
        )}
      </div>
    );
  };

  // --- Render: Tab 1 (Assignments & Grading) ---

  const renderAssignmentsTab = () => {
    if (gradingAssignment) {
      return renderGradingWorkspace();
    }

    const assignments = assignmentsQuery.data ?? [];

    return (
      <div className="space-y-4">
        {/* Class Selector & Create CTA */}
        <div className="flex flex-wrap items-end justify-between gap-3">
          <div className="w-full sm:w-72">
            <Select
              label={vi ? 'Chọn lớp học' : 'Select class'}
              placeholder={vi ? 'Chọn lớp...' : 'Choose a class...'}
              value={activeClassId}
              onValueChange={setSelectedClassId}
              disabled={classesQuery.isLoading || classes.length === 0}
              options={classes.map((c) => ({
                value: c.id,
                label: `${c.code} - ${c.name}`,
              }))}
            />
          </div>
          <Button
            variant="accent"
            leftIcon={<Plus className="h-4 w-4" />}
            disabled={!activeClassId}
            onClick={() => setCreateAsgOpen(true)}
          >
            {vi ? 'Tạo bài tập' : 'Create Assignment'}
          </Button>
        </div>

        {classesQuery.isLoading ? (
          <CardSkeleton rows={3} />
        ) : classesQuery.isError ? (
          <ErrorState
            title={vi ? 'Không thể tải danh sách lớp' : 'Failed to load classes'}
            description={extractErrorMessage(classesQuery.error)}
            onRetry={() => void classesQuery.refetch()}
          />
        ) : classes.length === 0 ? (
          <EmptyState
            icon={<Users className="h-5 w-5" />}
            title={vi ? 'Chưa có lớp học nào' : 'No classes assigned'}
            description={
              vi
                ? 'Bạn chưa phụ trách lớp học nào để giao và chấm bài tập.'
                : 'You do not have any classes yet to create or grade assignments.'
            }
          />
        ) : assignmentsQuery.isLoading ? (
          <CardSkeleton rows={4} />
        ) : assignmentsQuery.isError ? (
          <ErrorState
            title={vi ? 'Không thể tải danh sách bài tập' : 'Failed to load assignments'}
            description={extractErrorMessage(assignmentsQuery.error)}
            onRetry={() => void assignmentsQuery.refetch()}
          />
        ) : assignments.length === 0 ? (
          <EmptyState
            icon={<FileText className="h-5 w-5" />}
            title={vi ? 'Chưa có bài tập nào trong lớp này' : 'No assignments in this class'}
            description={
              vi
                ? 'Tạo bài tập đầu tiên kèm chính sách nộp muộn, rubric và lịch công bố điểm.'
                : 'Create your first assignment with late submission policies, rubrics, and grade release rules.'
            }
          />
        ) : (
          <div className="space-y-3">
            {assignments.map((asg) => (
              <Card key={asg.id} padding="md" className="space-y-3">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div className="space-y-1 min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <h3 className="text-ds-base font-semibold text-fg">{asg.title}</h3>
                      <Badge tone="neutral">
                        {vi ? 'Tối đa' : 'Max'}: {asg.maxScore}
                      </Badge>
                      <Badge tone={asg.gradeReleasePolicy === 'Immediate' ? 'success' : 'info'}>
                        {policyLabel(asg.gradeReleasePolicy)}
                      </Badge>
                      {asg.rubricTitle && (
                        <Badge tone="info">Rubric: {asg.rubricTitle}</Badge>
                      )}
                    </div>
                    {asg.description && (
                      <p className="text-ds-sm text-fg-secondary line-clamp-2">{asg.description}</p>
                    )}
                    <div className="flex flex-wrap items-center gap-x-4 gap-y-1 pt-1 text-ds-xs text-fg-secondary">
                      <span className="inline-flex items-center gap-1">
                        <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                        {vi ? 'Hạn nộp' : 'Due'}: {new Date(asg.dueAt).toLocaleString(intlLocale)}
                      </span>
                      <span>
                        {vi ? 'Bài nộp' : 'Submissions'}: <strong className="text-fg">{asg.submissionCount}</strong>
                      </span>
                      <span>
                        {asg.allowLateSubmission
                          ? asg.latePenaltyPercentPerDay > 0
                            ? `${vi ? 'Cho nộp trễ' : 'Late allowed'} (-${asg.latePenaltyPercentPerDay}%/${vi ? 'ngày' : 'day'})`
                            : vi
                              ? 'Cho nộp trễ (không trừ điểm)'
                              : 'Late allowed (no penalty)'
                          : vi
                            ? 'Không cho nộp trễ'
                            : 'No late submissions'}
                      </span>
                      <span>
                        {asg.allowResubmission
                          ? vi
                            ? 'Cho phép nộp lại'
                            : 'Resubmission allowed'
                          : vi
                            ? 'Chỉ nộp 1 lần'
                            : 'Single submission'}
                      </span>
                      {asg.gradesPublishedAt && (
                        <span>
                          {vi ? 'Công bố lúc' : 'Published'}:{' '}
                          {new Date(asg.gradesPublishedAt).toLocaleString(intlLocale)}
                        </span>
                      )}
                    </div>
                  </div>

                  <div className="flex flex-wrap items-center gap-2 shrink-0">
                    <Button variant="secondary" size="sm" leftIcon={<Settings2 className="h-3.5 w-3.5" />} onClick={() => setSetupId(asg.id)}>
                      {t('center.work.setup')}
                    </Button>
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<SlidersHorizontal className="h-3.5 w-3.5" />}
                      onClick={() => openEditPolicy(asg)}
                    >
                      {vi ? 'Chính sách' : 'Edit Policy'}
                    </Button>
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<Send className="h-3.5 w-3.5" />}
                      loading={publishGradesMutation.isPending}
                      onClick={() => publishGradesMutation.mutate(asg.id)}
                    >
                      {vi ? 'Công bố điểm' : 'Publish Grades'}
                    </Button>
                    <Button
                      variant="primary"
                      size="sm"
                      leftIcon={<ClipboardCheck className="h-3.5 w-3.5" />}
                      onClick={() => {
                        setGradingAssignment(asg);
                        setSelectedSubmissionIdx(0);
                      }}
                    >
                      {vi ? 'Chấm bài' : 'Grade Submissions'}
                    </Button>
                  </div>
                </div>
              </Card>
            ))}
          </div>
        )}
      </div>
    );
  };

  // --- Render: Tab 2 (Rubric Library - Pro) ---

  const renderRubricsTab = () => {
    if (entitlementsQuery.isLoading) {
      return <CardSkeleton rows={4} />;
    }

    if (!hasRubricsFeature) {
      return (
        <Card padding="lg" className="mx-auto max-w-2xl text-center space-y-4">
          <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-accent-bg text-accent">
            <Lock className="h-6 w-6" aria-hidden="true" />
          </div>
          <div className="space-y-1.5">
            <div className="inline-flex items-center gap-1.5 rounded-pill bg-accent-bg px-3 py-0.5 text-ds-xs font-semibold text-accent">
              <Sparkles className="h-3.5 w-3.5" aria-hidden="true" />
              Pro Feature
            </div>
            <h3 className="text-ds-lg font-semibold text-fg">
              {vi ? 'Thư viện Rubric yêu cầu gói Pro' : 'Rubric Library requires the Pro plan'}
            </h3>
            <p className="text-ds-sm text-fg-secondary">
              {vi
                ? 'Xây dựng thang điểm chi tiết theo từng tiêu chí, tự động cộng điểm khi chấm bài tập và chia sẻ rubric cho toàn trường với gói Pro.'
                : 'Build structured multi-level grading rubrics, auto-sum scores inside the grading workspace, and share rubrics across your institution on the Pro plan.'}
            </p>
          </div>
        </Card>
      );
    }

    const rubrics = rubricsQuery.data ?? [];

    return (
      <div className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="text-ds-base font-semibold text-fg">
              {vi ? 'Thư viện Rubric chấm điểm' : 'Grading Rubric Library'}
            </h2>
            <p className="text-ds-xs text-fg-secondary">
              {vi
                ? 'Tạo, nhân bản và chia sẻ rubric dùng chung cho các bài tập.'
                : 'Create, clone, and share structured rubrics across assignments.'}
            </p>
          </div>
          <Button variant="accent" leftIcon={<Plus className="h-4 w-4" />} onClick={openCreateRubric}>
            {vi ? 'Tạo Rubric' : 'New Rubric'}
          </Button>
        </div>

        {rubricsQuery.isLoading ? (
          <CardSkeleton rows={4} />
        ) : rubricsQuery.isError ? (
          <ErrorState
            title={vi ? 'Không thể tải danh sách rubric' : 'Failed to load rubrics'}
            description={extractErrorMessage(rubricsQuery.error)}
            onRetry={() => void rubricsQuery.refetch()}
          />
        ) : rubrics.length === 0 ? (
          <EmptyState
            icon={<BookOpen className="h-5 w-5" />}
            title={vi ? 'Chưa có rubric nào' : 'No rubrics yet'}
            description={
              vi
                ? 'Tạo rubric đầu tiên để chấm bài nhanh, nhất quán và minh bạch.'
                : 'Create your first rubric for faster, consistent, and transparent grading.'
            }
          />
        ) : (
          <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
            {rubrics.map((rubric) => {
              const criteria = parseRubricCriteria(rubric.criteriaJson);
              const editable = canManageItem(rubric.createdByTeacherId);
              return (
                <Card key={rubric.id} padding="md" className="flex flex-col justify-between gap-3">
                  <div className="space-y-2">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <h3 className="text-ds-base font-semibold text-fg">{rubric.title}</h3>
                      <div className="flex items-center gap-1.5">
                        <Badge tone="info">
                          {rubric.maxTotalPoints} {vi ? 'điểm' : 'pts'}
                        </Badge>
                        {rubric.isSharedWithTenant && (
                          <Badge tone="success">{vi ? 'Chia sẻ trường' : 'Shared'}</Badge>
                        )}
                      </div>
                    </div>
                    {rubric.description && (
                      <p className="text-ds-sm text-fg-secondary line-clamp-2">{rubric.description}</p>
                    )}
                    <div className="flex flex-wrap gap-1.5 pt-1">
                      {criteria.slice(0, 4).map((c) => (
                        <Badge key={c.id} tone="neutral">
                          {c.title} ({c.maxPoints})
                        </Badge>
                      ))}
                      {criteria.length > 4 && (
                        <Badge tone="neutral">+{criteria.length - 4}</Badge>
                      )}
                    </div>
                  </div>

                  <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border pt-3">
                    <span className="text-ds-xs text-fg-secondary">
                      {rubric.createdByTeacherName || (vi ? 'Giáo viên' : 'Teacher')} •{' '}
                      {new Date(rubric.updatedAt ?? rubric.createdAt).toLocaleDateString(intlLocale)}
                    </span>
                    <div className="flex items-center gap-1.5">
                      <Button
                        variant="secondary"
                        size="sm"
                        leftIcon={<Copy className="h-3.5 w-3.5" />}
                        onClick={() => {
                          setCloneTarget(rubric);
                          setCloneTitle(`${rubric.title} (${vi ? 'Bản sao' : 'Copy'})`);
                        }}
                      >
                        {vi ? 'Nhân bản' : 'Clone'}
                      </Button>
                      {editable && (
                        <>
                          <IconButton
                            aria-label={vi ? 'Sửa rubric' : 'Edit rubric'}
                            variant="bordered"
                            size="sm"
                            onClick={() => openEditRubric(rubric)}
                          >
                            <Pencil className="h-3.5 w-3.5" />
                          </IconButton>
                          <IconButton
                            aria-label={vi ? 'Xóa rubric' : 'Delete rubric'}
                            variant="danger"
                            size="sm"
                            onClick={() => setDeleteRubricTarget(rubric)}
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </IconButton>
                        </>
                      )}
                    </div>
                  </div>
                </Card>
              );
            })}
          </div>
        )}
      </div>
    );
  };

  // --- Render: Tab 3 (Comment Bank - Free) ---

  const renderCommentBankTab = () => {
    const entries = commentBankQuery.data ?? [];

    return (
      <div className="space-y-4">
        <div className="flex flex-wrap items-end justify-between gap-3">
          <div className="flex flex-wrap items-end gap-3 flex-1 min-w-[260px]">
            <div className="w-full sm:w-64">
              <Input
                label={vi ? 'Tìm kiếm mẫu nhận xét' : 'Search snippets'}
                placeholder={vi ? 'Nhập từ khóa, thẻ...' : 'Search by title, text, tag...'}
                value={cbSearch}
                onChange={(e) => setCbSearch(e.target.value)}
                leftIcon={<Search className="h-4 w-4" />}
              />
            </div>
            <div className="w-full sm:w-48">
              <Select
                label={vi ? 'Danh mục' : 'Category'}
                value={cbCategory}
                onValueChange={setCbCategory}
                options={[
                  { value: ALL_CATEGORIES_VALUE, label: vi ? 'Tất cả danh mục' : 'All categories' },
                  ...COMMENT_CATEGORIES.map((c) => ({ value: c, label: c })),
                ]}
              />
            </div>
          </div>

          <Button variant="accent" leftIcon={<Plus className="h-4 w-4" />} onClick={openCreateComment}>
            {vi ? 'Thêm mẫu nhận xét' : 'New Snippet'}
          </Button>
        </div>

        {commentBankQuery.isLoading ? (
          <CardSkeleton rows={4} />
        ) : commentBankQuery.isError ? (
          <ErrorState
            title={vi ? 'Không thể tải kho nhận xét' : 'Failed to load comment bank'}
            description={extractErrorMessage(commentBankQuery.error)}
            onRetry={() => void commentBankQuery.refetch()}
          />
        ) : entries.length === 0 ? (
          <EmptyState
            icon={<MessageSquarePlus className="h-5 w-5" />}
            title={vi ? 'Chưa có mẫu nhận xét nào' : 'No comment snippets yet'}
            description={
              vi
                ? 'Lưu các nhận xét thường dùng để chèn nhanh khi chấm bài tập.'
                : 'Save reusable feedback snippets to insert quickly while grading.'
            }
          />
        ) : (
          <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
            {entries.map((entry) => {
              const editable = canManageItem(entry.ownerTeacherId);
              const tags = (entry.tagsCsv ?? '')
                .split(',')
                .map((t) => t.trim())
                .filter(Boolean);
              return (
                <Card key={entry.id} padding="md" className="flex flex-col justify-between gap-3">
                  <div className="space-y-2">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <h3 className="text-ds-sm font-semibold text-fg">{entry.title}</h3>
                      <div className="flex items-center gap-1.5">
                        <Badge tone="neutral">{entry.category}</Badge>
                        {entry.isSharedWithTenant && (
                          <Badge tone="success">{vi ? 'Chia sẻ' : 'Shared'}</Badge>
                        )}
                      </div>
                    </div>
                    <p className="whitespace-pre-wrap text-ds-sm text-fg-secondary">{entry.content}</p>
                    {tags.length > 0 && (
                      <div className="flex flex-wrap gap-1">
                        {tags.map((tag) => (
                          <Badge key={tag} tone="info">
                            #{tag}
                          </Badge>
                        ))}
                      </div>
                    )}
                  </div>

                  <div className="flex items-center justify-between border-t border-border pt-2.5">
                    <span className="text-ds-xs text-fg-secondary">
                      {new Date(entry.createdAt).toLocaleDateString(intlLocale)}
                    </span>
                    <div className="flex items-center gap-1.5">
                      <IconButton
                        aria-label={vi ? 'Sao chép nội dung' : 'Copy content'}
                        variant="bordered"
                        size="sm"
                        onClick={() => {
                          void navigator.clipboard?.writeText(entry.content);
                          toast({ tone: 'success', title: vi ? 'Đã sao chép' : 'Copied to clipboard' });
                        }}
                      >
                        <Copy className="h-3.5 w-3.5" />
                      </IconButton>
                      {editable && (
                        <>
                          <IconButton
                            aria-label={vi ? 'Sửa mẫu nhận xét' : 'Edit snippet'}
                            variant="bordered"
                            size="sm"
                            onClick={() => openEditComment(entry)}
                          >
                            <Pencil className="h-3.5 w-3.5" />
                          </IconButton>
                          <IconButton
                            aria-label={vi ? 'Xóa mẫu nhận xét' : 'Delete snippet'}
                            variant="danger"
                            size="sm"
                            onClick={() => setDeleteCommentTarget(entry)}
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </IconButton>
                        </>
                      )}
                    </div>
                  </div>
                </Card>
              );
            })}
          </div>
        )}
      </div>
    );
  };

  // --- Main Render ---

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-ds-xl font-bold text-fg">
          {vi ? 'Bài tập & Chấm điểm' : 'Assignments & Grading'}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {vi
            ? 'Giao bài tập, chấm bài chia đôi màn hình, quản lý thư viện Rubric và kho nhận xét nhanh.'
            : 'Manage class assignments, grade submissions in split-screen, and organize rubrics and feedback snippets.'}
        </p>
      </div>

      <TeacherExtensionRequestsPanel />

      <Tabs
        value={activeTab}
        onValueChange={setActiveTab}
        items={[
          {
            value: 'assignments',
            label: vi ? 'Bài tập & Chấm điểm' : 'Assignments & Grading',
            icon: <ClipboardCheck className="h-4 w-4" />,
            content: renderAssignmentsTab(),
          },
          {
            value: 'rubrics',
            label: vi ? 'Thư viện Rubric (Pro)' : 'Rubric Library (Pro)',
            icon: <BookOpen className="h-4 w-4" />,
            content: renderRubricsTab(),
          },
          {
            value: 'comment-bank',
            label: vi ? 'Kho nhận xét' : 'Comment Bank',
            icon: <MessageSquarePlus className="h-4 w-4" />,
            content: renderCommentBankTab(),
          },
        ]}
      />

      {setupId && <AssignmentSetupDialog assignmentId={setupId} onClose={() => setSetupId(null)} />}

      {/* Create Assignment Dialog */}
      <Dialog
        open={createAsgOpen}
        onOpenChange={setCreateAsgOpen}
        title={vi ? 'Tạo bài tập mới' : 'Create Assignment'}
        size="lg"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            createAssignmentMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={vi ? 'Tiêu đề bài tập' : 'Assignment title'}
            required
            value={asgTitle}
            onChange={(e) => setAsgTitle(e.target.value)}
          />
          <Textarea
            label={vi ? 'Mô tả / Hướng dẫn' : 'Description / Instructions'}
            rows={3}
            value={asgDesc}
            onChange={(e) => setAsgDesc(e.target.value)}
          />
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Input
              label={vi ? 'Hạn nộp bài' : 'Due date'}
              type="datetime-local"
              required
              value={asgDueAt}
              onChange={(e) => setAsgDueAt(e.target.value)}
            />
            <Input
              label={vi ? 'Điểm tối đa' : 'Max score'}
              type="number"
              required
              min={1}
              step="0.5"
              value={asgMaxScore}
              onChange={(e) => setAsgMaxScore(e.target.value)}
            />
          </div>

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Switch
              checked={asgAllowLate}
              onCheckedChange={setAsgAllowLate}
              label={vi ? 'Cho phép nộp muộn' : 'Allow late submissions'}
            />
            <Switch
              checked={asgAllowResub}
              onCheckedChange={setAsgAllowResub}
              label={vi ? 'Cho phép nộp lại' : 'Allow resubmission'}
            />
          </div>

          {asgAllowLate && (
            <Input
              label={vi ? 'Phạt nộp muộn (% mỗi ngày)' : 'Late penalty (% per day)'}
              type="number"
              min={0}
              max={100}
              step="1"
              value={asgLatePenalty}
              onChange={(e) => setAsgLatePenalty(e.target.value)}
            />
          )}

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Select
              label={vi ? 'Chính sách công bố điểm' : 'Grade release policy'}
              value={asgReleasePolicy}
              onValueChange={(v) => setAsgReleasePolicy(v as GradeReleasePolicy)}
              options={releasePolicyOptions}
            />
            {hasRubricsFeature ? (
              <Select
                label={vi ? 'Gắn Rubric chấm điểm (tùy chọn)' : 'Attach Rubric (optional)'}
                value={asgRubricId}
                onValueChange={setAsgRubricId}
                options={rubricOptions}
              />
            ) : (
              <div className="rounded-control border border-dashed border-border bg-surface p-2.5 text-ds-xs text-fg-secondary flex items-center gap-2">
                <Lock className="h-4 w-4 shrink-0" aria-hidden="true" />
                <span>{vi ? 'Gắn Rubric yêu cầu gói Pro.' : 'Attaching rubrics requires Pro plan.'}</span>
              </div>
            )}
          </div>

          {asgReleasePolicy === 'Scheduled' && (
            <Input
              label={vi ? 'Thời điểm công bố điểm' : 'Scheduled grade publish time'}
              type="datetime-local"
              required
              value={asgPublishAt}
              onChange={(e) => setAsgPublishAt(e.target.value)}
            />
          )}

          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCreateAsgOpen(false)}>
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button type="submit" variant="primary" loading={createAssignmentMutation.isPending}>
              {vi ? 'Tạo bài tập' : 'Create'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Edit Policy Dialog */}
      <Dialog
        open={Boolean(policyTarget)}
        onOpenChange={(open) => {
          if (!open) setPolicyTarget(null);
        }}
        title={vi ? 'Chỉnh sửa chính sách bài tập' : 'Edit Assignment Policy'}
        description={policyTarget?.title}
        size="lg"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            updatePolicyMutation.mutate();
          }}
          className="space-y-4"
        >
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Input
              label={vi ? 'Hạn nộp bài' : 'Due date'}
              type="datetime-local"
              required
              value={polDueAt}
              onChange={(e) => setPolDueAt(e.target.value)}
            />
            <Input
              label={vi ? 'Điểm tối đa' : 'Max score'}
              type="number"
              required
              min={1}
              step="0.5"
              value={polMaxScore}
              onChange={(e) => setPolMaxScore(e.target.value)}
            />
          </div>

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Switch
              checked={polAllowLate}
              onCheckedChange={setPolAllowLate}
              label={vi ? 'Cho phép nộp muộn' : 'Allow late submissions'}
            />
            <Switch
              checked={polAllowResub}
              onCheckedChange={setPolAllowResub}
              label={vi ? 'Cho phép nộp lại' : 'Allow resubmission'}
            />
          </div>

          {polAllowLate && (
            <Input
              label={vi ? 'Phạt nộp muộn (% mỗi ngày)' : 'Late penalty (% per day)'}
              type="number"
              min={0}
              max={100}
              step="1"
              value={polLatePenalty}
              onChange={(e) => setPolLatePenalty(e.target.value)}
            />
          )}

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Select
              label={vi ? 'Chính sách công bố điểm' : 'Grade release policy'}
              value={polReleasePolicy}
              onValueChange={(v) => setPolReleasePolicy(v as GradeReleasePolicy)}
              options={releasePolicyOptions}
            />
            {hasRubricsFeature && (
              <Select
                label={vi ? 'Rubric chấm điểm' : 'Grading Rubric'}
                value={polRubricId}
                onValueChange={setPolRubricId}
                options={rubricOptions}
              />
            )}
          </div>

          {polReleasePolicy === 'Scheduled' && (
            <Input
              label={vi ? 'Thời điểm công bố điểm' : 'Scheduled grade publish time'}
              type="datetime-local"
              required
              value={polPublishAt}
              onChange={(e) => setPolPublishAt(e.target.value)}
            />
          )}

          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setPolicyTarget(null)}>
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button type="submit" variant="primary" loading={updatePolicyMutation.isPending}>
              {vi ? 'Lưu chính sách' : 'Save Policy'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Create / Edit Rubric Dialog */}
      <Dialog
        open={rubricDialogOpen}
        onOpenChange={setRubricDialogOpen}
        title={
          editingRubric
            ? vi
              ? 'Chỉnh sửa Rubric'
              : 'Edit Rubric'
            : vi
              ? 'Tạo Rubric mới'
              : 'Create Rubric'
        }
        size="lg"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            upsertRubricMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={vi ? 'Tên Rubric' : 'Rubric title'}
            required
            value={rubTitle}
            onChange={(e) => setRubTitle(e.target.value)}
          />
          <Textarea
            label={vi ? 'Mô tả' : 'Description'}
            rows={2}
            value={rubDesc}
            onChange={(e) => setRubDesc(e.target.value)}
          />
          <Switch
            checked={rubShared}
            onCheckedChange={setRubShared}
            label={vi ? 'Chia sẻ với giáo viên khác trong trường' : 'Share with other teachers in tenant'}
          />

          {/* Structured Criteria & Levels Editor */}
          <div className="space-y-3 border-t border-border pt-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <h4 className="text-ds-sm font-semibold text-fg">
                  {vi ? 'Các tiêu chí chấm điểm' : 'Grading Criteria'}
                </h4>
                <Badge tone="info">
                  {vi ? 'Tổng điểm' : 'Total'}: {rubricEditorTotalPoints}
                </Badge>
              </div>
              <Button
                variant="secondary"
                size="sm"
                leftIcon={<Plus className="h-3.5 w-3.5" />}
                onClick={() => setRubCriteria((prev) => [...prev, createEmptyCriterion(vi)])}
              >
                {vi ? 'Thêm tiêu chí' : 'Add criterion'}
              </Button>
            </div>

            <div className="space-y-3 max-h-[340px] overflow-y-auto pr-1">
              {rubCriteria.map((crit, cIdx) => (
                <div key={crit.id} className="rounded-control border border-border bg-surface p-3 space-y-2.5">
                  <div className="flex items-start gap-2">
                    <div className="grid flex-1 grid-cols-1 gap-2 sm:grid-cols-3">
                      <div className="sm:col-span-2">
                        <Input
                          label={`${vi ? 'Tiêu chí' : 'Criterion'} #${cIdx + 1}`}
                          required
                          value={crit.title}
                          onChange={(e) =>
                            setRubCriteria((prev) =>
                              prev.map((item) =>
                                item.id === crit.id ? { ...item, title: e.target.value } : item
                              )
                            )
                          }
                        />
                      </div>
                      <Input
                        label={vi ? 'Điểm tối đa' : 'Max pts'}
                        type="number"
                        min={0.5}
                        step="0.5"
                        required
                        value={String(crit.maxPoints)}
                        onChange={(e) =>
                          setRubCriteria((prev) =>
                            prev.map((item) =>
                              item.id === crit.id
                                ? { ...item, maxPoints: Math.max(0, Number(e.target.value) || 0) }
                                : item
                            )
                          )
                        }
                      />
                    </div>
                    {rubCriteria.length > 1 && (
                      <IconButton
                        aria-label={vi ? 'Xóa tiêu chí' : 'Remove criterion'}
                        variant="danger"
                        size="sm"
                        className="mt-6"
                        onClick={() => setRubCriteria((prev) => prev.filter((item) => item.id !== crit.id))}
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </IconButton>
                    )}
                  </div>

                  <Input
                    placeholder={vi ? 'Mô tả tiêu chí (tùy chọn)...' : 'Criterion description (optional)...'}
                    value={crit.description}
                    onChange={(e) =>
                      setRubCriteria((prev) =>
                        prev.map((item) =>
                          item.id === crit.id ? { ...item, description: e.target.value } : item
                        )
                      )
                    }
                  />

                  {/* Point Levels */}
                  <div className="space-y-1.5">
                    <div className="flex items-center justify-between">
                      <span className="text-ds-xs font-medium text-fg-secondary">
                        {vi ? 'Các mức điểm' : 'Point levels'}
                      </span>
                      <Button
                        variant="text"
                        size="sm"
                        onClick={() =>
                          setRubCriteria((prev) =>
                            prev.map((item) =>
                              item.id === crit.id
                                ? {
                                    ...item,
                                    levels: [
                                      ...item.levels,
                                      {
                                        id: makeId('lvl'),
                                        label: vi ? 'Mức mới' : 'New level',
                                        points: 0,
                                        description: '',
                                      },
                                    ],
                                  }
                                : item
                            )
                          )
                        }
                      >
                        + {vi ? 'Thêm mức' : 'Add level'}
                      </Button>
                    </div>
                    {crit.levels.map((lvl) => (
                      <div key={lvl.id} className="grid grid-cols-12 items-center gap-2">
                        <div className="col-span-5">
                          <Input
                            placeholder={vi ? 'Tên mức' : 'Label'}
                            value={lvl.label}
                            onChange={(e) =>
                              setRubCriteria((prev) =>
                                prev.map((item) =>
                                  item.id === crit.id
                                    ? {
                                        ...item,
                                        levels: item.levels.map((l) =>
                                          l.id === lvl.id ? { ...l, label: e.target.value } : l
                                        ),
                                      }
                                    : item
                                )
                              )
                            }
                          />
                        </div>
                        <div className="col-span-3">
                          <Input
                            type="number"
                            min={0}
                            step="0.5"
                            placeholder={vi ? 'Điểm' : 'Pts'}
                            value={String(lvl.points)}
                            onChange={(e) => {
                              const pts = Math.max(0, Number(e.target.value) || 0);
                              setRubCriteria((prev) =>
                                prev.map((item) => {
                                  if (item.id !== crit.id) return item;
                                  const nextLevels = item.levels.map((l) =>
                                    l.id === lvl.id ? { ...l, points: pts } : l
                                  );
                                  const maxLvl = nextLevels.reduce((acc, l) => Math.max(acc, l.points), 0);
                                  return {
                                    ...item,
                                    levels: nextLevels,
                                    maxPoints: Math.max(item.maxPoints, maxLvl),
                                  };
                                })
                              );
                            }}
                          />
                        </div>
                        <div className="col-span-3">
                          <Input
                            placeholder={vi ? 'Ghi chú' : 'Desc'}
                            value={lvl.description}
                            onChange={(e) =>
                              setRubCriteria((prev) =>
                                prev.map((item) =>
                                  item.id === crit.id
                                    ? {
                                        ...item,
                                        levels: item.levels.map((l) =>
                                          l.id === lvl.id ? { ...l, description: e.target.value } : l
                                        ),
                                      }
                                    : item
                                )
                              )
                            }
                          />
                        </div>
                        <div className="col-span-1 flex justify-end">
                          <IconButton
                            aria-label={vi ? 'Xóa mức' : 'Remove level'}
                            variant="danger"
                            size="sm"
                            onClick={() =>
                              setRubCriteria((prev) =>
                                prev.map((item) =>
                                  item.id === crit.id
                                    ? { ...item, levels: item.levels.filter((l) => l.id !== lvl.id) }
                                    : item
                                )
                              )
                            }
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </IconButton>
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              ))}
            </div>
          </div>

          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setRubricDialogOpen(false)}>
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button type="submit" variant="primary" loading={upsertRubricMutation.isPending}>
              {editingRubric ? (vi ? 'Lưu thay đổi' : 'Save Changes') : vi ? 'Tạo Rubric' : 'Create Rubric'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Clone Rubric Dialog */}
      <Dialog
        open={Boolean(cloneTarget)}
        onOpenChange={(open) => {
          if (!open) setCloneTarget(null);
        }}
        title={vi ? 'Nhân bản Rubric' : 'Clone Rubric'}
        size="sm"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            cloneRubricMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={vi ? 'Tên bản sao' : 'New rubric title'}
            required
            value={cloneTitle}
            onChange={(e) => setCloneTitle(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setCloneTarget(null)}>
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button type="submit" variant="primary" loading={cloneRubricMutation.isPending}>
              {vi ? 'Nhân bản' : 'Clone'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Delete Rubric Confirm */}
      <ConfirmDialog
        open={Boolean(deleteRubricTarget)}
        onOpenChange={(open) => {
          if (!open) setDeleteRubricTarget(null);
        }}
        title={vi ? 'Xóa Rubric?' : 'Delete Rubric?'}
        description={
          vi
            ? `Bạn có chắc muốn xóa rubric "${deleteRubricTarget?.title ?? ''}"?`
            : `Are you sure you want to delete "${deleteRubricTarget?.title ?? ''}"?`
        }
        confirmLabel={vi ? 'Xóa' : 'Delete'}
        cancelLabel={vi ? 'Hủy' : 'Cancel'}
        destructive
        loading={deleteRubricMutation.isPending}
        onConfirm={() => {
          if (deleteRubricTarget) deleteRubricMutation.mutate(deleteRubricTarget.id);
        }}
      />

      {/* Create / Edit Comment Snippet Dialog */}
      <Dialog
        open={cbDialogOpen}
        onOpenChange={setCbDialogOpen}
        title={
          editingComment
            ? vi
              ? 'Chỉnh sửa mẫu nhận xét'
              : 'Edit Comment Snippet'
            : vi
              ? 'Thêm mẫu nhận xét'
              : 'New Comment Snippet'
        }
        size="md"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            upsertCommentMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={vi ? 'Tiêu đề ngắn' : 'Title'}
            required
            value={cbTitle}
            onChange={(e) => setCbTitle(e.target.value)}
          />
          <Select
            label={vi ? 'Danh mục' : 'Category'}
            value={cbFormCategory}
            onValueChange={setCbFormCategory}
            options={COMMENT_CATEGORIES.map((c) => ({ value: c, label: c }))}
          />
          <Textarea
            label={vi ? 'Nội dung nhận xét' : 'Snippet content'}
            required
            rows={4}
            value={cbContent}
            onChange={(e) => setCbContent(e.target.value)}
          />
          <Input
            label={vi ? 'Thẻ (phân tách bằng dấu phẩy)' : 'Tags (comma-separated)'}
            placeholder="essay, structure, intro"
            value={cbTagsCsv}
            onChange={(e) => setCbTagsCsv(e.target.value)}
          />
          <Switch
            checked={cbShared}
            onCheckedChange={setCbShared}
            label={vi ? 'Chia sẻ với giáo viên khác trong trường' : 'Share with other teachers in tenant'}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCbDialogOpen(false)}>
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button type="submit" variant="primary" loading={upsertCommentMutation.isPending}>
              {editingComment ? (vi ? 'Lưu thay đổi' : 'Save Changes') : vi ? 'Tạo mẫu' : 'Create'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Delete Comment Confirm */}
      <ConfirmDialog
        open={Boolean(deleteCommentTarget)}
        onOpenChange={(open) => {
          if (!open) setDeleteCommentTarget(null);
        }}
        title={vi ? 'Xóa mẫu nhận xét?' : 'Delete Comment Snippet?'}
        description={
          vi
            ? `Bạn có chắc muốn xóa mẫu "${deleteCommentTarget?.title ?? ''}"?`
            : `Are you sure you want to delete "${deleteCommentTarget?.title ?? ''}"?`
        }
        confirmLabel={vi ? 'Xóa' : 'Delete'}
        cancelLabel={vi ? 'Hủy' : 'Cancel'}
        destructive
        loading={deleteCommentMutation.isPending}
        onConfirm={() => {
          if (deleteCommentTarget) deleteCommentMutation.mutate(deleteCommentTarget.id);
        }}
      />
    </div>
  );
}
