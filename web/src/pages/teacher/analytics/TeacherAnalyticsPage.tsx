import { useQuery } from '@tanstack/react-query';
import {
  AlertCircle,
  AlertTriangle,
  ArrowRight,
  BarChart3,
  BookOpen,
  CalendarCheck2,
  ClipboardCheck,
  Download,
  Info,
  Layers,
  Lock,
  Printer,
  Sparkles,
  TrendingUp,
  Users,
} from 'lucide-react';
import { useMemo, useState } from 'react';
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
  Select,
  StatCard,
  useToast,
  type BadgeTone,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { cn } from '../../../lib/cn';
import type { ClassGroupDto } from '../../../lib/types';

interface ScoreDistributionBucketDto {
  label: string;
  count: number;
  percent: number;
}

interface ScoreTrendPointDto {
  periodLabel: string;
  averageScore10: number;
  sampleCount: number;
}

interface AttendanceTrendPointDto {
  sessionId: string;
  startsAt: string;
  topicTitle?: string | null;
  presentCount: number;
  totalMarked: number;
  attendanceRatePercent: number;
}

interface AssignmentCompletionItemDto {
  assignmentId: string;
  title: string;
  dueAt: string;
  submittedCount: number;
  activeStudentsCount: number;
  completionRatePercent: number;
  averageScore10?: number | null;
}

type MasteryLevel = 'Strong' | 'Developing' | 'NeedsReview';

interface TopicMasteryItemDto {
  topicId: string;
  topicName: string;
  subjectName: string;
  totalAnswers: number;
  correctAnswers: number;
  masteryPercent: number;
  level: MasteryLevel;
}

interface ClassComparisonItemDto {
  classGroupId: string;
  classCode: string;
  className: string;
  activeStudents: number;
  averageScore10?: number | null;
  attendanceRatePercent?: number | null;
  assignmentCompletionPercent?: number | null;
}

type RecommendationSeverity = 'danger' | 'warning' | 'info';

interface AnalyticsRecommendationDto {
  kind: string;
  severity: RecommendationSeverity;
  title: string;
  detail: string;
  actionRoute: string;
}

interface TeacherTeachingAnalyticsDto {
  generatedAtUtc: string;
  selectedClassGroupId?: string | null;
  scopeLabel: string;
  hasProAnalytics: boolean;
  totalActiveStudents: number;
  overallAverageScore10?: number | null;
  overallAttendanceRatePercent?: number | null;
  overallAssignmentCompletionPercent?: number | null;
  scoreDistribution: ScoreDistributionBucketDto[];
  scoreTrends: ScoreTrendPointDto[];
  attendanceTrends: AttendanceTrendPointDto[];
  assignmentCompletions: AssignmentCompletionItemDto[];
  topicMastery: TopicMasteryItemDto[];
  classComparisons: ClassComparisonItemDto[];
  recommendations: AnalyticsRecommendationDto[];
}

const ALL_CLASSES_VALUE = '__all__';

function formatScore10(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—';
  return `${value.toFixed(1)} / 10`;
}

function formatPercent(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—';
  return `${Math.round(value * 10) / 10}%`;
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

function formatDateTime(iso: string, intlLocale: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return iso;
  return new Intl.DateTimeFormat(intlLocale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(date);
}

function scoreTone(score: number | null | undefined): 'default' | 'success' | 'warning' | 'danger' {
  if (score === null || score === undefined || !Number.isFinite(score)) return 'default';
  if (score >= 8) return 'success';
  if (score >= 6.5) return 'default';
  if (score >= 5) return 'warning';
  return 'danger';
}

function rateTone(rate: number | null | undefined): 'default' | 'success' | 'warning' | 'danger' {
  if (rate === null || rate === undefined || !Number.isFinite(rate)) return 'default';
  if (rate >= 85) return 'success';
  if (rate >= 70) return 'warning';
  return 'danger';
}

function progressToneFromRate(rate: number): 'success' | 'warning' | 'danger' {
  if (rate >= 80) return 'success';
  if (rate >= 60) return 'warning';
  return 'danger';
}

function masteryBadgeTone(level: MasteryLevel): BadgeTone {
  switch (level) {
    case 'Strong':
      return 'success';
    case 'Developing':
      return 'warning';
    case 'NeedsReview':
    default:
      return 'danger';
  }
}

function masteryTileClasses(level: MasteryLevel): string {
  switch (level) {
    case 'Strong':
      return 'border-success/35 bg-success-bg/60 text-fg';
    case 'Developing':
      return 'border-warning/35 bg-warning-bg/60 text-fg';
    case 'NeedsReview':
    default:
      return 'border-danger/35 bg-danger-bg/60 text-fg';
  }
}

function masteryLabel(level: MasteryLevel, vi: boolean): string {
  switch (level) {
    case 'Strong':
      return vi ? 'Vững (≥80%)' : 'Strong (≥80%)';
    case 'Developing':
      return vi ? 'Đang tiến bộ (60–79%)' : 'Developing (60–79%)';
    case 'NeedsReview':
    default:
      return vi ? 'Cần ôn tập (<60%)' : 'Needs Review (<60%)';
  }
}

function recommendationTone(severity: RecommendationSeverity): BadgeTone {
  return severity;
}

function recommendationLabel(severity: RecommendationSeverity, vi: boolean): string {
  switch (severity) {
    case 'danger':
      return vi ? 'Ưu tiên cao' : 'High priority';
    case 'warning':
      return vi ? 'Cần lưu ý' : 'Attention';
    case 'info':
    default:
      return vi ? 'Gợi ý' : 'Insight';
  }
}

function recommendationIcon(severity: RecommendationSeverity) {
  switch (severity) {
    case 'danger':
      return <AlertCircle className="h-3.5 w-3.5" aria-hidden="true" />;
    case 'warning':
      return <AlertTriangle className="h-3.5 w-3.5" aria-hidden="true" />;
    case 'info':
    default:
      return <Info className="h-3.5 w-3.5" aria-hidden="true" />;
  }
}

function distributionBarColor(index: number, total: number): string {
  if (total <= 1) return 'bg-accent-solid';
  const ratio = index / (total - 1);
  if (ratio >= 0.75) return 'bg-success';
  if (ratio >= 0.45) return 'bg-accent-solid';
  if (ratio >= 0.25) return 'bg-warning';
  return 'bg-danger';
}

export function TeacherAnalyticsPage() {
  const { locale, to } = useLocale();
  const vi = locale === 'vi';
  const intlLocale = vi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();

  const [selectedClassId, setSelectedClassId] = useState<string>(ALL_CLASSES_VALUE);
  const [exportingCsv, setExportingCsv] = useState(false);

  const classesQuery = useQuery({
    queryKey: ['teacher-analytics-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const activeClassParam = selectedClassId === ALL_CLASSES_VALUE ? undefined : selectedClassId;

  const analyticsQuery = useQuery({
    queryKey: ['teacher-teaching-analytics', activeClassParam ?? 'all'],
    queryFn: async () =>
      (
        await api.get<TeacherTeachingAnalyticsDto>('/teachers/me/analytics', {
          params: activeClassParam ? { classGroupId: activeClassParam } : undefined,
        })
      ).data,
  });

  const classes = classesQuery.data ?? [];
  const analytics = analyticsQuery.data;

  const classOptions = useMemo(
    () => [
      {
        value: ALL_CLASSES_VALUE,
        label: vi ? 'Tất cả lớp đang hoạt động' : 'All Active Classes',
      },
      ...classes.map((cls) => ({
        value: cls.id,
        label: `${cls.code} — ${cls.name}`,
      })),
    ],
    [classes, vi]
  );

  const totalDistributionSamples = useMemo(
    () => (analytics?.scoreDistribution ?? []).reduce((sum, item) => sum + item.count, 0),
    [analytics?.scoreDistribution]
  );

  const maxDistributionPercent = useMemo(
    () => Math.max(10, ...(analytics?.scoreDistribution ?? []).map((b) => b.percent)),
    [analytics?.scoreDistribution]
  );

  async function handleExportCsv() {
    setExportingCsv(true);
    try {
      const res = await api.get<Blob>('/teachers/me/analytics/csv', {
        params: activeClassParam ? { classGroupId: activeClassParam } : undefined,
        responseType: 'blob',
      });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = 'teaching-analytics.csv';
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
      toast({
        tone: 'success',
        title: vi ? 'Đã xuất báo cáo CSV' : 'Teaching analytics CSV exported',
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

  function handlePrint() {
    window.print();
  }

  return (
    <div className="space-y-6 pb-8">
      {/* Page Header & Controls */}
      <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
        <div className="min-w-0 space-y-1">
          <div className="flex flex-wrap items-center gap-2">
            <h1 className="text-ds-2xl font-semibold tracking-tight text-fg">
              {vi ? 'Phân tích giảng dạy' : 'Teaching Analytics'}
            </h1>
            {analytics?.scopeLabel && (
              <Badge tone="neutral">{analytics.scopeLabel}</Badge>
            )}
          </div>
          <p className="text-ds-sm text-fg-secondary">
            {vi
              ? 'Theo dõi phổ điểm, xu hướng chuyên cần, tiến độ bài tập và mức độ nắm vững chủ đề.'
              : 'Track score distributions, attendance trends, assignment completion, and topic mastery.'}
          </p>
          {analytics?.generatedAtUtc && (
            <p className="text-ds-xs text-fg-secondary">
              {vi ? 'Cập nhật lúc:' : 'Updated:'}{' '}
              <span className="tabular-nums">{formatDateTime(analytics.generatedAtUtc, intlLocale)}</span>
            </p>
          )}
        </div>

        <div className="flex flex-col gap-2.5 sm:flex-row sm:items-end print:hidden">
          <div className="w-full sm:w-64">
            <Select
              label={vi ? 'Phạm vi lớp học' : 'Class scope'}
              value={selectedClassId}
              onValueChange={setSelectedClassId}
              options={classOptions}
              disabled={classesQuery.isLoading}
            />
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <Button
              variant="secondary"
              size="md"
              leftIcon={<Printer className="h-4 w-4" aria-hidden="true" />}
              onClick={handlePrint}
              disabled={analyticsQuery.isLoading || !analytics}
            >
              {vi ? 'In / Xuất PDF' : 'Print / Export PDF'}
            </Button>
            <Button
              variant="accent"
              size="md"
              leftIcon={<Download className="h-4 w-4" aria-hidden="true" />}
              loading={exportingCsv}
              onClick={handleExportCsv}
              disabled={analyticsQuery.isLoading || !analytics}
            >
              {vi ? 'Xuất CSV' : 'Export CSV'}
            </Button>
          </div>
        </div>
      </div>

      {/* Loading State */}
      {analyticsQuery.isLoading && (
        <div className="space-y-6" aria-busy="true" aria-label={vi ? 'Đang tải phân tích' : 'Loading analytics'}>
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <CardSkeleton rows={2} />
            <CardSkeleton rows={2} />
            <CardSkeleton rows={2} />
            <CardSkeleton rows={2} />
          </div>
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
            <CardSkeleton rows={5} />
            <CardSkeleton rows={5} />
          </div>
        </div>
      )}

      {/* Error State */}
      {analyticsQuery.isError && (
        <ErrorState
          title={vi ? 'Không thể tải dữ liệu phân tích' : 'Failed to load teaching analytics'}
          description={extractErrorMessage(analyticsQuery.error)}
          onRetry={() => void analyticsQuery.refetch()}
          retryLabel={vi ? 'Thử lại' : 'Retry'}
        />
      )}

      {/* Main Content */}
      {!analyticsQuery.isLoading && !analyticsQuery.isError && analytics && (
        <>
          {/* KPI Strip (4 StatCards) */}
          <section aria-label={vi ? 'Chỉ số tổng quan' : 'Key performance indicators'}>
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
              <StatCard
                label={vi ? 'Học sinh đang học' : 'Active Students'}
                value={analytics.totalActiveStudents.toLocaleString(intlLocale)}
                hint={analytics.scopeLabel}
                icon={<Users className="h-4 w-4" aria-hidden="true" />}
              />
              <StatCard
                label={vi ? 'Điểm trung bình' : 'Overall Avg Score'}
                value={formatScore10(analytics.overallAverageScore10)}
                hint={vi ? 'Thang điểm 10' : 'Out of 10'}
                tone={scoreTone(analytics.overallAverageScore10)}
                icon={<TrendingUp className="h-4 w-4" aria-hidden="true" />}
              />
              <StatCard
                label={vi ? 'Tỉ lệ chuyên cần' : 'Overall Attendance Rate'}
                value={formatPercent(analytics.overallAttendanceRatePercent)}
                hint={
                  analytics.attendanceTrends.length > 0
                    ? vi
                      ? `Qua ${analytics.attendanceTrends.length} buổi đã điểm danh`
                      : `Across ${analytics.attendanceTrends.length} tracked sessions`
                    : vi
                      ? 'Chưa có dữ liệu điểm danh'
                      : 'No attendance data yet'
                }
                tone={rateTone(analytics.overallAttendanceRatePercent)}
                icon={<CalendarCheck2 className="h-4 w-4" aria-hidden="true" />}
              />
              <StatCard
                label={vi ? 'Tỉ lệ hoàn thành bài tập' : 'Assignment Completion'}
                value={formatPercent(analytics.overallAssignmentCompletionPercent)}
                hint={
                  analytics.assignmentCompletions.length > 0
                    ? vi
                      ? `Qua ${analytics.assignmentCompletions.length} bài tập đã giao`
                      : `Across ${analytics.assignmentCompletions.length} assignments`
                    : vi
                      ? 'Chưa có bài tập nào'
                      : 'No assignments yet'
                }
                tone={rateTone(analytics.overallAssignmentCompletionPercent)}
                icon={<ClipboardCheck className="h-4 w-4" aria-hidden="true" />}
              />
            </div>
          </section>

          {/* Actionable Recommendations Panel (Free) */}
          {analytics.recommendations.length > 0 && (
            <section aria-labelledby="recommendations-heading">
              <Card padding="md" className="space-y-4">
                <CardHeader
                  title={
                    <span id="recommendations-heading" className="inline-flex items-center gap-2">
                      <Sparkles className="h-4 w-4 text-accent" aria-hidden="true" />
                      {vi ? 'Khuyến nghị hành động' : 'Actionable Recommendations'}
                    </span>
                  }
                  description={
                    vi
                      ? 'Các gợi ý ưu tiên dựa trên dữ liệu lớp học hiện tại của bạn.'
                      : 'Prioritized next steps surfaced from your current teaching data.'
                  }
                  action={
                    <Badge tone="neutral">
                      {analytics.recommendations.length}{' '}
                      {vi ? 'khuyến nghị' : analytics.recommendations.length === 1 ? 'item' : 'items'}
                    </Badge>
                  }
                />

                <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                  {analytics.recommendations.map((rec, idx) => (
                    <div
                      key={`${rec.kind}-${idx}`}
                      className="flex flex-col justify-between gap-3 rounded-card border border-border bg-surface/50 p-4"
                    >
                      <div className="space-y-2">
                        <div className="flex flex-wrap items-center gap-2">
                          <Badge
                            tone={recommendationTone(rec.severity)}
                            icon={recommendationIcon(rec.severity)}
                          >
                            {recommendationLabel(rec.severity, vi)}
                          </Badge>
                        </div>
                        <h3 className="text-ds-sm font-semibold text-fg">{rec.title}</h3>
                        <p className="text-ds-sm text-fg-secondary">{rec.detail}</p>
                      </div>

                      {rec.actionRoute && (
                        <div className="pt-1 print:hidden">
                          <Link
                            to={to(rec.actionRoute)}
                            className="inline-flex h-8 items-center gap-1.5 rounded-pill border border-border bg-bg px-3.5 text-ds-xs font-medium text-fg transition-colors hover:bg-surface-hover"
                          >
                            <span>{vi ? 'Đi tới mục liên quan' : 'Open action'}</span>
                            <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                          </Link>
                        </div>
                      )}
                    </div>
                  ))}
                </div>
              </Card>
            </section>
          )}

          {/* Core Charts & Accessible Tables (2x2 grid on large screens) */}
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
            {/* 1. Score Distribution */}
            <Card padding="md" className="flex flex-col gap-4">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <BarChart3 className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {vi ? 'Phổ điểm học sinh' : 'Score Distribution'}
                  </span>
                }
                description={
                  vi
                    ? 'Phân bố điểm theo 5 nhóm thang điểm 10.'
                    : 'Distribution of graded scores across 5 buckets on a 10-point scale.'
                }
                action={
                  totalDistributionSamples > 0 ? (
                    <Badge tone="neutral">
                      {totalDistributionSamples.toLocaleString(intlLocale)}{' '}
                      {vi ? 'lượt chấm' : 'scores'}
                    </Badge>
                  ) : undefined
                }
              />

              {analytics.scoreDistribution.length === 0 || totalDistributionSamples === 0 ? (
                <EmptyState
                  icon={<BarChart3 className="h-5 w-5" aria-hidden="true" />}
                  title={vi ? 'Chưa có dữ liệu phổ điểm' : 'No score distribution data yet'}
                  description={
                    vi
                      ? 'Khi bài kiểm tra hoặc bài tập được chấm điểm, phổ điểm sẽ hiển thị tại đây.'
                      : 'Once exams or assignments are graded, score buckets will appear here.'
                  }
                  className="py-8"
                />
              ) : (
                <div className="space-y-5">
                  {/* Accessible horizontal bar chart */}
                  <div
                    role="img"
                    aria-label={
                      vi
                        ? `Biểu đồ phổ điểm gồm ${analytics.scoreDistribution.length} nhóm, tổng ${totalDistributionSamples} lượt chấm.`
                        : `Score distribution bar chart with ${analytics.scoreDistribution.length} buckets and ${totalDistributionSamples} graded scores.`
                    }
                    className="space-y-3"
                  >
                    {analytics.scoreDistribution.map((bucket, idx) => {
                      const widthPct = Math.min(
                        100,
                        Math.max(bucket.count > 0 ? 4 : 0, (bucket.percent / maxDistributionPercent) * 100)
                      );
                      return (
                        <div key={bucket.label} className="space-y-1">
                          <div className="flex items-center justify-between gap-2 text-ds-xs">
                            <span className="font-medium text-fg">{bucket.label}</span>
                            <span className="tabular-nums text-fg-secondary">
                              {bucket.count.toLocaleString(intlLocale)} ({formatPercent(bucket.percent)})
                            </span>
                          </div>
                          <div className="h-3 w-full overflow-hidden rounded-pill bg-surface-hover">
                            <div
                              className={cn(
                                'h-full rounded-pill transition-all',
                                distributionBarColor(idx, analytics.scoreDistribution.length)
                              )}
                              style={{ width: `${widthPct}%` }}
                            />
                          </div>
                        </div>
                      );
                    })}
                  </div>

                  {/* Paired accessible data table */}
                  <div className="overflow-x-auto rounded-card border border-border">
                    <table className="w-full border-collapse text-left text-ds-xs">
                      <caption className="sr-only">
                        {vi ? 'Bảng dữ liệu phổ điểm' : 'Score distribution data table'}
                      </caption>
                      <thead>
                        <tr className="border-b border-border bg-surface text-fg-secondary">
                          <th scope="col" className="px-3 py-2 font-medium">
                            {vi ? 'Nhóm điểm' : 'Score Bucket'}
                          </th>
                          <th scope="col" className="px-3 py-2 text-right font-medium">
                            {vi ? 'Số lượng' : 'Count'}
                          </th>
                          <th scope="col" className="px-3 py-2 text-right font-medium">
                            {vi ? 'Tỉ lệ' : 'Share'}
                          </th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-border-subtle">
                        {analytics.scoreDistribution.map((bucket) => (
                          <tr key={bucket.label} className="hover:bg-surface/50">
                            <th scope="row" className="px-3 py-2 font-medium text-fg">
                              {bucket.label}
                            </th>
                            <td className="px-3 py-2 text-right tabular-nums text-fg">
                              {bucket.count.toLocaleString(intlLocale)}
                            </td>
                            <td className="px-3 py-2 text-right tabular-nums text-fg-secondary">
                              {formatPercent(bucket.percent)}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>
              )}
            </Card>

            {/* 2. Score Trend Over Time */}
            <Card padding="md" className="flex flex-col gap-4">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <TrendingUp className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {vi ? 'Xu hướng điểm theo thời gian' : 'Score Trend Over Time'}
                  </span>
                }
                description={
                  vi
                    ? 'Điểm trung bình theo từng kỳ (tháng) trên thang điểm 10.'
                    : 'Monthly average score progression on a 10-point scale.'
                }
              />

              {analytics.scoreTrends.length === 0 ? (
                <EmptyState
                  icon={<TrendingUp className="h-5 w-5" aria-hidden="true" />}
                  title={vi ? 'Chưa có dữ liệu xu hướng điểm' : 'No score trends yet'}
                  description={
                    vi
                      ? 'Biểu đồ xu hướng sẽ xuất hiện khi có dữ liệu điểm theo thời gian.'
                      : 'Trend data will appear once graded results span one or more periods.'
                  }
                  className="py-8"
                />
              ) : (
                <div className="space-y-5">
                  {/* Lightweight SVG bar + sparkline visual */}
                  <ScoreTrendChart points={analytics.scoreTrends} vi={vi} />

                  {/* Paired accessible data table */}
                  <div className="overflow-x-auto rounded-card border border-border">
                    <table className="w-full border-collapse text-left text-ds-xs">
                      <caption className="sr-only">
                        {vi ? 'Bảng xu hướng điểm theo kỳ' : 'Score trend by period table'}
                      </caption>
                      <thead>
                        <tr className="border-b border-border bg-surface text-fg-secondary">
                          <th scope="col" className="px-3 py-2 font-medium">
                            {vi ? 'Kỳ' : 'Period'}
                          </th>
                          <th scope="col" className="px-3 py-2 text-right font-medium">
                            {vi ? 'Điểm TB' : 'Avg Score'}
                          </th>
                          <th scope="col" className="px-3 py-2 text-right font-medium">
                            {vi ? 'Số bài chấm' : 'Samples'}
                          </th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-border-subtle">
                        {analytics.scoreTrends.map((point) => (
                          <tr key={point.periodLabel} className="hover:bg-surface/50">
                            <th scope="row" className="px-3 py-2 font-medium text-fg">
                              {point.periodLabel}
                            </th>
                            <td className="px-3 py-2 text-right tabular-nums font-medium text-fg">
                              {formatScore10(point.averageScore10)}
                            </td>
                            <td className="px-3 py-2 text-right tabular-nums text-fg-secondary">
                              {point.sampleCount.toLocaleString(intlLocale)}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>
              )}
            </Card>

            {/* 3. Attendance Rate by Session */}
            <Card padding="md" className="flex flex-col gap-4">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <CalendarCheck2 className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {vi ? 'Tỉ lệ chuyên cần theo buổi học' : 'Attendance Rate by Session'}
                  </span>
                }
                description={
                  vi
                    ? 'Tỉ lệ có mặt trong các buổi học đã thực hiện điểm danh.'
                    : 'Presence rate across sessions with recorded attendance.'
                }
              />

              {analytics.attendanceTrends.length === 0 ? (
                <EmptyState
                  icon={<CalendarCheck2 className="h-5 w-5" aria-hidden="true" />}
                  title={vi ? 'Chưa có dữ liệu điểm danh' : 'No attendance records yet'}
                  description={
                    vi
                      ? 'Hãy điểm danh các buổi học để theo dõi xu hướng chuyên cần của lớp.'
                      : 'Record session attendance to track attendance rates over time.'
                  }
                  className="py-8"
                />
              ) : (
                <div className="space-y-5">
                  {/* Visual progress bars for recent sessions */}
                  <div className="space-y-3">
                    {analytics.attendanceTrends.slice(-6).map((session) => {
                      const sessionLabel = session.topicTitle
                        ? `${formatShortDate(session.startsAt, intlLocale)} · ${session.topicTitle}`
                        : formatShortDate(session.startsAt, intlLocale);
                      return (
                        <Progress
                          key={session.sessionId}
                          value={session.attendanceRatePercent}
                          max={100}
                          tone={progressToneFromRate(session.attendanceRatePercent)}
                          label={sessionLabel}
                        />
                      );
                    })}
                  </div>

                  {/* Paired accessible data table */}
                  <div className="overflow-x-auto rounded-card border border-border">
                    <table className="w-full border-collapse text-left text-ds-xs">
                      <caption className="sr-only">
                        {vi ? 'Bảng tỉ lệ chuyên cần theo buổi học' : 'Attendance rate by session table'}
                      </caption>
                      <thead>
                        <tr className="border-b border-border bg-surface text-fg-secondary">
                          <th scope="col" className="px-3 py-2 font-medium">
                            {vi ? 'Ngày học' : 'Session Date'}
                          </th>
                          <th scope="col" className="px-3 py-2 font-medium">
                            {vi ? 'Chủ đề' : 'Topic'}
                          </th>
                          <th scope="col" className="px-3 py-2 text-right font-medium">
                            {vi ? 'Có mặt' : 'Present'}
                          </th>
                          <th scope="col" className="px-3 py-2 text-right font-medium">
                            {vi ? 'Tỉ lệ' : 'Rate'}
                          </th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-border-subtle">
                        {analytics.attendanceTrends.map((session) => (
                          <tr key={session.sessionId} className="hover:bg-surface/50">
                            <th scope="row" className="whitespace-nowrap px-3 py-2 font-medium text-fg tabular-nums">
                              {formatShortDate(session.startsAt, intlLocale)}
                            </th>
                            <td className="px-3 py-2 text-fg-secondary">
                              {session.topicTitle || (vi ? 'Buổi học thường kỳ' : 'Regular session')}
                            </td>
                            <td className="whitespace-nowrap px-3 py-2 text-right tabular-nums text-fg">
                              {session.presentCount}/{session.totalMarked}
                            </td>
                            <td className="whitespace-nowrap px-3 py-2 text-right tabular-nums font-medium text-fg">
                              {formatPercent(session.attendanceRatePercent)}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>
              )}
            </Card>

            {/* 4. Assignment Completion Rates */}
            <Card padding="md" className="flex flex-col gap-4">
              <CardHeader
                title={
                  <span className="inline-flex items-center gap-2">
                    <ClipboardCheck className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {vi ? 'Tỉ lệ hoàn thành bài tập' : 'Assignment Completion Rates'}
                  </span>
                }
                description={
                  vi
                    ? 'Tỉ lệ nộp bài và điểm trung bình cho từng bài tập đã giao.'
                    : 'Submission progress and average score per assignment.'
                }
              />

              {analytics.assignmentCompletions.length === 0 ? (
                <EmptyState
                  icon={<ClipboardCheck className="h-5 w-5" aria-hidden="true" />}
                  title={vi ? 'Chưa có bài tập nào' : 'No assignments tracked yet'}
                  description={
                    vi
                      ? 'Giao bài tập cho lớp để theo dõi tỉ lệ nộp bài và điểm trung bình.'
                      : 'Publish assignments to monitor student completion rates and averages.'
                  }
                  className="py-8"
                />
              ) : (
                <div className="space-y-5">
                  {/* Visual progress bars */}
                  <div className="space-y-3">
                    {analytics.assignmentCompletions.slice(0, 6).map((item) => (
                      <Progress
                        key={item.assignmentId}
                        value={item.completionRatePercent}
                        max={100}
                        tone={progressToneFromRate(item.completionRatePercent)}
                        label={item.title}
                      />
                    ))}
                  </div>

                  {/* Paired accessible data table */}
                  <div className="overflow-x-auto rounded-card border border-border">
                    <table className="w-full border-collapse text-left text-ds-xs">
                      <caption className="sr-only">
                        {vi ? 'Bảng tỉ lệ hoàn thành bài tập' : 'Assignment completion rates table'}
                      </caption>
                      <thead>
                        <tr className="border-b border-border bg-surface text-fg-secondary">
                          <th scope="col" className="px-3 py-2 font-medium">
                            {vi ? 'Bài tập' : 'Assignment'}
                          </th>
                          <th scope="col" className="px-3 py-2 whitespace-nowrap font-medium">
                            {vi ? 'Hạn nộp' : 'Due Date'}
                          </th>
                          <th scope="col" className="px-3 py-2 text-right font-medium">
                            {vi ? 'Đã nộp' : 'Submitted'}
                          </th>
                          <th scope="col" className="px-3 py-2 text-right font-medium">
                            {vi ? 'Hoàn thành' : 'Completion'}
                          </th>
                          <th scope="col" className="px-3 py-2 text-right font-medium">
                            {vi ? 'Điểm TB' : 'Avg / 10'}
                          </th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-border-subtle">
                        {analytics.assignmentCompletions.map((item) => (
                          <tr key={item.assignmentId} className="hover:bg-surface/50">
                            <th scope="row" className="px-3 py-2 font-medium text-fg">
                              {item.title}
                            </th>
                            <td className="whitespace-nowrap px-3 py-2 tabular-nums text-fg-secondary">
                              {formatShortDate(item.dueAt, intlLocale)}
                            </td>
                            <td className="whitespace-nowrap px-3 py-2 text-right tabular-nums text-fg">
                              {item.submittedCount}/{item.activeStudentsCount}
                            </td>
                            <td className="whitespace-nowrap px-3 py-2 text-right tabular-nums font-medium text-fg">
                              {formatPercent(item.completionRatePercent)}
                            </td>
                            <td className="whitespace-nowrap px-3 py-2 text-right tabular-nums text-fg-secondary">
                              {formatScore10(item.averageScore10)}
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

          {/* Pro Analytics Section */}
          <section aria-labelledby="pro-analytics-heading" className="space-y-6">
            {!analytics.hasProAnalytics ? (
              <Card padding="lg" className="border-accent/30 bg-accent-bg/30">
                <div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
                  <div className="flex items-start gap-3.5">
                    <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-accent-bg text-accent border border-accent/25">
                      <Lock className="h-5 w-5" aria-hidden="true" />
                    </div>
                    <div className="space-y-1.5">
                      <div className="flex flex-wrap items-center gap-2">
                        <h2 id="pro-analytics-heading" className="text-ds-base font-semibold text-fg">
                          {vi ? 'Phân tích chuyên sâu (Gói Pro)' : 'Pro Teaching Analytics'}
                        </h2>
                        <Badge tone="accent">Pro · analytics.item_analysis</Badge>
                      </div>
                      <p className="max-w-2xl text-ds-sm text-fg-secondary">
                        {vi
                          ? 'Nâng cấp lên gói Pro (analytics.item_analysis) để mở khóa Bản đồ nhiệt mức độ nắm vững chủ đề (Topic Mastery Heatmap) và So sánh ẩn danh giữa các lớp (Anonymized Cross-Class Comparison).'
                          : 'Upgrade to the Pro plan (analytics.item_analysis) to unlock the Topic Mastery Heatmap and Anonymized Cross-Class Comparison.'}
                      </p>
                      <ul className="mt-2 grid grid-cols-1 gap-1.5 text-ds-xs text-fg-secondary sm:grid-cols-2">
                        <li className="flex items-center gap-1.5">
                          <BookOpen className="h-3.5 w-3.5 shrink-0 text-accent" aria-hidden="true" />
                          <span>
                            {vi
                              ? 'Bản đồ nhiệt mức độ nắm vững theo từng chủ đề'
                              : 'Color-coded Topic Mastery Heatmap & breakdown'}
                          </span>
                        </li>
                        <li className="flex items-center gap-1.5">
                          <Layers className="h-3.5 w-3.5 shrink-0 text-accent" aria-hidden="true" />
                          <span>
                            {vi
                              ? 'So sánh hiệu suất ẩn danh giữa các lớp (không lộ thông tin học sinh)'
                              : 'Anonymized Cross-Class Comparison with zero student PII'}
                          </span>
                        </li>
                      </ul>
                    </div>
                  </div>
                </div>
              </Card>
            ) : (
              <>
                <div className="flex flex-wrap items-center gap-2">
                  <h2 id="pro-analytics-heading" className="text-ds-lg font-semibold text-fg">
                    {vi ? 'Phân tích chuyên sâu' : 'Pro Analytics'}
                  </h2>
                  <Badge tone="accent">Pro</Badge>
                </div>

                {/* Pro 1: Topic Mastery Heatmap */}
                <Card padding="md" className="space-y-5">
                  <CardHeader
                    title={
                      <span className="inline-flex items-center gap-2">
                        <BookOpen className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                        {vi ? 'Bản đồ nhiệt mức độ nắm vững chủ đề' : 'Topic Mastery Heatmap'}
                      </span>
                    }
                    description={
                      vi
                        ? 'Tỉ lệ trả lời đúng theo từng chủ đề: Vững (≥80%), Đang tiến bộ (60–79%), Cần ôn tập (<60%).'
                        : 'Accuracy by topic: Strong (≥80%), Developing (60–79%), Needs Review (<60%).'
                    }
                  />

                  {analytics.topicMastery.length === 0 ? (
                    <EmptyState
                      icon={<BookOpen className="h-5 w-5" aria-hidden="true" />}
                      title={vi ? 'Chưa có dữ liệu nắm vững chủ đề' : 'No topic mastery data yet'}
                      description={
                        vi
                          ? 'Khi học sinh hoàn thành câu hỏi gắn chủ đề, bản đồ nhiệt sẽ tự động hiển thị.'
                          : 'Topic mastery tiles will appear once students answer topic-tagged questions.'
                      }
                      className="py-8"
                    />
                  ) : (
                    <div className="space-y-5">
                      {/* Legend */}
                      <div className="flex flex-wrap items-center gap-2 text-ds-xs">
                        <Badge tone="success">{masteryLabel('Strong', vi)}</Badge>
                        <Badge tone="warning">{masteryLabel('Developing', vi)}</Badge>
                        <Badge tone="danger">{masteryLabel('NeedsReview', vi)}</Badge>
                      </div>

                      {/* Heatmap Tiles */}
                      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
                        {analytics.topicMastery.map((topic) => (
                          <div
                            key={topic.topicId}
                            className={cn(
                              'flex flex-col justify-between gap-2.5 rounded-card border p-4',
                              masteryTileClasses(topic.level)
                            )}
                          >
                            <div className="flex items-start justify-between gap-2">
                              <div className="min-w-0">
                                <p className="text-ds-xs font-medium text-fg-secondary truncate">
                                  {topic.subjectName}
                                </p>
                                <h3 className="text-ds-sm font-semibold text-fg leading-snug">
                                  {topic.topicName}
                                </h3>
                              </div>
                              <span className="shrink-0 text-ds-base font-semibold tabular-nums text-fg">
                                {formatPercent(topic.masteryPercent)}
                              </span>
                            </div>
                            <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs">
                              <Badge tone={masteryBadgeTone(topic.level)}>
                                {masteryLabel(topic.level, vi)}
                              </Badge>
                              <span className="tabular-nums text-fg-secondary">
                                {topic.correctAnswers}/{topic.totalAnswers}{' '}
                                {vi ? 'câu đúng' : 'correct'}
                              </span>
                            </div>
                          </div>
                        ))}
                      </div>

                      {/* Accessible Topic Mastery Table */}
                      <div className="overflow-x-auto rounded-card border border-border">
                        <table className="w-full border-collapse text-left text-ds-xs">
                          <caption className="sr-only">
                            {vi ? 'Bảng chi tiết mức độ nắm vững chủ đề' : 'Topic mastery breakdown table'}
                          </caption>
                          <thead>
                            <tr className="border-b border-border bg-surface text-fg-secondary">
                              <th scope="col" className="px-3 py-2 font-medium">
                                {vi ? 'Môn học' : 'Subject'}
                              </th>
                              <th scope="col" className="px-3 py-2 font-medium">
                                {vi ? 'Chủ đề' : 'Topic'}
                              </th>
                              <th scope="col" className="px-3 py-2 text-right font-medium">
                                {vi ? 'Đúng / Tổng' : 'Correct / Total'}
                              </th>
                              <th scope="col" className="px-3 py-2 text-right font-medium">
                                {vi ? 'Mức nắm vững' : 'Mastery %'}
                              </th>
                              <th scope="col" className="px-3 py-2 font-medium">
                                {vi ? 'Đánh giá' : 'Level'}
                              </th>
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-border-subtle">
                            {analytics.topicMastery.map((topic) => (
                              <tr key={topic.topicId} className="hover:bg-surface/50">
                                <td className="px-3 py-2 text-fg-secondary">{topic.subjectName}</td>
                                <th scope="row" className="px-3 py-2 font-medium text-fg">
                                  {topic.topicName}
                                </th>
                                <td className="whitespace-nowrap px-3 py-2 text-right tabular-nums text-fg">
                                  {topic.correctAnswers}/{topic.totalAnswers}
                                </td>
                                <td className="whitespace-nowrap px-3 py-2 text-right tabular-nums font-medium text-fg">
                                  {formatPercent(topic.masteryPercent)}
                                </td>
                                <td className="px-3 py-2">
                                  <Badge tone={masteryBadgeTone(topic.level)}>
                                    {masteryLabel(topic.level, vi)}
                                  </Badge>
                                </td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                    </div>
                  )}
                </Card>

                {/* Pro 2: Anonymized Cross-Class Comparison */}
                <Card padding="md" className="space-y-4">
                  <CardHeader
                    title={
                      <span className="inline-flex items-center gap-2">
                        <Layers className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                        {vi ? 'So sánh ẩn danh giữa các lớp' : 'Anonymized Cross-Class Comparison'}
                      </span>
                    }
                    description={
                      vi
                        ? 'Tổng hợp chỉ số theo lớp, hoàn toàn ẩn danh và không hiển thị thông tin cá nhân học sinh.'
                        : 'Aggregated class-level metrics across your classes with zero student PII.'
                    }
                  />

                  {analytics.classComparisons.length === 0 ? (
                    <EmptyState
                      icon={<Layers className="h-5 w-5" aria-hidden="true" />}
                      title={vi ? 'Chưa có lớp để so sánh' : 'No classes available for comparison'}
                      description={
                        vi
                          ? 'Cần ít nhất một lớp học đang hoạt động để hiển thị bảng so sánh.'
                          : 'Active classes will appear here once data is recorded.'
                      }
                      className="py-8"
                    />
                  ) : (
                    <div className="overflow-x-auto rounded-card border border-border">
                      <table className="w-full border-collapse text-left text-ds-sm">
                        <caption className="sr-only">
                          {vi
                            ? 'Bảng so sánh chỉ số ẩn danh giữa các lớp'
                            : 'Anonymized cross-class performance comparison table'}
                        </caption>
                        <thead>
                          <tr className="border-b border-border bg-surface text-ds-xs text-fg-secondary">
                            <th scope="col" className="px-4 py-2.5 font-medium">
                              {vi ? 'Mã lớp' : 'Code'}
                            </th>
                            <th scope="col" className="px-4 py-2.5 font-medium">
                              {vi ? 'Tên lớp' : 'Class Name'}
                            </th>
                            <th scope="col" className="px-4 py-2.5 text-right font-medium">
                              {vi ? 'Sĩ số' : 'Active Students'}
                            </th>
                            <th scope="col" className="px-4 py-2.5 text-right font-medium">
                              {vi ? 'Điểm TB' : 'Avg / 10'}
                            </th>
                            <th scope="col" className="px-4 py-2.5 text-right font-medium">
                              {vi ? 'Chuyên cần' : 'Attendance %'}
                            </th>
                            <th scope="col" className="px-4 py-2.5 text-right font-medium">
                              {vi ? 'Hoàn thành BT' : 'Assignment %'}
                            </th>
                          </tr>
                        </thead>
                        <tbody className="divide-y divide-border-subtle">
                          {analytics.classComparisons.map((cls) => {
                            const isSelected = cls.classGroupId === activeClassParam;
                            return (
                              <tr
                                key={cls.classGroupId}
                                className={cn(
                                  'hover:bg-surface/50',
                                  isSelected && 'bg-accent-bg/35'
                                )}
                              >
                                <td className="whitespace-nowrap px-4 py-3 font-mono text-ds-xs font-medium text-fg">
                                  {cls.classCode}
                                </td>
                                <th scope="row" className="px-4 py-3 font-medium text-fg">
                                  <div className="flex items-center gap-2">
                                    <span>{cls.className}</span>
                                    {isSelected && (
                                      <Badge tone="accent">
                                        {vi ? 'Đang chọn' : 'Selected'}
                                      </Badge>
                                    )}
                                  </div>
                                </th>
                                <td className="whitespace-nowrap px-4 py-3 text-right tabular-nums text-fg">
                                  {cls.activeStudents.toLocaleString(intlLocale)}
                                </td>
                                <td className="whitespace-nowrap px-4 py-3 text-right tabular-nums font-medium text-fg">
                                  {formatScore10(cls.averageScore10)}
                                </td>
                                <td className="whitespace-nowrap px-4 py-3 text-right tabular-nums text-fg">
                                  {formatPercent(cls.attendanceRatePercent)}
                                </td>
                                <td className="whitespace-nowrap px-4 py-3 text-right tabular-nums text-fg">
                                  {formatPercent(cls.assignmentCompletionPercent)}
                                </td>
                              </tr>
                            );
                          })}
                        </tbody>
                      </table>
                    </div>
                  )}
                </Card>
              </>
            )}
          </section>
        </>
      )}
    </div>
  );
}

function ScoreTrendChart({ points, vi }: { points: ScoreTrendPointDto[]; vi: boolean }) {
  const width = 480;
  const height = 180;
  const padLeft = 34;
  const padRight = 16;
  const padTop = 18;
  const padBottom = 30;
  const plotWidth = width - padLeft - padRight;
  const plotHeight = height - padTop - padBottom;

  const barStep = plotWidth / Math.max(1, points.length);
  const barWidth = Math.min(34, Math.max(12, barStep * 0.48));

  const coords = points.map((pt, idx) => {
    const clamped = Math.min(10, Math.max(0, pt.averageScore10));
    const cx = padLeft + barStep * idx + barStep / 2;
    const cy = padTop + plotHeight - (clamped / 10) * plotHeight;
    return { ...pt, clamped, cx, cy };
  });

  const polylinePoints = coords.map((c) => `${c.cx},${c.cy}`).join(' ');

  return (
    <div className="w-full overflow-x-auto">
      <svg
        viewBox={`0 0 ${width} ${height}`}
        role="img"
        aria-label={
          vi
            ? `Biểu đồ xu hướng điểm trung bình qua ${points.length} kỳ.`
            : `Average score trend chart across ${points.length} periods.`
        }
        className="h-44 w-full min-w-[280px]"
      >
        {/* Horizontal reference gridlines: 0, 5, 10 */}
        {[0, 5, 10].map((tick) => {
          const y = padTop + plotHeight - (tick / 10) * plotHeight;
          return (
            <g key={tick}>
              <line
                x1={padLeft}
                y1={y}
                x2={width - padRight}
                y2={y}
                stroke="var(--border)"
                strokeDasharray={tick === 0 ? undefined : '3 3'}
                strokeWidth="1"
              />
              <text
                x={padLeft - 8}
                y={y + 3.5}
                textAnchor="end"
                fontSize="10"
                fill="var(--text-secondary)"
              >
                {tick}
              </text>
            </g>
          );
        })}

        {/* Bars */}
        {coords.map((pt) => {
          const barHeight = Math.max(2, padTop + plotHeight - pt.cy);
          return (
            <g key={pt.periodLabel}>
              <rect
                x={pt.cx - barWidth / 2}
                y={pt.cy}
                width={barWidth}
                height={barHeight}
                rx="4"
                fill="var(--accent-bg)"
                stroke="var(--accent)"
                strokeWidth="1"
              />
              <text
                x={pt.cx}
                y={Math.max(12, pt.cy - 6)}
                textAnchor="middle"
                fontSize="10"
                fontWeight="600"
                fill="var(--text)"
              >
                {pt.averageScore10.toFixed(1)}
              </text>
              <text
                x={pt.cx}
                y={height - 10}
                textAnchor="middle"
                fontSize="10"
                fill="var(--text-secondary)"
              >
                {pt.periodLabel}
              </text>
            </g>
          );
        })}

        {/* Connecting trend line */}
        {coords.length > 1 && (
          <polyline
            fill="none"
            stroke="var(--accent)"
            strokeWidth="2"
            strokeLinecap="round"
            strokeLinejoin="round"
            points={polylinePoints}
          />
        )}

        {/* Data point dots */}
        {coords.map((pt) => (
          <circle
            key={`dot-${pt.periodLabel}`}
            cx={pt.cx}
            cy={pt.cy}
            r="3.5"
            fill="var(--accent-solid)"
            stroke="var(--bg)"
            strokeWidth="1.5"
          />
        ))}
      </svg>
    </div>
  );
}
