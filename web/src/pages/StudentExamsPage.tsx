import { useMutation, useQuery } from '@tanstack/react-query';
import { BookOpen, Search } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { StudentExamCard } from '../components/student/StudentExamCard';
import {
  Breadcrumb,
  Button,
  CardSkeleton,
  Chip,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Pagination,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import type { AttemptPaperDto, ExamSummaryDto, PagedResult } from '../lib/types';

export function StudentExamsPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();

  const [search, setSearch] = useState(searchParams.get('q') ?? '');
  const [subjectFilter, setSubjectFilter] = useState('');
  const [page, setPage] = useState(1);
  const [startingExamId, setStartingExamId] = useState<string | null>(null);
  const [accessPromptExam, setAccessPromptExam] = useState<ExamSummaryDto | null>(null);
  const [accessCodeInput, setAccessCodeInput] = useState('');

  const examsQuery = useQuery({
    queryKey: ['student-exams', page],
    queryFn: async () => (await api.get<PagedResult<ExamSummaryDto>>(`/exams?page=${page}&pageSize=12`)).data,
  });

  const startMutation = useMutation({
    mutationFn: async ({ examId, accessCode }: { examId: string; accessCode?: string }) => {
      setStartingExamId(examId);
      return (
        await api.post<AttemptPaperDto>(
          `/exams/${examId}/attempts/start`,
          accessCode ? { accessCode } : {}
        )
      ).data;
    },
    onSuccess: (paper) => {
      setAccessPromptExam(null);
      setAccessCodeInput('');
      navigate(to(`/student/attempts/${paper.attemptId}`));
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
    onSettled: () => setStartingExamId(null),
  });

  const allItems = examsQuery.data?.items ?? [];

  const subjects = useMemo(
    () => Array.from(new Set(allItems.map((e) => e.subjectName))).sort(),
    [allItems]
  );

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    return allItems.filter((exam) => {
      if (subjectFilter && exam.subjectName !== subjectFilter) return false;
      if (!q) return true;
      return exam.title.toLowerCase().includes(q) || exam.subjectName.toLowerCase().includes(q);
    });
  }, [allItems, search, subjectFilter]);

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb items={[{ label: t('nav.dashboard'), to: to('/student') }, { label: t('exams.studentTitle') }]} />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('exams.studentTitle')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('exams.studentSubtitle')}</p>
      </div>

      {/* Filters */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div className="w-full sm:max-w-xs">
          <Input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder={t('exams.searchPlaceholder')}
            leftIcon={<Search className="h-4 w-4" />}
          />
        </div>
        {subjects.length > 1 && (
          <div className="flex flex-wrap items-center gap-1.5">
            <Chip
              label={t('exams.allSubjects')}
              selected={subjectFilter === ''}
              onClick={() => setSubjectFilter('')}
            />
            {subjects.map((sub) => (
              <Chip
                key={sub}
                label={sub}
                selected={subjectFilter === sub}
                onClick={() => setSubjectFilter(sub)}
              />
            ))}
          </div>
        )}
      </div>

      {examsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(examsQuery.error)}
          onRetry={() => void examsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : examsQuery.isLoading ? (
        <div className="grid gap-4 md:grid-cols-2">
          {Array.from({ length: 4 }).map((_, i) => (
            <CardSkeleton key={i} rows={2} />
          ))}
        </div>
      ) : filtered.length === 0 ? (
        <EmptyState
          icon={<BookOpen className="h-5 w-5" />}
          title={allItems.length === 0 ? t('dashboard.student.noExams') : t('exams.noExamsMatch')}
        />
      ) : (
        <>
          <div className="grid gap-4 md:grid-cols-2">
            {filtered.map((exam) => {
              const isStarting = startingExamId === exam.id && startMutation.isPending;
              return (
                <StudentExamCard
                  key={exam.id}
                  exam={exam}
                  isStarting={isStarting}
                  disabled={startMutation.isPending && !isStarting}
                  onStart={(target) => {
                    if (target.hasAccessCode) {
                      setAccessCodeInput('');
                      setAccessPromptExam(target);
                    } else {
                      startMutation.mutate({ examId: target.id });
                    }
                  }}
                />
              );
            })}
          </div>

          {examsQuery.data && examsQuery.data.totalPages > 1 && (
            <Pagination
              page={page}
              totalPages={examsQuery.data.totalPages}
              onPageChange={setPage}
              previousLabel={t('common.previous')}
              nextLabel={t('common.next')}
              pageLabel={t('common.page')}
              ofLabel={t('common.of')}
            />
          )}
        </>
      )}

      <Dialog
        open={Boolean(accessPromptExam)}
        onOpenChange={(open) => !open && setAccessPromptExam(null)}
        title={t('exams.teacher.enterAccessCode')}
        description={t('exams.teacher.accessCodeRequired')}
        size="sm"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (accessPromptExam) {
              startMutation.mutate({ examId: accessPromptExam.id, accessCode: accessCodeInput.trim() });
            }
          }}
          className="space-y-4"
        >
          <Input
            label={t('exams.teacher.accessCode')}
            required
            value={accessCodeInput}
            onChange={(e) => setAccessCodeInput(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setAccessPromptExam(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={startMutation.isPending}>
              {t('dashboard.student.startOrResume')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
