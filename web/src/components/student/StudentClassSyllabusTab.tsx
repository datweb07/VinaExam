import { useQuery } from '@tanstack/react-query';
import { BookOpen, CheckCircle2, Circle, ClipboardList, ExternalLink, ListChecks } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { api, extractErrorMessage } from '../../lib/api';
import type { StudentClassLessonPlanDto } from '../../lib/types';
import { Badge, Card, CardSkeleton, EmptyState, ErrorState, Progress } from '../ui';

interface StudentClassSyllabusTabProps {
  classGroupId: string;
}

export function StudentClassSyllabusTab({ classGroupId }: StudentClassSyllabusTabProps) {
  const { t } = useTranslation();

  const syllabusQuery = useQuery({
    queryKey: ['student-class-syllabus', classGroupId],
    enabled: Boolean(classGroupId),
    queryFn: async () =>
      (await api.get<StudentClassLessonPlanDto>(`/students/me/classes/${classGroupId}/lesson-plan`)).data,
  });

  if (syllabusQuery.isLoading) {
    return <CardSkeleton rows={4} />;
  }

  if (syllabusQuery.isError) {
    return (
      <ErrorState
        title={t('common.somethingWentWrong')}
        description={extractErrorMessage(syllabusQuery.error)}
        onRetry={() => void syllabusQuery.refetch()}
        retryLabel={t('common.retry')}
      />
    );
  }

  const data = syllabusQuery.data;
  if (!data || !data.hasProFeature) {
    return (
      <Card>
        <EmptyState
          icon={<ListChecks className="h-5 w-5" />}
          title={t('studentResults.syllabusProOnlyTitle')}
          description={t('studentResults.syllabusNotSharedDesc')}
        />
      </Card>
    );
  }

  if (!data.isShared) {
    return (
      <Card>
        <EmptyState
          icon={<ListChecks className="h-5 w-5" />}
          title={t('studentResults.syllabusNotSharedTitle')}
          description={t('studentResults.syllabusNotSharedDesc')}
        />
      </Card>
    );
  }

  const sessionPct =
    data.plannedSessionsCount > 0
      ? Math.min(100, Math.round((data.taughtSessionsCount / data.plannedSessionsCount) * 100))
      : 0;
  const itemsPct =
    data.totalItems > 0 ? Math.min(100, Math.round((data.completedItems / data.totalItems) * 100)) : 0;

  return (
    <div className="space-y-4">
      <Card padding="md">
        <div className="grid gap-4 sm:grid-cols-2">
          <div className="space-y-1.5">
            <div className="flex items-center justify-between text-ds-xs font-medium text-fg">
              <span>
                {t('studentResults.syllabusProgressSessions', {
                  taught: data.taughtSessionsCount,
                  planned: data.plannedSessionsCount,
                })}
              </span>
              <span className="tabular-nums text-fg-secondary">{sessionPct}%</span>
            </div>
            <Progress value={sessionPct} />
          </div>
          <div className="space-y-1.5">
            <div className="flex items-center justify-between text-ds-xs font-medium text-fg">
              <span>
                {t('studentResults.syllabusProgressItems', {
                  done: data.completedItems,
                  total: data.totalItems,
                })}
              </span>
              <span className="tabular-nums text-fg-secondary">{itemsPct}%</span>
            </div>
            <Progress value={itemsPct} />
          </div>
        </div>
      </Card>

      {data.items.length === 0 ? (
        <Card>
          <EmptyState
            icon={<ListChecks className="h-5 w-5" />}
            title={t('studentResults.syllabusNotSharedTitle')}
          />
        </Card>
      ) : (
        <div className="space-y-2.5">
          {data.items.map((item) => (
            <Card key={item.id} padding="md" className="space-y-2">
              <div className="flex items-start gap-3">
                <div className="mt-0.5 shrink-0">
                  {item.isCompleted ? (
                    <CheckCircle2 className="h-4 w-4 text-success" aria-hidden="true" />
                  ) : (
                    <Circle className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                  )}
                </div>
                <div className="min-w-0 flex-1 space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge tone={item.isCompleted ? 'success' : 'neutral'}>
                      {t('studentResults.syllabusSessionPrefix', { num: item.sessionNumber })}
                    </Badge>
                    <h3 className="text-ds-sm font-semibold text-fg">{item.title}</h3>
                  </div>
                  {item.objectives && (
                    <p className="text-ds-xs text-fg-secondary whitespace-pre-wrap">{item.objectives}</p>
                  )}

                  {(item.linkedMaterialUrl || item.linkedAssignmentTitle) && (
                    <div className="flex flex-wrap items-center gap-3 pt-1 text-ds-xs">
                      {item.linkedMaterialUrl && item.linkedMaterialTitle && (
                        <a
                          href={item.linkedMaterialUrl}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1 text-accent hover:underline"
                        >
                          <BookOpen className="h-3.5 w-3.5" aria-hidden="true" />
                          <span>
                            {t('studentResults.syllabusLinkedMaterial')}: {item.linkedMaterialTitle}
                          </span>
                          <ExternalLink className="h-3 w-3" aria-hidden="true" />
                        </a>
                      )}
                      {item.linkedAssignmentTitle && (
                        <span className="inline-flex items-center gap-1 text-fg-secondary">
                          <ClipboardList className="h-3.5 w-3.5" aria-hidden="true" />
                          <span>
                            {t('studentResults.syllabusLinkedAssignment')}: {item.linkedAssignmentTitle}
                          </span>
                        </span>
                      )}
                    </div>
                  )}
                </div>
              </div>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
