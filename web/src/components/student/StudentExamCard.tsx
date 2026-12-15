import { useQuery } from '@tanstack/react-query';
import { CheckCircle2, Clock, Eye, FileText, Lock, Play, Target, Timer } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Card } from '../ui';
import { useLocale } from '../../i18n/useLocale';
import { api } from '../../lib/api';
import type { ExamSummaryDto, StudentExamSummaryDto } from '../../lib/types';

interface StudentExamCardProps {
  exam: ExamSummaryDto;
  isStarting: boolean;
  disabled: boolean;
  onStart: (exam: ExamSummaryDto) => void;
}

export function StudentExamCard({ exam, isStarting, disabled, onStart }: StudentExamCardProps) {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const summaryQuery = useQuery({
    queryKey: ['exam-my-summary', exam.id],
    queryFn: async () => (await api.get<StudentExamSummaryDto>(`/exams/${exam.id}/my-summary`)).data,
    staleTime: 60_000,
  });

  const summary = summaryQuery.data;
  const completed = summary?.completedAttempts ?? 0;
  const maxAttempts = summary?.maxAttempts ?? exam.maxAttempts ?? 0;
  const remaining = summary?.remainingAttempts;
  const resultsVisible = summary?.resultsVisible ?? true;
  const latestAttempt = summary?.attempts?.length ? summary.attempts[summary.attempts.length - 1] : null;

  const isCooldownActive = Boolean(
    summary?.nextRetakeAvailableAt && new Date(summary.nextRetakeAvailableAt).getTime() > Date.now()
  );
  const noAttemptsLeft = remaining !== null && remaining !== undefined && remaining <= 0;

  return (
    <Card className="flex flex-col justify-between gap-4">
      <div className="space-y-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <Badge tone="info">{exam.subjectName}</Badge>
          {exam.hasAccessCode && (
            <Badge tone="neutral" icon={<Lock className="h-3 w-3" />}>
              {t('exams.teacher.accessCode')}
            </Badge>
          )}
        </div>

        <h2 className="text-ds-lg font-semibold text-fg leading-snug">{exam.title}</h2>

        <div className="flex flex-wrap gap-x-4 gap-y-1.5 text-ds-xs text-fg-secondary tabular-nums">
          <span className="inline-flex items-center gap-1.5">
            <Clock className="h-3.5 w-3.5" aria-hidden="true" />
            {exam.durationMinutes} {t('dashboard.student.minutes')}
          </span>
          <span className="inline-flex items-center gap-1.5">
            <FileText className="h-3.5 w-3.5" aria-hidden="true" />
            {t('dashboard.student.questionsCount', { count: exam.totalQuestions })}
          </span>
          <span className="inline-flex items-center gap-1.5">
            <Target className="h-3.5 w-3.5" aria-hidden="true" />
            {t('dashboard.student.passScore', {
              score: exam.passScore,
              total: exam.totalPoints,
            })}
          </span>
        </div>

        {/* Personal Attempt Summary from GET /exams/{id}/my-summary */}
        {summary && (
          <div className="rounded-control border border-border-subtle bg-surface/60 p-3 space-y-1.5 text-ds-xs">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-fg-secondary">
                {t('studentExams.attemptsUsed')}:{' '}
                <strong className="text-fg tabular-nums">
                  {maxAttempts > 0 ? `${completed}/${maxAttempts}` : completed}
                </strong>
                {remaining !== null && remaining !== undefined && (
                  <span className="ml-1.5 text-fg-secondary">
                    ({t('studentExams.remainingCount', { count: remaining })})
                  </span>
                )}
              </span>

              {completed > 0 &&
                (resultsVisible ? (
                  summary.officialScore !== null && summary.officialScore !== undefined ? (
                    <Badge
                      tone={summary.isPassed ? 'success' : 'warning'}
                      icon={summary.isPassed ? <CheckCircle2 className="h-3 w-3" /> : undefined}
                    >
                      {t('studentExams.officialScore', {
                        score: summary.officialScore,
                        total: exam.totalPoints,
                      })}
                    </Badge>
                  ) : null
                ) : (
                  <Badge tone="neutral">{t('studentExams.pendingPublication')}</Badge>
                ))}
            </div>

            {isCooldownActive && summary.nextRetakeAvailableAt && (
              <div className="inline-flex items-center gap-1.5 text-warning">
                <Timer className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                <span>
                  {t('studentExams.cooldownUntil', {
                    time: new Date(summary.nextRetakeAvailableAt).toLocaleString(intlLocale),
                  })}
                </span>
              </div>
            )}
          </div>
        )}
      </div>

      <div className="flex flex-wrap items-center gap-2">
        <Button
          loading={isStarting}
          disabled={disabled || isCooldownActive || noAttemptsLeft}
          leftIcon={<Play className="h-4 w-4" />}
          onClick={() => onStart(exam)}
          className="flex-1"
        >
          {isStarting
            ? t('dashboard.student.starting')
            : noAttemptsLeft
              ? t('studentExams.noAttemptsRemaining')
              : completed > 0
                ? t('studentExams.retakeExam')
                : t('dashboard.student.startOrResume')}
        </Button>

        {latestAttempt && resultsVisible && (
          <Link to={to(`/student/attempts/${latestAttempt.attemptId}/result`)}>
            <Button variant="secondary" leftIcon={<Eye className="h-4 w-4" />}>
              {t('studentExams.viewResult')}
            </Button>
          </Link>
        )}
      </div>
    </Card>
  );
}
