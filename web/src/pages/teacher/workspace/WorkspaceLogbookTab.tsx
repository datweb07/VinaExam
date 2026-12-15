import { BookMarked, Calendar, ClipboardList, NotebookPen } from 'lucide-react';
import { Badge, Card, CardSkeleton, EmptyState } from '../../../components/ui';
import type { SessionLogbookEntryDto } from './types';

interface WorkspaceLogbookTabProps {
  entries: SessionLogbookEntryDto[] | undefined;
  isLoading: boolean;
  isStaff: boolean;
  intlLocale: string;
}

export function WorkspaceLogbookTab({
  entries,
  isLoading,
  isStaff,
  intlLocale,
}: WorkspaceLogbookTabProps) {
  const isVi = intlLocale.startsWith('vi');

  if (isLoading) {
    return <CardSkeleton rows={3} />;
  }

  const visibleEntries = (entries ?? []).filter((entry) =>
    isStaff ? true : Boolean(entry.logbookId || entry.topicTaught || entry.lessonSummary || entry.homeworkAssigned),
  );

  if (visibleEntries.length === 0) {
    return (
      <EmptyState
        icon={<BookMarked className="h-5 w-5" />}
        title={isVi ? 'Chưa có nhật ký buổi học' : 'No lesson logbook entries yet'}
        description={
          isVi
            ? 'Nội dung bài học và bài tập về nhà được giáo viên chia sẻ sau mỗi buổi học sẽ hiển thị tại đây.'
            : 'Session topics, lesson summaries, and homework shared by your teacher will appear here.'
        }
      />
    );
  }

  return (
    <div className="space-y-3">
      {visibleEntries.map((entry) => {
        const start = new Date(entry.startsAt);
        const end = new Date(entry.endsAt);
        const dateLabel = start.toLocaleDateString(intlLocale, {
          weekday: 'short',
          year: 'numeric',
          month: 'short',
          day: 'numeric',
        });
        const timeLabel = `${start.toLocaleTimeString(intlLocale, {
          hour: '2-digit',
          minute: '2-digit',
        })} – ${end.toLocaleTimeString(intlLocale, {
          hour: '2-digit',
          minute: '2-digit',
        })}`;
        const topic = entry.topicTaught || entry.sessionTopicTitle;
        const statusTone =
          entry.sessionStatus === 'Completed'
            ? 'success'
            : entry.sessionStatus === 'Cancelled'
              ? 'danger'
              : 'neutral';

        return (
          <Card key={entry.classSessionId} padding="md" className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex flex-wrap items-center gap-2 text-ds-xs text-fg-secondary">
                <Calendar className="h-3.5 w-3.5" aria-hidden="true" />
                <span className="font-medium text-fg">{dateLabel}</span>
                <span>·</span>
                <span className="tabular-nums">{timeLabel}</span>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                {isStaff && (entry.presentCount > 0 || entry.absentCount > 0) && (
                  <span className="text-ds-xs text-fg-secondary tabular-nums">
                    {isVi
                      ? `Có mặt: ${entry.presentCount} · Vắng: ${entry.absentCount}`
                      : `Present: ${entry.presentCount} · Absent: ${entry.absentCount}`}
                  </span>
                )}
                <Badge tone={statusTone}>{entry.sessionStatus}</Badge>
              </div>
            </div>

            {topic && (
              <div className="flex items-start gap-2">
                <NotebookPen className="mt-0.5 h-4 w-4 shrink-0 text-primary" aria-hidden="true" />
                <div>
                  <div className="text-ds-xs font-medium text-fg-secondary">
                    {isVi ? 'Chủ đề buổi học' : 'Session topic'}
                  </div>
                  <h3 className="text-ds-base font-semibold text-fg">{topic}</h3>
                </div>
              </div>
            )}

            {entry.lessonSummary ? (
              <div className="space-y-1">
                <div className="text-ds-xs font-medium text-fg-secondary">
                  {isVi ? 'Tóm tắt nội dung' : 'Lesson summary'}
                </div>
                <p className="text-ds-sm text-fg whitespace-pre-wrap">{entry.lessonSummary}</p>
              </div>
            ) : (
              !entry.homeworkAssigned && (
                <p className="text-ds-xs italic text-fg-secondary">
                  {isVi ? 'Chưa có ghi chép cho buổi học này.' : 'No logbook notes recorded for this session yet.'}
                </p>
              )
            )}

            {entry.homeworkAssigned && (
              <div className="rounded-ds-md border border-border bg-bg-subtle p-3 space-y-1">
                <div className="flex items-center gap-1.5 text-ds-xs font-semibold text-fg">
                  <ClipboardList className="h-3.5 w-3.5 text-warning" aria-hidden="true" />
                  <span>{isVi ? 'Bài tập về nhà' : 'Homework'}</span>
                </div>
                <p className="text-ds-sm text-fg whitespace-pre-wrap">{entry.homeworkAssigned}</p>
              </div>
            )}

            {isStaff && entry.generalRemarks && (
              <div className="text-ds-xs text-fg-secondary border-t border-border pt-2">
                <span className="font-medium">{isVi ? 'Nhận xét chung (Nội bộ): ' : 'General remarks (Staff): '}</span>
                <span className="whitespace-pre-wrap">{entry.generalRemarks}</span>
              </div>
            )}
          </Card>
        );
      })}
    </div>
  );
}
