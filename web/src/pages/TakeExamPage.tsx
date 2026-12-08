import { useMutation, useQuery } from '@tanstack/react-query';
import {
  AlertTriangle,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Cloud,
  CloudOff,
  Flag,
  LayoutGrid,
  Loader2,
  Save,
  Send,
} from 'lucide-react';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useParams } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  ConfirmDialog,
  Drawer,
  ErrorState,
  IconButton,
  Progress,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { ExamAutosaveController } from '../hooks/useExamAutosave';
import { api, extractErrorMessage } from '../lib/api';
import { cn } from '../lib/cn';
import type { AttemptPaperDto, AttemptResultDto, QuestionType } from '../lib/types';

function formatClock(totalSeconds: number): string {
  const h = Math.floor(totalSeconds / 3600);
  const m = Math.floor((totalSeconds % 3600) / 60);
  const s = totalSeconds % 60;
  if (h > 0) {
    return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
  }
  return `${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
}

type SyncState = 'idle' | 'saving' | 'saved' | 'offline';

export function TakeExamPage() {
  const { attemptId } = useParams<{ attemptId: string }>();
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const navigate = useNavigate();

  const [answers, setAnswers] = useState<Record<string, string[]>>({});
  const [textAnswers, setTextAnswers] = useState<Record<string, string>>({});
  const [flagged, setFlagged] = useState<Record<string, boolean>>({});
  const [currentIndex, setCurrentIndex] = useState(0);
  const [remainingSeconds, setRemainingSeconds] = useState<number | null>(null);
  const [syncState, setSyncState] = useState<SyncState>('idle');
  const [lastSaved, setLastSaved] = useState<string | null>(null);
  const [tabWarnings, setTabWarnings] = useState(0);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const answersRef = useRef(answers);
  answersRef.current = answers;
  const textAnswersRef = useRef(textAnswers);
  textAnswersRef.current = textAnswers;
  const submittedOnceRef = useRef(false);
  const sessionTokenRef = useRef(
    typeof crypto !== 'undefined' && 'randomUUID' in crypto
      ? crypto.randomUUID()
      : `sess-${Date.now()}-${Math.random().toString(36).slice(2)}`
  );

  const autosaveController = useMemo(() => {
    if (!attemptId) return null;
    return new ExamAutosaveController({
      attemptId,
      transport: {
        saveAnswers: async (id, payload) => {
          const { data } = await api.put<{ remainingSeconds: number }>(`/attempts/${id}/answers`, {
            answers: payload,
          });
          return data;
        },
      },
      onServerTimeSync: (sec) => setRemainingSeconds(sec),
      onStateChange: (state, _pending, errMsg) => {
        setSyncState(state);
        if (state === 'saved') {
          setLastSaved(new Date().toLocaleTimeString(locale === 'vi' ? 'vi-VN' : 'en-US'));
          setError(null);
        } else if (errMsg) {
          setError(errMsg);
        }
      },
    });
  }, [attemptId, locale]);

  const {
    data: paper,
    isLoading,
    isError,
    error: queryError,
    refetch,
  } = useQuery({
    queryKey: ['attempt-paper', attemptId],
    queryFn: async () => (await api.get<AttemptPaperDto>(`/attempts/${attemptId}`)).data,
    enabled: Boolean(attemptId),
  });

  useEffect(() => {
    if (!paper) return;
    if (paper.status !== 'InProgress') {
      navigate(to(`/student/attempts/${paper.attemptId}/result`), { replace: true });
      return;
    }
    const initial: Record<string, string[]> = {};
    const initialText: Record<string, string> = {};
    for (const q of paper.questions) {
      initial[q.questionId] = q.selectedOptionIds;
      if (q.textAnswer) initialText[q.questionId] = q.textAnswer;
    }
    setAnswers(initial);
    setTextAnswers(initialText);
    setRemainingSeconds(paper.remainingSeconds);
  }, [paper, navigate, to]);

  const buildPayload = useCallback(() => {
    const allIds = new Set([...Object.keys(answersRef.current), ...Object.keys(textAnswersRef.current)]);
    return Array.from(allIds).map((questionId) => ({
      questionId,
      selectedOptionIds: answersRef.current[questionId] ?? [],
      textAnswer: textAnswersRef.current[questionId] ?? null,
    }));
  }, []);

  const saveAnswers = useCallback(async () => {
    if (!autosaveController) return;
    await autosaveController.enqueueAndSync(buildPayload());
  }, [autosaveController, buildPayload]);

  const submitMutation = useMutation({
    mutationFn: async () => {
      await saveAnswers();
      return (await api.post<AttemptResultDto>(`/attempts/${attemptId}/submit`)).data;
    },
    onSuccess: (res) => {
      setConfirmOpen(false);
      navigate(to(`/student/attempts/${res.attemptId}/result`), { replace: true });
    },
    onError: (err) => {
      submittedOnceRef.current = false;
      setConfirmOpen(false);
      setError(extractErrorMessage(err));
    },
  });

  // Sync network online/offline status and auto-flush IndexedDB queue on reconnect.
  useEffect(() => {
    const onOffline = () => setSyncState('offline');
    const onOnline = () => {
      if (autosaveController) void autosaveController.flush();
    };
    window.addEventListener('offline', onOffline);
    window.addEventListener('online', onOnline);
    return () => {
      window.removeEventListener('offline', onOffline);
      window.removeEventListener('online', onOnline);
    };
  }, [autosaveController]);

  // Single stable 1s countdown interval (no recreate-per-second bug) synced by server responses & heartbeat.
  const hasTimerStarted = remainingSeconds !== null;
  useEffect(() => {
    if (!hasTimerStarted) return;
    const timer = setInterval(() => {
      setRemainingSeconds((prev) => (prev !== null && prev > 0 ? prev - 1 : 0));
    }, 1000);
    return () => clearInterval(timer);
  }, [hasTimerStarted]);

  // Auto-submit exactly once when server-synced timer reaches 0.
  useEffect(() => {
    if (remainingSeconds === 0 && !submittedOnceRef.current && !submitMutation.isPending) {
      submittedOnceRef.current = true;
      submitMutation.mutate();
    }
  }, [remainingSeconds, submitMutation]);

  // Periodic autosave & server-time heartbeat every 15 seconds.
  useEffect(() => {
    if (!attemptId) return;
    const interval = setInterval(() => {
      void saveAnswers();
      if (typeof navigator === 'undefined' || navigator.onLine) {
        api
          .post<{ remainingSeconds: number; status: string; suspiciousEventCount: number }>(
            `/attempts/${attemptId}/heartbeat`,
            { sessionToken: sessionTokenRef.current }
          )
          .then(({ data }) => {
            setRemainingSeconds(data.remainingSeconds);
            setTabWarnings(data.suspiciousEventCount);
            if (data.status !== 'InProgress') {
              navigate(to(`/student/attempts/${attemptId}/result`), { replace: true });
            }
          })
          .catch(() => {});
      }
    }, 15000);
    return () => clearInterval(interval);
  }, [attemptId, saveAnswers, navigate, to]);

  // Anti-cheat: report tab switches, copy/paste attempts, and right-click context menu to server.
  useEffect(() => {
    if (!attemptId) return;
    const reportEvent = (eventType: string, details: string) => {
      api
        .post<{ suspiciousEventCount: number }>(`/attempts/${attemptId}/suspicious-events`, {
          eventType,
          details,
        })
        .then((res) => setTabWarnings(res.data.suspiciousEventCount))
        .catch(() => {});
    };

    function onVisibilityChange() {
      if (document.hidden) reportEvent('TabSwitch', 'Student switched browser tab');
    }
    function onCopyOrPaste(e: ClipboardEvent) {
      e.preventDefault();
      reportEvent('CopyPasteAttempt', `Attempted ${e.type} during exam`);
    }
    function onContextMenu(e: MouseEvent) {
      e.preventDefault();
      reportEvent('RightClick', 'Opened context menu during exam');
    }

    document.addEventListener('visibilitychange', onVisibilityChange);
    document.addEventListener('copy', onCopyOrPaste);
    document.addEventListener('paste', onCopyOrPaste);
    document.addEventListener('contextmenu', onContextMenu);
    return () => {
      document.removeEventListener('visibilitychange', onVisibilityChange);
      document.removeEventListener('copy', onCopyOrPaste);
      document.removeEventListener('paste', onCopyOrPaste);
      document.removeEventListener('contextmenu', onContextMenu);
    };
  }, [attemptId]);

  const questions = paper?.questions ?? [];
  const activeQuestion = questions[currentIndex];

  const answeredCount = useMemo(
    () =>
      questions.filter(
        (q) =>
          (answers[q.questionId]?.length ?? 0) > 0 ||
          Boolean(textAnswers[q.questionId]?.trim())
      ).length,
    [answers, questions, textAnswers]
  );
  const unansweredCount = Math.max(0, questions.length - answeredCount);

  function toggleOption(questionId: string, optionId: string, type: QuestionType) {
    setAnswers((prev) => {
      const current = prev[questionId] ?? [];
      if (type === 'SingleChoice' || type === 'TrueFalse') {
        return { ...prev, [questionId]: [optionId] };
      }
      const next = current.includes(optionId) ? current.filter((x) => x !== optionId) : [...current, optionId];
      return { ...prev, [questionId]: next };
    });
  }

  function toggleFlag(questionId: string) {
    setFlagged((prev) => ({ ...prev, [questionId]: !prev[questionId] }));
  }

  function renderNavigator(onSelect?: () => void) {
    return (
      <div className="space-y-4">
        <div className="flex items-center justify-between text-ds-xs">
          <span className="font-semibold text-fg">{t('exams.take.navigatorTitle')}</span>
          <span className="text-fg-secondary tabular-nums">
            {t('exams.take.answeredCount', { answered: answeredCount, total: questions.length })}
          </span>
        </div>

        <Progress value={answeredCount} max={Math.max(1, questions.length)} tone="default" />

        <div className="grid grid-cols-5 gap-2">
          {questions.map((q, idx) => {
            const isAnswered =
              (answers[q.questionId]?.length ?? 0) > 0 || Boolean(textAnswers[q.questionId]?.trim());
            const isFlagged = Boolean(flagged[q.questionId]);
            const isCurrent = idx === currentIndex;

            return (
              <button
                key={q.questionId}
                type="button"
                onClick={() => {
                  setCurrentIndex(idx);
                  onSelect?.();
                }}
                aria-label={`${t('exams.take.questionNumber', { number: q.order })}`}
                aria-current={isCurrent ? 'step' : undefined}
                className={cn(
                  'relative flex h-9 items-center justify-center rounded-control border text-ds-xs font-medium tabular-nums transition-colors',
                  isAnswered
                    ? 'bg-primary text-primary-fg border-primary'
                    : 'bg-bg text-fg border-border hover:bg-surface-hover',
                  isCurrent && 'ring-2 ring-info ring-offset-1 ring-offset-bg',
                  isFlagged && !isAnswered && 'border-warning text-warning bg-warning-bg'
                )}
              >
                {q.order}
                {isFlagged && (
                  <span
                    className="absolute -right-1 -top-1 h-2.5 w-2.5 rounded-full bg-warning border border-bg"
                    aria-hidden="true"
                  />
                )}
              </button>
            );
          })}
        </div>

        <div className="flex flex-wrap gap-3 pt-2 border-t border-border-subtle text-ds-xs text-fg-secondary">
          <span className="inline-flex items-center gap-1.5">
            <span className="h-3 w-3 rounded border border-border bg-bg" />
            {t('exams.take.legendUnanswered')}
          </span>
          <span className="inline-flex items-center gap-1.5">
            <span className="h-3 w-3 rounded bg-primary" />
            {t('exams.take.legendAnswered')}
          </span>
          <span className="inline-flex items-center gap-1.5">
            <span className="h-3 w-3 rounded-full bg-warning" />
            {t('exams.take.legendFlagged')}
          </span>
        </div>
      </div>
    );
  }

  if (isLoading) {
    return (
      <div className="min-h-screen bg-surface/40 p-6">
        <div className="mx-auto max-w-5xl space-y-4">
          <CardSkeleton rows={1} />
          <CardSkeleton rows={5} />
        </div>
      </div>
    );
  }

  if (isError || !paper) {
    return (
      <div className="min-h-screen bg-surface/40 flex items-center justify-center p-6">
        <div className="w-full max-w-md">
          <ErrorState
            title={t('common.somethingWentWrong')}
            description={extractErrorMessage(queryError)}
            onRetry={() => void refetch()}
            retryLabel={t('common.retry')}
          />
        </div>
      </div>
    );
  }

  const seconds = remainingSeconds ?? 0;
  const timerToneClass =
    seconds <= 60
      ? 'bg-danger-bg text-danger border-danger/30'
      : seconds <= 300
        ? 'bg-warning-bg text-warning border-warning/30'
        : 'bg-surface text-fg border-border';

  return (
    <div className="min-h-screen flex flex-col bg-surface/40 text-fg">
      {/* Focused Exam Top Bar (no distracting navigation) */}
      <header className="sticky top-0 z-30 border-b border-border bg-bg/95 backdrop-blur-sm">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-3 px-4 py-3 sm:px-6">
          <div className="min-w-0">
            <h1 className="text-ds-base font-semibold text-fg truncate">{paper.examTitle}</h1>
            <div className="mt-0.5 flex flex-wrap items-center gap-3 text-ds-xs text-fg-secondary">
              {syncState === 'saving' && (
                <span className="inline-flex items-center gap-1">
                  <Loader2 className="h-3.5 w-3.5 animate-spin" aria-hidden="true" />
                  {t('exams.take.saving')}
                </span>
              )}
              {syncState === 'saved' && lastSaved && (
                <span className="inline-flex items-center gap-1 text-success">
                  <CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" />
                  {t('exams.take.savedAt', { time: lastSaved })}
                </span>
              )}
              {syncState === 'offline' && (
                <span className="inline-flex items-center gap-1 text-warning">
                  <CloudOff className="h-3.5 w-3.5" aria-hidden="true" />
                  {t('exams.take.offline')}
                </span>
              )}
              {syncState === 'idle' && (
                <span className="inline-flex items-center gap-1">
                  <Cloud className="h-3.5 w-3.5" aria-hidden="true" />
                  {t('exams.take.autoSaveReady')}
                </span>
              )}
              {tabWarnings > 0 && (
                <Badge tone="warning" icon={<AlertTriangle className="h-3 w-3" />}>
                  {t('exams.take.tabWarnings', { count: tabWarnings })}
                </Badge>
              )}
            </div>
          </div>

          <div className="flex items-center gap-2 sm:gap-3">
            <div
              role="timer"
              aria-live="off"
              className={cn(
                'inline-flex items-center gap-1.5 rounded-pill border px-3.5 py-1.5 font-mono text-ds-sm font-semibold tabular-nums',
                timerToneClass
              )}
            >
              <Clock className="h-4 w-4" aria-hidden="true" />
              {formatClock(seconds)}
            </div>

            <IconButton
              aria-label={t('exams.take.navigatorTitle')}
              variant="bordered"
              onClick={() => setMobileNavOpen(true)}
              className="lg:hidden"
            >
              <LayoutGrid className="h-4 w-4" />
            </IconButton>

            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Save className="h-3.5 w-3.5" />}
              onClick={() => void saveAnswers()}
              disabled={syncState === 'saving'}
              className="hidden sm:inline-flex"
            >
              {t('exams.take.saveDraft')}
            </Button>

            <Button
              variant="primary"
              size="sm"
              leftIcon={<Send className="h-3.5 w-3.5" />}
              onClick={() => setConfirmOpen(true)}
              loading={submitMutation.isPending}
            >
              {submitMutation.isPending ? t('exams.take.submitting') : t('exams.take.submit')}
            </Button>
          </div>
        </div>
      </header>

      {/* Main Content */}
      <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-6 sm:px-6">
        {error && (
          <div
            role="alert"
            className="mb-4 rounded-control border border-danger/30 bg-danger-bg px-4 py-3 text-ds-sm text-danger"
          >
            {error}
          </div>
        )}

        <div className="grid gap-6 lg:grid-cols-[1fr_280px] items-start">
          {/* Active Question Card */}
          {activeQuestion && (
            <Card padding="lg" className="space-y-5">
              <div className="flex flex-wrap items-center justify-between gap-2 pb-4 border-b border-border-subtle">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="text-ds-base font-semibold text-fg">
                    {t('exams.take.questionNumber', { number: activeQuestion.order })}
                  </span>
                  <Badge tone="neutral">
                    {t('exams.take.points', { points: activeQuestion.points })}
                  </Badge>
                  <Badge tone="info">
                    {t(`questionType.${activeQuestion.type}`, { defaultValue: activeQuestion.type })}
                  </Badge>
                </div>

                <Button
                  variant={flagged[activeQuestion.questionId] ? 'secondary' : 'text'}
                  size="sm"
                  leftIcon={
                    <Flag
                      className={cn(
                        'h-3.5 w-3.5',
                        flagged[activeQuestion.questionId] && 'fill-warning text-warning'
                      )}
                    />
                  }
                  onClick={() => toggleFlag(activeQuestion.questionId)}
                >
                  {flagged[activeQuestion.questionId]
                    ? t('exams.take.flagged')
                    : t('exams.take.flagQuestion')}
                </Button>
              </div>

              <div className="text-ds-base text-fg leading-relaxed whitespace-pre-wrap">
                {activeQuestion.content}
              </div>

              {activeQuestion.imageUrl && (
                <img
                  src={activeQuestion.imageUrl}
                  alt={t('exams.take.questionNumber', { number: activeQuestion.order })}
                  className="max-h-72 rounded-card border border-border object-contain"
                />
              )}

              {activeQuestion.type === 'FillInTheBlank' ||
              activeQuestion.type === 'Essay' ||
              activeQuestion.type === 'Matching' ||
              activeQuestion.type === 'Ordering' ? (
                <div className="pt-1">
                  <textarea
                    rows={activeQuestion.type === 'FillInTheBlank' ? 2 : 5}
                    value={textAnswers[activeQuestion.questionId] ?? ''}
                    onChange={(e) =>
                      setTextAnswers((prev) => ({
                        ...prev,
                        [activeQuestion.questionId]: e.target.value,
                      }))
                    }
                    placeholder={t('exams.teacher.textAnswerPlaceholder')}
                    className="w-full rounded-control border border-border bg-bg px-3.5 py-2.5 text-ds-sm text-fg placeholder:text-fg-disabled focus:border-info focus:outline-none focus:ring-2 focus:ring-info/20"
                  />
                </div>
              ) : (
                <div className="space-y-2.5 pt-1">
                  {activeQuestion.options.map((opt, optIdx) => {
                    const selected = (answers[activeQuestion.questionId] ?? []).includes(opt.optionId);
                    const letter = String.fromCharCode(65 + optIdx);
                    return (
                      <label
                        key={opt.optionId}
                        className={cn(
                          'flex items-start gap-3 rounded-card border p-3.5 cursor-pointer transition-colors',
                          selected
                            ? 'border-primary bg-surface ring-1 ring-primary'
                            : 'border-border bg-bg hover:bg-surface'
                        )}
                      >
                        <input
                          type={activeQuestion.type === 'MultipleChoice' ? 'checkbox' : 'radio'}
                          name={`q-${activeQuestion.questionId}`}
                          checked={selected}
                          onChange={() =>
                            toggleOption(activeQuestion.questionId, opt.optionId, activeQuestion.type)
                          }
                          className="mt-1 h-4 w-4 accent-[var(--primary)] shrink-0"
                        />
                        <span className="text-ds-sm text-fg">
                          <strong className="mr-2 text-fg-secondary">{letter}.</strong>
                          {opt.content}
                        </span>
                      </label>
                    );
                  })}
                </div>
              )}

              {/* Prev / Next Controls */}
              <div className="flex items-center justify-between gap-3 pt-4 border-t border-border-subtle">
                <Button
                  variant="secondary"
                  disabled={currentIndex === 0}
                  leftIcon={<ChevronLeft className="h-4 w-4" />}
                  onClick={() => setCurrentIndex((i) => Math.max(0, i - 1))}
                >
                  {t('exams.take.prevQuestion')}
                </Button>

                <span className="text-ds-xs text-fg-secondary tabular-nums">
                  {currentIndex + 1} / {questions.length}
                </span>

                {currentIndex < questions.length - 1 ? (
                  <Button
                    variant="primary"
                    rightIcon={<ChevronRight className="h-4 w-4" />}
                    onClick={() => setCurrentIndex((i) => Math.min(questions.length - 1, i + 1))}
                  >
                    {t('exams.take.nextQuestion')}
                  </Button>
                ) : (
                  <Button
                    variant="primary"
                    leftIcon={<Send className="h-4 w-4" />}
                    onClick={() => setConfirmOpen(true)}
                  >
                    {t('exams.take.submit')}
                  </Button>
                )}
              </div>
            </Card>
          )}

          {/* Desktop Question Navigator */}
          <Card className="hidden lg:block sticky top-24">{renderNavigator()}</Card>
        </div>
      </main>

      {/* Mobile Navigator Drawer */}
      <Drawer
        open={mobileNavOpen}
        onOpenChange={setMobileNavOpen}
        title={t('exams.take.navigatorTitle')}
      >
        {renderNavigator(() => setMobileNavOpen(false))}
      </Drawer>

      {/* Submit Confirmation Dialog */}
      <ConfirmDialog
        open={confirmOpen}
        onOpenChange={setConfirmOpen}
        title={t('exams.take.confirmSubmitTitle')}
        description={
          unansweredCount > 0
            ? t('exams.take.confirmSubmitDesc', {
                answered: answeredCount,
                total: questions.length,
                unanswered: unansweredCount,
              })
            : t('exams.take.confirmSubmitAllDone', { total: questions.length })
        }
        confirmLabel={t('exams.take.submit')}
        cancelLabel={t('common.cancel')}
        loading={submitMutation.isPending}
        onConfirm={() => submitMutation.mutate()}
      />
    </div>
  );
}
