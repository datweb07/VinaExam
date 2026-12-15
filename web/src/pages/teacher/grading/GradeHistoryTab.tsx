import { useQuery } from '@tanstack/react-query';
import { ArrowRight, CheckCircle2, Clock, History, Search, ShieldCheck, User } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Card,
  CardSkeleton,
  Chip,
  EmptyState,
  ErrorState,
  Input,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { GradeChangeLogDto } from './types';

function formatTargetType(targetType: string, isVi: boolean): string {
  const normalized = targetType.trim().toLowerCase();
  if (normalized === 'examanswer' || normalized === 'essayanswer' || normalized === 'answer') {
    return isVi ? 'Bài tự luận' : 'Essay Answer';
  }
  if (normalized === 'examattempt' || normalized === 'attempt') {
    return isVi ? 'Bài thi' : 'Exam Attempt';
  }
  if (normalized === 'assignmentsubmission' || normalized === 'assignment') {
    return isVi ? 'Bài tập' : 'Assignment';
  }
  if (normalized === 'gradeappeal' || normalized === 'appeal') {
    return isVi ? 'Phúc khảo' : 'Grade Appeal';
  }
  return targetType;
}

export function GradeHistoryTab() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';

  const [search, setSearch] = useState('');
  const [selectedType, setSelectedType] = useState<string>('all');

  const historyQuery = useQuery({
    queryKey: ['grade-history'],
    queryFn: async () => (await api.get<GradeChangeLogDto[]>('/teachers/me/grade-history')).data,
  });

  const targetTypes = useMemo(() => {
    const types = new Set<string>();
    for (const row of historyQuery.data ?? []) {
      if (row.targetType) types.add(row.targetType);
    }
    return Array.from(types).sort();
  }, [historyQuery.data]);

  const filteredLogs = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (historyQuery.data ?? []).filter((row) => {
      if (selectedType !== 'all' && row.targetType !== selectedType) return false;
      if (!term) return true;
      return (
        row.studentName.toLowerCase().includes(term) ||
        row.changedByName.toLowerCase().includes(term) ||
        row.targetType.toLowerCase().includes(term) ||
        (row.reason ?? '').toLowerCase().includes(term)
      );
    });
  }, [historyQuery.data, search, selectedType]);

  if (historyQuery.isError) {
    return (
      <ErrorState
        title={t('common.somethingWentWrong')}
        description={extractErrorMessage(historyQuery.error)}
        onRetry={() => void historyQuery.refetch()}
      />
    );
  }

  if (historyQuery.isLoading) {
    return <CardSkeleton rows={5} />;
  }

  const allLogs = historyQuery.data ?? [];
  if (allLogs.length === 0) {
    return (
      <EmptyState
        icon={<History className="h-5 w-5" />}
        title={isVi ? 'Chưa có lịch sử chỉnh sửa điểm' : 'No grade change history yet'}
        description={
          isVi
            ? 'Mọi thao tác chấm điểm hoặc điều chỉnh điểm số sẽ được ghi nhận bất biến tại đây.'
            : 'All manual grading and score adjustments are recorded immutably here.'
        }
      />
    );
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div className="w-full sm:max-w-sm">
          <Input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder={
              isVi
                ? 'Tìm theo học sinh, người sửa hoặc lý do...'
                : 'Search by student, actor, or reason...'
            }
            leftIcon={<Search className="h-4 w-4" />}
          />
        </div>
        <div className="flex flex-wrap items-center gap-1.5">
          <Chip
            label={`${isVi ? 'Tất cả' : 'All'} (${allLogs.length})`}
            selected={selectedType === 'all'}
            onClick={() => setSelectedType('all')}
          />
          {targetTypes.map((type) => (
            <Chip
              key={type}
              label={formatTargetType(type, isVi)}
              selected={selectedType === type}
              onClick={() => setSelectedType(type)}
            />
          ))}
        </div>
      </div>

      {filteredLogs.length === 0 ? (
        <EmptyState
          icon={<History className="h-5 w-5" />}
          title={isVi ? 'Không tìm thấy bản ghi phù hợp' : 'No matching grade records'}
        />
      ) : (
        <div className="space-y-2.5">
          {filteredLogs.map((log) => {
            const hasOld = log.oldScore !== null && log.oldScore !== undefined;
            const delta = hasOld ? Number((log.newScore - (log.oldScore ?? 0)).toFixed(2)) : null;

            return (
              <Card key={log.id} padding="md" className="space-y-2">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div className="space-y-1 min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="text-ds-sm font-semibold text-fg">
                        {log.studentName || (isVi ? 'Học sinh' : 'Student')}
                      </span>
                      <Badge tone="info">{formatTargetType(log.targetType, isVi)}</Badge>
                      <Badge
                        tone={log.wasPublishedAtChange ? 'warning' : 'neutral'}
                        icon={
                          log.wasPublishedAtChange ? (
                            <ShieldCheck className="h-3 w-3" />
                          ) : (
                            <CheckCircle2 className="h-3 w-3" />
                          )
                        }
                      >
                        {log.wasPublishedAtChange
                          ? isVi
                            ? 'Đã công bố'
                            : 'Published'
                          : isVi
                            ? 'Chưa công bố'
                            : 'Unpublished'}
                      </Badge>
                    </div>

                    {log.reason && (
                      <p className="text-ds-sm text-fg-secondary break-words">{log.reason}</p>
                    )}

                    <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-ds-xs text-fg-muted">
                      <span className="inline-flex items-center gap-1">
                        <User className="h-3.5 w-3.5" aria-hidden="true" />
                        {isVi ? 'Người thực hiện' : 'By'}:{' '}
                        <strong className="font-medium text-fg-secondary">
                          {log.changedByName || '—'}
                        </strong>
                      </span>
                      <span className="inline-flex items-center gap-1">
                        <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                        {new Date(log.changedAt).toLocaleString(intlLocale)}
                      </span>
                    </div>
                  </div>

                  <div className="flex items-center gap-2 shrink-0">
                    <div className="inline-flex items-center gap-1.5 rounded-control border border-border bg-surface px-3 py-1.5 text-ds-sm font-medium">
                      <span className="text-fg-secondary">
                        {hasOld ? log.oldScore : '—'}
                      </span>
                      <ArrowRight className="h-3.5 w-3.5 text-fg-muted" aria-hidden="true" />
                      <span className="font-semibold text-fg">{log.newScore}</span>
                      <span className="text-ds-xs text-fg-muted">/ {log.maxScore}</span>
                    </div>
                    {delta !== null && delta !== 0 && (
                      <Badge tone={delta > 0 ? 'success' : 'danger'}>
                        {delta > 0 ? `+${delta}` : delta}
                      </Badge>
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
}
