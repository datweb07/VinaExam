import { useQuery } from '@tanstack/react-query';
import { api } from '../lib/api';
import type { ChildOverviewDto } from '../lib/types';

export function ParentDashboardPage() {
  const { data: children, isLoading } = useQuery({
    queryKey: ['parent-children'],
    queryFn: async () => (await api.get<ChildOverviewDto[]>('/parents/me/children')).data,
  });

  if (isLoading) {
    return <div className="text-sm text-slate-500">Đang tải thông tin học tập của con...</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-xl font-bold text-slate-900">Cổng thông tin Phụ huynh</h1>
        <p className="text-sm text-slate-500">Theo dõi lớp học, điểm danh, điểm quá trình và kết quả thi của con bạn.</p>
      </div>

      {children?.map((child) => (
        <div key={child.studentId} className="bg-white rounded-lg border border-slate-200 p-5 space-y-4">
          <div className="flex flex-wrap justify-between gap-2">
            <div>
              <h2 className="text-lg font-bold text-slate-900">{child.studentName}</h2>
              <div className="text-xs text-slate-500">{child.studentEmail} · {child.relationship}</div>
            </div>
            <div className="flex gap-3 text-xs">
              <span className="px-2.5 py-1 rounded bg-emerald-50 text-emerald-700">Có mặt: {child.presentCount}</span>
              <span className="px-2.5 py-1 rounded bg-amber-50 text-amber-700">Muộn: {child.lateCount}</span>
              <span className="px-2.5 py-1 rounded bg-red-50 text-red-700">Vắng: {child.absentCount}</span>
            </div>
          </div>

          <div className="text-sm">
            <span className="font-semibold text-slate-700">Lớp đang học: </span>
            {child.enrolledClasses.length > 0 ? child.enrolledClasses.join(', ') : 'Chưa ghi danh lớp nào'}
          </div>

          {child.recentExams.length > 0 && (
            <div>
              <div className="text-xs font-semibold text-slate-600 uppercase mb-2">Kết quả thi gần đây</div>
              <div className="divide-y divide-slate-200 border border-slate-200 rounded-md text-sm">
                {child.recentExams.map((ex) => (
                  <div key={ex.attemptId} className="p-3 flex justify-between">
                    <span>{ex.examTitle}</span>
                    <span className={ex.isPassed ? 'font-bold text-emerald-700' : 'font-bold text-red-600'}>
                      {ex.score} / {ex.maxScore}
                    </span>
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>
      ))}
    </div>
  );
}
