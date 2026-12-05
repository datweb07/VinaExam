import { useMutation, useQuery } from '@tanstack/react-query';
import { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { api, extractErrorMessage } from '../lib/api';
import type { AttemptPaperDto, AttemptResultDto } from '../lib/types';

function formatClock(totalSeconds: number): string {
  const m = Math.floor(totalSeconds / 60);
  const s = totalSeconds % 60;
  return `${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
}

export function TakeExamPage() {
  const { attemptId } = useParams<{ attemptId: string }>();
  const navigate = useNavigate();

  const [answers, setAnswers] = useState<Record<string, string[]>>({});
  const [remainingSeconds, setRemainingSeconds] = useState<number | null>(null);
  const [lastSaved, setLastSaved] = useState<string | null>(null);
  const [tabWarnings, setTabWarnings] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const answersRef = useRef(answers);
  answersRef.current = answers;

  const { data: paper, isLoading } = useQuery({
    queryKey: ['attempt-paper', attemptId],
    queryFn: async () => (await api.get<AttemptPaperDto>(`/attempts/${attemptId}`)).data,
    enabled: Boolean(attemptId),
  });

  useEffect(() => {
    if (!paper) return;
    if (paper.status !== 'InProgress') {
      navigate(`/student/attempts/${paper.attemptId}/result`, { replace: true });
      return;
    }
    const initial: Record<string, string[]> = {};
    for (const q of paper.questions) {
      initial[q.questionId] = q.selectedOptionIds;
    }
    setAnswers(initial);
    setRemainingSeconds(paper.remainingSeconds);
  }, [paper, navigate]);

  const saveAnswers = useCallback(async () => {
    if (!attemptId) return;
    const payload = Object.entries(answersRef.current).map(([questionId, selectedOptionIds]) => ({
      questionId,
      selectedOptionIds,
    }));
    try {
      const { data } = await api.put<{ remainingSeconds: number }>(`/attempts/${attemptId}/answers`, {
        answers: payload,
      });
      setRemainingSeconds(data.remainingSeconds);
      setLastSaved(new Date().toLocaleTimeString('vi-VN'));
    } catch (err) {
      setError(extractErrorMessage(err));
    }
  }, [attemptId]);

  const submitMutation = useMutation({
    mutationFn: async () => {
      await saveAnswers();
      return (await api.post<AttemptResultDto>(`/attempts/${attemptId}/submit`)).data;
    },
    onSuccess: (res) => navigate(`/student/attempts/${res.attemptId}/result`, { replace: true }),
    onError: (err) => setError(extractErrorMessage(err)),
  });

  // Countdown tick synced with server remainingSeconds.
  useEffect(() => {
    if (remainingSeconds === null) return;
    if (remainingSeconds <= 0) {
      if (!submitMutation.isPending) submitMutation.mutate();
      return;
    }
    const timer = setInterval(() => {
      setRemainingSeconds((prev) => (prev !== null && prev > 0 ? prev - 1 : 0));
    }, 1000);
    return () => clearInterval(timer);
  }, [remainingSeconds, submitMutation]);

  // Periodic autosave every 15 seconds.
  useEffect(() => {
    const interval = setInterval(() => {
      void saveAnswers();
    }, 15000);
    return () => clearInterval(interval);
  }, [saveAnswers]);

  // Anti-cheat signal: detect tab switches and report to server with server timestamp.
  useEffect(() => {
    if (!attemptId) return;
    function onVisibilityChange() {
      if (document.hidden) {
        api
          .post<{ suspiciousEventCount: number }>(`/attempts/${attemptId}/suspicious-events`, {
            eventType: 'TabSwitch',
            details: 'Student switched browser tab',
          })
          .then((res) => setTabWarnings(res.data.suspiciousEventCount))
          .catch(() => {});
      }
    }
    document.addEventListener('visibilitychange', onVisibilityChange);
    return () => document.removeEventListener('visibilitychange', onVisibilityChange);
  }, [attemptId]);

  function toggleOption(questionId: string, optionId: string, type: 'SingleChoice' | 'MultipleChoice') {
    setAnswers((prev) => {
      const current = prev[questionId] ?? [];
      if (type === 'SingleChoice') {
        return { ...prev, [questionId]: [optionId] };
      }
      const next = current.includes(optionId) ? current.filter((x) => x !== optionId) : [...current, optionId];
      return { ...prev, [questionId]: next };
    });
  }

  if (isLoading || !paper) {
    return <div className="text-sm text-slate-500">Đang tải đề thi...</div>;
  }

  return (
    <div className="space-y-4">
      <div className="bg-white rounded-lg border border-slate-200 p-4 sticky top-16 z-10 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="font-bold text-slate-900">{paper.examTitle}</h1>
          <div className="text-xs text-slate-500">
            {lastSaved ? `Đã tự động lưu lúc ${lastSaved}` : 'Tự động lưu mỗi 15 giây'}
            {tabWarnings > 0 && (
              <span className="ml-3 text-amber-600 font-medium">⚠ Chuyển tab: {tabWarnings} lần</span>
            )}
          </div>
        </div>
        <div className="flex items-center gap-3">
          <div
            className={`px-3 py-1.5 rounded-md font-mono font-bold text-sm ${
              (remainingSeconds ?? 999) <= 60 ? 'bg-red-100 text-red-700' : 'bg-indigo-50 text-indigo-700'
            }`}
          >
            ⏱ {formatClock(remainingSeconds ?? 0)}
          </div>
          <button
            type="button"
            onClick={() => void saveAnswers()}
            className="px-3 py-1.5 rounded-md border border-slate-300 text-sm hover:bg-slate-100"
          >
            Lưu nháp
          </button>
          <button
            type="button"
            onClick={() => submitMutation.mutate()}
            disabled={submitMutation.isPending}
            className="px-4 py-1.5 rounded-md bg-emerald-600 text-white text-sm font-medium hover:bg-emerald-700 disabled:opacity-50"
          >
            {submitMutation.isPending ? 'Đang nộp...' : 'Nộp bài'}
          </button>
        </div>
      </div>

      {error && <div className="rounded-md bg-red-50 border border-red-200 p-3 text-sm text-red-700">{error}</div>}

      <div className="space-y-4">
        {paper.questions.map((q) => {
          const selected = answers[q.questionId] ?? [];
          return (
            <div key={q.questionId} className="bg-white rounded-lg border border-slate-200 p-5">
              <div className="flex items-start justify-between gap-2">
                <div className="font-medium text-slate-900">
                  <span className="text-indigo-600 mr-2">Câu {q.order}.</span>
                  {q.content}
                </div>
                <span className="text-xs px-2 py-0.5 rounded bg-slate-100 text-slate-600 shrink-0">
                  {q.points} đ · {q.type === 'MultipleChoice' ? 'Nhiều đáp án' : '1 đáp án'}
                </span>
              </div>
              {q.imageUrl && (
                <img src={q.imageUrl} alt="Question attachment" className="mt-3 max-h-60 rounded border" />
              )}
              <div className="mt-3 space-y-2">
                {q.options.map((opt) => {
                  const checked = selected.includes(opt.optionId);
                  return (
                    <label
                      key={opt.optionId}
                      className={`flex items-center gap-3 p-2.5 rounded-md border cursor-pointer text-sm ${
                        checked ? 'border-indigo-500 bg-indigo-50' : 'border-slate-200 hover:bg-slate-50'
                      }`}
                    >
                      <input
                        type={q.type === 'MultipleChoice' ? 'checkbox' : 'radio'}
                        name={`q-${q.questionId}`}
                        checked={checked}
                        onChange={() => toggleOption(q.questionId, opt.optionId, q.type)}
                      />
                      <span>{opt.content}</span>
                    </label>
                  );
                })}
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}
