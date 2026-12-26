import { useQuery } from '@tanstack/react-query';
import { CalendarPlus, Edit3, Users, XCircle } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Progress, type BadgeTone } from '../../../components/ui';
import { useTerms } from '../../../features/center/Terms';
import { api } from '../../../lib/api';
import type { ClassGroupDto, ClassSessionProgressDto } from '../../../lib/types';

function classStatusTone(status: string, isActive: boolean): BadgeTone {
  if (status === 'Cancelled' || !isActive) return 'danger';
  if (status === 'Completed') return 'info';
  return 'success';
}

interface ClassCardProps {
  cls: ClassGroupDto;
  onEdit: (cls: ClassGroupDto) => void;
  onCancel: (cls: ClassGroupDto) => void;
  onCreateMakeup: (cls: ClassGroupDto) => void;
  onManageClass?: (cls: ClassGroupDto) => void;
}

export function ClassCard({ cls, onEdit, onCancel, onCreateMakeup, onManageClass }: ClassCardProps) {
  const { t } = useTranslation();

  const progressQuery = useQuery({
    queryKey: ['class-session-progress', cls.id],
    queryFn: async () => (await api.get<ClassSessionProgressDto>(`/classes/${cls.id}/session-progress`)).data,
    staleTime: 60_000,
  });

  const term = useTerms().data?.find((x) => x.id === cls.academicTermId);
  const progress = progressQuery.data;
  const status = progress?.status ?? (cls.isActive ? 'Active' : 'Cancelled');
  const planned = progress?.plannedTotalSessions ?? 0;
  const taughtOrScheduled = progress
    ? Math.max(0, planned - progress.remainingSessions)
    : 0;
  const completedCount = progress?.completedCount ?? 0;
  const percent = planned > 0 ? Math.min(100, Math.round((taughtOrScheduled / planned) * 100)) : 0;
  const isCancelled = status === 'Cancelled' || !cls.isActive;

  return (
    <Card padding="md" className="flex flex-col justify-between gap-3">
      <div className="space-y-3">
        <div className="flex items-start justify-between gap-2">
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-1.5">
              <span className="font-mono text-ds-xs text-fg-secondary">{cls.code}</span>
              <Badge tone={classStatusTone(status, cls.isActive)}>
                {t(`lms.classStatus.${status}`, { defaultValue: status })}
              </Badge>
              {term && <Badge tone="neutral">{term.name} · {term.schoolYear}</Badge>}
            </div>
            <h3 className="mt-1 text-ds-base font-semibold text-fg truncate">{cls.name}</h3>
            <p className="text-ds-xs text-fg-secondary truncate">{cls.courseName}</p>
          </div>
          <Badge tone={cls.activeStudentCount >= cls.maxStudents ? 'warning' : 'success'}>
            {t('lms.studentsEnrolled', {
              active: cls.activeStudentCount,
              max: cls.maxStudents,
            })}
          </Badge>
        </div>

        {/* Session progress bar */}
        {progress && (
          <div className="space-y-1.5 rounded-control bg-surface/60 p-2.5 border border-border-subtle">
            <div className="flex items-center justify-between text-ds-xs">
              <span className="font-medium text-fg">
                {t('lms.ops.sessionProgressLabel')}
              </span>
              <span className="tabular-nums text-fg-secondary">
                {t('lms.ops.sessionProgressSummary', {
                  done: taughtOrScheduled,
                  planned: progress.plannedTotalSessions,
                  remaining: progress.remainingSessions,
                })}
              </span>
            </div>
            <Progress value={percent} />
            <div className="flex flex-wrap gap-x-3 gap-y-1 text-[11px] text-fg-secondary tabular-nums">
              <span>{t('lms.ops.completedShort', { count: completedCount })}</span>
              <span>{t('lms.ops.scheduledShort', { count: progress.scheduledCount })}</span>
              {progress.makeupCount > 0 && (
                <span>{t('lms.ops.makeupShort', { count: progress.makeupCount })}</span>
              )}
              {progress.cancelledCount > 0 && (
                <span className="text-danger">{t('lms.ops.cancelledShort', { count: progress.cancelledCount })}</span>
              )}
            </div>
          </div>
        )}

        <div className="flex flex-wrap justify-between gap-2 pt-2 border-t border-border-subtle text-ds-xs text-fg-secondary">
          <span>
            {t('lms.teacherLabel')}: <strong className="text-fg">{cls.teacherName}</strong>
          </span>
          <span>
            {t('lms.startDate')}: {cls.startDate}
            {cls.endDate ? ` - ${cls.endDate}` : ''}
          </span>
        </div>
      </div>

      {/* Actions */}
      <div className="flex flex-wrap items-center gap-1.5 pt-2 border-t border-border-subtle">
        <Button
          size="sm"
          variant="secondary"
          leftIcon={<Edit3 className="h-3.5 w-3.5" />}
          onClick={() => onEdit(cls)}
        >
          {t('common.edit')}
        </Button>
        {!isCancelled && (
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<CalendarPlus className="h-3.5 w-3.5" />}
            onClick={() => onCreateMakeup(cls)}
          >
            {t('lms.ops.createMakeup')}
          </Button>
        )}
        {onManageClass && (
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<Users className="h-3.5 w-3.5" />}
            onClick={() => onManageClass(cls)}
          >
            {t('lms.ops.rosterAndContact')}
          </Button>
        )}
        {!isCancelled && (
          <Button
            size="sm"
            variant="text"
            className="ml-auto text-danger hover:bg-danger-bg"
            leftIcon={<XCircle className="h-3.5 w-3.5" />}
            onClick={() => onCancel(cls)}
          >
            {t('lms.ops.cancelClass')}
          </Button>
        )}
      </div>
    </Card>
  );
}
