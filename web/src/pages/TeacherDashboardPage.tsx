import { useQuery } from '@tanstack/react-query';
import {
  ArrowRight,
  BookOpen,
  CheckCircle2,
  ClipboardCheck,
  Clock,
  FileQuestion,
  Layers,
} from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  StatCard,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { ExamSummaryDto, PagedResult, QuestionDto, SubjectDto } from '../lib/types';

export function TeacherDashboardPage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { to } = useLocale();

  const subjectsQuery = useQuery({
    queryKey: ['teacher-dashboard-subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
  });

  const questionsQuery = useQuery({
    queryKey: ['teacher-dashboard-questions'],
    queryFn: async () => (await api.get<PagedResult<QuestionDto>>('/questions?page=1&pageSize=1')).data,
  });

  const examsQuery = useQuery({
    queryKey: ['teacher-dashboard-exams'],
    queryFn: async () => (await api.get<PagedResult<ExamSummaryDto>>('/exams?page=1&pageSize=20')).data,
  });

  const isLoading = subjectsQuery.isLoading || questionsQuery.isLoading || examsQuery.isLoading;
  const isError = subjectsQuery.isError || questionsQuery.isError || examsQuery.isError;
  const firstError = subjectsQuery.error ?? questionsQuery.error ?? examsQuery.error;

  const exams = examsQuery.data?.items ?? [];
  const publishedCount = exams.filter((e) => e.isPublished).length;

  function refetchAll() {
    void subjectsQuery.refetch();
    void questionsQuery.refetch();
    void examsQuery.refetch();
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {t('dashboard.welcome', { name: user?.fullName ?? '' })}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('dashboard.teacher.subtitle')}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Link to={to('/teacher/questions')}>
            <Button variant="secondary" size="sm" leftIcon={<FileQuestion className="h-4 w-4" />}>
              {t('dashboard.teacher.openQuestionBank')}
            </Button>
          </Link>
          <Link to={to('/teacher/exams')}>
            <Button variant="primary" size="sm" leftIcon={<ClipboardCheck className="h-4 w-4" />}>
              {t('dashboard.teacher.openExamManager')}
            </Button>
          </Link>
        </div>
      </div>

      {isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(firstError)}
          onRetry={refetchAll}
          retryLabel={t('common.retry')}
        />
      ) : isLoading ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {Array.from({ length: 4 }).map((_, i) => (
            <CardSkeleton key={i} rows={1} />
          ))}
        </div>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <StatCard
              label={t('dashboard.teacher.totalQuestions')}
              value={questionsQuery.data?.totalCount ?? 0}
              icon={<FileQuestion className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.teacher.totalExams')}
              value={examsQuery.data?.totalCount ?? exams.length}
              icon={<ClipboardCheck className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.teacher.publishedExams')}
              value={publishedCount}
              tone="success"
              icon={<CheckCircle2 className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.teacher.subjectsCount')}
              value={subjectsQuery.data?.length ?? 0}
              icon={<Layers className="h-4 w-4" />}
            />
          </div>

          <Card>
            <CardHeader
              title={t('dashboard.teacher.recentExams')}
              action={
                <Link
                  to={to('/teacher/exams')}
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
                  title={t('dashboard.teacher.noExams')}
                  action={
                    <Link to={to('/teacher/exams')}>
                      <Button size="sm">{t('dashboard.teacher.openExamManager')}</Button>
                    </Link>
                  }
                />
              ) : (
                <div className="divide-y divide-border-subtle">
                  {exams.slice(0, 6).map((exam) => (
                    <div key={exam.id} className="flex flex-wrap items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                      <div className="min-w-0">
                        <div className="text-ds-sm font-medium text-fg truncate">{exam.title}</div>
                        <div className="mt-0.5 flex flex-wrap items-center gap-2 text-ds-xs text-fg-secondary">
                          <span>{exam.subjectName}</span>
                          <span>·</span>
                          <span>{t('dashboard.student.questionsCount', { count: exam.totalQuestions })}</span>
                          <span>·</span>
                          <span className="inline-flex items-center gap-1">
                            <Clock className="h-3 w-3" aria-hidden="true" />
                            {exam.durationMinutes} {t('dashboard.student.minutes')}
                          </span>
                        </div>
                      </div>
                      <Badge tone={exam.isPublished ? 'success' : 'neutral'}>
                        {exam.isPublished ? t('status.Published') : t('status.Draft')}
                      </Badge>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </Card>
        </>
      )}
    </div>
  );
}
