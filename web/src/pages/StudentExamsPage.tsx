import { useMutation, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, extractErrorMessage } from '../lib/api';
import type { AttemptPaperDto, ExamSummaryDto, PagedResult } from '../lib/types';

export function StudentExamsPage() {
  const navigate = useNavigate();
  const [error, setError] = useState<string | null>(null);

  const { data, isLoading } = useQuery({
    queryKey: ['student-exams'],
    queryFn: async () => (await api.get<PagedResult<ExamSummaryDto>>('/exams?page=1&pageSize=50')).data,
  });

  const startMutation = useMutation({
    mutationFn: async (examId: string) =>
      (await api.post<AttemptPaperDto>(`/exams/${examId}/attempts/start`)).data,
    onSuccess: (paper) => navigate(`/student/attempts/${paper.attemptId}`),
    onError: (err) => setError(extractErrorMessage(err)),
  });

  return (
    <div className="space-y-4">
      <div>
        <h1 className="text-xl font-bold text-slate-900">Danh sách kỳ thi</h1>
        <p className="text-sm text-slate-500">Chọn kỳ thi để bắt đầu hoặc tiếp tục bài làm đang dở.</p>
      </div>

      {error && <div className="rounded-md bg-red-50 border border-red-200 p-3 text-sm text-red-700">{error}</div>}

      {isLoading ? (
        <div className="text-sm text-slate-500">Đang tải danh sách kỳ thi...</div>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {data?.items.map((exam) => (
            <div key={exam.id} className="bg-white rounded-lg border border-slate-200 p-5 flex flex-col justify-between">
              <div>
                <div className="text-xs font-medium text-indigo-600">{exam.subjectName}</div>
                <h2 className="text-lg font-semibold text-slate-900 mt-1">{exam.title}</h2>
                <div className="mt-3 flex flex-wrap gap-3 text-xs text-slate-600">
                  <span>⏱ {exam.durationMinutes} phút</span>
                  <span>📝 {exam.totalQuestions} câu</span>
                  <span>🎯 Tổng {exam.totalPoints} điểm (Đạt ≥ {exam.passScore})</span>
                </div>
              </div>
              <button
                onClick={() => {
                  setError(null);
                  startMutation.mutate(exam.id);
                }}
                disabled={startMutation.isPending}
                className="mt-4 w-full rounded-md bg-indigo-600 text-white py-2 text-sm font-medium hover:bg-indigo-700 disabled:opacity-50"
              >
                {startMutation.isPending ? 'Đang khởi tạo đề...' : 'Bắt đầu / Tiếp tục làm bài'}
              </button>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
