import { useMutation } from '@tanstack/react-query';
import {
  ArrowLeft,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Info,
  Send,
  XCircle,
} from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAccessibility } from '../../lib/accessibility';
import { api, extractErrorMessage } from '../../lib/api';
import { cn } from '../../lib/cn';
import type {
  PracticeAnswerFeedbackDto,
  PracticeSessionPaperDto,
  PracticeSessionResultDto,
  QuestionType,
} from '../../lib/types';
import { ExamToolbar } from '../exam/ExamToolbar';
import { PassageSplitPane } from '../exam/PassageSplitPane';
import { QuestionRenderer } from '../exam/QuestionRenderer';
import { Badge, Button, Card, CardHeader, Progress, useToast } from '../ui';
import { MathText } from '../../components/math/MathText';

interface PracticeSessionRunnerProps {
  paper: PracticeSessionPaperDto;
  onExit: () => void;
  onCompleted: () => void;
}

export function PracticeSessionRunner({
  paper,
  onExit,
  onCompleted,
}: PracticeSessionRunnerProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const { prefs: a11yPrefs } = useAccessibility();

  const [fontScale, setFontScale] = useState<'sm' | 'md' | 'lg'>(a11yPrefs.fontScale);
  const [highContrast, setHighContrast] = useState(a11yPrefs.highContrast);
  const [questionNotes, setQuestionNotes] = useState<Record<string, string>>({});
  const [currentIndex, setCurrentIndex] = useState(0);

  useEffect(() => {
    setFontScale(a11yPrefs.fontScale);
    setHighContrast(a11yPrefs.highContrast);
  }, [a11yPrefs.fontScale, a11yPrefs.highContrast]);
  const [answers, setAnswers] = useState<Record<string, string[]>>({});
  const [textAnswers, setTextAnswers] = useState<Record<string, string>>({});
  const [struckOptions, setStruckOptions] = useState<Record<string, boolean>>({});
  const [feedbackByQId, setFeedbackByQId] = useState<Record<string, PracticeAnswerFeedbackDto>>({});
  const [result, setResult] = useState<PracticeSessionResultDto | null>(null);
  const [remainingSeconds, setRemainingSeconds] = useState<number | null>(
    paper.mode === 'MockExam' && paper.durationMinutes ? paper.durationMinutes * 60 : null
  );

  const activeQuestion = paper.questions[currentIndex];

  const checkAnswerMutation = useMutation({
    mutationFn: async (questionId: string) =>
      (
        await api.post<PracticeAnswerFeedbackDto>(
          `/students/me/practice/sessions/${paper.sessionId}/answer`,
          {
            questionId,
            selectedOptionIds: answers[questionId] ?? [],
            textAnswer: textAnswers[questionId] ?? null,
          }
        )
      ).data,
    onSuccess: (fb) => {
      setFeedbackByQId((prev) => ({ ...prev, [fb.questionId]: fb }));
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    },
  });

  const completeMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<PracticeSessionResultDto>(
          `/students/me/practice/sessions/${paper.sessionId}/complete`,
          {
            answers: paper.questions.map((q) => ({
              questionId: q.questionId,
              selectedOptionIds: answers[q.questionId] ?? [],
              textAnswer: textAnswers[q.questionId] ?? null,
            })),
          }
        )
      ).data,
    onSuccess: (res) => {
      setResult(res);
      onCompleted();
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    },
  });

  useEffect(() => {
    if (remainingSeconds === null || result) return;
    if (remainingSeconds === 0) {
      if (!completeMutation.isPending) completeMutation.mutate();
      return;
    }
    const timer = setInterval(() => {
      setRemainingSeconds((prev) => (prev !== null && prev > 0 ? prev - 1 : 0));
    }, 1000);
    return () => clearInterval(timer);
  }, [remainingSeconds, result, completeMutation]);

  function toggleOption(questionId: string, optionId: string, type: QuestionType) {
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
  }

  if (result) {
    return (
      <div className="space-y-6">
        <Card padding="lg" className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-4">
            <div>
              <Badge tone="info">
                {result.mode === 'Study' ? t('studentPractice.modeStudy') : t('studentPractice.modeMock')}
              </Badge>
              <h2 className="mt-2 text-ds-xl font-semibold text-fg">{t('studentPractice.resultTitle')}</h2>
            </div>
            <div className="text-right tabular-nums">
              <div className="text-ds-2xl font-bold text-fg">
                {result.correctCount}/{result.totalQuestions}
              </div>
              <div className="text-ds-xs text-fg-secondary">{result.accuracyPercent}%</div>
            </div>
          </div>

          <Progress
            value={result.accuracyPercent}
            tone={result.accuracyPercent >= 70 ? 'success' : result.accuracyPercent >= 50 ? 'default' : 'danger'}
          />

          {result.byTopic.length > 0 && (
            <div className="pt-3 border-t border-border-subtle space-y-2.5">
              <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary">
                {t('studentPractice.topicBreakdown')}
              </h3>
              <div className="grid gap-2.5 sm:grid-cols-2">
                {result.byTopic.map((tp) => (
                  <div
                    key={tp.topicId}
                    className="rounded-control border border-border-subtle bg-surface/50 p-3 space-y-1.5 text-ds-xs"
                  >
                    <div className="flex justify-between gap-2">
                      <span className="font-semibold text-fg truncate">{tp.topicName}</span>
                      <span className="tabular-nums text-fg-secondary">
                        {tp.correct}/{tp.total} ({tp.accuracyPercent}%)
                      </span>
                    </div>
                    <Progress value={tp.accuracyPercent} />
                  </div>
                ))}
              </div>
            </div>
          )}

          <div className="flex justify-end pt-2">
            <Button variant="accent" leftIcon={<ArrowLeft className="h-4 w-4" />} onClick={onExit}>
              {t('studentPractice.backToPractice')}
            </Button>
          </div>
        </Card>

        {/* Detailed review */}
        <div className="space-y-3">
          {result.questions.map((q) => (
            <Card key={q.questionId} padding="md" className="space-y-2.5">
              <div className="flex items-start justify-between gap-3">
                <div className="flex items-start gap-2 min-w-0">
                  {q.isCorrect ? (
                    <CheckCircle2 className="h-4 w-4 text-success shrink-0 mt-0.5" aria-hidden="true" />
                  ) : (
                    <XCircle className="h-4 w-4 text-danger shrink-0 mt-0.5" aria-hidden="true" />
                  )}
                  <div className="text-ds-sm font-medium text-fg">
                    <span className="text-fg-secondary mr-1.5">#{q.order}</span>
                    <MathText>{q.content}</MathText>
                  </div>
                </div>
                <Badge tone="neutral">{q.topicName}</Badge>
              </div>
              {q.explanation && (
                <div className="flex items-start gap-2 rounded-control bg-surface px-3 py-2 text-ds-xs text-fg-secondary">
                  <Info className="h-3.5 w-3.5 shrink-0 mt-0.5 text-accent" aria-hidden="true" />
                  <span><MathText>{q.explanation}</MathText></span>
                </div>
              )}
            </Card>
          ))}
        </div>
      </div>
    );
  }

  const activeFeedback = activeQuestion ? feedbackByQId[activeQuestion.questionId] : undefined;
  const mins = remainingSeconds !== null ? Math.floor(remainingSeconds / 60) : 0;
  const secs = remainingSeconds !== null ? remainingSeconds % 60 : 0;

  return (
    <div className="space-y-5">
      {/* Header Bar */}
      <Card padding="sm" className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2">
          <Button variant="secondary" size="sm" leftIcon={<ArrowLeft className="h-3.5 w-3.5" />} onClick={onExit}>
            {t('common.back')}
          </Button>
          <Badge tone="info">
            {paper.mode === 'Study' ? t('studentPractice.modeStudy') : t('studentPractice.modeMock')}
          </Badge>
          <span className="text-ds-xs text-fg-secondary tabular-nums">
            {currentIndex + 1} / {paper.questions.length}
          </span>
        </div>

        <div className="flex items-center gap-2">
          {remainingSeconds !== null && (
            <div className="inline-flex items-center gap-1.5 rounded-pill border border-border bg-surface px-3 py-1 font-mono text-ds-xs font-semibold tabular-nums text-fg">
              <Clock className="h-3.5 w-3.5" aria-hidden="true" />
              {String(mins).padStart(2, '0')}:{String(secs).padStart(2, '0')}
            </div>
          )}
          <Button
            variant="accent"
            size="sm"
            loading={completeMutation.isPending}
            leftIcon={<Send className="h-3.5 w-3.5" />}
            onClick={() => completeMutation.mutate()}
          >
            {t('studentPractice.finishSession')}
          </Button>
        </div>
      </Card>

      {activeQuestion && (
        <div
          className={cn(
            'grid gap-5 items-start',
            activeQuestion.passage && 'lg:grid-cols-2',
            highContrast && 'high-contrast'
          )}
        >
          {activeQuestion.passage && (
            <PassageSplitPane
              passage={activeQuestion.passage}
              attemptId={paper.sessionId}
              fontSizeClass={fontScale === 'lg' ? 'text-ds-lg' : fontScale === 'sm' ? 'text-ds-xs' : 'text-ds-sm'}
            />
          )}

          <Card
            padding="lg"
            className={cn(
              'space-y-5',
              fontScale === 'lg' ? 'text-ds-lg' : fontScale === 'sm' ? 'text-ds-xs' : 'text-ds-sm'
            )}
          >
            <CardHeader
              title={`${t('exams.take.questionNumber', { number: activeQuestion.order })} / ${paper.questions.length}`}
              action={
                <div className="flex flex-wrap items-center gap-2">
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
                  <Badge tone="neutral">
                    {t(`questionType.${activeQuestion.type}`, { defaultValue: activeQuestion.type })}
                  </Badge>
                </div>
              }
            />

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
              fontSizeClass="text-ds-sm"
            />

            {/* Study Mode Immediate Feedback */}
            {paper.mode === 'Study' && (
              <div className="space-y-3">
                <Button
                  variant="secondary"
                  size="sm"
                  loading={checkAnswerMutation.isPending}
                  onClick={() => checkAnswerMutation.mutate(activeQuestion.questionId)}
                >
                  {t('studentPractice.checkAnswerBtn')}
                </Button>

                {activeFeedback && (
                  <div
                    className={cn(
                      'rounded-control border p-3.5 space-y-1.5 text-ds-xs',
                      activeFeedback.isCorrect
                        ? 'border-success/40 bg-success-bg/30 text-fg'
                        : 'border-danger/40 bg-danger-bg/30 text-fg'
                    )}
                  >
                    <div className="flex items-center gap-1.5 font-semibold">
                      {activeFeedback.isCorrect ? (
                        <>
                          <CheckCircle2 className="h-4 w-4 text-success" aria-hidden="true" />
                          <span className="text-success">{t('studentPractice.correctFeedback')}</span>
                        </>
                      ) : (
                        <>
                          <XCircle className="h-4 w-4 text-danger" aria-hidden="true" />
                          <span className="text-danger">{t('studentPractice.wrongFeedback')}</span>
                        </>
                      )}
                    </div>
                    {activeFeedback.explanation && (
                      <p className="text-fg-secondary whitespace-pre-wrap"><MathText>{activeFeedback.explanation}</MathText></p>
                    )}
                  </div>
                )}
              </div>
            )}

            <div className="flex items-center justify-between gap-2 pt-3 border-t border-border-subtle">
              <Button
                variant="secondary"
                disabled={currentIndex === 0}
                leftIcon={<ChevronLeft className="h-4 w-4" />}
                onClick={() => setCurrentIndex((i) => Math.max(0, i - 1))}
              >
                {t('common.previous')}
              </Button>
              {currentIndex < paper.questions.length - 1 ? (
                <Button
                  variant="primary"
                  rightIcon={<ChevronRight className="h-4 w-4" />}
                  onClick={() => setCurrentIndex((i) => Math.min(paper.questions.length - 1, i + 1))}
                >
                  {t('common.next')}
                </Button>
              ) : (
                <Button
                  variant="accent"
                  loading={completeMutation.isPending}
                  leftIcon={<Send className="h-4 w-4" />}
                  onClick={() => completeMutation.mutate()}
                >
                  {t('studentPractice.finishSession')}
                </Button>
              )}
            </div>
          </Card>
        </div>
      )}
    </div>
  );
}
