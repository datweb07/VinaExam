import {
  AlertTriangle,
  Calendar,
  CheckCircle2,
  Clock,
  Activity,
} from 'lucide-react';
import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, EmptyState } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { cn } from '../../../lib/cn';
import type { ClassGroupDto, ExamSummaryDto } from '../../../lib/types';

interface ExamCalendarViewProps {
  exams: ExamSummaryDto[];
  classes: ClassGroupDto[];
  selectedExamId: string | null;
  onSelectExam: (examId: string) => void;
  onOpenMonitor: (examId: string) => void;
}

interface ScheduledExamItem {
  exam: ExamSummaryDto;
  startMs: number;
  endMs: number;
  dayKey: string;
  overlapsWith: string[];
}

function toDayKey(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function ExamCalendarView({
  exams,
  classes,
  selectedExamId,
  onSelectExam,
  onOpenMonitor,
}: ExamCalendarViewProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';

  const classMap = useMemo(() => {
    const map = new Map<string, ClassGroupDto>();
    for (const c of classes) {
      map.set(c.id, c);
    }
    return map;
  }, [classes]);

  const { dayGroups, unscheduled, overlappingExamCount } = useMemo(() => {
    const scheduledItems: ScheduledExamItem[] = [];
    const unscheduledItems: ExamSummaryDto[] = [];

    for (const exam of exams) {
      if (!exam.startsAt) {
        unscheduledItems.push(exam);
        continue;
      }
      const startDate = new Date(exam.startsAt);
      const startMs = startDate.getTime();
      if (Number.isNaN(startMs)) {
        unscheduledItems.push(exam);
        continue;
      }
      const fallbackEndMs = startMs + Math.max(1, exam.durationMinutes) * 60_000;
      const parsedEndMs = exam.endsAt ? new Date(exam.endsAt).getTime() : NaN;
      const endMs = !Number.isNaN(parsedEndMs) && parsedEndMs > startMs ? parsedEndMs : fallbackEndMs;

      scheduledItems.push({
        exam,
        startMs,
        endMs,
        dayKey: toDayKey(startDate),
        overlapsWith: [],
      });
    }

    scheduledItems.sort((a, b) => a.startMs - b.startMs);

    // Group by calendar day and detect overlapping windows on the same day
    const groupsMap = new Map<string, ScheduledExamItem[]>();
    for (const item of scheduledItems) {
      const list = groupsMap.get(item.dayKey) ?? [];
      list.push(item);
      groupsMap.set(item.dayKey, list);
    }

    let overlapCount = 0;
    for (const list of groupsMap.values()) {
      for (let i = 0; i < list.length; i++) {
        for (let j = i + 1; j < list.length; j++) {
          const a = list[i];
          const b = list[j];
          if (a.startMs < b.endMs && b.startMs < a.endMs) {
            a.overlapsWith.push(b.exam.title);
            b.overlapsWith.push(a.exam.title);
          }
        }
      }
      for (const item of list) {
        if (item.overlapsWith.length > 0) {
          overlapCount++;
        }
      }
    }

    const sortedGroups = Array.from(groupsMap.entries())
      .sort(([dayA], [dayB]) => dayA.localeCompare(dayB))
      .map(([dayKey, items]) => ({
        dayKey,
        dateLabel: new Date(`${dayKey}T00:00:00`).toLocaleDateString(intlLocale, {
          weekday: 'long',
          year: 'numeric',
          month: 'short',
          day: 'numeric',
        }),
        items,
        hasOverlap: items.some((i) => i.overlapsWith.length > 0),
      }));

    return {
      dayGroups: sortedGroups,
      unscheduled: unscheduledItems,
      overlappingExamCount: overlapCount,
    };
  }, [exams, intlLocale]);

  const formatTime = (ms: number) =>
    new Date(ms).toLocaleTimeString(intlLocale, { hour: '2-digit', minute: '2-digit' });

  if (dayGroups.length === 0 && unscheduled.length === 0) {
    return (
      <EmptyState
        icon={<Calendar className="h-5 w-5" />}
        title={isVi ? 'Chưa có kỳ thi nào được lên lịch' : 'No scheduled exams yet'}
      />
    );
  }

  return (
    <div className="space-y-5">
      {overlappingExamCount > 0 && (
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-card border border-warning/40 bg-warning/10 px-4 py-3 text-ds-sm text-fg"
        >
          <AlertTriangle className="h-4 w-4 shrink-0 text-warning mt-0.5" />
          <div>
            <div className="font-semibold">
              {isVi
                ? `Phát hiện ${overlappingExamCount} kỳ thi có khung giờ trùng lặp trong cùng ngày`
                : `${overlappingExamCount} scheduled exam(s) have overlapping time windows on the same day`}
            </div>
            <p className="text-ds-xs text-fg-secondary mt-0.5">
              {isVi
                ? 'Các kỳ thi trùng khung giờ được đánh dấu màu cam bên dưới để bạn dễ dàng điều chỉnh.'
                : 'Overlapping exam windows are highlighted below so you can spot potential conflicts.'}
            </p>
          </div>
        </div>
      )}

      {dayGroups.length === 0 ? (
        <Card padding="lg">
          <EmptyState
            icon={<Calendar className="h-5 w-5" />}
            title={isVi ? 'Chưa có kỳ thi nào có thời gian bắt đầu' : 'No exams with scheduled start times'}
          />
        </Card>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {dayGroups.map((group) => (
            <Card
              key={group.dayKey}
              padding="md"
              className={cn(
                'space-y-3',
                group.hasOverlap && 'border-warning/60'
              )}
            >
              <div className="flex items-center justify-between gap-2 border-b border-border-subtle pb-2.5">
                <div className="flex items-center gap-2">
                  <Calendar className="h-4 w-4 text-primary" />
                  <h3 className="text-ds-sm font-semibold text-fg capitalize">{group.dateLabel}</h3>
                </div>
                <div className="flex items-center gap-1.5">
                  {group.hasOverlap && (
                    <Badge tone="warning" icon={<AlertTriangle className="h-3 w-3" />}>
                      {isVi ? 'Trùng khung giờ' : 'Overlap'}
                    </Badge>
                  )}
                  <Badge tone="neutral">
                    {group.items.length} {isVi ? 'kỳ thi' : group.items.length === 1 ? 'exam' : 'exams'}
                  </Badge>
                </div>
              </div>

              <div className="space-y-2.5">
                {group.items.map(({ exam, startMs, endMs, overlapsWith }) => {
                  const isOverlapping = overlapsWith.length > 0;
                  const isSelected = selectedExamId === exam.id;
                  const assignedClass = exam.assignedClassGroupId
                    ? classMap.get(exam.assignedClassGroupId)
                    : undefined;

                  return (
                    <div
                      key={exam.id}
                      onClick={() => onSelectExam(exam.id)}
                      className={cn(
                        'cursor-pointer rounded-control border p-3 transition-colors space-y-2',
                        isOverlapping
                          ? 'border-warning/60 bg-warning/5 hover:bg-warning/10'
                          : 'border-border bg-surface/40 hover:bg-surface',
                        isSelected && 'ring-1 ring-primary border-primary'
                      )}
                    >
                      <div className="flex items-start justify-between gap-2">
                        <div className="min-w-0">
                          <div className="text-ds-xs font-medium text-fg-secondary">
                            {exam.subjectName}
                            {assignedClass ? ` · ${assignedClass.code}` : ''}
                          </div>
                          <div className="text-ds-sm font-semibold text-fg truncate">{exam.title}</div>
                        </div>
                        <div className="flex items-center gap-1 shrink-0">
                          <Badge
                            tone={exam.isPublished ? 'success' : 'neutral'}
                            icon={exam.isPublished ? <CheckCircle2 className="h-3 w-3" /> : undefined}
                          >
                            {exam.isPublished ? t('status.Published') : t('status.Draft')}
                          </Badge>
                        </div>
                      </div>

                      <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs text-fg-secondary">
                        <div className="flex flex-wrap items-center gap-3">
                          <span className="inline-flex items-center gap-1 font-medium text-fg tabular-nums">
                            <Clock className="h-3.5 w-3.5 text-primary" />
                            {formatTime(startMs)} – {formatTime(endMs)}
                          </span>
                          <span>
                            {exam.durationMinutes} {t('dashboard.student.minutes')}
                          </span>
                          <span>{t('dashboard.student.questionsCount', { count: exam.totalQuestions })}</span>
                        </div>
                        <Button
                          variant="text"
                          size="sm"
                          leftIcon={<Activity className="h-3.5 w-3.5" />}
                          onClick={(e) => {
                            e.stopPropagation();
                            onOpenMonitor(exam.id);
                          }}
                        >
                          {t('phase22.liveMonitor')}
                        </Button>
                      </div>

                      {isOverlapping && (
                        <div className="flex items-center gap-1.5 text-ds-xs text-warning">
                          <AlertTriangle className="h-3.5 w-3.5 shrink-0" />
                          <span className="truncate">
                            {isVi ? 'Trùng giờ với: ' : 'Overlaps with: '}
                            {overlapsWith.join(', ')}
                          </span>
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

      {unscheduled.length > 0 && (
        <Card padding="md" className="space-y-3">
          <div className="flex items-center justify-between">
            <h3 className="text-ds-sm font-semibold text-fg">
              {isVi ? 'Kỳ thi chưa đặt lịch cố định' : 'Unscheduled / Always-Open Exams'}
            </h3>
            <Badge tone="neutral">{unscheduled.length}</Badge>
          </div>
          <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
            {unscheduled.map((exam) => (
              <div
                key={exam.id}
                onClick={() => onSelectExam(exam.id)}
                className={cn(
                  'cursor-pointer rounded-control border border-border p-2.5 text-ds-xs hover:bg-surface transition-colors',
                  selectedExamId === exam.id && 'border-primary ring-1 ring-primary'
                )}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="font-semibold text-fg truncate">{exam.title}</span>
                  <Badge tone={exam.isPublished ? 'success' : 'neutral'}>
                    {exam.isPublished ? t('status.Published') : t('status.Draft')}
                  </Badge>
                </div>
                <div className="mt-1 text-fg-secondary">
                  {exam.subjectName} · {exam.durationMinutes} {t('dashboard.student.minutes')}
                </div>
              </div>
            ))}
          </div>
        </Card>
      )}
    </div>
  );
}
