import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Award, CheckCircle2, ClipboardList, Clock, GraduationCap, Users, XCircle } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Avatar,
  Badge,
  Button,
  Card,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Input,
  Progress,
  StatCard,
  useToast,
} from '../components/ui';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import type { ChildOverviewDto } from '../lib/types';

export function ParentDashboardPage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const [linkCode, setLinkCode] = useState('');

  const linkMutation = useMutation({
    mutationFn: async () =>
      (await api.post<{ studentName: string }>('/onboarding/parent-link', { code: linkCode.trim() })).data,
    onSuccess: (res) => {
      setLinkCode('');
      void queryClient.invalidateQueries({ queryKey: ['parent-children'] });
      toast({ tone: 'success', title: `Đã liên kết với học viên ${res.studentName}` });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const {
    data: children,
    isLoading,
    isError,
    error,
    refetch,
  } = useQuery({
    queryKey: ['parent-children'],
    queryFn: async () => (await api.get<ChildOverviewDto[]>('/parents/me/children')).data,
  });

  const list = children ?? [];
  const totalAttendance = list.reduce((s, c) => s + c.presentCount + c.lateCount + c.absentCount, 0);
  const attendedCount = list.reduce((s, c) => s + c.presentCount + c.lateCount, 0);
  const attendanceRate = totalAttendance > 0 ? Math.round((attendedCount / totalAttendance) * 100) : 100;
  const totalRecentExams = list.reduce((s, c) => s + c.recentExams.length, 0);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-ds-xl font-semibold text-fg">
          {t('dashboard.welcome', { name: user?.fullName ?? '' })}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('dashboard.parent.subtitle')}</p>
      </div>

      <Card padding="sm" className="flex flex-wrap items-end gap-3">
        <div className="flex-1 min-w-[200px]">
          <Input
            label="Mã liên kết học viên / Parent Link Code"
            placeholder="VD: XY89ZT12"
            value={linkCode}
            onChange={(e) => setLinkCode(e.target.value.toUpperCase())}
          />
        </div>
        <Button
          size="md"
          disabled={!linkCode.trim()}
          loading={linkMutation.isPending}
          onClick={() => linkMutation.mutate()}
        >
          Liên kết con
        </Button>
      </Card>

      {isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(error)}
          onRetry={() => void refetch()}
          retryLabel={t('common.retry')}
        />
      ) : isLoading ? (
        <div className="space-y-4">
          <div className="grid gap-4 sm:grid-cols-3">
            {Array.from({ length: 3 }).map((_, i) => (
              <CardSkeleton key={i} rows={1} />
            ))}
          </div>
          <CardSkeleton rows={4} />
        </div>
      ) : list.length === 0 ? (
        <EmptyState
          icon={<Users className="h-5 w-5" />}
          title={t('dashboard.parent.noChildren')}
        />
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-3">
            <StatCard
              label={t('dashboard.parent.linkedChildren')}
              value={list.length}
              icon={<Users className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.parent.attendanceRate')}
              value={`${attendanceRate}%`}
              tone={attendanceRate >= 80 ? 'success' : 'warning'}
              icon={<CheckCircle2 className="h-4 w-4" />}
            />
            <StatCard
              label={t('dashboard.parent.recentExamsCount')}
              value={totalRecentExams}
              icon={<Award className="h-4 w-4" />}
            />
          </div>

          <div className="space-y-5">
            {list.map((child) => {
              const totalSessions = child.presentCount + child.lateCount + child.absentCount;
              const childRate =
                totalSessions > 0
                  ? Math.round(((child.presentCount + child.lateCount) / totalSessions) * 100)
                  : 100;

              return (
                <Card key={child.studentId} className="space-y-5">
                  <div className="flex flex-wrap items-start justify-between gap-4">
                    <div className="flex items-center gap-3">
                      <Avatar name={child.studentName} size="md" />
                      <div>
                        <h2 className="text-ds-lg font-semibold text-fg">{child.studentName}</h2>
                        <div className="text-ds-xs text-fg-secondary">
                          {child.studentEmail} · {child.relationship}
                        </div>
                      </div>
                    </div>

                    <div className="flex flex-wrap gap-2">
                      <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                        {t('dashboard.parent.present')}: {child.presentCount}
                      </Badge>
                      <Badge tone="warning" icon={<Clock className="h-3 w-3" />}>
                        {t('dashboard.parent.late')}: {child.lateCount}
                      </Badge>
                      <Badge tone="danger" icon={<XCircle className="h-3 w-3" />}>
                        {t('dashboard.parent.absent')}: {child.absentCount}
                      </Badge>
                    </div>
                  </div>

                  {totalSessions > 0 && (
                    <Progress
                      value={childRate}
                      tone={childRate >= 80 ? 'success' : 'warning'}
                      label={t('dashboard.parent.attendanceRate')}
                    />
                  )}

                  <div className="flex flex-wrap items-center gap-2 text-ds-sm">
                    <span className="inline-flex items-center gap-1.5 font-medium text-fg-secondary">
                      <GraduationCap className="h-4 w-4" aria-hidden="true" />
                      {t('dashboard.parent.enrolledClasses')}:
                    </span>
                    {child.enrolledClasses.length > 0 ? (
                      child.enrolledClasses.map((cls) => (
                        <Badge key={cls} tone="neutral">
                          {cls}
                        </Badge>
                      ))
                    ) : (
                      <span className="text-fg-secondary">{t('dashboard.parent.noClasses')}</span>
                    )}
                  </div>

                  <div className="grid gap-5 lg:grid-cols-2 pt-2 border-t border-border-subtle">
                    {/* Recent Exams */}
                    <div>
                      <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary mb-2.5 flex items-center gap-1.5">
                        <Award className="h-3.5 w-3.5" aria-hidden="true" />
                        {t('dashboard.parent.recentExams')}
                      </h3>
                      {child.recentExams.length === 0 ? (
                        <p className="text-ds-sm text-fg-secondary">{t('dashboard.parent.noExams')}</p>
                      ) : (
                        <div className="divide-y divide-border-subtle rounded-control border border-border">
                          {child.recentExams.map((ex) => (
                            <div key={ex.attemptId} className="flex items-center justify-between gap-3 px-3.5 py-2.5 text-ds-sm">
                              <span className="font-medium text-fg truncate">{ex.examTitle}</span>
                              <div className="flex items-center gap-2 shrink-0">
                                <span className="font-semibold tabular-nums text-fg">
                                  {ex.score} / {ex.maxScore}
                                </span>
                                <Badge tone={ex.isPassed ? 'success' : 'danger'}>
                                  {ex.isPassed ? t('dashboard.parent.passed') : t('dashboard.parent.failed')}
                                </Badge>
                              </div>
                            </div>
                          ))}
                        </div>
                      )}
                    </div>

                    {/* Progress Grades */}
                    <div>
                      <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary mb-2.5 flex items-center gap-1.5">
                        <ClipboardList className="h-3.5 w-3.5" aria-hidden="true" />
                        {t('dashboard.parent.progressGrades')}
                      </h3>
                      {child.progressGrades.length === 0 ? (
                        <p className="text-ds-sm text-fg-secondary">{t('dashboard.parent.noGrades')}</p>
                      ) : (
                        <div className="divide-y divide-border-subtle rounded-control border border-border">
                          {child.progressGrades.map((g) => (
                            <div key={g.id} className="flex items-center justify-between gap-3 px-3.5 py-2.5 text-ds-sm">
                              <div className="min-w-0">
                                <div className="font-medium text-fg truncate">{g.title}</div>
                                {g.comment && <div className="text-ds-xs text-fg-secondary truncate">{g.comment}</div>}
                              </div>
                              <span className="font-semibold tabular-nums text-fg shrink-0">
                                {g.score} / {g.maxScore}
                              </span>
                            </div>
                          ))}
                        </div>
                      )}
                    </div>
                  </div>
                </Card>
              );
            })}
          </div>
        </>
      )}
    </div>
  );
}
