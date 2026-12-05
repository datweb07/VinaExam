import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { FormEvent, useState } from 'react';
import { api, extractErrorMessage } from '../lib/api';
import type {
  ExamQuestionAnalyticsDto,
  ExamStatisticsDto,
  ExamSummaryDto,
  PagedResult,
  SubjectDto,
} from '../lib/types';

export function TeacherExamsPage() {
  const queryClient = useQueryClient();
  const [selectedExamId, setSelectedExamId] = useState<string | null>(null);
  const [title, setTitle] = useState('');
  const [durationMinutes, setDurationMinutes] = useState(15);
  const [questionCount, setQuestionCount] = useState(2);
  const [error, setError] = useState<string | null>(null);

  const { data: subjects } = useQuery({
    queryKey: ['subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
  });

  const { data: exams } = useQuery({
    queryKey: ['teacher-exams'],
    queryFn: async () => (await api.get<PagedResult<ExamSummaryDto>>('/exams?page=1&pageSize=50')).data,
  });

  const activeExamId = selectedExamId ?? exams?.items[0]?.id ?? null;

  const { data: stats } = useQuery({
    queryKey: ['exam-stats', activeExamId],
    queryFn: async () => (await api.get<ExamStatisticsDto>(`/exams/${activeExamId}/statistics`)).data,
    enabled: Boolean(activeExamId),
  });

  const { data: qAnalytics } = useQuery({
    queryKey: ['exam-q-analytics', activeExamId],
    queryFn: async () => (await api.get<ExamQuestionAnalyticsDto>(`/exams/${activeExamId}/question-analytics`)).data,
    enabled: Boolean(activeExamId),
  });

  const createExamMutation = useMutation({
    mutationFn: async () => {
      const subject = subjects?.[0];
      const topic = subject?.topics[0];
      if (!subject || !topic) throw new Error('Cần có ít nhất 1 môn học và 1 chủ đề.');
      await api.post('/exams', {
        subjectId: subject.id,
        title,
        durationMinutes,
        passScore: 1,
        shuffleQuestions: true,
        shuffleOptions: true,
        matrixRules: [{ topicId: topic.id, difficulty: 'Easy', questionCount, pointsPerQuestion: 1 }],
      });
    },
    onSuccess: () => {
      setTitle('');
      setError(null);
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => setError(extractErrorMessage(err)),
  });

  const publishMutation = useMutation({
    mutationFn: async (examId: string) => {
      await api.post(`/exams/${examId}/publish`);
    },
    onSuccess: () => {
      setError(null);
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => setError(extractErrorMessage(err)),
  });

  function handleCreate(e: FormEvent) {
    e.preventDefault();
    createExamMutation.mutate();
  }

  const maxBucket = Math.max(1, ...(stats?.histogram.map((b) => b.count) ?? [1]));

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-xl font-bold text-slate-900">Kỳ thi theo ma trận &amp; Thống kê phổ điểm</h1>
        <p className="text-sm text-slate-500">Tạo kỳ thi theo ma trận, publish kiểm tra đủ câu hỏi và xem phổ điểm / phân tích câu hỏi.</p>
      </div>

      {error && <div className="rounded-md bg-red-50 border border-red-200 p-3 text-sm text-red-700">{error}</div>}

      <form onSubmit={handleCreate} className="bg-white rounded-lg border border-slate-200 p-4 flex flex-wrap gap-3 items-end">
        <div className="flex-1 min-w-[200px]">
          <label className="block text-xs font-medium text-slate-600">Tên kỳ thi mới</label>
          <input
            required
            placeholder="VD: Kiểm tra ngữ pháp tuần 5"
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            className="mt-1 w-full rounded-md border border-slate-300 px-3 py-1.5 text-sm"
          />
        </div>
        <div className="w-28">
          <label className="block text-xs font-medium text-slate-600">Thời gian (phút)</label>
          <input
            type="number"
            min={1}
            value={durationMinutes}
            onChange={(e) => setDurationMinutes(Number(e.target.value))}
            className="mt-1 w-full rounded-md border border-slate-300 px-3 py-1.5 text-sm"
          />
        </div>
        <div className="w-28">
          <label className="block text-xs font-medium text-slate-600">Số câu Dễ</label>
          <input
            type="number"
            min={1}
            value={questionCount}
            onChange={(e) => setQuestionCount(Number(e.target.value))}
            className="mt-1 w-full rounded-md border border-slate-300 px-3 py-1.5 text-sm"
          />
        </div>
        <button
          type="submit"
          disabled={createExamMutation.isPending}
          className="px-4 py-2 rounded-md bg-indigo-600 text-white text-sm font-medium hover:bg-indigo-700"
        >
          Tạo kỳ thi
        </button>
      </form>

      <div className="grid gap-3 md:grid-cols-2">
        {exams?.items.map((exam) => (
          <div
            key={exam.id}
            onClick={() => setSelectedExamId(exam.id)}
            className={`bg-white rounded-lg border p-4 cursor-pointer transition ${
              activeExamId === exam.id ? 'border-indigo-600 ring-1 ring-indigo-600' : 'border-slate-200 hover:border-slate-300'
            }`}
          >
            <div className="flex items-start justify-between gap-2">
              <div>
                <div className="font-semibold text-slate-900 text-sm">{exam.title}</div>
                <div className="text-xs text-slate-500 mt-1">
                  {exam.totalQuestions} câu · {exam.durationMinutes} phút · Tổng {exam.totalPoints}đ
                </div>
              </div>
              {exam.isPublished ? (
                <span className="px-2 py-0.5 rounded-full text-xs bg-emerald-100 text-emerald-800">Published</span>
              ) : (
                <button
                  type="button"
                  onClick={(e) => {
                    e.stopPropagation();
                    publishMutation.mutate(exam.id);
                  }}
                  className="px-2.5 py-1 rounded text-xs bg-indigo-600 text-white hover:bg-indigo-700"
                >
                  Publish
                </button>
              )}
            </div>
          </div>
        ))}
      </div>

      {stats && (
        <div className="bg-white rounded-lg border border-slate-200 p-5 space-y-5">
          <h2 className="font-bold text-slate-900">Thống kê: {stats.examTitle}</h2>
          <div className="grid grid-cols-2 md:grid-cols-5 gap-3">
            {[
              ['Lượt nộp', String(stats.totalSubmittedAttempts)],
              ['Điểm TB', String(stats.meanScore)],
              ['Trung vị', String(stats.medianScore)],
              ['Tỉ lệ đạt', `${stats.passRatePercent}%`],
              ['Bị gắn cờ', String(stats.flaggedForReviewCount)],
            ].map(([label, val]) => (
              <div key={label} className="rounded-md bg-slate-50 border border-slate-200 p-3">
                <div className="text-xs text-slate-500">{label}</div>
                <div className="text-lg font-bold text-indigo-700 mt-0.5">{val}</div>
              </div>
            ))}
          </div>

          <div>
            <div className="text-sm font-semibold text-slate-800 mb-3">Phổ điểm (Histogram)</div>
            <div className="grid grid-cols-10 gap-2 items-end h-40 pt-4 border-b border-slate-200">
              {stats.histogram.map((b) => (
                <div key={b.label} className="flex flex-col items-center h-full justify-end">
                  <div className="text-xs text-slate-600 mb-1">{b.count}</div>
                  <div
                    className="w-full bg-indigo-500 rounded-t transition-all"
                    style={{ height: `${Math.max(4, (b.count / maxBucket) * 100)}%` }}
                  />
                  <div className="text-[10px] text-slate-500 mt-1 text-center">{b.label}</div>
                </div>
              ))}
            </div>
          </div>

          {qAnalytics && qAnalytics.questions.length > 0 && (
            <div>
              <div className="text-sm font-semibold text-slate-800 mb-2">Phân tích tỉ lệ đúng từng câu hỏi</div>
              <div className="overflow-x-auto">
                <table className="w-full text-xs text-left">
                  <thead className="bg-slate-50 text-slate-600">
                    <tr>
                      <th className="p-2">Câu hỏi</th>
                      <th className="p-2">Chủ đề</th>
                      <th className="p-2">Tỉ lệ đúng</th>
                      <th className="p-2">Đánh giá</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-200">
                    {qAnalytics.questions.map((q) => (
                      <tr key={q.questionId}>
                        <td className="p-2 font-medium text-slate-800">{q.content}</td>
                        <td className="p-2 text-slate-600">{q.topicName}</td>
                        <td className="p-2">{q.correctRatePercent}% ({q.correctCount}/{q.timesAppeared})</td>
                        <td className="p-2">
                          <span
                            className={`px-2 py-0.5 rounded font-medium ${
                              q.assessment === 'TooHard'
                                ? 'bg-red-100 text-red-700'
                                : q.assessment === 'TooEasy'
                                  ? 'bg-amber-100 text-amber-800'
                                  : 'bg-emerald-100 text-emerald-700'
                            }`}
                          >
                            {q.assessment}
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
