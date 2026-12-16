import { useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  CheckCircle2,
  RefreshCw,
  Send,
  ShieldCheck,
  XCircle,
} from 'lucide-react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  CardSkeleton,
  Dialog,
  ErrorState,
  StatCard,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { cn } from '../../../lib/cn';
import type { ExamPrePublishChecklistDto } from './types';

interface ExamPrePublishDialogProps {
  examId: string | null;
  onClose: () => void;
  onPublish: (examId: string) => void;
  isPublishing: boolean;
}

export function ExamPrePublishDialog({
  examId,
  onClose,
  onPublish,
  isPublishing,
}: ExamPrePublishDialogProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isVi = locale === 'vi';

  const checklistQuery = useQuery({
    queryKey: ['exam-prepublish-checklist', examId],
    queryFn: async () =>
      (await api.get<ExamPrePublishChecklistDto>(`/exams/${examId}/prepublish-checklist`)).data,
    enabled: Boolean(examId),
  });

  const checklist = checklistQuery.data;

  return (
    <Dialog
      open={Boolean(examId)}
      onOpenChange={(open) => {
        if (!open) onClose();
      }}
      title={isVi ? 'Kiểm tra trước khi xuất bản' : 'Pre-Publish Checklist'}
      description={checklist?.examTitle}
      size="lg"
      footer={
        <>
          <Button
            variant="secondary"
            leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
            onClick={() => void checklistQuery.refetch()}
            disabled={checklistQuery.isFetching}
          >
            {isVi ? 'Kiểm tra lại' : 'Re-check'}
          </Button>
          <Button variant="secondary" onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            variant="primary"
            leftIcon={<Send className="h-3.5 w-3.5" />}
            loading={isPublishing}
            disabled={!checklist?.readyToPublish || checklistQuery.isLoading || !examId}
            onClick={() => {
              if (examId) {
                onPublish(examId);
              }
            }}
          >
            {isVi ? 'Xuất bản ngay' : 'Publish Now'}
          </Button>
        </>
      }
    >
      {checklistQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : checklistQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(checklistQuery.error)}
          onRetry={() => void checklistQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : checklist ? (
        <div className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-border bg-surface/60 px-3.5 py-2.5">
            <div className="flex items-center gap-2 text-ds-sm font-medium text-fg">
              <ShieldCheck className="h-4 w-4 text-primary" />
              <span>
                {checklist.readyToPublish
                  ? isVi
                    ? 'Đề thi đã sẵn sàng xuất bản'
                    : 'Exam is ready to publish'
                  : isVi
                    ? 'Cần khắc phục các mục lỗi trước khi xuất bản'
                    : 'Resolve blocking errors before publishing'}
              </span>
            </div>
            <Badge tone={checklist.readyToPublish ? 'success' : 'danger'}>
              {checklist.readyToPublish
                ? isVi
                  ? 'Sẵn sàng'
                  : 'Ready'
                : isVi
                  ? 'Chưa sẵn sàng'
                  : 'Blocked'}
            </Badge>
          </div>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-2.5">
            <StatCard
              label={isVi ? 'Số câu hỏi' : 'Questions'}
              value={checklist.totalQuestions}
            />
            <StatCard
              label={isVi ? 'Tổng điểm / Đạt' : 'Points / Pass'}
              value={`${checklist.passScore} / ${checklist.totalPoints}`}
            />
            <StatCard
              label={isVi ? 'Lớp được giao' : 'Assigned Classes'}
              value={checklist.assignedClassCount}
            />
            <StatCard
              label={isVi ? 'Trùng lịch thi' : 'Schedule Conflicts'}
              value={checklist.conflictingExamsCount}
              tone={checklist.conflictingExamsCount > 0 ? 'warning' : 'default'}
            />
          </div>

          {checklist.conflictingExamsCount > 0 && (
            <div
              role="alert"
              className="flex items-start gap-2.5 rounded-control border border-warning/40 bg-warning/10 px-3.5 py-2.5 text-ds-sm text-fg"
            >
              <AlertTriangle className="h-4 w-4 shrink-0 text-warning mt-0.5" />
              <div>
                <div className="font-semibold">
                  {isVi ? 'Cảnh báo trùng lịch lớp học' : 'Class Schedule Conflict Warning'}
                </div>
                <p className="text-ds-xs text-fg-secondary mt-0.5">
                  {isVi
                    ? `Phát hiện ${checklist.conflictingExamsCount} kỳ thi khác có khung giờ trùng lặp với các lớp được giao. Vui lòng kiểm tra lại khung giờ nếu cần.`
                    : `Detected ${checklist.conflictingExamsCount} other exam(s) with overlapping windows for assigned classes. Review the schedule if needed.`}
                </p>
              </div>
            </div>
          )}

          <div className="divide-y divide-border-subtle rounded-control border border-border overflow-hidden">
            {checklist.checks.map((check) => {
              const isErrorFail = !check.passed && check.severity === 'error';
              const isWarningFail = !check.passed && check.severity === 'warning';
              return (
                <div
                  key={check.key}
                  className={cn(
                    'flex items-start justify-between gap-3 px-3.5 py-2.5 text-ds-sm',
                    isErrorFail && 'bg-danger-bg/40',
                    isWarningFail && 'bg-warning/5'
                  )}
                >
                  <div className="flex items-start gap-2.5 min-w-0">
                    {check.passed ? (
                      <CheckCircle2 className="h-4 w-4 shrink-0 text-success mt-0.5" />
                    ) : check.severity === 'error' ? (
                      <XCircle className="h-4 w-4 shrink-0 text-danger mt-0.5" />
                    ) : (
                      <AlertTriangle className="h-4 w-4 shrink-0 text-warning mt-0.5" />
                    )}
                    <div className="min-w-0">
                      <div className="font-medium text-fg">{check.detail}</div>
                      <div className="text-ds-xs text-fg-secondary font-mono">{check.key}</div>
                    </div>
                  </div>
                  <Badge
                    tone={
                      check.passed
                        ? 'success'
                        : check.severity === 'error'
                          ? 'danger'
                          : 'warning'
                    }
                  >
                    {check.passed
                      ? isVi
                        ? 'Đạt'
                        : 'Pass'
                      : check.severity === 'error'
                        ? isVi
                          ? 'Lỗi'
                          : 'Error'
                        : isVi
                          ? 'Cảnh báo'
                          : 'Warning'}
                  </Badge>
                </div>
              );
            })}
          </div>
        </div>
      ) : null}
    </Dialog>
  );
}
