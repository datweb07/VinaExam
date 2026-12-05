import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { FormEvent, useState } from 'react';
import { api, extractErrorMessage } from '../lib/api';
import type { PagedResult, QuestionDto, SubjectDto } from '../lib/types';

export function TeacherQuestionsPage() {
  const queryClient = useQueryClient();
  const [selectedSubjectId, setSelectedSubjectId] = useState('');
  const [difficultyFilter, setDifficultyFilter] = useState('');
  const [content, setContent] = useState('');
  const [topicId, setTopicId] = useState('');
  const [difficulty, setDifficulty] = useState<'Easy' | 'Medium' | 'Hard'>('Easy');
  const [optA, setOptA] = useState('');
  const [optB, setOptB] = useState('');
  const [optC, setOptC] = useState('');
  const [optD, setOptD] = useState('');
  const [correctIdx, setCorrectIdx] = useState(0);
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const { data: subjects } = useQuery({
    queryKey: ['subjects'],
    queryFn: async () => (await api.get<SubjectDto[]>('/subjects')).data,
  });

  const activeSubject = subjects?.find((s) => s.id === selectedSubjectId) ?? subjects?.[0];

  const { data: questions, isLoading } = useQuery({
    queryKey: ['questions', activeSubject?.id, difficultyFilter],
    queryFn: async () => {
      const params = new URLSearchParams({ page: '1', pageSize: '50' });
      if (activeSubject?.id) params.set('subjectId', activeSubject.id);
      if (difficultyFilter) params.set('difficulty', difficultyFilter);
      return (await api.get<PagedResult<QuestionDto>>(`/questions?${params}`)).data;
    },
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      const sid = activeSubject?.id;
      const tid = topicId || activeSubject?.topics[0]?.id;
      if (!sid || !tid) throw new Error('Vui lòng chọn môn học và chủ đề.');
      const opts = [optA, optB, optC, optD]
        .map((c, idx) => ({ content: c.trim(), isCorrect: idx === correctIdx }))
        .filter((o) => o.content.length > 0);
      await api.post('/questions', {
        subjectId: sid,
        topicId: tid,
        difficulty,
        type: 'SingleChoice',
        content,
        options: opts,
      });
    },
    onSuccess: () => {
      setContent('');
      setOptA('');
      setOptB('');
      setOptC('');
      setOptD('');
      setError(null);
      setMessage('Đã thêm câu hỏi mới vào ngân hàng.');
      void queryClient.invalidateQueries({ queryKey: ['questions'] });
    },
    onError: (err) => setError(extractErrorMessage(err)),
  });

  async function handleImport(file: File | undefined) {
    if (!file || !activeSubject) return;
    setError(null);
    setMessage(null);
    const form = new FormData();
    form.append('file', file);
    try {
      const { data } = await api.post<{ importedCount: number; failedCount: number; errors: Array<{ rowNumber: number; message: string }> }>(
        `/questions/import?subjectId=${activeSubject.id}`,
        form,
        { headers: { 'Content-Type': 'multipart/form-data' } }
      );
      if (data.failedCount > 0) {
        setError(`Import lỗi ${data.failedCount} dòng: dòng ${data.errors[0]?.rowNumber} — ${data.errors[0]?.message}`);
      } else {
        setMessage(`Đã import thành công ${data.importedCount} câu hỏi.`);
        void queryClient.invalidateQueries({ queryKey: ['questions'] });
      }
    } catch (err) {
      setError(extractErrorMessage(err));
    }
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    createMutation.mutate();
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-xl font-bold text-slate-900">Ngân hàng câu hỏi</h1>
          <p className="text-sm text-slate-500">Quản lý câu hỏi theo môn, chủ đề, độ khó và import hàng loạt từ Excel/CSV.</p>
        </div>
        <label className="px-3 py-2 rounded-md border border-indigo-600 text-indigo-700 text-sm font-medium hover:bg-indigo-50 cursor-pointer">
          Import Excel / CSV
          <input
            type="file"
            accept=".xlsx,.csv"
            className="hidden"
            onChange={(e) => void handleImport(e.target.files?.[0])}
          />
        </label>
      </div>

      {message && <div className="rounded-md bg-emerald-50 border border-emerald-200 p-3 text-sm text-emerald-700">{message}</div>}
      {error && <div className="rounded-md bg-red-50 border border-red-200 p-3 text-sm text-red-700">{error}</div>}

      <form onSubmit={handleSubmit} className="bg-white rounded-lg border border-slate-200 p-4 space-y-3">
        <div className="font-semibold text-sm text-slate-800">Thêm nhanh câu hỏi</div>
        <div className="grid gap-3 md:grid-cols-3">
          <select
            value={activeSubject?.id ?? ''}
            onChange={(e) => {
              setSelectedSubjectId(e.target.value);
              setTopicId('');
            }}
            className="rounded-md border border-slate-300 px-3 py-2 text-sm"
          >
            {subjects?.map((s) => (
              <option key={s.id} value={s.id}>{s.code} — {s.name}</option>
            ))}
          </select>
          <select
            value={topicId || activeSubject?.topics[0]?.id || ''}
            onChange={(e) => setTopicId(e.target.value)}
            className="rounded-md border border-slate-300 px-3 py-2 text-sm"
          >
            {activeSubject?.topics.map((t) => (
              <option key={t.id} value={t.id}>{t.name}</option>
            ))}
          </select>
          <select
            value={difficulty}
            onChange={(e) => setDifficulty(e.target.value as 'Easy' | 'Medium' | 'Hard')}
            className="rounded-md border border-slate-300 px-3 py-2 text-sm"
          >
            <option value="Easy">Dễ (Easy)</option>
            <option value="Medium">Trung bình (Medium)</option>
            <option value="Hard">Khó (Hard)</option>
          </select>
        </div>
        <input
          required
          placeholder="Nội dung câu hỏi..."
          value={content}
          onChange={(e) => setContent(e.target.value)}
          className="w-full rounded-md border border-slate-300 px-3 py-2 text-sm"
        />
        <div className="grid gap-2 md:grid-cols-2">
          {[
            [optA, setOptA, 'Đáp án A'],
            [optB, setOptB, 'Đáp án B'],
            [optC, setOptC, 'Đáp án C'],
            [optD, setOptD, 'Đáp án D'],
          ].map(([val, setter, label], idx) => (
            <div key={label as string} className="flex items-center gap-2">
              <input type="radio" name="correct" checked={correctIdx === idx} onChange={() => setCorrectIdx(idx)} />
              <input
                required={idx < 2}
                placeholder={label as string}
                value={val as string}
                onChange={(e) => (setter as (v: string) => void)(e.target.value)}
                className="flex-1 rounded-md border border-slate-300 px-3 py-1.5 text-sm"
              />
            </div>
          ))}
        </div>
        <button
          type="submit"
          disabled={createMutation.isPending}
          className="px-4 py-2 rounded-md bg-indigo-600 text-white text-sm font-medium hover:bg-indigo-700"
        >
          Lưu câu hỏi
        </button>
      </form>

      <div className="flex items-center gap-3">
        <span className="text-sm text-slate-600">Lọc độ khó:</span>
        {['', 'Easy', 'Medium', 'Hard'].map((d) => (
          <button
            key={d || 'all'}
            onClick={() => setDifficultyFilter(d)}
            className={`px-3 py-1 rounded text-xs font-medium ${
              difficultyFilter === d ? 'bg-indigo-600 text-white' : 'bg-white border border-slate-200 text-slate-700'
            }`}
          >
            {d || 'Tất cả'}
          </button>
        ))}
      </div>

      {isLoading ? (
        <div className="text-sm text-slate-500">Đang tải câu hỏi...</div>
      ) : (
        <div className="bg-white rounded-lg border border-slate-200 divide-y divide-slate-200">
          {questions?.items.map((q) => (
            <div key={q.id} className="p-4 flex items-start justify-between gap-4">
              <div>
                <div className="flex items-center gap-2 text-xs text-slate-500">
                  <span className="font-semibold text-indigo-700">{q.topicName}</span>
                  <span>·</span>
                  <span>{q.difficulty}</span>
                  <span>·</span>
                  <span>{q.type}</span>
                </div>
                <div className="text-sm font-medium text-slate-900 mt-1">{q.content}</div>
                <div className="mt-1 flex flex-wrap gap-2 text-xs">
                  {q.options.map((o) => (
                    <span
                      key={o.id}
                      className={`px-2 py-0.5 rounded ${
                        o.isCorrect ? 'bg-emerald-100 text-emerald-800 font-medium' : 'bg-slate-100 text-slate-600'
                      }`}
                    >
                      {o.content}
                    </span>
                  ))}
                </div>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
