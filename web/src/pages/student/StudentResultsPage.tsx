import { useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  BarChart3,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  Download,
  Eye,
  FileText,
  GraduationCap,
  Target,
  TrendingUp,
  XCircle,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { ScoreTrendChart } from '../../components/student/ScoreTrendChart';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Chip,
  EmptyState,
  ErrorState,
  Pagination,
  Progress,
  Tabs,
  useToast,
} from '../../components/ui';
import { StudentOutcomeGoalBadge } from '../../components/student/StudentOutcomeGoalBadge';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import type {
  PagedResult,
  StudentAttemptHistoryItemDto,
  StudentAttendanceOverviewDto,
  StudentClassGradesDto,
  StudentLearningOutcomesOverviewDto,
  StudentOutcomeGoalDto,
  StudentProgressDto,
  StudentPublishedReportCardDto,
  SubjectDto,
} from '../../lib/types';

export function StudentResultsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [page, setPage] = useState(1);
  const [subjectFilter, setSubjectFilter] = useState('');
  const [downloadingCardId, setDownloadingCardId] = useState<string | null>(null);

  const subjectsQuery = useQuery({
    queryKey: ['student-results-subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
    staleTime: 300_000,
  });

  const reportCardsQuery = useQuery({
    queryKey: ['student-published-report-cards'],
    queryFn: async () => (await api.get<StudentPublishedReportCardDto[]>('/students/me/report-cards')).data,
  });

  const cloQuery = useQuery({
    queryKey: ['student-learning-outcomes'],
    queryFn: async () => (await api.get<StudentLearningOutcomesOverviewDto>('/students/me/learning-outcomes')).data,
  });

  const outcomeGoalsQuery = useQuery({
    queryKey: ['student-outcome-goals'],
    queryFn: async () => (await api.get<StudentOutcomeGoalDto[]>('/students/me/learning-outcome-goals')).data,
  });

  const goalByOutcomeId = useMemo(() => {
    const map = new Map<string, StudentOutcomeGoalDto>();
    for (const g of outcomeGoalsQuery.data ?? []) {
      map.set(g.learningOutcomeId, g);
    }
    return map;
  }, [outcomeGoalsQuery.data]);

  async function handleDownloadReportCardPdf(rc: StudentPublishedReportCardDto) {
    setDownloadingCardId(rc.id);
    try {
      const response = await api.get<Blob>(`/students/me/report-cards/${rc.id}/pdf`, {
        responseType: 'blob',
      });
      const blobUrl = URL.createObjectURL(response.data);
      try {
        const a = document.createElement('a');
        a.href = blobUrl;
        a.download = `report-card-${rc.classCode}-${rc.periodLabel}.pdf`.replace(/[^a-zA-Z0-9._-]/g, '_');
        document.body.appendChild(a);
        a.click();
        a.remove();
      } finally {
        setTimeout(() => URL.revokeObjectURL(blobUrl), 5000);
      }
    } catch (err) {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    } finally {
      setDownloadingCardId(null);
    }
  }

  const attemptsQuery = useQuery({
    queryKey: ['student-attempts-history', page, subjectFilter],
    queryFn: async () => {
      const params = new URLSearchParams({ page: String(page), pageSize: '15' });
      if (subjectFilter) params.set('subjectId', subjectFilter);
      return (await api.get<PagedResult<StudentAttemptHistoryItemDto>>(`/students/me/attempts?${params}`)).data;
    },
  });

  const progressQuery = useQuery({
    queryKey: ['student-progress', subjectFilter],
    queryFn: async () => {
      const qs = subjectFilter ? `?subjectId=${encodeURIComponent(subjectFilter)}` : '';
      return (await api.get<StudentProgressDto>(`/students/me/progress${qs}`)).data;
    },
  });

  const gradesQuery = useQuery({
    queryKey: ['student-grades'],
    queryFn: async () => (await api.get<StudentClassGradesDto[]>('/students/me/grades')).data,
  });

  const attendanceQuery = useQuery({
    queryKey: ['student-attendance'],
    queryFn: async () => (await api.get<StudentAttendanceOverviewDto>('/students/me/attendance')).data,
  });

  const subjects = subjectsQuery.data ?? [];
  const attempts = attemptsQuery.data?.items ?? [];

  const historyTab = (
    <div className="space-y-4">
      {subjects.length > 0 && (
        <div className="flex flex-wrap gap-1.5">
          <Chip
            label={t('exams.allSubjects')}
            selected={subjectFilter === ''}
            onClick={() => {
              setSubjectFilter('');
              setPage(1);
            }}
          />
          {subjects.map((sub) => (
            <Chip
              key={sub.id}
              label={sub.name}
              selected={subjectFilter === sub.id}
              onClick={() => {
                setSubjectFilter(sub.id);
                setPage(1);
              }}
            />
          ))}
        </div>
      )}

      {attemptsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(attemptsQuery.error)}
          onRetry={() => void attemptsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : attemptsQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : attempts.length === 0 ? (
        <Card>
          <EmptyState
            icon={<ClipboardCheck className="h-5 w-5" />}
            title={t('studentResults.noAttemptsTitle')}
            description={t('studentResults.noAttemptsDesc')}
            action={
              <Link to={to('/student/exams')}>
                <Button variant="secondary" size="sm">
                  {t('nav.student.exams')}
                </Button>
              </Link>
            }
          />
        </Card>
      ) : (
        <>
          <Card padding="none" className="divide-y divide-border-subtle overflow-hidden">
            {attempts.map((a) => (
              <div
                key={a.attemptId}
                className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 p-4"
              >
                <div className="min-w-0 space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge tone="info">{a.subjectName}</Badge>
                    <h3 className="text-ds-sm font-semibold text-fg truncate">{a.examTitle}</h3>
                  </div>
                  <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-ds-xs text-fg-secondary tabular-nums">
                    <span className="inline-flex items-center gap-1">
                      <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                      {new Date(a.submittedAt ?? a.startedAt).toLocaleString(intlLocale)}
                    </span>
                    <span>{t(`status.${a.status}`, { defaultValue: a.status })}</span>
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2.5 shrink-0">
                  {a.resultsVisible ? (
                    <>
                      <span className="font-mono text-ds-sm font-bold text-fg tabular-nums">
                        {a.score ?? 0}/{a.maxScore}
                        {typeof a.percentage === 'number' ? ` (${a.percentage}%)` : ''}
                      </span>
                      <Badge
                        tone={a.isPassed ? 'success' : 'danger'}
                        icon={
                          a.isPassed ? (
                            <CheckCircle2 className="h-3 w-3" />
                          ) : (
                            <XCircle className="h-3 w-3" />
                          )
                        }
                      >
                        {a.isPassed ? t('exams.result.passed') : t('exams.result.failed')}
                      </Badge>
                      <Link to={to(`/student/attempts/${a.attemptId}/result`)}>
                        <Button variant="secondary" size="sm" leftIcon={<Eye className="h-3.5 w-3.5" />}>
                          {t('studentExams.viewResult')}
                        </Button>
                      </Link>
                    </>
                  ) : (
                    <Badge tone="neutral">{t('studentExams.pendingPublication')}</Badge>
                  )}
                </div>
              </div>
            ))}
          </Card>

          {attemptsQuery.data && attemptsQuery.data.totalPages > 1 && (
            <Pagination
              page={page}
              totalPages={attemptsQuery.data.totalPages}
              onPageChange={setPage}
              previousLabel={t('common.previous')}
              nextLabel={t('common.next')}
              pageLabel={t('common.page')}
              ofLabel={t('common.of')}
            />
          )}
        </>
      )}
    </div>
  );

  const progressTab = progressQuery.isError ? (
    <ErrorState
      title={t('common.somethingWentWrong')}
      description={extractErrorMessage(progressQuery.error)}
      onRetry={() => void progressQuery.refetch()}
      retryLabel={t('common.retry')}
    />
  ) : progressQuery.isLoading ? (
    <div className="space-y-4">
      <CardSkeleton rows={4} />
      <CardSkeleton rows={4} />
    </div>
  ) : (
    <div className="space-y-6">
      <ScoreTrendChart points={progressQuery.data?.trend ?? []} />

      <div className="grid gap-6 lg:grid-cols-2">
        {/* Subject breakdown */}
        <Card>
          <CardHeader title={t('studentResults.bySubjectTitle')} />
          {(progressQuery.data?.bySubject.length ?? 0) === 0 ? (
            <p className="mt-3 text-ds-sm text-fg-secondary">{t('studentResults.noSubjectData')}</p>
          ) : (
            <div className="mt-4 space-y-3.5">
              {progressQuery.data!.bySubject.map((sub) => (
                <div key={sub.subjectId} className="space-y-1.5">
                  <div className="flex items-center justify-between gap-2 text-ds-xs">
                    <span className="font-semibold text-fg">{sub.subjectName}</span>
                    <span className="text-fg-secondary tabular-nums">
                      {t('studentResults.subjectStats', {
                        avg: sub.averagePercentage,
                        best: sub.bestPercentage,
                        count: sub.attemptCount,
                      })}
                    </span>
                  </div>
                  <Progress
                    value={sub.averagePercentage}
                    tone={sub.averagePercentage >= 70 ? 'success' : sub.averagePercentage >= 50 ? 'default' : 'danger'}
                  />
                </div>
              ))}
            </div>
          )}
        </Card>

        {/* Topic mastery (only when >= 3 questions per topic) */}
        <Card>
          <CardHeader
            title={t('studentResults.byTopicTitle')}
            description={t('studentResults.byTopicSubtitle')}
          />
          {(progressQuery.data?.byTopic.length ?? 0) === 0 ? (
            <p className="mt-3 text-ds-sm text-fg-secondary">{t('studentResults.noTopicData')}</p>
          ) : (
            <div className="mt-4 space-y-3.5">
              {progressQuery.data!.byTopic.map((topic) => (
                <div key={topic.topicId} className="space-y-1.5">
                  <div className="flex items-center justify-between gap-2 text-ds-xs">
                    <div className="min-w-0">
                      <span className="font-semibold text-fg">{topic.topicName}</span>
                      <span className="text-fg-secondary ml-1.5">· {topic.subjectName}</span>
                    </div>
                    <span className="shrink-0 font-mono tabular-nums text-fg">
                      {topic.accuracyPercent}% ({topic.correctCount}/{topic.answeredCount})
                    </span>
                  </div>
                  <Progress
                    value={topic.accuracyPercent}
                    tone={topic.accuracyPercent >= 75 ? 'success' : topic.accuracyPercent >= 50 ? 'default' : 'danger'}
                  />
                </div>
              ))}
            </div>
          )}
        </Card>
      </div>
    </div>
  );

  const gradesAndAttendanceTab = (
    <div className="space-y-6">
      {/* Weighted Class Grades */}
      <Card>
        <CardHeader
          title={t('studentResults.gradesTitle')}
          description={t('studentResults.gradesSubtitle')}
        />
        {gradesQuery.isLoading ? (
          <div className="mt-4">
            <CardSkeleton rows={3} />
          </div>
        ) : gradesQuery.isError ? (
          <ErrorState
            title={t('common.somethingWentWrong')}
            description={extractErrorMessage(gradesQuery.error)}
            onRetry={() => void gradesQuery.refetch()}
            retryLabel={t('common.retry')}
          />
        ) : (gradesQuery.data?.length ?? 0) === 0 ? (
          <div className="mt-4">
            <EmptyState
              icon={<GraduationCap className="h-5 w-5" />}
              title={t('studentResults.noGradesTitle')}
              description={t('studentResults.noGradesDesc')}
            />
          </div>
        ) : (
          <div className="mt-4 space-y-4">
            {gradesQuery.data!.map((cls) => (
              <div
                key={cls.classGroupId}
                className="rounded-card border border-border bg-surface/40 p-4 space-y-3"
              >
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <h3 className="text-ds-base font-semibold text-fg">
                      {cls.className}{' '}
                      <span className="font-mono text-ds-xs font-normal text-fg-secondary">
                        ({cls.classCode})
                      </span>
                    </h3>
                  </div>
                  <Badge tone={cls.finalScore10 >= 5 ? 'success' : 'warning'}>
                    {t('studentResults.projectedFinal', { score: cls.finalScore10 })}
                  </Badge>
                </div>

                <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 text-ds-xs tabular-nums">
                  <div className="rounded-control border border-border-subtle bg-bg p-2.5">
                    <div className="text-fg-secondary">
                      {t('studentResults.compAttendance')} ({cls.weights.attendanceWeight}%)
                    </div>
                    <div className="mt-0.5 text-ds-base font-semibold text-fg">{cls.attendanceScore10}/10</div>
                  </div>
                  <div className="rounded-control border border-border-subtle bg-bg p-2.5">
                    <div className="text-fg-secondary">
                      {t('studentResults.compAssignment')} ({cls.weights.assignmentWeight}%)
                    </div>
                    <div className="mt-0.5 text-ds-base font-semibold text-fg">{cls.assignmentScore10}/10</div>
                  </div>
                  <div className="rounded-control border border-border-subtle bg-bg p-2.5">
                    <div className="text-fg-secondary">
                      {t('studentResults.compExam')} ({cls.weights.examWeight}%)
                    </div>
                    <div className="mt-0.5 text-ds-base font-semibold text-fg">{cls.examScore10}/10</div>
                  </div>
                  <div className="rounded-control border border-border-subtle bg-bg p-2.5">
                    <div className="text-fg-secondary">
                      {t('studentResults.compProgress')} ({cls.weights.progressWeight}%)
                    </div>
                    <div className="mt-0.5 text-ds-base font-semibold text-fg">{cls.progressScore10}/10</div>
                  </div>
                  {cls.groups?.map((g) => (
                    <div key={g.name} className="rounded-control border border-border-subtle bg-bg p-2.5">
                      <div className="break-words text-fg-secondary">{g.name} ({g.weight}%)</div>
                      <div className="mt-0.5 text-ds-base font-semibold text-fg">{g.score10}/10</div>
                    </div>
                  ))}
                </div>
              </div>
            ))}
          </div>
        )}
      </Card>

      {/* Attendance by class & session history */}
      <Card>
        <CardHeader
          title={t('studentResults.attendanceTitle')}
          description={t('studentResults.attendanceSubtitle')}
        />
        {attendanceQuery.isLoading ? (
          <div className="mt-4">
            <CardSkeleton rows={3} />
          </div>
        ) : attendanceQuery.isError ? (
          <ErrorState
            title={t('common.somethingWentWrong')}
            description={extractErrorMessage(attendanceQuery.error)}
            onRetry={() => void attendanceQuery.refetch()}
            retryLabel={t('common.retry')}
          />
        ) : !attendanceQuery.data || attendanceQuery.data.totalRecorded === 0 ? (
          <div className="mt-4">
            <EmptyState
              icon={<Clock className="h-5 w-5" />}
              title={t('studentResults.noAttendanceTitle')}
              description={t('studentResults.noAttendanceDesc')}
            />
          </div>
        ) : (
          <div className="mt-4 space-y-5">
            <div className="grid gap-3 md:grid-cols-2">
              {attendanceQuery.data.byClass.map((cls) => (
                <div
                  key={cls.classGroupId}
                  className="rounded-control border border-border bg-surface/40 p-3.5 space-y-2"
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-ds-sm font-semibold text-fg">{cls.className}</span>
                    <Badge tone={cls.isLowAttendance ? 'warning' : 'success'}>
                      {cls.attendanceRatePercent ?? 0}%
                    </Badge>
                  </div>
                  <div className="flex flex-wrap gap-x-3 gap-y-1 text-ds-xs text-fg-secondary tabular-nums">
                    <span>{t('studentResults.attPresent')}: {cls.presentCount}</span>
                    <span>{t('studentResults.attLate')}: {cls.lateCount}</span>
                    <span>{t('studentResults.attExcused')}: {cls.excusedCount}</span>
                    <span className={cls.absentCount > 0 ? 'text-danger font-medium' : undefined}>
                      {t('studentResults.attAbsent')}: {cls.absentCount}
                    </span>
                  </div>
                  {cls.isLowAttendance && (
                    <div className="flex items-center gap-1.5 text-ds-xs text-warning">
                      <AlertTriangle className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                      <span>{t('studentResults.lowAttendanceWarning')}</span>
                    </div>
                  )}
                </div>
              ))}
            </div>

            <div className="overflow-x-auto">
              <table className="w-full text-left text-ds-xs">
                <thead className="border-b border-border text-fg-secondary">
                  <tr>
                    <th className="py-2 pr-3">{t('studentSchedule.dateLabel')}</th>
                    <th className="py-2 px-3">{t('lms.classLabel')}</th>
                    <th className="py-2 px-3">{t('common.status')}</th>
                    <th className="py-2 pl-3">{t('studentResults.attNote')}</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border-subtle">
                  {attendanceQuery.data.records.map((r) => (
                    <tr key={`${r.sessionId}-${r.startsAt}`}>
                      <td className="py-2 pr-3 tabular-nums text-fg-secondary">
                        {new Date(r.startsAt).toLocaleDateString(intlLocale)}
                      </td>
                      <td className="py-2 px-3 font-medium text-fg">
                        {r.className}
                        {r.topicTitle ? ` · ${r.topicTitle}` : ''}
                      </td>
                      <td className="py-2 px-3">
                        <Badge
                          tone={
                            r.status === 'Present'
                              ? 'success'
                              : r.status === 'Late' || r.status === 'Excused'
                                ? 'warning'
                                : 'danger'
                          }
                        >
                          {t(`studentResults.attStatus.${r.status}`, { defaultValue: r.status })}
                        </Badge>
                      </td>
                      <td className="py-2 pl-3 text-fg-secondary">{r.note || '-'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </Card>
    </div>
  );

  const reportCardsTab = (
    <div className="space-y-4">
      {reportCardsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(reportCardsQuery.error)}
          onRetry={() => void reportCardsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : reportCardsQuery.isLoading ? (
        <CardSkeleton rows={3} />
      ) : (reportCardsQuery.data ?? []).length === 0 ? (
        <Card>
          <EmptyState
            icon={<FileText className="h-5 w-5" />}
            title={t('studentResults.noReportCardsTitle')}
            description={t('studentResults.noReportCardsDesc')}
          />
        </Card>
      ) : (
        <div className="space-y-4">
          {(reportCardsQuery.data ?? []).map((rc) => (
            <Card key={rc.id} padding="md" className="space-y-4">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="min-w-0 space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge tone="info">{rc.className}</Badge>
                    <Badge tone="neutral">{rc.periodLabel}</Badge>
                  </div>
                  <p className="text-ds-xs text-fg-secondary tabular-nums">
                    {t('studentResults.reportCardPublishedAt', {
                      time: new Date(rc.publishedAt).toLocaleString(intlLocale),
                    })}
                  </p>
                </div>

                <div className="flex flex-wrap items-center gap-2 shrink-0">
                  <Badge tone="success">
                    {t('studentResults.reportCardFinalScore')}: {rc.finalScore10}/10
                  </Badge>
                  {rc.canDownloadPdf ? (
                    <Button
                      variant="secondary"
                      size="sm"
                      loading={downloadingCardId === rc.id}
                      leftIcon={<Download className="h-3.5 w-3.5" />}
                      onClick={() => void handleDownloadReportCardPdf(rc)}
                    >
                      {t('studentResults.downloadReportCardPdf')}
                    </Button>
                  ) : (
                    <Badge tone="neutral">{t('studentResults.pdfProOnlyHint')}</Badge>
                  )}
                </div>
              </div>

              <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-5">
                <div className="rounded-control border border-border-subtle bg-surface/40 p-2.5">
                  <div className="text-[11px] text-fg-secondary">{t('studentResults.reportCardAttendanceRate')}</div>
                  <div className="mt-0.5 text-ds-sm font-semibold text-fg tabular-nums">
                    {rc.attendanceScore10}/10 ({rc.attendanceRatePercent}%)
                  </div>
                </div>
                <div className="rounded-control border border-border-subtle bg-surface/40 p-2.5">
                  <div className="text-[11px] text-fg-secondary">{t('nav.student.assignments')}</div>
                  <div className="mt-0.5 text-ds-sm font-semibold text-fg tabular-nums">{rc.assignmentScore10}/10</div>
                </div>
                <div className="rounded-control border border-border-subtle bg-surface/40 p-2.5">
                  <div className="text-[11px] text-fg-secondary">{t('nav.student.exams')}</div>
                  <div className="mt-0.5 text-ds-sm font-semibold text-fg tabular-nums">{rc.examScore10}/10</div>
                </div>
                <div className="rounded-control border border-border-subtle bg-surface/40 p-2.5">
                  <div className="text-[11px] text-fg-secondary">{t('studentResults.tabProgress')}</div>
                  <div className="mt-0.5 text-ds-sm font-semibold text-fg tabular-nums">{rc.progressScore10}/10</div>
                </div>
                <div className="rounded-control border border-accent/30 bg-accent/5 p-2.5">
                  <div className="text-[11px] text-fg-secondary">{t('studentResults.reportCardFinalScore')}</div>
                  <div className="mt-0.5 text-ds-sm font-bold text-accent tabular-nums">{rc.finalScore10}/10</div>
                </div>
              </div>

              {rc.teacherRemark && (
                <div className="rounded-control border border-border-subtle bg-surface/50 px-3.5 py-2.5 text-ds-xs text-fg">
                  <span className="font-semibold">{t('studentResults.reportCardTeacherRemark')}: </span>
                  <span className="text-fg-secondary whitespace-pre-wrap">{rc.teacherRemark}</span>
                </div>
              )}
            </Card>
          ))}
        </div>
      )}
    </div>
  );

  const cloTab = (
    <div className="space-y-4">
      {cloQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(cloQuery.error)}
          onRetry={() => void cloQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : cloQuery.isLoading ? (
        <CardSkeleton rows={3} />
      ) : !cloQuery.data?.hasProFeature ? (
        <Card>
          <EmptyState
            icon={<Target className="h-5 w-5" />}
            title={t('studentResults.cloProOnlyTitle')}
            description={t('studentResults.cloProOnlyDesc')}
          />
        </Card>
      ) : cloQuery.data.courses.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Target className="h-5 w-5" />}
            title={t('studentResults.noCloTitle')}
            description={t('studentResults.noCloDesc')}
          />
        </Card>
      ) : (
        <div className="space-y-4">
          <p className="text-ds-xs text-fg-secondary">{t('studentResults.cloPrivacyNote')}</p>
          {cloQuery.data.courses.map((course) => (
            <Card key={course.classGroupId} padding="md" className="space-y-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div>
                  <h2 className="text-ds-base font-semibold text-fg">{course.courseName}</h2>
                  <p className="text-ds-xs text-fg-secondary">
                    {course.className} ({course.classCode})
                  </p>
                </div>
              </div>

              <div className="space-y-3">
                {course.outcomes.map((o) => {
                  const tone =
                    o.status === 'Achieved'
                      ? 'success'
                      : o.status === 'NearTarget'
                        ? 'warning'
                        : o.status === 'NeedsImprovement'
                          ? 'danger'
                          : 'neutral';
                  return (
                    <div
                      key={o.outcomeId}
                      className="rounded-control border border-border-subtle bg-surface/40 p-3 space-y-2"
                    >
                      <div className="flex flex-wrap items-start justify-between gap-2">
                        <div className="min-w-0">
                          <div className="flex flex-wrap items-center gap-2">
                            <Badge tone="neutral">{o.code}</Badge>
                            <span className="text-ds-sm font-semibold text-fg">{o.title}</span>
                          </div>
                          {o.description && (
                            <p className="mt-1 text-ds-xs text-fg-secondary">{o.description}</p>
                          )}
                        </div>
                        <div className="flex items-center gap-2 shrink-0">
                          {o.attainmentPercent !== null && o.attainmentPercent !== undefined && (
                            <span className="text-ds-sm font-semibold tabular-nums text-fg">
                              {o.attainmentPercent}%
                            </span>
                          )}
                          <Badge tone={tone}>
                            {t(`studentResults.cloStatus.${o.status}`, { defaultValue: o.status })}
                          </Badge>
                        </div>
                      </div>

                      {o.attainmentPercent !== null && o.attainmentPercent !== undefined && (
                        <Progress value={Math.min(100, Math.max(0, o.attainmentPercent))} />
                      )}

                      <StudentOutcomeGoalBadge
                        outcomeId={o.outcomeId}
                        outcomeCode={o.code}
                        outcomeTitle={o.title}
                        currentPercent={o.attainmentPercent}
                        goal={goalByOutcomeId.get(o.outcomeId)}
                      />

                      {o.evidences.length > 0 && (
                        <div className="space-y-1 pt-1">
                          <div className="text-[11px] font-medium text-fg-secondary">
                            {t('studentResults.cloEvidencesLabel', { count: o.evidenceCount })}
                          </div>
                          <div className="flex flex-wrap gap-1.5">
                            {o.evidences.map((ev, idx) => (
                              <span
                                key={`${ev.targetId}_${idx}`}
                                className="inline-flex items-center gap-1.5 rounded-control border border-border-subtle bg-bg px-2 py-0.5 text-[11px] text-fg"
                              >
                                <span className="max-w-[200px] truncate">{ev.title}</span>
                                <span className="font-semibold tabular-nums text-accent">{ev.scorePercent}%</span>
                              </span>
                            ))}
                          </div>
                        </div>
                      )}
                    </div>
                  );
                })}
              </div>
            </Card>
          ))}
        </div>
      )}
    </div>
  );

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[
            { label: t('nav.dashboard'), to: to('/student') },
            { label: t('nav.student.results') },
          ]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">
          {t('studentPortal.modules.results.title')}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {t('studentPortal.modules.results.description')}
        </p>
      </div>

      <Tabs
        items={[
          {
            value: 'history',
            label: t('studentResults.tabHistory'),
            icon: <ClipboardCheck className="h-4 w-4" />,
            content: historyTab,
          },
          {
            value: 'progress',
            label: t('studentResults.tabProgress'),
            icon: <TrendingUp className="h-4 w-4" />,
            content: progressTab,
          },
          {
            value: 'grades',
            label: t('studentResults.tabGradesAttendance'),
            icon: <BarChart3 className="h-4 w-4" />,
            content: gradesAndAttendanceTab,
          },
          {
            value: 'report-cards',
            label: t('studentResults.tabReportCards'),
            icon: <FileText className="h-4 w-4" />,
            content: reportCardsTab,
          },
          {
            value: 'clo',
            label: t('studentResults.tabClo'),
            icon: <Target className="h-4 w-4" />,
            content: cloTab,
          },
        ]}
      />
    </div>
  );
}
