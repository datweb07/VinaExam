import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from 'react-router-dom';
import { api } from '../lib/api';
import type { AttemptResultDto } from '../lib/types';

export function AttemptResultPage() {
  const { attemptId } = useParams<{ attemptId: string }>();

  const { data: result, isLoading } = useQuery({
    queryKey: ['attempt-result', attemptId],
    queryFn: async () => (await api.get<AttemptResultDto>(`/attempts/${attemptId}/result`)).data,
    enabled: Boolean(attemptId),
  });

  if (isLoading || !result) {
    return <div className="text-sm text-slate-500">Đang tải kết quả...</div>;
  }

  return (
    <div className="space-y-5">
      <div className="bg-white rounded-lg border border-slate-200 p-6 flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-xl font-bold text-slate-900">{result.examTitle}</h1>
          <div className="text-sm text-slate-500 mt-1">
            Trạng thái: {result.status}
            {result.flaggedForReview && (
              <span className="ml-2 text-amber-600 font-medium">
                ⚠ Đã gắn cờ xem xét ({result.suspiciousEventCount} sự kiện)
              </span>
            )}
          </div>
        </div>
        <div className="text-right">
          <div className="text-3xl font-bold text-indigo-700">
            {result.score} / {result.maxScore}
          </div>
          <span
            className={`inline-block mt-1 px-2.5 py-0.5 rounded-full text-xs font-semibold ${
              result.isPassed ? 'bg-emerald-100 text-emerald-800' : 'bg-red-100 text-red-700'
            }`}
          >
            {result.isPassed ? 'ĐẠT' : 'CHƯA ĐẠT'}
          </span>
        </div>
      </div>

      <div className="space-y-3">
        {result.questions.map((q) => (
          <div key={q.questionId} className="bg-white rounded-lg border border-slate-200 p-4">
            <div className="flex justify-between gap-3">
              <div className="font-medium text-sm text-slate-900">
                Câu {q.order}: {q.content}
              </div>
              <span
                className={`text-xs font-semibold shrink-0 px-2 py-0.5 rounded ${
                  q.isCorrect
                    ? 'bg-emerald-100 text-emerald-700'
                    : q.earnedPoints > 0
                      ? 'bg-amber-100 text-amber-700'
                      : 'bg-red-100 text-red-700'
                }`}
              >
                {q.earnedPoints} / {q.maxPoints} đ
              </span>
            </div>
            {q.explanation && <p className="mt-2 text-xs text-slate-600">Giải thích: {q.explanation}</p>}
          </div>
        ))}
      </div>

      <Link
        to="/student/exams"
        className="inline-block px-4 py-2 rounded-md bg-indigo-600 text-white text-sm font-medium hover:bg-indigo-700"
      >
        ← Quay lại danh sách kỳ thi
      </Link>
    </div>
  );
}
