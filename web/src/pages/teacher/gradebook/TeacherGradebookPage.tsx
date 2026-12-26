import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  CheckCircle2,
  ClipboardList,
  Download,
  FileSpreadsheet,
  Pencil,
  Plus,
  RotateCcw,
  Save,
  Search,
  ShieldAlert,
  SlidersHorizontal,
  Table2,
  X,
} from 'lucide-react';
import { FormEvent, useEffect, useMemo, useState } from 'react';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Select,
  Tabs,
  Textarea,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  ClassEnrollmentDetailDto,
  ClassGradebookDto,
  ClassGroupDto,
} from '../../../lib/types';
import { useTranslation } from 'react-i18next';
import { GradeGrid } from '../../../features/gradebook/GradeGrid';
import { GradeGroups, type GradeGroupDraft } from '../../../features/gradebook/GradeGroups';

interface ProgressGradeDto {
  id: string;
  classGroupId: string;
  studentId: string;
  studentName: string;
  title: string;
  score: number;
  maxScore: number;
  weight: number;
  comment?: string | null;
  gradedAt: string;
  isExempt?: boolean;
  gradeCategoryId?: string | null;
}

interface DraftWeights {
  attendanceWeight: number;
  assignmentWeight: number;
  examWeight: number;
  progressWeight: number;
}

interface ParsedBatchRow {
  lineNumber: number;
  rawIdentifier: string;
  rawScore: string;
  comment: string;
  matchedStudent: ClassEnrollmentDetailDto | null;
  score: number | null;
  error: string | null;
}

function round2(n: number): number {
  return Math.round(n * 100) / 100;
}

function normalizeText(value: string): string {
  return value.trim().toLowerCase().replace(/\s+/g, ' ');
}

export function TeacherGradebookPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const vi = locale === 'vi';
  const intlLocale = vi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [selectedClassId, setSelectedClassId] = useState('');
  const [activeTab, setActiveTab] = useState('gradebook');

  // Weights draft state
  const [draftWeights, setDraftWeights] = useState<DraftWeights>({
    attendanceWeight: 10,
    assignmentWeight: 30,
    examWeight: 40,
    progressWeight: 20,
  });

  const [draftGroups, setDraftGroups] = useState<GradeGroupDraft[]>([]);

  // Inline add / edit component grade form state
  const [editingGrade, setEditingGrade] = useState<ProgressGradeDto | null>(null);
  const [formStudentId, setFormStudentId] = useState('');
  const [formTitle, setFormTitle] = useState('');
  const [formScore, setFormScore] = useState('8');
  const [formMaxScore, setFormMaxScore] = useState('10');
  const [formWeight, setFormWeight] = useState('1');
  const [formComment, setFormComment] = useState('');
  const [gradeSearch, setGradeSearch] = useState('');

  // Batch import dialog state
  const [batchOpen, setBatchOpen] = useState(false);
  const [batchTitle, setBatchTitle] = useState('');
  const [batchMaxScore, setBatchMaxScore] = useState('10');
  const [batchWeight, setBatchWeight] = useState('1');
  const [batchRawText, setBatchRawText] = useState('');

  const [exportingCsv, setExportingCsv] = useState(false);

  // Fetch classes
  const classesQuery = useQuery({
    queryKey: ['teacher-gradebook-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];
  const activeClassId = selectedClassId || classes[0]?.id || '';
  const activeClass = useMemo(
    () => classes.find((c) => c.id === activeClassId) ?? null,
    [classes, activeClassId]
  );

  // Fetch class gradebook
  const gradebookQuery = useQuery({
    queryKey: ['class-gradebook', activeClassId],
    queryFn: async () =>
      (await api.get<ClassGradebookDto>(`/classes/${activeClassId}/gradebook`)).data,
    enabled: Boolean(activeClassId),
  });

  // Fetch component progress grades
  const gradesQuery = useQuery({
    queryKey: ['class-progress-grades', activeClassId],
    queryFn: async () =>
      (await api.get<ProgressGradeDto[]>(`/classes/${activeClassId}/grades`)).data,
    enabled: Boolean(activeClassId),
  });

  // Fetch class enrollments
  const enrollmentsQuery = useQuery({
    queryKey: ['class-enrollments', activeClassId],
    queryFn: async () =>
      (await api.get<ClassEnrollmentDetailDto[]>(`/classes/${activeClassId}/enrollments`)).data,
    enabled: Boolean(activeClassId),
  });

  const gradebook = gradebookQuery.data;
  const grades = gradesQuery.data ?? [];
  const enrollments = enrollmentsQuery.data ?? [];

  // Eligible students for grading (backend rejects Waitlisted)
  const gradableEnrollments = useMemo(
    () => enrollments.filter((e) => e.status !== 'Waitlisted'),
    [enrollments]
  );

  // Sync draft weights when gradebook loads or class changes
  useEffect(() => {
    if (gradebook?.weights) {
      setDraftWeights({
        attendanceWeight: gradebook.weights.attendanceWeight,
        assignmentWeight: gradebook.weights.assignmentWeight,
        examWeight: gradebook.weights.examWeight,
        progressWeight: gradebook.weights.progressWeight,
      });
      setDraftGroups(gradebook.categories ?? []);
    }
  }, [
    activeClassId,
    gradebook?.weights.attendanceWeight,
    gradebook?.weights.assignmentWeight,
    gradebook?.weights.examWeight,
    gradebook?.weights.progressWeight,
    gradebook?.categories,
  ]);

  // Reset edit mode when switching classes
  useEffect(() => {
    setEditingGrade(null);
    setFormStudentId('');
  }, [activeClassId]);

  // Weight calculations & live impact preview
  const weightSum = round2(
    (Number.isFinite(draftWeights.attendanceWeight) ? draftWeights.attendanceWeight : 0) +
      (Number.isFinite(draftWeights.assignmentWeight) ? draftWeights.assignmentWeight : 0) +
      (Number.isFinite(draftWeights.examWeight) ? draftWeights.examWeight : 0) +
      (Number.isFinite(draftWeights.progressWeight) ? draftWeights.progressWeight : 0) +
      draftGroups.reduce((sum, g) => sum + (Number.isFinite(g.weight) ? g.weight : 0), 0)
  );
  const allWeightsNonNegative =
    draftWeights.attendanceWeight >= 0 &&
    draftWeights.assignmentWeight >= 0 &&
    draftWeights.examWeight >= 0 &&
    draftWeights.progressWeight >= 0 &&
    draftGroups.every((g) => g.weight >= 0);
  const isWeightSumValid = Math.abs(weightSum - 100) < 0.001 && allWeightsNonNegative;

  const hasWeightChanges = Boolean(
    gradebook &&
      (draftWeights.attendanceWeight !== gradebook.weights.attendanceWeight ||
        draftWeights.assignmentWeight !== gradebook.weights.assignmentWeight ||
        draftWeights.examWeight !== gradebook.weights.examWeight ||
        draftWeights.progressWeight !== gradebook.weights.progressWeight ||
        JSON.stringify(draftGroups) !== JSON.stringify(gradebook.categories ?? []))
  );
  // A new, removed or re-ruled group changes the averages themselves, which only the server can work out.
  const canPreview =
    hasWeightChanges &&
    isWeightSumValid &&
    draftGroups.map((g) => `${g.id}:${g.dropLowest}`).join() === (gradebook?.categories ?? []).map((g) => `${g.id}:${g.dropLowest}`).join();

  const previewRows = useMemo(() => {
    if (!gradebook) return [];
    return gradebook.rows.map((row) => {
      const projected = canPreview
        ? round2(
            (row.attendanceScore10 * draftWeights.attendanceWeight +
              row.assignmentScore10 * draftWeights.assignmentWeight +
              row.examScore10 * draftWeights.examWeight +
              row.progressScore10 * draftWeights.progressWeight +
              draftGroups.reduce((sum, g) => sum + (row.categoryScores?.find((s) => s.categoryId === g.id)?.score10 ?? 0) * g.weight, 0)) /
              100
          )
        : row.finalScore10;
      const delta = round2(projected - row.finalScore10);
      return { ...row, projectedFinal10: projected, delta };
    });
  }, [gradebook, draftWeights, draftGroups, canPreview]);

  const impactSummary = useMemo(() => {
    let improved = 0;
    let lowered = 0;
    let unchanged = 0;
    for (const r of previewRows) {
      if (r.delta > 0) improved += 1;
      else if (r.delta < 0) lowered += 1;
      else unchanged += 1;
    }
    return { improved, lowered, unchanged };
  }, [previewRows]);

  // Save weights mutation
  const saveWeightsMutation = useMutation({
    mutationFn: async () => {
      await api.put(`/classes/${activeClassId}/gradebook/groups`, { ...draftWeights, categories: draftGroups });
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi ? 'Đã lưu trọng số điểm' : 'Gradebook weights saved',
      });
      void queryClient.invalidateQueries({ queryKey: ['class-gradebook', activeClassId] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Không thể lưu trọng số' : 'Failed to save weights',
        description: extractErrorMessage(err),
      }),
  });

  // Export CSV handler
  async function handleExportCsv() {
    if (!activeClassId) return;
    setExportingCsv(true);
    try {
      const res = await api.get<Blob>(`/classes/${activeClassId}/gradebook/csv`, {
        responseType: 'blob',
      });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `gradebook-${activeClass?.code ?? activeClassId}.csv`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      toast({
        tone: 'success',
        title: vi ? 'Đã xuất bảng điểm CSV' : 'Gradebook CSV exported',
      });
    } catch (err) {
      toast({
        tone: 'danger',
        title: vi ? 'Xuất CSV thất bại' : 'CSV export failed',
        description: extractErrorMessage(err),
      });
    } finally {
      setExportingCsv(false);
    }
  }

  // Inline grade form validation
  const parsedFormScore = Number(formScore);
  const parsedFormMaxScore = Number(formMaxScore);
  const parsedFormWeight = Number(formWeight);
  const effectiveStudentId = editingGrade
    ? editingGrade.studentId
    : formStudentId || gradableEnrollments[0]?.studentId || '';

  const formScoreError = useMemo(() => {
    if (formScore.trim() === '' || !Number.isFinite(parsedFormScore)) {
      return vi ? 'Điểm phải là một số hợp lệ.' : 'Score must be a valid number.';
    }
    if (!Number.isFinite(parsedFormMaxScore) || parsedFormMaxScore <= 0) {
      return vi ? 'Điểm tối đa phải lớn hơn 0.' : 'Max score must be greater than 0.';
    }
    if (parsedFormScore < 0 || parsedFormScore > parsedFormMaxScore) {
      return vi
        ? `Điểm phải nằm trong khoảng 0 đến ${parsedFormMaxScore}.`
        : `Score must be between 0 and ${parsedFormMaxScore}.`;
    }
    return null;
  }, [formScore, parsedFormScore, parsedFormMaxScore, vi]);

  const formCanSubmit =
    Boolean(activeClassId) &&
    Boolean(effectiveStudentId) &&
    formTitle.trim().length > 0 &&
    !formScoreError &&
    Number.isFinite(parsedFormWeight) &&
    parsedFormWeight > 0;

  // Create / Update grade mutation
  const saveGradeMutation = useMutation({
    mutationFn: async () => {
      const payload = {
        studentId: effectiveStudentId,
        title: formTitle.trim(),
        score: parsedFormScore,
        maxScore: parsedFormMaxScore,
        weight: parsedFormWeight,
        comment: formComment.trim() || null,
      };
      if (editingGrade) {
        await api.put(`/classes/${activeClassId}/grades/${editingGrade.id}`, payload);
      } else {
        await api.post(`/classes/${activeClassId}/grades`, payload);
      }
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: editingGrade
          ? vi
            ? 'Đã cập nhật điểm thành phần'
            : 'Component grade updated'
          : vi
            ? 'Đã ghi nhận điểm thành phần'
            : 'Component grade recorded',
      });
      setEditingGrade(null);
      setFormTitle('');
      setFormScore('8');
      setFormMaxScore('10');
      setFormWeight('1');
      setFormComment('');
      void queryClient.invalidateQueries({ queryKey: ['class-progress-grades', activeClassId] });
      void queryClient.invalidateQueries({ queryKey: ['class-gradebook', activeClassId] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Không thể lưu điểm' : 'Failed to save grade',
        description: extractErrorMessage(err),
      }),
  });

  function startEditGrade(grade: ProgressGradeDto) {
    setEditingGrade(grade);
    setFormStudentId(grade.studentId);
    setFormTitle(grade.title);
    setFormScore(String(grade.score));
    setFormMaxScore(String(grade.maxScore));
    setFormWeight(String(grade.weight));
    setFormComment(grade.comment ?? '');
  }

  function cancelEditGrade() {
    setEditingGrade(null);
    setFormTitle('');
    setFormScore('8');
    setFormMaxScore('10');
    setFormWeight('1');
    setFormComment('');
  }

  // Filtered component grades
  const filteredGrades = useMemo(() => {
    const q = normalizeText(gradeSearch);
    if (!q) return grades;
    return grades.filter(
      (g) =>
        normalizeText(g.studentName).includes(q) ||
        normalizeText(g.title).includes(q) ||
        normalizeText(g.comment ?? '').includes(q)
    );
  }, [grades, gradeSearch]);

  // Batch CSV/Excel live parser
  const parsedBatchMax = Number(batchMaxScore);
  const parsedBatchWeight = Number(batchWeight);

  const parsedBatchRows = useMemo<ParsedBatchRow[]>(() => {
    if (!batchRawText.trim()) return [];

    const byEmail = new Map<string, ClassEnrollmentDetailDto>();
    const byName = new Map<string, ClassEnrollmentDetailDto>();
    const waitlistedLookup = new Set<string>();

    for (const en of enrollments) {
      const emailKey = normalizeText(en.studentEmail);
      const nameKey = normalizeText(en.studentName);
      if (en.status === 'Waitlisted') {
        waitlistedLookup.add(emailKey);
        waitlistedLookup.add(nameKey);
      } else {
        byEmail.set(emailKey, en);
        byName.set(nameKey, en);
      }
    }

    const lines = batchRawText.split(/\r?\n/);
    const rows: ParsedBatchRow[] = [];

    lines.forEach((rawLine, idx) => {
      const trimmed = rawLine.trim();
      if (!trimmed) return;

      const isTab = rawLine.includes('\t');
      const parts = isTab ? rawLine.split('\t') : rawLine.split(',');
      const rawIdentifier = (parts[0] ?? '').trim();
      const rawScore = (parts[1] ?? '').trim();
      const comment = parts.slice(2).join(isTab ? ' ' : ',').trim();

      const key = normalizeText(rawIdentifier);
      const matched = byEmail.get(key) ?? byName.get(key) ?? null;

      // Parse score (allow comma decimal if tab-separated)
      const normalizedScoreStr = isTab ? rawScore.replace(',', '.') : rawScore;
      const numericScore = normalizedScoreStr === '' ? Number.NaN : Number(normalizedScoreStr);

      let error: string | null = null;
      if (!rawIdentifier) {
        error = vi ? 'Thiếu email hoặc họ tên' : 'Missing email or full name';
      } else if (!matched) {
        if (waitlistedLookup.has(key)) {
          error = vi ? 'Học viên đang trong danh sách chờ' : 'Student is waitlisted';
        } else {
          error = vi ? 'Không tìm thấy học viên trong lớp' : 'Student not found in class';
        }
      } else if (!Number.isFinite(numericScore)) {
        error = vi ? 'Điểm không hợp lệ (NaN)' : 'Invalid score (NaN)';
      } else if (!Number.isFinite(parsedBatchMax) || parsedBatchMax <= 0) {
        error = vi ? 'Điểm tối đa phải > 0' : 'Max score must be > 0';
      } else if (numericScore < 0 || numericScore > parsedBatchMax) {
        error = vi
          ? `Điểm ngoài khoảng 0..${parsedBatchMax}`
          : `Score out of range (0..${parsedBatchMax})`;
      }

      rows.push({
        lineNumber: idx + 1,
        rawIdentifier,
        rawScore,
        comment,
        matchedStudent: matched,
        score: Number.isFinite(numericScore) ? numericScore : null,
        error,
      });
    });

    return rows;
  }, [batchRawText, enrollments, parsedBatchMax, vi]);

  const validBatchRows = useMemo(
    () => parsedBatchRows.filter((r) => !r.error && r.matchedStudent && r.score !== null),
    [parsedBatchRows]
  );
  const errorBatchCount = parsedBatchRows.length - validBatchRows.length;

  const batchImportMutation = useMutation({
    mutationFn: async () => {
      const entries = validBatchRows.map((r) => ({
        studentId: r.matchedStudent!.studentId,
        title: batchTitle.trim(),
        score: r.score!,
        maxScore: parsedBatchMax,
        weight: parsedBatchWeight,
        comment: r.comment || null,
      }));
      await api.post(`/classes/${activeClassId}/grades/batch`, { entries });
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: vi
          ? `Đã nhập ${validBatchRows.length} điểm thành phần`
          : `Imported ${validBatchRows.length} component grades`,
      });
      setBatchOpen(false);
      setBatchRawText('');
      setBatchTitle('');
      void queryClient.invalidateQueries({ queryKey: ['class-progress-grades', activeClassId] });
      void queryClient.invalidateQueries({ queryKey: ['class-gradebook', activeClassId] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: vi ? 'Nhập điểm hàng loạt thất bại' : 'Batch import failed',
        description: extractErrorMessage(err),
      }),
  });

  const canSubmitBatch =
    validBatchRows.length > 0 &&
    validBatchRows.length <= 200 &&
    batchTitle.trim().length > 0 &&
    Number.isFinite(parsedBatchMax) &&
    parsedBatchMax > 0 &&
    Number.isFinite(parsedBatchWeight) &&
    parsedBatchWeight > 0;

  return (
    <div className="space-y-6">
      {/* Page Header & Class Selector */}
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="text-ds-2xl font-bold tracking-tight text-fg">
            {vi ? 'Sổ điểm & Trọng số lớp học' : 'Class Gradebook & Weights'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {vi
              ? 'Quản lý trọng số tổng kết, nhập điểm thành phần và dán hàng loạt từ Excel/CSV.'
              : 'Configure weighted finals, record component grades, and batch-import from Excel/CSV.'}
          </p>
        </div>

        <div className="w-full sm:w-80">
          <Select
            label={vi ? 'Chọn lớp học' : 'Select class'}
            value={activeClassId}
            onValueChange={setSelectedClassId}
            placeholder={vi ? 'Chọn lớp...' : 'Choose a class...'}
            options={classes.map((c) => ({
              value: c.id,
              label: `${c.code} - ${c.name}`,
            }))}
          />
        </div>
      </div>

      {classesQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : classesQuery.isError ? (
        <ErrorState
          title={vi ? 'Không tải được danh sách lớp' : 'Failed to load classes'}
          description={extractErrorMessage(classesQuery.error)}
          onRetry={() => void classesQuery.refetch()}
          retryLabel={vi ? 'Thử lại' : 'Retry'}
        />
      ) : classes.length === 0 ? (
        <EmptyState
          icon={<Table2 className="h-6 w-6" />}
          title={vi ? 'Chưa có lớp học nào được phân công' : 'No assigned classes yet'}
          description={
            vi
              ? 'Khi quản trị viên phân công lớp cho bạn, sổ điểm sẽ hiển thị tại đây.'
              : 'Once an administrator assigns classes to you, the gradebook will appear here.'
          }
        />
      ) : (
        <Tabs
          value={activeTab}
          onValueChange={setActiveTab}
          items={[
            {
              value: 'gradebook',
              label: vi ? 'Bảng điểm & Trọng số' : 'Class Gradebook & Weights',
              icon: <Table2 className="h-4 w-4" />,
              content: gradebookQuery.isLoading ? (
                <CardSkeleton rows={5} />
              ) : gradebookQuery.isError ? (
                <ErrorState
                  title={vi ? 'Không tải được sổ điểm' : 'Failed to load gradebook'}
                  description={extractErrorMessage(gradebookQuery.error)}
                  onRetry={() => void gradebookQuery.refetch()}
                  retryLabel={vi ? 'Thử lại' : 'Retry'}
                />
              ) : !gradebook ? (
                <EmptyState
                  icon={<Table2 className="h-5 w-5" />}
                  title={vi ? 'Chưa có dữ liệu sổ điểm' : 'No gradebook data'}
                />
              ) : (
                <div className="space-y-6">
                  {/* Weights Configuration Panel */}
                  <Card className="space-y-4">
                    <CardHeader
                      title={vi ? 'Cấu hình trọng số tổng kết (%)' : 'Final Score Weights (%)'}
                      description={
                        vi
                          ? 'Tổng các trọng số phải bằng 100%. Thay đổi sẽ hiển thị xem trước tác động ngay trên bảng điểm bên dưới.'
                          : 'All weights must sum to 100%. Draft changes preview live score deltas in the table below before saving.'
                      }
                      action={
                        <Badge tone={isWeightSumValid ? 'success' : 'danger'}>
                          {vi ? 'Tổng' : 'Total'}: {weightSum}%
                        </Badge>
                      }
                    />

                    <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                      <Input
                        label={vi ? 'Chuyên cần (%)' : 'Attendance (%)'}
                        type="number"
                        min={0}
                        max={100}
                        step={1}
                        value={draftWeights.attendanceWeight}
                        onChange={(e) =>
                          setDraftWeights((prev) => ({
                            ...prev,
                            attendanceWeight: Number(e.target.value),
                          }))
                        }
                      />
                      <Input
                        label={vi ? 'Bài tập (%)' : 'Assignments (%)'}
                        type="number"
                        min={0}
                        max={100}
                        step={1}
                        value={draftWeights.assignmentWeight}
                        onChange={(e) =>
                          setDraftWeights((prev) => ({
                            ...prev,
                            assignmentWeight: Number(e.target.value),
                          }))
                        }
                      />
                      <Input
                        label={vi ? 'Bài kiểm tra (%)' : 'Exams (%)'}
                        type="number"
                        min={0}
                        max={100}
                        step={1}
                        value={draftWeights.examWeight}
                        onChange={(e) =>
                          setDraftWeights((prev) => ({
                            ...prev,
                            examWeight: Number(e.target.value),
                          }))
                        }
                      />
                      <Input
                        label={vi ? 'Điểm thành phần (%)' : 'Progress Grades (%)'}
                        type="number"
                        min={0}
                        max={100}
                        step={1}
                        value={draftWeights.progressWeight}
                        onChange={(e) =>
                          setDraftWeights((prev) => ({
                            ...prev,
                            progressWeight: Number(e.target.value),
                          }))
                        }
                      />
                    </div>

                    <GradeGroups groups={draftGroups} onChange={setDraftGroups} disabled={Boolean(gradebook.options.lockedAt)} />

                    {!isWeightSumValid && (
                      <div
                        role="alert"
                        className="flex items-center gap-2 rounded-control border border-danger/30 bg-danger-bg px-3.5 py-2.5 text-ds-xs text-danger"
                      >
                        <AlertTriangle className="h-4 w-4 shrink-0" />
                        <span>
                          {vi
                            ? `Tổng trọng số hiện tại là ${weightSum}%. Vui lòng điều chỉnh để tổng bằng đúng 100% và không có giá trị âm.`
                            : `Current total is ${weightSum}%. Adjust weights so they are non-negative and sum to exactly 100%.`}
                        </span>
                      </div>
                    )}

                    {canPreview && (
                      <div className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-info/30 bg-info-bg/60 px-3.5 py-2.5 text-ds-xs">
                        <div className="flex items-center gap-2 font-medium text-fg">
                          <SlidersHorizontal className="h-4 w-4 text-info shrink-0" />
                          <span>
                            {vi
                              ? 'Đang xem trước tác động của trọng số mới (chưa lưu):'
                              : 'Live impact preview of draft weights (unsaved):'}
                          </span>
                        </div>
                        <div className="flex flex-wrap items-center gap-2">
                          <Badge tone="success">
                            {vi ? 'Tăng' : 'Up'}: {impactSummary.improved}
                          </Badge>
                          <Badge tone="danger">
                            {vi ? 'Giảm' : 'Down'}: {impactSummary.lowered}
                          </Badge>
                          <Badge tone="neutral">
                            {vi ? 'Giữ nguyên' : 'Same'}: {impactSummary.unchanged}
                          </Badge>
                        </div>
                      </div>
                    )}

                    <div className="flex flex-wrap items-center justify-end gap-2">
                      {hasWeightChanges && (
                        <Button
                          variant="secondary"
                          size="sm"
                          leftIcon={<RotateCcw className="h-3.5 w-3.5" />}
                          onClick={() => {
                            setDraftWeights({
                              attendanceWeight: gradebook.weights.attendanceWeight,
                              assignmentWeight: gradebook.weights.assignmentWeight,
                              examWeight: gradebook.weights.examWeight,
                              progressWeight: gradebook.weights.progressWeight,
                            });
                            setDraftGroups(gradebook.categories ?? []);
                          }
                          }
                        >
                          {vi ? 'Khôi phục' : 'Reset'}
                        </Button>
                      )}
                      <Button
                        variant="accent"
                        size="sm"
                        leftIcon={<Save className="h-3.5 w-3.5" />}
                        loading={saveWeightsMutation.isPending}
                        disabled={!isWeightSumValid || !hasWeightChanges || draftGroups.some((g) => !g.name.trim()) || Boolean(gradebook.options.lockedAt)}
                        onClick={() => saveWeightsMutation.mutate()}
                      >
                        {vi ? 'Lưu trọng số' : 'Save Weights'}
                      </Button>
                    </div>
                  </Card>

                  {/* Student Weighted Summary Table */}
                  <Card padding="none" className="overflow-hidden">
                    <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-5 py-4">
                      <div>
                        <h2 className="text-ds-base font-semibold text-fg">
                          {vi ? 'Bảng điểm tổng hợp học viên' : 'Student Weighted Summary'}
                        </h2>
                        <p className="text-ds-xs text-fg-secondary">
                          {vi
                            ? `${previewRows.length} học viên · Thang điểm 10`
                            : `${previewRows.length} students · 10-point scale`}
                        </p>
                      </div>
                      <Button
                        variant="secondary"
                        size="sm"
                        leftIcon={<Download className="h-3.5 w-3.5" />}
                        loading={exportingCsv}
                        onClick={() => void handleExportCsv()}
                      >
                        {vi ? 'Xuất CSV' : 'Export CSV'}
                      </Button>
                    </div>

                    {previewRows.length === 0 ? (
                      <div className="p-6">
                        <EmptyState
                          icon={<Table2 className="h-5 w-5" />}
                          title={vi ? 'Chưa có học viên trong lớp' : 'No students enrolled in this class'}
                        />
                      </div>
                    ) : (
                      <div className="overflow-x-auto">
                        <table className="w-full text-left text-ds-sm">
                          <thead className="bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
                            <tr>
                              <th className="px-4 py-2.5">{vi ? 'Học viên' : 'Student'}</th>
                              <th className="px-4 py-2.5 text-right">
                                {vi ? 'Chuyên cần' : 'Attendance'} ({gradebook.weights.attendanceWeight}%)
                              </th>
                              <th className="px-4 py-2.5 text-right">
                                {vi ? 'Bài tập' : 'Assignment'} ({gradebook.weights.assignmentWeight}%)
                              </th>
                              <th className="px-4 py-2.5 text-right">
                                {vi ? 'Kiểm tra' : 'Exam'} ({gradebook.weights.examWeight}%)
                              </th>
                              <th className="px-4 py-2.5 text-right">
                                {vi ? 'Thành phần' : 'Progress'} ({gradebook.weights.progressWeight}%)
                              </th>
                              {(gradebook.categories ?? []).map((g) => (
                                <th key={g.id} className="px-4 py-2.5 text-right">{g.name} ({g.weight}%)</th>
                              ))}
                              <th className="px-4 py-2.5 text-right">
                                {vi ? 'Tổng kết' : 'Final'}
                              </th>
                              {canPreview && (
                                <th className="px-4 py-2.5 text-right">
                                  {vi ? 'Dự kiến (Δ)' : 'Projected (Δ)'}
                                </th>
                              )}
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-border-subtle tabular-nums">
                            {previewRows.map((row) => (
                              <tr key={row.studentId} className="hover:bg-surface/60">
                                <td className="px-4 py-2.5">
                                  <div className="font-medium text-fg">{row.studentName}</div>
                                  <div className="text-ds-xs text-fg-secondary">{row.studentEmail}</div>
                                </td>
                                <td className="px-4 py-2.5 text-right">{row.attendanceScore10.toFixed(2)}</td>
                                <td className="px-4 py-2.5 text-right">{row.assignmentScore10.toFixed(2)}</td>
                                <td className="px-4 py-2.5 text-right">{row.examScore10.toFixed(2)}</td>
                                <td className="px-4 py-2.5 text-right">{row.progressScore10.toFixed(2)}</td>
                                {(gradebook.categories ?? []).map((g) => (
                                  <td key={g.id} className="px-4 py-2.5 text-right">{(row.categoryScores?.find((s) => s.categoryId === g.id)?.score10 ?? 0).toFixed(2)}</td>
                                ))}
                                <td className="px-4 py-2.5 text-right font-semibold text-fg">
                                  {row.finalScore10.toFixed(2)}
                                </td>
                                {canPreview && (
                                  <td className="px-4 py-2.5 text-right">
                                    <div className="inline-flex items-center justify-end gap-1.5">
                                      <span className="font-semibold text-fg">
                                        {row.projectedFinal10.toFixed(2)}
                                      </span>
                                      <Badge
                                        tone={
                                          row.delta > 0
                                            ? 'success'
                                            : row.delta < 0
                                              ? 'danger'
                                              : 'neutral'
                                        }
                                      >
                                        {row.delta > 0 ? `+${row.delta.toFixed(2)}` : row.delta.toFixed(2)}
                                      </Badge>
                                    </div>
                                  </td>
                                )}
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                    )}
                  </Card>
                </div>
              ),
            },
            {
              value: 'table',
              label: t('grades.tab'),
              icon: <Pencil className="h-4 w-4" />,
              content: gradebook && !gradesQuery.isLoading && !enrollmentsQuery.isLoading ? (
                <GradeGrid key={activeClassId} classId={activeClassId} students={gradableEnrollments} grades={grades} options={gradebook.options} categories={gradebook.categories ?? []} />
              ) : (
                <CardSkeleton rows={5} />
              ),
            },
            {
              value: 'components',
              label: `${vi ? 'Điểm thành phần & Nhập nhanh' : 'Component Grades & Batch Import'} (${grades.length})`,
              icon: <ClipboardList className="h-4 w-4" />,
              content: (
                <div className="space-y-6">
                  {/* Inline Add / Edit Form */}
                  <Card className="space-y-4">
                    <CardHeader
                      title={
                        editingGrade
                          ? vi
                            ? `Chỉnh sửa điểm: ${editingGrade.studentName}`
                            : `Edit Grade: ${editingGrade.studentName}`
                          : vi
                            ? 'Nhập điểm thành phần'
                            : 'Add Component Grade'
                      }
                      description={
                        vi
                          ? 'Ghi nhận điểm kiểm tra miệng, thuyết trình, dự án hoặc bài tập trên lớp.'
                          : 'Record quiz, presentation, lab, or participation scores for enrolled students.'
                      }
                      action={
                        <Button
                          variant="accent"
                          size="sm"
                          leftIcon={<FileSpreadsheet className="h-4 w-4" />}
                          disabled={gradableEnrollments.length === 0}
                          onClick={() => setBatchOpen(true)}
                        >
                          {vi ? 'Dán từ Excel / CSV' : 'Paste from Excel / CSV'}
                        </Button>
                      }
                    />

                    {editingGrade && (
                      <div
                        role="status"
                        className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-warning/40 bg-warning-bg px-3.5 py-2.5 text-ds-xs text-warning"
                      >
                        <div className="flex items-center gap-2">
                          <ShieldAlert className="h-4 w-4 shrink-0" />
                          <span>
                            {vi
                              ? 'Lưu ý kiểm toán: Mọi chỉnh sửa đối với điểm đã nhập sẽ được ghi nhận vào nhật ký hệ thống.'
                              : 'Audit notice: Updating an existing grade is recorded in the audit trail.'}
                          </span>
                        </div>
                        <Button
                          size="sm"
                          variant="text"
                          leftIcon={<X className="h-3.5 w-3.5" />}
                          onClick={cancelEditGrade}
                        >
                          {vi ? 'Hủy sửa' : 'Cancel edit'}
                        </Button>
                      </div>
                    )}

                    {gradableEnrollments.length === 0 && !editingGrade ? (
                      <EmptyState
                        title={
                          vi
                            ? 'Chưa có học viên chính thức trong lớp để nhập điểm'
                            : 'No enrolled students available for grading'
                        }
                      />
                    ) : (
                      <form
                        onSubmit={(e: FormEvent) => {
                          e.preventDefault();
                          if (formCanSubmit) saveGradeMutation.mutate();
                        }}
                        className="space-y-4"
                      >
                        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                          <Select
                            label={vi ? 'Học viên' : 'Student'}
                            disabled={Boolean(editingGrade)}
                            value={effectiveStudentId}
                            onValueChange={setFormStudentId}
                            options={gradableEnrollments.map((en) => ({
                              value: en.studentId,
                              label: `${en.studentName} (${en.studentEmail})`,
                            }))}
                          />
                          <Input
                            label={vi ? 'Tên đầu điểm' : 'Title'}
                            required
                            placeholder={vi ? 'VD: Kiểm tra 15 phút #1' : 'e.g. Quiz 1'}
                            value={formTitle}
                            onChange={(e) => setFormTitle(e.target.value)}
                          />
                          <Input
                            label={vi ? 'Nhận xét (tùy chọn)' : 'Comment (optional)'}
                            placeholder={vi ? 'Ghi chú cho học viên...' : 'Optional feedback...'}
                            value={formComment}
                            onChange={(e) => setFormComment(e.target.value)}
                          />
                        </div>

                        <div className="grid gap-3 sm:grid-cols-3">
                          <Input
                            label={vi ? 'Điểm đạt' : 'Score'}
                            type="number"
                            step="0.25"
                            min={0}
                            max={Number.isFinite(parsedFormMaxScore) && parsedFormMaxScore > 0 ? parsedFormMaxScore : undefined}
                            value={formScore}
                            error={formScoreError ?? undefined}
                            onChange={(e) => setFormScore(e.target.value)}
                          />
                          <Input
                            label={vi ? 'Điểm tối đa' : 'Max Score'}
                            type="number"
                            step="0.5"
                            min={0.5}
                            value={formMaxScore}
                            onChange={(e) => setFormMaxScore(e.target.value)}
                          />
                          <Input
                            label={vi ? 'Hệ số' : 'Weight'}
                            type="number"
                            step="0.1"
                            min={0.1}
                            value={formWeight}
                            onChange={(e) => setFormWeight(e.target.value)}
                          />
                        </div>

                        <div className="flex items-center justify-end gap-2">
                          {editingGrade && (
                            <Button variant="secondary" size="sm" onClick={cancelEditGrade}>
                              {vi ? 'Hủy' : 'Cancel'}
                            </Button>
                          )}
                          <Button
                            type="submit"
                            variant="primary"
                            size="sm"
                            leftIcon={
                              editingGrade ? (
                                <Save className="h-3.5 w-3.5" />
                              ) : (
                                <Plus className="h-3.5 w-3.5" />
                              )
                            }
                            loading={saveGradeMutation.isPending}
                            disabled={!formCanSubmit}
                          >
                            {editingGrade
                              ? vi
                                ? 'Cập nhật điểm'
                                : 'Update Grade'
                              : vi
                                ? 'Thêm điểm'
                                : 'Add Grade'}
                          </Button>
                        </div>
                      </form>
                    )}
                  </Card>

                  {/* Component Grades Table */}
                  <Card padding="none" className="overflow-hidden">
                    <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-5 py-4">
                      <div>
                        <h2 className="text-ds-base font-semibold text-fg">
                          {vi ? 'Danh sách điểm thành phần' : 'Recorded Component Grades'}
                        </h2>
                        <p className="text-ds-xs text-fg-secondary">
                          {vi
                            ? `${filteredGrades.length} / ${grades.length} bản ghi`
                            : `${filteredGrades.length} of ${grades.length} records`}
                        </p>
                      </div>
                      <div className="w-full sm:w-64">
                        <Input
                          placeholder={vi ? 'Tìm theo tên, đầu điểm...' : 'Search student or title...'}
                          leftIcon={<Search className="h-4 w-4" />}
                          value={gradeSearch}
                          onChange={(e) => setGradeSearch(e.target.value)}
                        />
                      </div>
                    </div>

                    {gradesQuery.isLoading ? (
                      <div className="p-5">
                        <CardSkeleton rows={4} />
                      </div>
                    ) : gradesQuery.isError ? (
                      <div className="p-5">
                        <ErrorState
                          title={vi ? 'Không tải được điểm thành phần' : 'Failed to load grades'}
                          description={extractErrorMessage(gradesQuery.error)}
                          onRetry={() => void gradesQuery.refetch()}
                          retryLabel={vi ? 'Thử lại' : 'Retry'}
                        />
                      </div>
                    ) : filteredGrades.length === 0 ? (
                      <div className="p-6">
                        <EmptyState
                          icon={<ClipboardList className="h-5 w-5" />}
                          title={vi ? 'Chưa có điểm thành phần nào' : 'No component grades recorded'}
                        />
                      </div>
                    ) : (
                      <div className="overflow-x-auto">
                        <table className="w-full text-left text-ds-sm">
                          <thead className="bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
                            <tr>
                              <th className="px-4 py-2.5">{vi ? 'Học viên' : 'Student'}</th>
                              <th className="px-4 py-2.5">{vi ? 'Đầu điểm' : 'Title'}</th>
                              <th className="px-4 py-2.5 text-right">{vi ? 'Điểm' : 'Score'}</th>
                              <th className="px-4 py-2.5 text-right">{vi ? 'Hệ số' : 'Weight'}</th>
                              <th className="px-4 py-2.5">{vi ? 'Nhận xét' : 'Comment'}</th>
                              <th className="px-4 py-2.5">{vi ? 'Ngày chấm' : 'Graded At'}</th>
                              <th className="px-4 py-2.5 text-right">{vi ? 'Thao tác' : 'Action'}</th>
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-border-subtle">
                            {filteredGrades.map((g) => (
                              <tr
                                key={g.id}
                                className={
                                  editingGrade?.id === g.id
                                    ? 'bg-accent-bg/40'
                                    : 'hover:bg-surface/60'
                                }
                              >
                                <td className="px-4 py-2.5 font-medium text-fg">{g.studentName}</td>
                                <td className="px-4 py-2.5 text-fg">{g.title}</td>
                                <td className="px-4 py-2.5 text-right tabular-nums font-semibold text-fg">
                                  {g.isExempt ? t('grades.exempt') : `${g.score} / ${g.maxScore}`}
                                </td>
                                <td className="px-4 py-2.5 text-right tabular-nums text-fg-secondary">
                                  ×{g.weight}
                                </td>
                                <td className="px-4 py-2.5 text-ds-xs text-fg-secondary max-w-xs truncate">
                                  {g.comment || '-'}
                                </td>
                                <td className="px-4 py-2.5 text-ds-xs text-fg-secondary whitespace-nowrap">
                                  {new Date(g.gradedAt).toLocaleString(intlLocale)}
                                </td>
                                <td className="px-4 py-2.5 text-right">
                                  <Button
                                    size="sm"
                                    variant="secondary"
                                    leftIcon={<Pencil className="h-3.5 w-3.5" />}
                                    onClick={() => startEditGrade(g)}
                                  >
                                    {vi ? 'Sửa' : 'Edit'}
                                  </Button>
                                </td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                    )}
                  </Card>
                </div>
              ),
            },
          ]}
        />
      )}

      {/* Paste from Excel / CSV Dialog */}
      <Dialog
        open={batchOpen}
        onOpenChange={setBatchOpen}
        size="lg"
        title={vi ? 'Dán điểm hàng loạt từ Excel / CSV' : 'Paste Grades from Excel / CSV'}
        description={
          vi
            ? 'Mỗi dòng có định dạng: email_hoặc_họ_tên, điểm, nhận_xét (hỗ trợ dấu phẩy hoặc Tab từ Excel).'
            : 'One student per line: email_or_fullName, score, comment (supports comma or Tab from Excel).'
        }
        footer={
          <>
            <Button variant="secondary" onClick={() => setBatchOpen(false)}>
              {vi ? 'Hủy' : 'Cancel'}
            </Button>
            <Button
              variant="primary"
              loading={batchImportMutation.isPending}
              disabled={!canSubmitBatch}
              onClick={() => batchImportMutation.mutate()}
            >
              {vi
                ? `Nhập ${validBatchRows.length} dòng hợp lệ`
                : `Import ${validBatchRows.length} valid rows`}
            </Button>
          </>
        }
      >
        <div className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-3">
            <Input
              label={vi ? 'Tên đầu điểm chung' : 'Shared Title'}
              required
              placeholder={vi ? 'VD: Kiểm tra giữa kỳ' : 'e.g. Midterm Quiz'}
              value={batchTitle}
              onChange={(e) => setBatchTitle(e.target.value)}
            />
            <Input
              label={vi ? 'Điểm tối đa' : 'Max Score'}
              type="number"
              step="0.5"
              min={0.5}
              value={batchMaxScore}
              onChange={(e) => setBatchMaxScore(e.target.value)}
            />
            <Input
              label={vi ? 'Hệ số' : 'Weight'}
              type="number"
              step="0.1"
              min={0.1}
              value={batchWeight}
              onChange={(e) => setBatchWeight(e.target.value)}
            />
          </div>

          <Textarea
            label={vi ? 'Dữ liệu dán vào' : 'Pasted rows'}
            rows={5}
            placeholder={
              vi
                ? 'student1@example.com, 8.5, Làm bài tốt\nNguyễn Văn A\t9\tHoàn thành xuất sắc'
                : 'student1@example.com, 8.5, Good work\nJohn Doe\t9\tExcellent'
            }
            value={batchRawText}
            onChange={(e) => setBatchRawText(e.target.value)}
          />

          {parsedBatchRows.length > 0 && (
            <div className="space-y-2.5">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="text-ds-xs font-semibold text-fg">
                  {vi ? 'Xem trước kết quả phân tích' : 'Live Parse Preview'}
                </span>
                <div className="flex items-center gap-2">
                  <Badge tone="success">
                    {vi ? 'Hợp lệ' : 'Valid'}: {validBatchRows.length}
                  </Badge>
                  {errorBatchCount > 0 && (
                    <Badge tone="danger">
                      {vi ? 'Lỗi' : 'Errors'}: {errorBatchCount}
                    </Badge>
                  )}
                </div>
              </div>

              {validBatchRows.length > 200 && (
                <div
                  role="alert"
                  className="rounded-control border border-danger/30 bg-danger-bg px-3 py-2 text-ds-xs text-danger"
                >
                  {vi
                    ? 'Tối đa 200 dòng mỗi lần nhập hàng loạt.'
                    : 'A batch import cannot exceed 200 rows at once.'}
                </div>
              )}

              <div className="max-h-60 overflow-auto rounded-control border border-border">
                <table className="w-full text-left text-ds-xs">
                  <thead className="sticky top-0 bg-surface border-b border-border text-fg-secondary">
                    <tr>
                      <th className="px-3 py-2">#</th>
                      <th className="px-3 py-2">{vi ? 'Đầu vào' : 'Input'}</th>
                      <th className="px-3 py-2">{vi ? 'Học viên khớp' : 'Matched Student'}</th>
                      <th className="px-3 py-2 text-right">{vi ? 'Điểm' : 'Score'}</th>
                      <th className="px-3 py-2">{vi ? 'Trạng thái' : 'Status'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border-subtle">
                    {parsedBatchRows.map((row) => (
                      <tr
                        key={row.lineNumber}
                        className={row.error ? 'bg-danger-bg/40' : 'bg-bg'}
                      >
                        <td className="px-3 py-2 tabular-nums text-fg-secondary">{row.lineNumber}</td>
                        <td className="px-3 py-2 font-mono text-fg truncate max-w-[160px]">
                          {row.rawIdentifier || '-'}
                        </td>
                        <td className="px-3 py-2">
                          {row.matchedStudent ? (
                            <span className="font-medium text-fg">{row.matchedStudent.studentName}</span>
                          ) : (
                            <span className="text-danger">-</span>
                          )}
                        </td>
                        <td className="px-3 py-2 text-right tabular-nums">
                          {row.score !== null ? row.score : row.rawScore || '-'}
                        </td>
                        <td className="px-3 py-2">
                          {row.error ? (
                            <Badge tone="danger">{row.error}</Badge>
                          ) : (
                            <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                              {vi ? 'Hợp lệ' : 'Valid'}
                            </Badge>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </div>
      </Dialog>
    </div>
  );
}
