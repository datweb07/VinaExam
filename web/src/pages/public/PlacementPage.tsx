import { useMutation, useQuery } from '@tanstack/react-query';
import { CheckCircle2, Clock } from 'lucide-react';
import { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useLocation, useParams } from 'react-router-dom';
import { ExamNavigator } from '../../components/exam/ExamNavigator';
import { PassageSplitPane } from '../../components/exam/PassageSplitPane';
import { QuestionRenderer } from '../../components/exam/QuestionRenderer';
import { SectionHeading } from '../../components/exam/SectionHeading';
import { isQuestionAnswered } from '../../components/exam/examAnswerHelpers';
import { Badge, Button, Card, CardSkeleton, ConfirmDialog, EmptyState } from '../../components/ui';
import { useFormat } from '../../features/center/shared';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { cn } from '../../lib/cn';
import type { AttemptQuestionViewDto, ExamSectionViewDto } from '../../lib/types';

interface Placement {
  centerName: string;
  logoUrl?: string | null;
  examTitle: string;
  durationMinutes: number;
  totalQuestions: number;
  status: 'Waiting' | 'Running' | 'Finished';
  expiresAt: string;
  remainingSeconds: number;
  sections: ExamSectionViewDto[];
  questions: AttemptQuestionViewDto[];
}

/** An entry test for someone without an account. The link carries its secret after "#", so it is never sent in an address. */
export function PlacementPage() {
  const { slug = '' } = useParams();
  const token = useLocation().hash.slice(1);
  const { t } = useTranslation();
  const { locale, switchLocale } = useLocale();
  const { dateTime } = useFormat();
  const base = `/public/placement/${encodeURIComponent(slug)}`;
  const [running, setRunning] = useState<Placement | null>(null);
  const [isFinished, setIsFinished] = useState(false);
  const show = (data: Placement) => {
    setRunning(data.status === 'Running' ? data : null);
    setIsFinished(data.status === 'Finished');
  };
  const query = useQuery({
    queryKey: ['placement', slug, token],
    queryFn: async () => {
      const { data } = await api.post<Placement>(`${base}/open`, { token });
      show(data);
      return data;
    },
    enabled: Boolean(token),
    retry: false,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
    gcTime: 0,
  });
  const start = useMutation({ mutationFn: async () => (await api.post<Placement>(`${base}/start`, { token })).data, onSuccess: show });

  if (query.isLoading) return <main className="mx-auto max-w-3xl p-6"><CardSkeleton rows={5} /></main>;
  if (!token || query.isError || !query.data) {
    return <main className="mx-auto max-w-xl p-6 pt-24"><EmptyState title={t('placement.closed')} description={t('placement.closedHint')} /></main>;
  }
  const info = query.data;
  return (
    <div className="min-h-screen bg-bg text-fg">
      <header className="border-b border-border-subtle">
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-4 sm:px-6">
          <div className="flex min-w-0 items-center gap-3">
            {info.logoUrl && <img src={info.logoUrl} alt="" className="h-10 w-10 rounded-control object-contain" />}
            <span className="truncate text-ds-base font-semibold">{info.centerName}</span>
          </div>
          {!running && <Button size="sm" variant="secondary" onClick={() => switchLocale(locale === 'vi' ? 'en' : 'vi')}>{locale === 'vi' ? 'English' : 'Tiếng Việt'}</Button>}
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-4 py-8 sm:px-6">
        {isFinished ? (
          <Card className="mx-auto max-w-xl space-y-2 text-center" role="status">
            <CheckCircle2 className="mx-auto h-8 w-8 text-success" aria-hidden="true" />
            <h1 className="text-ds-lg font-semibold">{t('placement.finished')}</h1>
            <p className="text-ds-sm text-fg-secondary">{t('placement.finishedHint', { name: info.centerName })}</p>
          </Card>
        ) : running ? (
          <Paper paper={running} token={token} base={base} onFinished={() => { setRunning(null); setIsFinished(true); }} />
        ) : (
          <Card className="mx-auto max-w-xl space-y-4">
            <div>
              <h1 className="text-ds-xl font-semibold">{info.examTitle}</h1>
              <p className="mt-1 text-ds-sm text-fg-secondary">{t('placement.info', { minutes: info.durationMinutes, count: info.totalQuestions })}</p>
            </div>
            <ul className="list-disc space-y-1 pl-5 text-ds-sm text-fg-secondary">
              <li>{t('placement.ruleOnce')}</li>
              <li>{t('placement.ruleSaved')}</li>
              <li>{t('placement.ruleExpires', { time: dateTime(info.expiresAt) })}</li>
            </ul>
            {start.isError && <p role="alert" className="text-ds-sm text-danger">{extractErrorMessage(start.error)}</p>}
            <Button className="w-full" loading={start.isPending} onClick={() => start.mutate()}>{t('placement.start')}</Button>
          </Card>
        )}
      </main>
    </div>
  );
}

function Paper({ paper, token, base, onFinished }: { paper: Placement; token: string; base: string; onFinished: () => void }) {
  const { t } = useTranslation();
  const [index, setIndex] = useState(0);
  const [selected, setSelected] = useState<Record<string, string[]>>(() => Object.fromEntries(paper.questions.map((q) => [q.questionId, q.selectedOptionIds])));
  const [texts, setTexts] = useState<Record<string, string>>(() => Object.fromEntries(paper.questions.map((q) => [q.questionId, q.textAnswer ?? ''])));
  const [struck, setStruck] = useState<Record<string, boolean>>({});
  const [isConfirming, setIsConfirming] = useState(false);
  const [saveState, setSaveState] = useState<'saved' | 'saving' | 'failed'>('saved');
  const [deadline] = useState(() => Date.now() + paper.remainingSeconds * 1000);
  const [left, setLeft] = useState(paper.remainingSeconds);
  const question = paper.questions[index];
  const answered = paper.questions.filter((q) => isQuestionAnswered(q, selected[q.questionId], texts[q.questionId])).length;

  const payload = useRef<object[]>([]);
  payload.current = paper.questions.map((q) => ({ questionId: q.questionId, selectedOptionIds: selected[q.questionId], textAnswer: texts[q.questionId] || null }));
  const isFirst = useRef(true);
  const isSubmitting = useRef(false);

  const submit = useMutation({
    mutationFn: () => api.post(`${base}/submit`, { token, answers: payload.current }),
    onSuccess: onFinished,
    onError: () => { isSubmitting.current = false; },
    retry: 2,
  });
  const { mutate } = submit;
  const handIn = useCallback(() => {
    if (isSubmitting.current) return;
    isSubmitting.current = true;
    mutate();
  }, [mutate]);

  useEffect(() => {
    if (isFirst.current) {
      isFirst.current = false;
      return;
    }
    setSaveState('saving');
    const timer = setTimeout(() => {
      if (isSubmitting.current) return;
      api.put<Placement>(`${base}/answers`, { token, answers: payload.current }).then(
        ({ data }) => (data.status === 'Finished' ? onFinished() : setSaveState('saved')),
        () => setSaveState('failed')
      );
    }, 1500);
    return () => clearTimeout(timer);
  }, [selected, texts, base, token]); // eslint-disable-line react-hooks/exhaustive-deps

  useEffect(() => {
    const timer = setInterval(() => {
      const seconds = Math.max(0, Math.ceil((deadline - Date.now()) / 1000));
      setLeft(seconds);
      if (seconds === 0) {
        clearInterval(timer);
        handIn();
      }
    }, 1000);
    return () => clearInterval(timer);
  }, [deadline, handIn]);

  const clock = `${String(Math.floor(left / 60)).padStart(2, '0')}:${String(left % 60).padStart(2, '0')}`;
  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0">
          <h1 className="break-words text-ds-lg font-semibold">{paper.examTitle}</h1>
          <p role="status" className={cn('text-ds-xs', saveState === 'failed' ? 'text-danger' : 'text-fg-secondary')}>{t(`placement.save.${saveState}`)}</p>
        </div>
        <div className="flex items-center gap-3">
          <span role="timer" className={cn('inline-flex items-center gap-1.5 text-ds-base font-semibold tabular-nums', left < 60 && 'text-danger')}><Clock className="h-4 w-4" aria-hidden="true" />{clock}</span>
          <Button loading={submit.isPending} onClick={() => setIsConfirming(true)}>{t('placement.submit')}</Button>
        </div>
      </div>
      {submit.isError && <p role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">{t('placement.submitFailed')} {extractErrorMessage(submit.error)}</p>}
      <div className="grid items-start gap-6 lg:grid-cols-[1fr_260px]">
        <div className={cn('grid min-w-0 items-start gap-5', question.passage && 'lg:grid-cols-2')}>
          {question.passage && <PassageSplitPane passage={question.passage} attemptId={token.slice(0, 12)} fontSizeClass="text-ds-base" />}
          <Card padding="lg" className="space-y-5">
            <SectionHeading sections={paper.sections} order={question.sectionOrder} />
            <Badge tone="info">{t('exams.take.questionNumber', { number: question.order })} / {paper.questions.length}</Badge>
            <QuestionRenderer
              key={question.questionId}
              question={question}
              selectedOptionIds={selected[question.questionId]}
              textAnswer={texts[question.questionId]}
              struckOptions={struck}
              onToggleStrike={(id) => setStruck((s) => ({ ...s, [id]: !s[id] }))}
              onToggleOption={(id, option, type) => setSelected((s) => ({ ...s, [id]: type === 'MultipleChoice' ? (s[id].includes(option) ? s[id].filter((x) => x !== option) : [...s[id], option]) : [option] }))}
              onTextAnswerChange={(id, value) => setTexts((s) => ({ ...s, [id]: value }))}
              fontSizeClass="text-ds-base"
            />
            <div className="flex justify-between gap-3 border-t border-border-subtle pt-4">
              <Button variant="secondary" disabled={index === 0} onClick={() => setIndex(index - 1)}>{t('examParts.previous')}</Button>
              <Button variant="secondary" disabled={index === paper.questions.length - 1} onClick={() => setIndex(index + 1)}>{t('examParts.next')}</Button>
            </div>
          </Card>
        </div>
        <Card><ExamNavigator questions={paper.questions} answers={selected} textAnswers={texts} flagged={{}} currentIndex={index} answeredCount={answered} onSelectIndex={setIndex} /></Card>
      </div>
      <ConfirmDialog
        open={isConfirming}
        onOpenChange={setIsConfirming}
        title={t('placement.confirmTitle')}
        description={t('placement.confirmText', { answered, total: paper.questions.length })}
        confirmLabel={t('placement.submit')}
        cancelLabel={t('common.cancel')}
        loading={submit.isPending}
        onConfirm={() => { setIsConfirming(false); handIn(); }}
      />
    </div>
  );
}
