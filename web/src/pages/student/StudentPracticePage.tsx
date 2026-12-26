import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  BookMarked,
  CheckCircle2,
  Clock,
  Flame,
  Play,
  RotateCcw,
  Sparkles,
  Target,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { PracticeSessionRunner } from '../../components/student/PracticeSessionRunner';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Chip,
  EmptyState,
  ErrorState,
  Progress,
  Select,
  Switch,
  Tabs,
  Textarea,
  useToast,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import type {
  Difficulty,
  PracticeMode,
  PracticeSessionPaperDto,
  StudentMistakeItemDto,
  StudentPracticeHistoryDto,
  SubjectDto,
} from '../../lib/types';
import { MathText } from '../../components/math/MathText';

const GOAL_PREFS_KEY = 'vinaexam_student_practice_goal_prefs';

function loadGoalPrefs(): { showGoals: boolean; weeklyTarget: number } {
  try {
    const raw = localStorage.getItem(GOAL_PREFS_KEY);
    if (!raw) return { showGoals: true, weeklyTarget: 4 };
    const parsed = JSON.parse(raw) as { showGoals?: boolean; weeklyTarget?: number };
    return {
      showGoals: parsed.showGoals !== false,
      weeklyTarget: Math.max(1, Math.min(14, Number(parsed.weeklyTarget) || 4)),
    };
  } catch {
    return { showGoals: true, weeklyTarget: 4 };
  }
}

export function StudentPracticePage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [activePaper, setActivePaper] = useState<PracticeSessionPaperDto | null>(null);
  const [subjectId, setSubjectId] = useState('');
  const [topicId, setTopicId] = useState('');
  const [difficulty, setDifficulty] = useState<'' | Difficulty>('');
  const [questionCount, setQuestionCount] = useState('10');
  const [mode, setMode] = useState<PracticeMode>('Study');

  const [mistakeSubject, setMistakeSubject] = useState('');
  const [dueOnly, setDueOnly] = useState(false);
  const [showMastered, setShowMastered] = useState(false);
  const [editingNoteId, setEditingNoteId] = useState<string | null>(null);
  const [noteDraft, setNoteDraft] = useState('');

  const [goalPrefs, setGoalPrefs] = useState(loadGoalPrefs);

  function updateGoalPrefs(next: { showGoals: boolean; weeklyTarget: number }) {
    setGoalPrefs(next);
    try {
      localStorage.setItem(GOAL_PREFS_KEY, JSON.stringify(next));
    } catch {
      // Ignore storage errors.
    }
  }

  const subjectsQuery = useQuery({
    queryKey: ['practice-subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
    staleTime: 300_000,
  });

  const historyQuery = useQuery({
    queryKey: ['student-practice-history'],
    queryFn: async () => (await api.get<StudentPracticeHistoryDto>('/students/me/practice/sessions')).data,
  });

  const mistakesQuery = useQuery({
    queryKey: ['student-mistakes', mistakeSubject, dueOnly, showMastered],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (mistakeSubject) params.set('subjectId', mistakeSubject);
      if (dueOnly) params.set('dueForReviewOnly', 'true');
      if (!showMastered) params.set('isMastered', 'false');
      const qs = params.toString();
      return (await api.get<StudentMistakeItemDto[]>(`/students/me/mistakes${qs ? `?${qs}` : ''}`)).data;
    },
  });

  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements-practice'],
    queryFn: async () => (await api.get<{ features?: string[] }>('/tenants/entitlements')).data,
    staleTime: 60_000,
  });
  const hasAiStudyPlan = (entitlementsQuery.data?.features ?? []).some(
    (f) => f.toLowerCase() === 'ai.study_plan'
  );

  const startMutation = useMutation({
    mutationFn: async (opts: { mistakesOnly?: boolean }) =>
      (
        await api.post<PracticeSessionPaperDto>('/students/me/practice/sessions', {
          subjectId: (opts.mistakesOnly ? mistakeSubject : subjectId) || null,
          topicId: opts.mistakesOnly ? null : topicId || null,
          difficulty: opts.mistakesOnly ? null : difficulty || null,
          questionCount: Number(questionCount) || 10,
          mode,
          mistakesOnly: Boolean(opts.mistakesOnly),
        })
      ).data,
    onSuccess: (paper) => {
      setActivePaper(paper);
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    },
  });

  const updateMistakeMutation = useMutation({
    mutationFn: async (payload: { questionId: string; personalNote: string | null; isMastered: boolean }) =>
      (
        await api.put<StudentMistakeItemDto>(`/students/me/mistakes/${payload.questionId}`, {
          personalNote: payload.personalNote,
          isMastered: payload.isMastered,
        })
      ).data,
    onSuccess: () => {
      setEditingNoteId(null);
      void queryClient.invalidateQueries({ queryKey: ['student-mistakes'] });
      toast({ tone: 'success', title: t('common.save') });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    },
  });

  const subjects = subjectsQuery.data ?? [];
  const activeSubjectTopics = useMemo(() => {
    const sub = subjects.find((s) => s.id === subjectId);
    return sub?.topics ?? [];
  }, [subjects, subjectId]);

  const history = historyQuery.data;
  const mistakes = mistakesQuery.data ?? [];

  if (activePaper) {
    return (
      <PracticeSessionRunner
        paper={activePaper}
        onExit={() => setActivePaper(null)}
        onCompleted={() => {
          void queryClient.invalidateQueries({ queryKey: ['student-practice-history'] });
          void queryClient.invalidateQueries({ queryKey: ['student-mistakes'] });
        }}
      />
    );
  }

  const practiceTab = (
    <div className="space-y-6">
      <Card>
        <CardHeader
          title={t('studentPractice.builderTitle')}
          description={t('studentPractice.builderSubtitle')}
        />
        <div className="mt-4 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <Select
            label={t('studentPractice.subjectLabel')}
            value={subjectId}
            onValueChange={(v) => {
              setSubjectId(v);
              setTopicId('');
            }}
            placeholder={t('exams.allSubjects')}
            options={subjects.map((s) => ({ value: s.id, label: s.name }))}
          />
          <Select
            label={t('studentPractice.topicLabel')}
            value={topicId}
            onValueChange={setTopicId}
            placeholder={t('common.all')}
            disabled={!subjectId || activeSubjectTopics.length === 0}
            options={activeSubjectTopics.map((tp) => ({ value: tp.id, label: tp.name }))}
          />
          <Select
            label={t('studentPractice.difficultyLabel')}
            value={difficulty}
            onValueChange={(v) => setDifficulty(v as '' | Difficulty)}
            placeholder={t('common.all')}
            options={[
              { value: 'Easy', label: t('difficulty.Easy') },
              { value: 'Medium', label: t('difficulty.Medium') },
              { value: 'Hard', label: t('difficulty.Hard') },
            ]}
          />
          <Select
            label={t('studentPractice.questionCountLabel')}
            value={questionCount}
            onValueChange={setQuestionCount}
            options={[
              { value: '5', label: '5' },
              { value: '10', label: '10' },
              { value: '15', label: '15' },
              { value: '20', label: '20' },
            ]}
          />
          <div className="sm:col-span-2 flex flex-col justify-end gap-2">
            <span className="text-ds-xs font-medium text-fg-secondary">{t('studentPractice.modeLabel')}</span>
            <div className="flex flex-wrap gap-2">
              <Chip
                label={t('studentPractice.modeStudyDesc')}
                selected={mode === 'Study'}
                onClick={() => setMode('Study')}
              />
              <Chip
                label={t('studentPractice.modeMockDesc')}
                selected={mode === 'MockExam'}
                onClick={() => setMode('MockExam')}
              />
            </div>
          </div>
        </div>

        <div className="mt-5 flex flex-wrap items-center justify-between gap-3 pt-4 border-t border-border-subtle">
          <p className="text-ds-xs text-fg-secondary">{t('studentPractice.safePoolNotice')}</p>
          <Button
            variant="accent"
            loading={startMutation.isPending}
            leftIcon={<Play className="h-4 w-4" />}
            onClick={() => startMutation.mutate({ mistakesOnly: false })}
          >
            {t('studentPractice.startPracticeBtn')}
          </Button>
        </div>
      </Card>

      {/* Recent Practice History */}
      <Card>
        <CardHeader title={t('studentPractice.recentSessionsTitle')} />
        {historyQuery.isLoading ? (
          <div className="mt-3">
            <CardSkeleton rows={3} />
          </div>
        ) : !history || history.recentSessions.length === 0 ? (
          <div className="mt-3">
            <EmptyState
              icon={<Target className="h-5 w-5" />}
              title={t('studentPractice.noSessionsTitle')}
              description={t('studentPractice.noSessionsDesc')}
            />
          </div>
        ) : (
          <div className="mt-3 divide-y divide-border-subtle">
            {history.recentSessions.map((s) => (
              <div key={s.sessionId} className="flex flex-wrap items-center justify-between gap-2 py-2.5 text-ds-xs">
                <div className="flex flex-wrap items-center gap-2">
                  <Badge tone={s.mode === 'Study' ? 'info' : 'neutral'}>
                    {s.mode === 'Study' ? t('studentPractice.modeStudy') : t('studentPractice.modeMock')}
                  </Badge>
                  <span className="text-fg-secondary tabular-nums inline-flex items-center gap-1">
                    <Clock className="h-3.5 w-3.5" aria-hidden="true" />
                    {new Date(s.completedAt ?? s.startedAt).toLocaleString(intlLocale)}
                  </span>
                </div>
                <span className="font-mono font-semibold text-fg tabular-nums">
                  {s.correctCount}/{s.totalQuestions} ({s.accuracyPercent}%)
                </span>
              </div>
            ))}
          </div>
        )}
      </Card>
    </div>
  );

  const mistakesTab = (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-1.5">
          <Chip
            label={t('exams.allSubjects')}
            selected={mistakeSubject === ''}
            onClick={() => setMistakeSubject('')}
          />
          {subjects.map((sub) => (
            <Chip
              key={sub.id}
              label={sub.name}
              selected={mistakeSubject === sub.id}
              onClick={() => setMistakeSubject(sub.id)}
            />
          ))}
        </div>

        <div className="flex flex-wrap items-center gap-3">
          <Switch label={t('studentPractice.dueForReviewOnly')} checked={dueOnly} onCheckedChange={setDueOnly} />
          <Switch label={t('studentPractice.showMastered')} checked={showMastered} onCheckedChange={setShowMastered} />
        </div>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-2">
        <Button
          variant="primary"
          size="sm"
          disabled={mistakes.filter((m) => !m.isMastered).length === 0}
          loading={startMutation.isPending}
          leftIcon={<RotateCcw className="h-3.5 w-3.5" />}
          onClick={() => startMutation.mutate({ mistakesOnly: true })}
        >
          {t('studentPractice.practiceMistakesBtn')}
        </Button>

        {hasAiStudyPlan && (
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Sparkles className="h-3.5 w-3.5" />}
            onClick={() => navigate(to('/ai'))}
          >
            {t('studentPractice.aiStudyPlanBtn')}
          </Button>
        )}
      </div>

      {mistakesQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(mistakesQuery.error)}
          onRetry={() => void mistakesQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : mistakesQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : mistakes.length === 0 ? (
        <Card>
          <EmptyState
            icon={<BookMarked className="h-5 w-5" />}
            title={t('studentPractice.noMistakesTitle')}
            description={t('studentPractice.noMistakesDesc')}
          />
        </Card>
      ) : (
        <div className="space-y-3">
          {mistakes.map((m) => {
            const isEditing = editingNoteId === m.questionId;
            return (
              <Card key={m.questionId} padding="md" className="space-y-2.5">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex flex-wrap items-center gap-1.5">
                    <Badge tone="info">{m.subjectName}</Badge>
                    <Badge tone="neutral">{m.topicName}</Badge>
                    {m.isDueForReview && !m.isMastered && (
                      <Badge tone="warning">{t('studentPractice.dueTodayBadge')}</Badge>
                    )}
                    {m.isMastered && (
                      <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                        {t('studentPractice.masteredBadge')}
                      </Badge>
                    )}
                  </div>
                  <div className="flex flex-wrap items-center gap-1.5">
                    <Button
                      variant="secondary"
                      size="sm"
                      onClick={() => {
                        if (isEditing) {
                          setEditingNoteId(null);
                        } else {
                          setEditingNoteId(m.questionId);
                          setNoteDraft(m.personalNote ?? '');
                        }
                      }}
                    >
                      {t('studentResults.personalNote')}
                    </Button>
                    <Button
                      variant="secondary"
                      size="sm"
                      onClick={() =>
                        updateMistakeMutation.mutate({
                          questionId: m.questionId,
                          personalNote: m.personalNote ?? null,
                          isMastered: !m.isMastered,
                        })
                      }
                    >
                      {m.isMastered
                        ? t('studentPractice.unmarkMastered')
                        : t('studentPractice.markMastered')}
                    </Button>
                  </div>
                </div>

                <p className="text-ds-sm font-medium text-fg whitespace-pre-wrap break-words"><MathText>{m.content}</MathText></p>
                {m.explanation && (
                  <p className="rounded-control bg-surface px-3 py-2 text-ds-xs text-fg-secondary">
                    <MathText>{m.explanation}</MathText>
                  </p>
                )}

                {isEditing ? (
                  <div className="space-y-2 pt-1">
                    <Textarea
                      rows={2}
                      value={noteDraft}
                      onChange={(e) => setNoteDraft(e.target.value)}
                      placeholder={t('studentResults.personalNotePlaceholder')}
                    />
                    <div className="flex justify-end gap-2">
                      <Button variant="secondary" size="sm" onClick={() => setEditingNoteId(null)}>
                        {t('common.cancel')}
                      </Button>
                      <Button
                        size="sm"
                        loading={updateMistakeMutation.isPending}
                        onClick={() =>
                          updateMistakeMutation.mutate({
                            questionId: m.questionId,
                            personalNote: noteDraft,
                            isMastered: m.isMastered,
                          })
                        }
                      >
                        {t('common.save')}
                      </Button>
                    </div>
                  </div>
                ) : (
                  m.personalNote && (
                    <div className="text-ds-xs text-fg-secondary italic">{m.personalNote}</div>
                  )
                )}
              </Card>
            );
          })}
        </div>
      )}
    </div>
  );

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[
              { label: t('nav.dashboard'), to: to('/student') },
              { label: t('nav.student.practice') },
            ]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">
            {t('studentPortal.modules.practice.title')}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {t('studentPortal.modules.practice.description')}
          </p>
        </div>

        <Switch
          label={t('studentPractice.toggleGoals')}
          checked={goalPrefs.showGoals}
          onCheckedChange={(checked) => updateGoalPrefs({ ...goalPrefs, showGoals: checked })}
        />
      </div>

      {/* Subtle Personal Study Goal & Streak (no leaderboards, toggleable) */}
      {goalPrefs.showGoals && history && (
        <Card padding="sm" className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-3 text-ds-xs">
            <div className="flex flex-wrap items-center gap-3">
              <span className="font-semibold text-fg">
                {t('studentPractice.weeklyGoalLabel', {
                  done: history.sessionsThisWeek,
                  target: goalPrefs.weeklyTarget,
                })}
              </span>
              {history.currentStreakDays > 0 && (
                <Badge tone="info" icon={<Flame className="h-3 w-3" />}>
                  {t('studentPractice.streakLabel', { days: history.currentStreakDays })}
                </Badge>
              )}
            </div>
            <div className="w-32">
              <Select
                aria-label={t('studentPractice.weeklyTargetSelect')}
                value={String(goalPrefs.weeklyTarget)}
                onValueChange={(v) => updateGoalPrefs({ ...goalPrefs, weeklyTarget: Number(v) })}
                options={[2, 3, 4, 5, 7].map((n) => ({
                  value: String(n),
                  label: t('studentPractice.sessionsPerWeek', { count: n }),
                }))}
              />
            </div>
          </div>
          <Progress
            value={Math.min(100, Math.round((history.sessionsThisWeek / goalPrefs.weeklyTarget) * 100))}
            tone={history.sessionsThisWeek >= goalPrefs.weeklyTarget ? 'success' : 'default'}
          />
        </Card>
      )}

      <Tabs
        items={[
          {
            value: 'practice',
            label: t('studentPractice.tabPractice'),
            icon: <Target className="h-4 w-4" />,
            content: practiceTab,
          },
          {
            value: 'mistakes',
            label: `${t('studentPractice.tabMistakes')}${mistakes.length > 0 ? ` (${mistakes.length})` : ''}`,
            icon: <BookMarked className="h-4 w-4" />,
            content: mistakesTab,
          },
        ]}
      />
    </div>
  );
}
