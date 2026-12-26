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
import { Link, useNavigate, useParams } from 'react-router-dom';
import { isQuestionAnswered } from '../components/exam/examAnswerHelpers';
import { ExamNavigator } from '../components/exam/ExamNavigator';
import { ExamToolbar } from '../components/exam/ExamToolbar';
import { PassageSplitPane } from '../components/exam/PassageSplitPane';
import { PreSubmitReviewDialog } from '../components/exam/PreSubmitReviewDialog';
import { SectionHeading } from '../components/exam/SectionHeading';
import { QuestionRenderer } from '../components/exam/QuestionRenderer';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Drawer,
  ErrorState,
  useToast,
} from '../components/ui';
import { ExamAutosaveController } from '../hooks/useExamAutosave';
import { useLocale } from '../i18n/useLocale';
import { useAccessibility } from '../lib/accessibility';
import { api, extractErrorMessage } from '../lib/api';
import { cn } from '../lib/cn';
import {
  captureEvidenceSnapshot,
  startExamTabBarMonitor,
  stopScreenShareProctoring,
} from '../lib/examEvidenceCapture';
import type {
  AttemptPaperDto,
  AttemptResultDto,
  HeartbeatAttemptResponse,
  QuestionType,
} from '../lib/types';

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
  const { toast } = useToast();
  const navigate = useNavigate();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [answers, setAnswers] = useState<Record<string, string[]>>({});
  const [textAnswers, setTextAnswers] = useState<Record<string, string>>({});
  const [flagged, setFlagged] = useState<Record<string, boolean>>(() => {
    try {
      const raw = localStorage.getItem(`vinaexam_flagged_${attemptId ?? ''}`);
      if (!raw) return {};
      const list = JSON.parse(raw) as string[];
      return Object.fromEntries(list.map((id) => [id, true]));
    } catch {
      return {};
    }
  });
  const { prefs: a11yPrefs } = useAccessibility();
  const [struckOptions, setStruckOptions] = useState<Record<string, boolean>>({});
  const [questionNotes, setQuestionNotes] = useState<Record<string, string>>({});
  const [fontScale, setFontScale] = useState<'sm' | 'md' | 'lg'>(a11yPrefs.fontScale);
  const [highContrast, setHighContrast] = useState(a11yPrefs.highContrast);

  useEffect(() => {
    setFontScale(a11yPrefs.fontScale);
    setHighContrast(a11yPrefs.highContrast);
  }, [a11yPrefs.fontScale, a11yPrefs.highContrast]);

  const [currentIndex, setCurrentIndex] = useState(0);
  const [remainingSeconds, setRemainingSeconds] = useState<number | null>(null);
  const [syncState, setSyncState] = useState<SyncState>('idle');
  const [lastSaved, setLastSaved] = useState<string | null>(null);
  const [tabWarnings, setTabWarnings] = useState(0);
  const [reviewOpen, setReviewOpen] = useState(false);
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [submissionReceipt, setSubmissionReceipt] = useState<AttemptResultDto | null>(null);

  const answersRef = useRef(answers);
  answersRef.current = answers;
  const textAnswersRef = useRef(textAnswers);
  textAnswersRef.current = textAnswers;
  const submittedOnceRef = useRef(false);
  const warnedMilestonesRef = useRef<Set<number>>(new Set());
  const sessionTokenRef = useRef(
    typeof crypto !== 'undefined' && 'randomUUID' in crypto
      ? crypto.randomUUID()
      : `sess-${Date.now()}-${Math.random().toString(36).slice(2)}`
  );
  const paperRef = useRef<AttemptPaperDto | undefined>(undefined);
  const currentIndexRef = useRef(currentIndex);
  currentIndexRef.current = currentIndex;
  const remainingSecondsRef = useRef(remainingSeconds);
  remainingSecondsRef.current = remainingSeconds;
  const answeredCountRef = useRef(0);
  const openTabCountGetterRef = useRef<() => number>(() => 1);
  const lastEventTsRef = useRef<Record<string, number>>({});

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
          setLastSaved(new Date().toLocaleTimeString(intlLocale));
          setError(null);
        } else if (errMsg) {
          setError(errMsg);
        }
      },
    });
  }, [attemptId, intlLocale]);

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
  paperRef.current = paper;

  // Ensure screen-share proctoring stream is always stopped when leaving TakeExamPage.
  useEffect(() => {
    return () => {
      stopScreenShareProctoring();
    };
  }, []);

  const captureCurrentSnapshot = useCallback((eventLabel: string, details: string) => {
    const currentPaper = paperRef.current;
    const currentQuestions = currentPaper?.questions ?? [];
    const idx = currentIndexRef.current;
    const activeQ = currentQuestions[idx];
    return captureEvidenceSnapshot({
      examTitle: currentPaper?.examTitle ?? 'Bài thi trực tuyến',
      eventLabel,
      details,
      questionIndex: activeQ ? idx : undefined,
      totalQuestions: currentQuestions.length || undefined,
      questionPreview: activeQ?.content,
      answeredCount: answeredCountRef.current,
      remainingSeconds: remainingSecondsRef.current ?? undefined,
      openTabCount: openTabCountGetterRef.current(),
    });
  }, []);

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
      stopScreenShareProctoring();
      setReviewOpen(false);
      setSubmissionReceipt(res);
    },
    onError: (err) => {
      submittedOnceRef.current = false;
      setReviewOpen(false);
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

  // Warn before accidentally closing/reloading tab while exam is in progress.
  useEffect(() => {
    if (submissionReceipt) return;
    const onBeforeUnload = (e: BeforeUnloadEvent) => {
      e.preventDefault();
      e.returnValue = '';
    };
    window.addEventListener('beforeunload', onBeforeUnload);
    return () => window.removeEventListener('beforeunload', onBeforeUnload);
  }, [submissionReceipt]);

  // Single stable 1s countdown interval synced by server responses & heartbeat.
  const hasTimerStarted = remainingSeconds !== null && !submissionReceipt;
  useEffect(() => {
    if (!hasTimerStarted) return;
    const timer = setInterval(() => {
      setRemainingSeconds((prev) => (prev !== null && prev > 0 ? prev - 1 : 0));
    }, 1000);
    return () => clearInterval(timer);
  }, [hasTimerStarted]);

  // Non-intrusive time warnings at 10, 5, and 1 minutes remaining.
  useEffect(() => {
    if (remainingSeconds === null || submissionReceipt) return;
    for (const milestone of [600, 300, 60]) {
      if (remainingSeconds === milestone && !warnedMilestonesRef.current.has(milestone)) {
        warnedMilestonesRef.current.add(milestone);
        toast({
          tone: milestone === 60 ? 'danger' : 'warning',
          title: t('examPhase3.timeWarning', { minutes: milestone / 60 }),
        });
      }
    }
  }, [remainingSeconds, submissionReceipt, t, toast]);

  // Auto-submit exactly once when server-synced timer reaches 0.
  useEffect(() => {
    if (remainingSeconds === 0 && !submittedOnceRef.current && !submitMutation.isPending && !submissionReceipt) {
      submittedOnceRef.current = true;
      submitMutation.mutate();
    }
  }, [remainingSeconds, submitMutation, submissionReceipt]);

  // Periodic autosave & server-time heartbeat every 15 seconds.
  useEffect(() => {
    if (!attemptId || submissionReceipt) return;
    const interval = setInterval(() => {
      void saveAnswers();
      if (typeof navigator === 'undefined' || navigator.onLine) {
        api
          .post<HeartbeatAttemptResponse>(`/attempts/${attemptId}/heartbeat`, {
            sessionToken: sessionTokenRef.current,
          })
          .then(({ data }) => {
            setRemainingSeconds(data.remainingSeconds);
            setTabWarnings(data.suspiciousEventCount);
            if (data.latestTriggeredLogId) {
              const snap = captureCurrentSnapshot(
                'Thay đổi mạng / phiên làm bài',
                'Hệ thống phát hiện thay đổi mạng/IP hoặc phiên đăng nhập mới trong lúc thi'
              );
              if (snap) {
                void api
                  .post(`/attempts/${attemptId}/suspicious-events/${data.latestTriggeredLogId}/snapshot`, {
                    snapshotDataUrl: snap.snapshotDataUrl,
                    captureMode: snap.captureMode,
                  })
                  .catch(() => {});
              }
            }
            if (data.status !== 'InProgress') {
              stopScreenShareProctoring();
              navigate(to(`/student/attempts/${attemptId}/result`), { replace: true });
            }
          })
          .catch(() => {});
      }
    }, 15000);
    return () => clearInterval(interval);
  }, [attemptId, saveAnswers, navigate, to, submissionReceipt, captureCurrentSnapshot]);

  // Anti-cheat: monitor extra tabs + report anomalies with visual evidence snapshots.
  useEffect(() => {
    if (!attemptId || submissionReceipt) return;

    const reportEvent = (eventType: string, details: string, eventLabel?: string, cooldownMs = 1500) => {
      const now = Date.now();
      const prev = lastEventTsRef.current[eventType] ?? 0;
      if (now - prev < cooldownMs) return;
      lastEventTsRef.current[eventType] = now;

      const snap = captureCurrentSnapshot(eventLabel ?? eventType, details);
      api
        .post<{ suspiciousEventCount: number }>(`/attempts/${attemptId}/suspicious-events`, {
          eventType,
          details,
          snapshotDataUrl: snap?.snapshotDataUrl ?? null,
          captureMode: snap?.captureMode ?? null,
        })
        .then((res) => setTabWarnings(res.data.suspiciousEventCount))
        .catch(() => {});
    };

    const tabMonitor = startExamTabBarMonitor(attemptId, (openTabs) => {
      if (openTabs > 1) {
        reportEvent(
          'ConcurrentSession',
          `Phát hiện mở thêm tab VinaExam khác khi đang làm bài (tổng ${openTabs} tab)`,
          'Mở thêm tab VinaExam',
          3000
        );
      }
    });
    openTabCountGetterRef.current = tabMonitor.getOpenTabCount;

    let wasFullscreen = Boolean(document.fullscreenElement);
    let lastWidth = window.innerWidth;
    let lastHeight = window.innerHeight;

    function onVisibilityChange() {
      if (document.hidden) {
        reportEvent('TabSwitch', 'Học viên chuyển sang tab trình duyệt khác', 'Chuyển tab');
      }
    }
    function onWindowBlur() {
      if (!document.hidden) {
        reportEvent('WindowBlur', 'Cửa sổ làm bài mất tiêu điểm (chuyển sang ứng dụng/cửa sổ khác)', 'Rời cửa sổ');
      }
    }
    function onFullscreenChange() {
      const isNowFullscreen = Boolean(document.fullscreenElement);
      if (wasFullscreen && !isNowFullscreen) {
        reportEvent('FullscreenExit', 'Học viên thoát chế độ toàn màn hình', 'Thoát toàn màn hình');
      }
      wasFullscreen = isNowFullscreen;
    }
    function onCopyOrPaste(e: ClipboardEvent) {
      e.preventDefault();
      reportEvent('CopyPasteAttempt', `Thử thao tác ${e.type} trong khi làm bài`, 'Sao chép / Dán');
    }
    function onContextMenu(e: MouseEvent) {
      e.preventDefault();
      reportEvent('RightClick', 'Mở menu chuột phải trong khi làm bài', 'Chuột phải');
    }
    function onWindowResize() {
      const dw = Math.abs(window.innerWidth - lastWidth);
      const dh = Math.abs(window.innerHeight - lastHeight);
      if (dw > 80 || dh > 80) {
        lastWidth = window.innerWidth;
        lastHeight = window.innerHeight;
        reportEvent(
          'WindowResize',
          `Thay đổi kích thước cửa sổ làm bài (${window.innerWidth}×${window.innerHeight})`,
          'Đổi kích thước cửa sổ',
          5000
        );
      }
    }

    document.addEventListener('visibilitychange', onVisibilityChange);
    window.addEventListener('blur', onWindowBlur);
    document.addEventListener('fullscreenchange', onFullscreenChange);
    document.addEventListener('copy', onCopyOrPaste);
    document.addEventListener('paste', onCopyOrPaste);
    document.addEventListener('contextmenu', onContextMenu);
    window.addEventListener('resize', onWindowResize);
    return () => {
      tabMonitor.stop();
      openTabCountGetterRef.current = () => 1;
      document.removeEventListener('visibilitychange', onVisibilityChange);
      window.removeEventListener('blur', onWindowBlur);
      document.removeEventListener('fullscreenchange', onFullscreenChange);
      document.removeEventListener('copy', onCopyOrPaste);
      document.removeEventListener('paste', onCopyOrPaste);
      document.removeEventListener('contextmenu', onContextMenu);
      window.removeEventListener('resize', onWindowResize);
    };
  }, [attemptId, submissionReceipt, captureCurrentSnapshot]);

  const questions = paper?.questions ?? [];
  const activeQuestion = questions[currentIndex];

  const answeredCount = useMemo(
    () =>
      questions.filter((q) => isQuestionAnswered(q, answers[q.questionId], textAnswers[q.questionId]))
        .length,
    [answers, questions, textAnswers]
  );
  answeredCountRef.current = answeredCount;
  const unansweredCount = Math.max(0, questions.length - answeredCount);

  const toggleOption = useCallback((questionId: string, optionId: string, type: QuestionType) => {
    setAnswers((prev) => {
      const current = prev[questionId] ?? [];
      if (type === 'SingleChoice' || type === 'TrueFalse') {
        return { ...prev, [questionId]: [optionId] };
      }
      const next = current.includes(optionId)
        ? current.filter((x) => x !== optionId)
        : [...current, optionId];
      return { ...prev, [questionId]: next };
    });
  }, []);

  const toggleFlag = useCallback(
    (questionId: string) => {
      setFlagged((prev) => {
        const next = { ...prev, [questionId]: !prev[questionId] };
        try {
          const flaggedIds = Object.entries(next)
            .filter(([, v]) => v)
            .map(([k]) => k);
          localStorage.setItem(`vinaexam_flagged_${attemptId ?? ''}`, JSON.stringify(flaggedIds));
        } catch {
          // Ignore storage errors.
        }
        return next;
      });
    },
    [attemptId]
  );

  // Keyboard shortcuts: Alt+ArrowLeft / Alt+ArrowRight (nav), Alt+F (flag), 1-4 (choice).
  useEffect(() => {
    if (!a11yPrefs.keyboardShortcutsEnabled || !activeQuestion || submissionReceipt || reviewOpen) return;
    function onKeyDown(e: KeyboardEvent) {
      const tag = (e.target as HTMLElement | null)?.tagName;
      const inEditable = tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT';

      if (e.altKey && e.key === 'ArrowLeft') {
        e.preventDefault();
        setCurrentIndex((i) => Math.max(0, i - 1));
      } else if (e.altKey && e.key === 'ArrowRight') {
        e.preventDefault();
        setCurrentIndex((i) => Math.min(questions.length - 1, i + 1));
      } else if (e.altKey && (e.key === 'f' || e.key === 'F')) {
        e.preventDefault();
        toggleFlag(activeQuestion.questionId);
      } else if (
        !inEditable &&
        !e.altKey &&
        !e.ctrlKey &&
        !e.metaKey &&
        (activeQuestion.type === 'SingleChoice' ||
          activeQuestion.type === 'MultipleChoice' ||
          activeQuestion.type === 'TrueFalse')
      ) {
        const num = Number(e.key);
        if (num >= 1 && num <= activeQuestion.options.length) {
          toggleOption(activeQuestion.questionId, activeQuestion.options[num - 1].optionId, activeQuestion.type);
        }
      }
    }
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [a11yPrefs.keyboardShortcutsEnabled, activeQuestion, questions.length, reviewOpen, submissionReceipt, toggleFlag, toggleOption]);

  // Post-Submission Receipt Screen (strictly respects ResultPolicy)
  if (submissionReceipt) {
    const canViewResult = submissionReceipt.resultsVisible !== false;
    return (
      <div className="min-h-screen bg-surface/40 flex items-center justify-center p-4">
        <Card padding="lg" className="w-full max-w-lg space-y-5 text-center">
          <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-success-bg text-success">
            <CheckCircle2 className="h-6 w-6" aria-hidden="true" />
          </div>
          <div className="space-y-1.5">
            <h1 className="text-ds-xl font-semibold text-fg">{t('examPhase3.receiptTitle')}</h1>
            <p className="text-ds-sm text-fg-secondary">{submissionReceipt.examTitle}</p>
          </div>

          <dl className="rounded-control border border-border bg-surface/50 p-4 space-y-2 text-left text-ds-xs tabular-nums">
            <div className="flex justify-between gap-2">
              <dt className="text-fg-secondary">{t('examPhase3.receiptAttemptId')}</dt>
              <dd className="font-mono font-semibold text-fg break-all">{submissionReceipt.attemptId}</dd>
            </div>
            <div className="flex justify-between gap-2">
              <dt className="text-fg-secondary">{t('examPhase3.receiptSubmittedAt')}</dt>
              <dd className="font-medium text-fg">
                {new Date(submissionReceipt.submittedAt ?? Date.now()).toLocaleString(intlLocale)}
              </dd>
            </div>
          </dl>

          {!canViewResult && (
            <div className="rounded-control border border-info/30 bg-info-bg/30 p-3.5 text-ds-xs text-fg">
              {submissionReceipt.resultsPublishedAt
                ? t('examPhase3.resultsPublishedLaterAt', {
                    time: new Date(submissionReceipt.resultsPublishedAt).toLocaleString(intlLocale),
                  })
                : t('examPhase3.resultsPendingNotice')}
            </div>
          )}

          <div className="flex flex-wrap justify-center gap-2.5 pt-2">
            {canViewResult && (
              <Link to={to(`/student/attempts/${submissionReceipt.attemptId}/result`)}>
                <Button variant="accent">{t('studentExams.viewResult')}</Button>
              </Link>
            )}
            <Link to={to('/student/exams')}>
              <Button variant="secondary">{t('exams.result.backToExams')}</Button>
            </Link>
          </div>
        </Card>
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

  const fontSizeClass =
    fontScale === 'lg' ? 'text-ds-lg' : fontScale === 'sm' ? 'text-ds-xs' : 'text-ds-sm';

  const hasPassage = Boolean(activeQuestion?.passage);

  return (
    <div
      className={cn(
        'min-h-screen flex flex-col bg-surface/40 text-fg',
        highContrast && 'contrast-125'
      )}
    >
      {/* Focused Exam Top Bar */}
      <header className="sticky top-0 z-30 border-b border-border bg-bg/95 backdrop-blur-sm">
        <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-3 px-4 py-3 sm:px-6">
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

          <div className="flex items-center gap-2">
            <div
              role="timer"
              aria-live="off"
              className={cn(
                'inline-flex items-center gap-1.5 rounded-pill border px-3 py-1.5 font-mono text-ds-sm font-semibold tabular-nums',
                timerToneClass
              )}
            >
              <Clock className="h-4 w-4" aria-hidden="true" />
              {formatClock(seconds)}
            </div>

            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Save className="h-3.5 w-3.5" />}
              onClick={() => void saveAnswers()}
              className="hidden sm:inline-flex"
            >
              {t('exams.take.saveNow')}
            </Button>

            <Button
              variant="secondary"
              size="sm"
              leftIcon={<LayoutGrid className="h-3.5 w-3.5" />}
              onClick={() => setMobileNavOpen(true)}
              className="lg:hidden"
            >
              {answeredCount}/{questions.length}
            </Button>

            <Button
              variant="accent"
              size="sm"
              leftIcon={<Send className="h-3.5 w-3.5" />}
              onClick={() => setReviewOpen(true)}
            >
              {t('exams.take.submitExam')}
            </Button>
          </div>
        </div>
      </header>

      {/* Main Content */}
      <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-5 pb-24 sm:px-6 lg:pb-8">
        {error && (
          <div
            role="alert"
            className="mb-4 flex items-center gap-2 rounded-control border border-danger/30 bg-danger-bg/40 px-4 py-2.5 text-ds-xs text-danger"
          >
            <AlertTriangle className="h-4 w-4 shrink-0" aria-hidden="true" />
            <span>{error}</span>
          </div>
        )}

        <div className="grid gap-6 lg:grid-cols-[1fr_280px] items-start">
          {/* Active Question + Optional Passage Split Pane */}
          <div className={cn('grid gap-5 items-start', hasPassage && 'lg:grid-cols-2')}>
            {activeQuestion?.passage && (
              <PassageSplitPane
                passage={activeQuestion.passage}
                attemptId={paper.attemptId}
                fontSizeClass={fontSizeClass}
              />
            )}

            {activeQuestion && (
              <Card padding="lg" className="space-y-5">
                <div className="flex flex-wrap items-center justify-between gap-2 pb-3 border-b border-border-subtle">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge tone="info">
                      {t('exams.take.questionNumber', { number: activeQuestion.order })} / {questions.length}
                    </Badge>
                    <Badge tone="neutral">
                      {t(`questionType.${activeQuestion.type}`, { defaultValue: activeQuestion.type })}
                    </Badge>
                    <span className="text-ds-xs text-fg-secondary tabular-nums">
                      ({activeQuestion.points} {t('exams.take.pointsUnit')})
                    </span>
                  </div>

                  <Button
                    variant="secondary"
                    size="sm"
                    leftIcon={<Flag className="h-3.5 w-3.5" />}
                    onClick={() => toggleFlag(activeQuestion.questionId)}
                    className={cn(
                      flagged[activeQuestion.questionId] && 'border-warning text-warning bg-warning-bg'
                    )}
                  >
                    {flagged[activeQuestion.questionId] ? t('exams.take.flagged') : t('exams.take.flag')}
                  </Button>
                </div>

                <SectionHeading sections={paper.sections} order={activeQuestion.sectionOrder} />

                {/* Client-side Exam Tools (no grading impact) */}
                <ExamToolbar
                  fontScale={fontScale}
                  onFontScaleChange={setFontScale}
                  highContrast={highContrast}
                  onToggleHighContrast={() => setHighContrast((v) => !v)}
                  noteValue={questionNotes[activeQuestion.questionId] ?? ''}
                  onNoteChange={(val) =>
                    setQuestionNotes((prev) => ({ ...prev, [activeQuestion.questionId]: val }))
                  }
                />

                {/* 7-Type Question Renderer */}
                <QuestionRenderer
                  question={activeQuestion}
                  selectedOptionIds={answers[activeQuestion.questionId] ?? []}
                  textAnswer={textAnswers[activeQuestion.questionId] ?? ''}
                  struckOptions={struckOptions}
                  onToggleStrike={(optId) =>
                    setStruckOptions((prev) => ({ ...prev, [optId]: !prev[optId] }))
                  }
                  onToggleOption={toggleOption}
                  onTextAnswerChange={(qId, val) =>
                    setTextAnswers((prev) => ({ ...prev, [qId]: val }))
                  }
                  fontSizeClass={fontSizeClass}
                />

                {/* Prev / Next Navigation Footer */}
                <div className="flex items-center justify-between gap-3 pt-4 border-t border-border-subtle">
                  <Button
                    variant="secondary"
                    disabled={currentIndex === 0}
                    leftIcon={<ChevronLeft className="h-4 w-4" />}
                    onClick={() => setCurrentIndex((i) => Math.max(0, i - 1))}
                  >
                    {t('common.previous')}
                  </Button>

                  <span className="hidden sm:inline text-[11px] text-fg-secondary">
                    {t('examPhase3.shortcutsHint')}
                  </span>

                  {currentIndex < questions.length - 1 ? (
                    <Button
                      variant="primary"
                      rightIcon={<ChevronRight className="h-4 w-4" />}
                      onClick={() => setCurrentIndex((i) => Math.min(questions.length - 1, i + 1))}
                    >
                      {t('common.next')}
                    </Button>
                  ) : (
                    <Button
                      variant="accent"
                      leftIcon={<Send className="h-4 w-4" />}
                      onClick={() => setReviewOpen(true)}
                    >
                      {t('exams.take.submitExam')}
                    </Button>
                  )}
                </div>
              </Card>
            )}
          </div>

          {/* Desktop Question Navigator */}
          <aside className="hidden lg:block sticky top-20">
            <Card padding="md">
              <ExamNavigator
                questions={questions}
                answers={answers}
                textAnswers={textAnswers}
                flagged={flagged}
                currentIndex={currentIndex}
                answeredCount={answeredCount}
                onSelectIndex={setCurrentIndex}
              />
            </Card>
          </aside>
        </div>
      </main>

      {/* Mobile Question Navigator Drawer */}
      <Drawer
        open={mobileNavOpen}
        onOpenChange={setMobileNavOpen}
        title={t('exams.take.navigatorTitle')}
        side="right"
      >
        <ExamNavigator
          questions={questions}
          answers={answers}
          textAnswers={textAnswers}
          flagged={flagged}
          currentIndex={currentIndex}
          answeredCount={answeredCount}
          onSelectIndex={(idx) => {
            setCurrentIndex(idx);
            setMobileNavOpen(false);
          }}
        />
      </Drawer>

      {/* Pre-Submit Review & Two-Step Confirmation */}
      <PreSubmitReviewDialog
        open={reviewOpen}
        onOpenChange={setReviewOpen}
        questions={questions}
        answers={answers}
        textAnswers={textAnswers}
        flagged={flagged}
        answeredCount={answeredCount}
        unansweredCount={unansweredCount}
        submitting={submitMutation.isPending}
        onJumpToQuestion={setCurrentIndex}
        onConfirmSubmit={() => {
          submittedOnceRef.current = true;
          submitMutation.mutate();
        }}
      />
    </div>
  );
}
