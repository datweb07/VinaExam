import { useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  BookOpen,
  CheckCircle2,
  ClipboardList,
  Clock,
  ExternalLink,
  FileText,
  Megaphone,
  Pin,
  ShieldAlert,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import {
  Badge,
  Card,
  CardSkeleton,
  EmptyState,
  ErrorState,
  StatCard,
} from '../../components/ui';
import { ResourceLink } from '../../features/center/ResourceLink';
import { CourseCards } from '../../features/course/CourseCards';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { ParentLearningOverviewDto } from '../../lib/types';

type LearningTab = 'courses' | 'assignments' | 'classes' | 'announcements' | 'materials';

export function ParentLearningPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const { selectedChildId } = useParentChild();

  const [params, setParams] = useSearchParams();
  const tab = (params.get('tab') as LearningTab | null) ?? 'courses';
  const setTab = (value: LearningTab) => setParams({ tab: value }, { replace: true });
  const [classFilter, setClassFilter] = useState<string>('all');

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

  const learningQuery = useQuery({
    queryKey: ['parent', user?.id, 'learning', studentParam ?? 'all', classFilter],
    queryFn: async () =>
      (
        await api.get<ParentLearningOverviewDto>('/parents/me/learning', {
          params: {
            ...(studentParam ? { studentId: studentParam } : {}),
            ...(classFilter !== 'all' ? { classGroupId: classFilter } : {}),
          },
        })
      ).data,
    enabled: !!user?.id,
  });

  const data = learningQuery.data;
  const dateLocale = locale === 'en' ? 'en-US' : 'vi-VN';

  const uniqueClasses = Array.from(
    new Map((data?.classes ?? []).map((c) => [c.classGroupId, c])).values()
  );

  function renderAssignmentStatus(status: string, isOverdue: boolean) {
    if (status === 'Graded') return <Badge tone="success">{t('parent.learning.statusGraded')}</Badge>;
    if (status === 'Submitted') return <Badge tone="accent">{t('parent.learning.statusSubmitted')}</Badge>;
    if (status === 'Late') return <Badge tone="warning">{t('parent.learning.statusLate')}</Badge>;
    if (isOverdue) return <Badge tone="danger">{t('parent.learning.statusOverdue')}</Badge>;
    return <Badge tone="neutral">{t('parent.learning.statusNotSubmitted')}</Badge>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.learning.title')}</h1>
        <p className="mt-1 text-sm text-fg-secondary">{t('parent.learning.subtitle')}</p>
      </div>

      <ParentChildSelector allowAll />

      {learningQuery.isLoading ? (
        <CardSkeleton />
      ) : learningQuery.isError || !data ? (
        <ErrorState title={t('common.errorLoading')} onRetry={() => void learningQuery.refetch()} />
      ) : data.scheduleConsentRevoked ? (
        <Card>
          <EmptyState
            icon={<ShieldAlert className="h-10 w-10 text-warning" />}
            title={t('parent.consent.scheduleBlockedTitle')}
            description={t('parent.consent.scheduleBlockedDescription')}
          />
        </Card>
      ) : (
        <>
          {/* Progress stats */}
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <StatCard
              label={t('parent.learning.kpiTotal')}
              value={data.totalAssignments}
              icon={<ClipboardList className="h-5 w-5" />}
            />
            <StatCard
              label={t('parent.learning.kpiCompleted')}
              value={data.completedAssignments}
              icon={<CheckCircle2 className="h-5 w-5" />}
              tone="success"
            />
            <StatCard
              label={t('parent.learning.kpiUpcoming')}
              value={data.upcomingAssignments}
              icon={<Clock className="h-5 w-5" />}
            />
            <StatCard
              label={t('parent.learning.kpiOverdue')}
              value={data.overdueAssignments}
              icon={<AlertTriangle className="h-5 w-5" />}
              tone={data.overdueAssignments > 0 ? 'danger' : 'default'}
            />
          </div>

          {/* Tabs + Class filter */}
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="inline-flex flex-wrap gap-1 rounded-xl border border-border-subtle bg-surface-raised p-1">
              {(
                [
                  { id: 'courses', label: t('center.courses'), count: data.classes.length },
                  { id: 'assignments', label: t('parent.learning.tabAssignments'), count: data.assignments.length },
                  { id: 'classes', label: t('parent.learning.tabClasses'), count: data.classes.length },
                  { id: 'announcements', label: t('parent.learning.tabAnnouncements'), count: data.announcements.length },
                  { id: 'materials', label: t('parent.learning.tabMaterials'), count: data.materials.length },
                ] as const
              ).map((item) => (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => setTab(item.id)}
                  className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors ${tab === item.id
                      ? 'bg-accent-solid text-accent-solid-fg'
                      : 'text-fg-secondary hover:bg-surface-sunken'
                    }`}
                >
                  {item.label} ({item.count})
                </button>
              ))}
            </div>

            {uniqueClasses.length > 0 && (
              <select
                aria-label={t('parent.schedule.filterClass')}
                value={classFilter}
                onChange={(e) => setClassFilter(e.target.value)}
                className="h-9 rounded-lg border border-border bg-surface px-3 text-sm text-fg"
              >
                <option value="all">{t('parent.schedule.allClasses')}</option>
                {uniqueClasses.map((c) => (
                  <option key={c.classGroupId} value={c.classGroupId}>
                    {c.code} - {c.name}
                  </option>
                ))}
              </select>
            )}
          </div>

          {/* Tab content */}
          {tab === 'courses' &&
            (studentParam ? <CourseCards studentId={studentParam} /> : <Card><EmptyState icon={<BookOpen className="h-5 w-5" />} title={t('course.my.chooseChild')} /></Card>)}
          {tab === 'assignments' && (
            <Card className="space-y-3">
              {data.assignments.length === 0 ? (
                <EmptyState
                  icon={<ClipboardList className="h-10 w-10 text-fg-muted" />}
                  title={t('parent.learning.emptyAssignmentsTitle')}
                  description={t('parent.learning.emptyAssignmentsDesc')}
                />
              ) : (
                <div className="divide-y divide-border-subtle">
                  {data.assignments.map((item) => (
                    <div key={`${item.assignmentId}-${item.studentId}`} className="py-3.5 space-y-1.5">
                      <div className="flex flex-wrap items-start justify-between gap-2">
                        <div>
                          <div className="font-semibold text-fg">{item.title}</div>
                          <div className="text-xs text-fg-secondary">
                            {item.studentName} · {item.className} · {t('parent.learning.dueLabel')}:{' '}
                            {new Date(item.dueAt).toLocaleString(dateLocale, {
                              month: 'short',
                              day: 'numeric',
                              hour: '2-digit',
                              minute: '2-digit',
                            })}
                          </div>
                        </div>
                        <div className="flex items-center gap-2">
                          {renderAssignmentStatus(item.submissionStatus, item.isOverdue)}
                          {item.publishedScore !== null && item.publishedScore !== undefined && (
                            <Badge tone="success">
                              {item.publishedScore}/{item.maxScore}
                            </Badge>
                          )}
                        </div>
                      </div>
                      {item.description && (
                        <p className="text-xs text-fg-secondary line-clamp-2">{item.description}</p>
                      )}
                      {item.publishedFeedback && (
                        <div className="rounded-lg bg-surface-sunken p-2.5 text-xs text-fg">
                          <strong>{t('parent.learning.teacherFeedback')}:</strong> {item.publishedFeedback}
                        </div>
                      )}
                      {item.gradeHiddenByConsent && (
                        <div className="text-xs text-warning">{t('parent.consent.gradesHidden')}</div>
                      )}
                      {item.gradeNotYetPublished && (
                        <div className="text-xs text-fg-muted">{t('parent.learning.gradeNotPublished')}</div>
                      )}
                    </div>
                  ))}
                </div>
              )}
            </Card>
          )}

          {tab === 'classes' && (
            <div className="grid gap-4 md:grid-cols-2">
              {data.classes.length === 0 ? (
                <Card className="md:col-span-2">
                  <EmptyState
                    icon={<BookOpen className="h-10 w-10 text-fg-muted" />}
                    title={t('parent.learning.emptyClassesTitle')}
                    description={t('parent.learning.emptyClassesDesc')}
                  />
                </Card>
              ) : (
                data.classes.map((cls) => (
                  <Card key={`${cls.classGroupId}-${cls.studentId}`} className="space-y-2">
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <h3 className="font-semibold text-fg">{cls.name}</h3>
                        <p className="text-xs text-fg-secondary">
                          {cls.code} · {cls.courseName}
                        </p>
                      </div>
                      <Badge tone={cls.enrollmentStatus === 'Active' ? 'success' : 'neutral'}>
                        {cls.enrollmentStatus}
                      </Badge>
                    </div>
                    <div className="text-xs text-fg-secondary space-y-1">
                      <div>
                        {t('parent.attendance.colStudent')}: <strong className="text-fg">{cls.studentName}</strong>
                      </div>
                      <div>
                        {t('parent.attendance.colTeacher')}: <strong className="text-fg">{cls.teacherName}</strong>
                      </div>
                      <div>
                        {t('parent.learning.period')}: {cls.startDate}
                        {cls.endDate ? ` – ${cls.endDate}` : ''}
                      </div>
                    </div>
                  </Card>
                ))
              )}
            </div>
          )}

          {tab === 'announcements' && (
            <Card>
              {data.announcements.length === 0 ? (
                <EmptyState
                  icon={<Megaphone className="h-10 w-10 text-fg-muted" />}
                  title={t('parent.learning.emptyAnnouncementsTitle')}
                  description={t('parent.learning.emptyAnnouncementsDesc')}
                />
              ) : (
                <div className="divide-y divide-border-subtle">
                  {data.announcements.map((a) => (
                    <div key={a.id} className="py-3.5 space-y-1">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <div className="flex items-center gap-2">
                          {a.isPinned && <Pin className="h-3.5 w-3.5 text-accent" />}
                          <span className="font-semibold text-fg">{a.title}</span>
                          <Badge tone="neutral">{a.className}</Badge>
                        </div>
                        <span className="text-xs text-fg-muted">
                          {new Date(a.createdAt).toLocaleString(dateLocale, {
                            month: 'short',
                            day: 'numeric',
                            hour: '2-digit',
                            minute: '2-digit',
                          })}
                        </span>
                      </div>
                      <p className="text-sm text-fg-secondary whitespace-pre-wrap">{a.content}</p>
                      <div className="text-xs text-fg-muted">{a.authorName}</div>
                    </div>
                  ))}
                </div>
              )}
            </Card>
          )}

          {tab === 'materials' && (
            <Card>
              {data.materials.length === 0 ? (
                <EmptyState
                  icon={<FileText className="h-10 w-10 text-fg-muted" />}
                  title={t('parent.learning.emptyMaterialsTitle')}
                  description={t('parent.learning.emptyMaterialsDesc')}
                />
              ) : (
                <div className="divide-y divide-border-subtle">
                  {data.materials.map((m) => (
                    <div key={m.id} className="flex flex-wrap items-center justify-between gap-3 py-3">
                      <div className="space-y-0.5">
                        <div className="flex items-center gap-2">
                          <span className="font-medium text-fg">{m.title}</span>
                          <Badge tone="neutral">{m.type}</Badge>
                        </div>
                        <div className="text-xs text-fg-secondary">
                          {m.className} · {m.chapterName}
                        </div>
                        {m.description && <p className="text-xs text-fg-muted">{m.description}</p>}
                      </div>
                      <ResourceLink
                        url={m.url}
                        name={m.title}
                        className="inline-flex items-center gap-1 text-xs font-medium text-accent hover:underline"
                      >
                        {t('parent.learning.openMaterial')}
                        <ExternalLink className="h-3.5 w-3.5" />
                      </ResourceLink>
                    </div>
                  ))}
                </div>
              )}
            </Card>
          )}
        </>
      )}
    </div>
  );
}
