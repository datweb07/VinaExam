import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { FormEvent, useState } from 'react';
import { api, extractErrorMessage } from '../lib/api';
import type { ClassGroupDto, ClassroomDto, ClassSessionDto } from '../lib/types';

export function AdminClassesPage() {
  const queryClient = useQueryClient();
  const [classId, setClassId] = useState('');
  const [classroomId, setClassroomId] = useState('');
  const [startsAt, setStartsAt] = useState('2026-12-10T19:00');
  const [endsAt, setEndsAt] = useState('2026-12-10T21:00');
  const [topicTitle, setTopicTitle] = useState('');
  const [conflictError, setConflictError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const { data: classes } = useQuery({
    queryKey: ['classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const { data: classrooms } = useQuery({
    queryKey: ['classrooms'],
    queryFn: async () => (await api.get<ClassroomDto[]>('/classrooms')).data,
  });

  const { data: sessions } = useQuery({
    queryKey: ['sessions'],
    queryFn: async () => (await api.get<ClassSessionDto[]>('/sessions')).data,
  });

  const scheduleMutation = useMutation({
    mutationFn: async () => {
      const targetClassId = classId || classes?.[0]?.id;
      const targetRoomId = classroomId || classrooms?.[0]?.id;
      if (!targetClassId || !targetRoomId) throw new Error('Vui lòng chọn lớp học và phòng học.');
      await api.post(`/classes/${targetClassId}/sessions`, {
        classroomId: targetRoomId,
        startsAt: new Date(startsAt).toISOString(),
        endsAt: new Date(endsAt).toISOString(),
        topicTitle: topicTitle || null,
      });
    },
    onSuccess: () => {
      setConflictError(null);
      setSuccess('Đã xếp buổi học thành công (không có xung đột lịch).');
      setTopicTitle('');
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
    },
    onError: (err) => {
      setSuccess(null);
      setConflictError(extractErrorMessage(err));
    },
  });

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    scheduleMutation.mutate();
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-xl font-bold text-slate-900">Quản lý lớp học &amp; Kiểm tra xung đột lịch</h1>
        <p className="text-sm text-slate-500">
          Thử xếp một buổi học trùng giờ với buổi đã có để xem hệ thống phát hiện xung đột phòng/giáo viên/học viên (HTTP 409).
        </p>
      </div>

      {conflictError && (
        <div className="rounded-md bg-red-50 border-2 border-red-300 p-4 text-sm text-red-800">
          <div className="font-bold">⚠ Phát hiện xung đột lịch!</div>
          <div className="mt-1">{conflictError}</div>
        </div>
      )}
      {success && <div className="rounded-md bg-emerald-50 border border-emerald-200 p-3 text-sm text-emerald-700">{success}</div>}

      <form onSubmit={handleSubmit} className="bg-white rounded-lg border border-slate-200 p-4 space-y-3">
        <div className="font-semibold text-sm text-slate-800">Xếp buổi học mới</div>
        <div className="grid gap-3 md:grid-cols-4">
          <select
            value={classId || classes?.[0]?.id || ''}
            onChange={(e) => setClassId(e.target.value)}
            className="rounded-md border border-slate-300 px-3 py-2 text-sm"
          >
            {classes?.map((c) => (
              <option key={c.id} value={c.id}>{c.code} — {c.name}</option>
            ))}
          </select>
          <select
            value={classroomId || classrooms?.[0]?.id || ''}
            onChange={(e) => setClassroomId(e.target.value)}
            className="rounded-md border border-slate-300 px-3 py-2 text-sm"
          >
            {classrooms?.map((r) => (
              <option key={r.id} value={r.id}>{r.code} — {r.name}</option>
            ))}
          </select>
          <input
            type="datetime-local"
            value={startsAt}
            onChange={(e) => setStartsAt(e.target.value)}
            className="rounded-md border border-slate-300 px-3 py-2 text-sm"
          />
          <input
            type="datetime-local"
            value={endsAt}
            onChange={(e) => setEndsAt(e.target.value)}
            className="rounded-md border border-slate-300 px-3 py-2 text-sm"
          />
        </div>
        <div className="flex gap-3">
          <input
            placeholder="Nội dung buổi học (tùy chọn)..."
            value={topicTitle}
            onChange={(e) => setTopicTitle(e.target.value)}
            className="flex-1 rounded-md border border-slate-300 px-3 py-2 text-sm"
          />
          <button
            type="submit"
            disabled={scheduleMutation.isPending}
            className="px-4 py-2 rounded-md bg-indigo-600 text-white text-sm font-medium hover:bg-indigo-700"
          >
            Xếp lịch
          </button>
        </div>
      </form>

      <div className="bg-white rounded-lg border border-slate-200 overflow-hidden">
        <div className="px-4 py-3 bg-slate-50 border-b border-slate-200 font-semibold text-sm text-slate-800">
          Lịch học hiện tại ({sessions?.length ?? 0} buổi)
        </div>
        <div className="divide-y divide-slate-200">
          {sessions?.map((s) => (
            <div key={s.id} className="p-3 px-4 flex flex-wrap justify-between gap-2 text-sm">
              <div>
                <span className="font-semibold text-slate-900">{s.className}</span>
                {s.topicTitle && <span className="text-slate-500"> · {s.topicTitle}</span>}
                <div className="text-xs text-slate-500">Phòng: {s.classroomName}</div>
              </div>
              <div className="text-xs font-mono text-indigo-700">
                {new Date(s.startsAt).toLocaleString('vi-VN')} → {new Date(s.endsAt).toLocaleTimeString('vi-VN')}
              </div>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
