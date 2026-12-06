import { useMutation, useQuery } from '@tanstack/react-query';
import { ArrowRight, BookOpen, Clock, FileText, Play, Target } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Input,
  StatCard,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { AttemptPaperDto, ExamSummaryDto, PagedResult } from '../lib/types';

export function StudentDashboardPage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const navigate = useNavigate();
  const [startingExamId, setStartingExamId] = useState<string | null>(null);
  const [joinCode, setJoinCode] = useState('');

  const joinClassMutation = useMutation({
    mutationFn: async () =>
      (await api.post<{ classCode: string; className: string; enrollmentStatus: string }>('/onboarding/join-class', {
        code: joinCode.trim(),
      })).data,
    onSuccess: (res) => {
      setJoinCode('');
      toast({
        tone: 'success',
        title: `${res.className} (${res.classCode})`,
        description: res.enrollmentStatus === 'Waitlisted' ? 'Added to waitlist' : 'Enrolled successfully',
      });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const examsQuery = useQuery({
    queryKey: ['student-dashboard-exams'],
    queryFn: async () => (await api.get<PagedResult<ExamSummaryDto>>('/exams?page=1&pageSize=20')).data,
  });

  const startMutation = useMutation({
    mutationFn: async (examId: string) => {
      setStartingExamId(examId);
      return (await api.post<AttemptPaperDto>(`/exams/${examId}/attempts/start`)).data;
    },
    onSuccess: (paper) => {
      navigate(to(`/student/attempts/${paper.attemptId}`));
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
    onSettled: () => setStartingExamId(null),
  });

  const exams = examsQuery.data?.items ?? [];
  const totalQuestions = exams.reduce((sum, e) => sum + e.totalQuestions, 0);
  const avgDuration =
    exams.length > 0 ? Math.round(exams.reduce((sum, e) => sum + e.durationMinutes, 0) / exams.length) : 0;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {t('dashboard.welcome', { name: user?.fullName ?? '' })}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('dashboard.student.subtitle')}</p>
        </div>
        <Link to={to('/student/exams')}>
          <Button variant="secondary" size="sm" rightIcon={<ArrowRight className="h-4 w-4" />}>
            {t('dashboard.student.openExamsList')}
          </Button>
        </Link>
      </div>

      <Card padding="sm" className="flex flex-wrap items-end gap-3">
        <div className="flex-1 min-w-[200px]">
          <Input
            label="Mã tham gia lớp / Class Join Code"
            placeholder="VD: AB12CD34"
            value={joinCode}
            onChange={(e) => setJoinCode(e.target.value.toUpperCase())}
          />
        </div>
        <Button
          size="md"
          disabled={!joinCode.trim()}
          loading={joinClassMutation.isPending}
          onClick={() => joinClassMutation.mutate()}
        >
          Tham gia lớp
        </Button>
      </Card>

      {examsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(examsQuery.error)}
          onRetry={() => void examsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : examsQuery.isLoading ? (
        <div className="grid gap-4 sm:grid-cols-3">
          {Array.from({ length: 3 }).map((_, i) => (
            <CardSkeleton key={i} rows={1} />
          ))}
        </div>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-3">
            <StatCard
              label={t('dashboard.student.availableExams')}
              value={exams.length}
              icon={<BookOpen className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.student.totalQuestions')}
              value={totalQuestions}
              icon={<FileText className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.student.avgDuration')}
              value={`${avgDuration} ${t('dashboard.student.minutes')}`}
              icon={<Clock className="h-4 w-4" />}
            />
          </div>

          <Card>
            <CardHeader
              title={t('dashboard.student.availableExams')}
              action={
                <Link
                  to={to('/student/exams')}
                  className="inline-flex items-center gap-1 text-ds-xs font-medium text-info hover:underline"
                >
                  {t('common.viewAll')}
                  <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
                </Link>
              }
            />
            <div className="mt-4">
              {exams.length === 0 ? (
                <EmptyState
                  icon={<BookOpen className="h-5 w-5" />}
                  title={t('dashboard.student.noExams')}
                />
              ) : (
                <div className="grid gap-4 md:grid-cols-2">
                  {exams.slice(0, 4).map((exam) => {
                    const isStarting = startingExamId === exam.id && startMutation.isPending;
                    return (
                      <div
                        key={exam.id}
                        className="flex flex-col justify-between rounded-card border border-border bg-bg p-4"
                      >
                        <div>
                          <Badge tone="info">{exam.subjectName}</Badge>
                          <h3 className="mt-2.5 text-ds-base font-semibold text-fg">{exam.title}</h3>
                          <div className="mt-2.5 flex flex-wrap gap-3 text-ds-xs text-fg-secondary">
                            <span className="inline-flex items-center gap-1">
                              <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                              {exam.durationMinutes} {t('dashboard.student.minutes')}
                            </span>
                            <span className="inline-flex items-center gap-1">
                              <FileText className="h-3.5 w-3.5" aria-hidden="true" />
                              {t('dashboard.student.questionsCount', { count: exam.totalQuestions })}
                            </span>
                            <span className="inline-flex items-center gap-1">
                              <Target className="h-3.5 w-3.5" aria-hidden="true" />
                              {t('dashboard.student.passScore', {
                                score: exam.passScore,
                                total: exam.totalPoints,
                              })}
                            </span>
                          </div>
                        </div>
                        <Button
                          size="sm"
                          loading={isStarting}
                          disabled={startMutation.isPending && !isStarting}
                          leftIcon={<Play className="h-3.5 w-3.5" />}
                          onClick={() => startMutation.mutate(exam.id)}
                          className="mt-4 w-full"
                        >
                          {isStarting ? t('dashboard.student.starting') : t('dashboard.student.startOrResume')}
                        </Button>
                      </div>
                    );
                  })}
                </div>
              )}
            </div>
          </Card>
        </>
      )}
    </div>
  );
}
