import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BookOpen, Building2, CalendarRange, Edit3, Plus, Trash2, Users } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Tabs,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { TermsTab } from '../../../features/center/Terms';
import { CoursesRoomsTab } from './CoursesRoomsTab';
import { useAdminClassesData } from './useAdminClassesData';

interface TopicCatalogItem {
  id: string;
  subjectId: string;
  name: string;
  description?: string | null;
  questionCount: number;
}

interface SubjectCatalogItem {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  questionCount: number;
  topics: TopicCatalogItem[];
}

interface TeacherWorkloadItem {
  teacherId: string;
  fullName: string;
  email: string;
  activeClassCount: number;
  activeStudentCount: number;
  upcomingSessionsNext30Days: number;
  sessionsThisMonth: number;
}

export function AdminCatalogPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const data = useAdminClassesData();

  const [editSubject, setEditSubject] = useState<SubjectCatalogItem | null>(null);
  const [deleteSubject, setDeleteSubject] = useState<SubjectCatalogItem | null>(null);
  const [editTopic, setEditTopic] = useState<TopicCatalogItem | null>(null);
  const [deleteTopic, setDeleteTopic] = useState<TopicCatalogItem | null>(null);
  const [createSubjectOpen, setCreateSubjectOpen] = useState(false);
  const [newSubCode, setNewSubCode] = useState('');
  const [nameInput, setNameInput] = useState('');
  const [descInput, setDescInput] = useState('');

  const subjectsQuery = useQuery({
    queryKey: ['admin-subject-catalog'],
    queryFn: async () => (await api.get<SubjectCatalogItem[]>('/subjects/catalog')).data,
  });

  const workloadQuery = useQuery({
    queryKey: ['admin-teacher-workload'],
    queryFn: async () => (await api.get<TeacherWorkloadItem[]>('/teachers/workload')).data,
  });

  const createSubjectMutation = useMutation({
    mutationFn: async () => {
      await api.post('/subjects', { code: newSubCode.trim(), name: nameInput.trim(), description: descInput.trim() || null });
    },
    onSuccess: () => {
      setCreateSubjectOpen(false);
      setNewSubCode('');
      setNameInput('');
      setDescInput('');
      toast({ tone: 'success', title: t('catalog.subjectSaved') });
      void queryClient.invalidateQueries({ queryKey: ['admin-subject-catalog'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const updateSubjectMutation = useMutation({
    mutationFn: async () => {
      if (!editSubject) return;
      await api.put(`/subjects/${editSubject.id}`, { name: nameInput.trim(), description: descInput.trim() || null });
    },
    onSuccess: () => {
      setEditSubject(null);
      toast({ tone: 'success', title: t('catalog.subjectSaved') });
      void queryClient.invalidateQueries({ queryKey: ['admin-subject-catalog'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteSubjectMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/subjects/${id}`);
    },
    onSuccess: () => {
      setDeleteSubject(null);
      toast({ tone: 'info', title: t('catalog.subjectDeleted') });
      void queryClient.invalidateQueries({ queryKey: ['admin-subject-catalog'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const updateTopicMutation = useMutation({
    mutationFn: async () => {
      if (!editTopic) return;
      await api.put(`/subjects/topics/${editTopic.id}`, { name: nameInput.trim(), description: descInput.trim() || null });
    },
    onSuccess: () => {
      setEditTopic(null);
      toast({ tone: 'success', title: t('catalog.topicSaved') });
      void queryClient.invalidateQueries({ queryKey: ['admin-subject-catalog'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteTopicMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/subjects/topics/${id}`);
    },
    onSuccess: () => {
      setDeleteTopic(null);
      toast({ tone: 'info', title: t('catalog.topicDeleted') });
      void queryClient.invalidateQueries({ queryKey: ['admin-subject-catalog'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.catalog') }]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.catalog')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('catalog.subtitle')}</p>
      </div>

      <Tabs
        items={[
          {
            value: 'coursesRooms',
            label: t('lms.tabs.coursesRooms'),
            icon: <Building2 className="h-4 w-4" />,
            content:
              data.coursesQuery.isError || data.classroomsQuery.isError ? (
                <ErrorState
                  title={t('common.somethingWentWrong')}
                  description={extractErrorMessage(data.coursesQuery.error ?? data.classroomsQuery.error)}
                  onRetry={() => {
                    void data.coursesQuery.refetch();
                    void data.classroomsQuery.refetch();
                  }}
                  retryLabel={t('common.retry')}
                />
              ) : data.coursesQuery.isLoading || data.classroomsQuery.isLoading ? (
                <CardSkeleton rows={4} />
              ) : (
                <CoursesRoomsTab courses={data.courses} classrooms={data.classrooms} />
              ),
          },
          {
            value: 'subjects',
            label: `${t('catalog.subjectsTab')} (${subjectsQuery.data?.length ?? 0})`,
            icon: <BookOpen className="h-4 w-4" />,
            content: (
              <div className="space-y-4">
                <div className="flex justify-end">
                  <Button
                    size="sm"
                    variant="primary"
                    leftIcon={<Plus className="h-4 w-4" />}
                    onClick={() => {
                      setNewSubCode('');
                      setNameInput('');
                      setDescInput('');
                      setCreateSubjectOpen(true);
                    }}
                  >
                    {t('catalog.createSubject')}
                  </Button>
                </div>

                {subjectsQuery.isLoading ? (
                  <CardSkeleton rows={4} />
                ) : (subjectsQuery.data?.length ?? 0) === 0 ? (
                  <Card>
                    <EmptyState icon={<BookOpen className="h-5 w-5" />} title={t('common.noData')} />
                  </Card>
                ) : (
                  <div className="space-y-3">
                    {subjectsQuery.data!.map((sub) => (
                      <Card key={sub.id} padding="md" className="space-y-3">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <div>
                            <div className="flex items-center gap-2">
                              <span className="font-mono text-ds-xs text-fg-secondary">{sub.code}</span>
                              <span className="text-ds-base font-semibold text-fg">{sub.name}</span>
                              <Badge tone="info">{t('catalog.questionCountBadge', { count: sub.questionCount })}</Badge>
                            </div>
                            {sub.description && <p className="text-ds-xs text-fg-secondary mt-0.5">{sub.description}</p>}
                          </div>
                          <div className="flex items-center gap-1">
                            <Button
                              size="sm"
                              variant="text"
                              leftIcon={<Edit3 className="h-3.5 w-3.5" />}
                              onClick={() => {
                                setEditSubject(sub);
                                setNameInput(sub.name);
                                setDescInput(sub.description ?? '');
                              }}
                            >
                              {t('common.edit')}
                            </Button>
                            <Button
                              size="sm"
                              variant="text"
                              className="text-danger hover:bg-danger-bg"
                              leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                              onClick={() => setDeleteSubject(sub)}
                            >
                              {t('common.delete')}
                            </Button>
                          </div>
                        </div>

                        {sub.topics.length > 0 && (
                          <div className="divide-y divide-border-subtle border-t border-border-subtle pt-2">
                            {sub.topics.map((tp) => (
                              <div key={tp.id} className="flex items-center justify-between gap-2 py-2 text-ds-sm">
                                <div className="flex items-center gap-2 min-w-0">
                                  <span className="text-fg truncate">{tp.name}</span>
                                  <Badge tone="neutral">{tp.questionCount}</Badge>
                                </div>
                                <div className="flex items-center gap-1 shrink-0">
                                  <Button
                                    size="sm"
                                    variant="text"
                                    onClick={() => {
                                      setEditTopic(tp);
                                      setNameInput(tp.name);
                                      setDescInput(tp.description ?? '');
                                    }}
                                  >
                                    {t('common.edit')}
                                  </Button>
                                  <Button
                                    size="sm"
                                    variant="text"
                                    className="text-danger hover:bg-danger-bg"
                                    onClick={() => setDeleteTopic(tp)}
                                  >
                                    {t('common.delete')}
                                  </Button>
                                </div>
                              </div>
                            ))}
                          </div>
                        )}
                      </Card>
                    ))}
                  </div>
                )}
              </div>
            ),
          },
          { value: 'terms', label: t('terms.tab'), icon: <CalendarRange className="h-4 w-4" />, content: <TermsTab /> },
          {
            value: 'workload',
            label: t('catalog.workloadTab'),
            icon: <Users className="h-4 w-4" />,
            content: workloadQuery.isLoading ? (
              <CardSkeleton rows={4} />
            ) : (workloadQuery.data?.length ?? 0) === 0 ? (
              <Card>
                <EmptyState icon={<Users className="h-5 w-5" />} title={t('common.noData')} />
              </Card>
            ) : (
              <Card padding="none" className="overflow-x-auto">
                <CardHeader title={t('catalog.workloadTitle')} className="p-4 border-b border-border" />
                <table className="w-full text-left text-ds-sm">
                  <thead className="border-b border-border bg-surface text-ds-xs font-semibold uppercase text-fg-secondary">
                    <tr>
                      <th className="px-4 py-3">{t('lms.teacherLabel')}</th>
                      <th className="px-4 py-3 text-right">{t('catalog.activeClasses')}</th>
                      <th className="px-4 py-3 text-right">{t('catalog.activeStudents')}</th>
                      <th className="px-4 py-3 text-right">{t('catalog.sessionsThisMonth')}</th>
                      <th className="px-4 py-3 text-right">{t('catalog.upcomingNext30')}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border-subtle">
                    {workloadQuery.data!.map((w) => (
                      <tr key={w.teacherId} className="hover:bg-surface-hover/50">
                        <td className="px-4 py-3">
                          <div className="font-medium text-fg">{w.fullName}</div>
                          <div className="text-ds-xs text-fg-secondary">{w.email}</div>
                        </td>
                        <td className="px-4 py-3 text-right tabular-nums font-medium text-fg">{w.activeClassCount}</td>
                        <td className="px-4 py-3 text-right tabular-nums text-fg-secondary">{w.activeStudentCount}</td>
                        <td className="px-4 py-3 text-right tabular-nums text-fg-secondary">{w.sessionsThisMonth}</td>
                        <td className="px-4 py-3 text-right tabular-nums font-semibold text-accent">{w.upcomingSessionsNext30Days}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </Card>
            ),
          },
        ]}
      />

      {/* Create / Edit Subject or Topic Dialog */}
      <Dialog
        open={createSubjectOpen || Boolean(editSubject) || Boolean(editTopic)}
        onOpenChange={(open) => {
          if (!open) {
            setCreateSubjectOpen(false);
            setEditSubject(null);
            setEditTopic(null);
          }
        }}
        title={
          createSubjectOpen
            ? t('catalog.createSubject')
            : editSubject
              ? t('catalog.editSubject')
              : t('catalog.editTopic')
        }
        size="sm"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (createSubjectOpen) createSubjectMutation.mutate();
            else if (editSubject) updateSubjectMutation.mutate();
            else if (editTopic) updateTopicMutation.mutate();
          }}
          className="space-y-3"
        >
          {createSubjectOpen && (
            <Input label={t('lms.code')} required value={newSubCode} onChange={(e) => setNewSubCode(e.target.value)} />
          )}
          <Input label={t('lms.name')} required value={nameInput} onChange={(e) => setNameInput(e.target.value)} />
          <Input label={t('billing.description')} value={descInput} onChange={(e) => setDescInput(e.target.value)} />
          <div className="flex justify-end gap-2 pt-2">
            <Button
              variant="secondary"
              onClick={() => {
                setCreateSubjectOpen(false);
                setEditSubject(null);
                setEditTopic(null);
              }}
            >
              {t('common.cancel')}
            </Button>
            <Button
              type="submit"
              loading={createSubjectMutation.isPending || updateSubjectMutation.isPending || updateTopicMutation.isPending}
            >
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      <ConfirmDialog
        open={Boolean(deleteSubject)}
        onOpenChange={(open) => !open && setDeleteSubject(null)}
        title={t('common.delete')}
        description={t('catalog.deleteSubjectDesc', { name: deleteSubject?.name ?? '' })}
        confirmLabel={t('common.delete')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={deleteSubjectMutation.isPending}
        onConfirm={() => {
          if (deleteSubject) deleteSubjectMutation.mutate(deleteSubject.id);
        }}
      />

      <ConfirmDialog
        open={Boolean(deleteTopic)}
        onOpenChange={(open) => !open && setDeleteTopic(null)}
        title={t('common.delete')}
        description={t('catalog.deleteTopicDesc', { name: deleteTopic?.name ?? '' })}
        confirmLabel={t('common.delete')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={deleteTopicMutation.isPending}
        onConfirm={() => {
          if (deleteTopic) deleteTopicMutation.mutate(deleteTopic.id);
        }}
      />
    </div>
  );
}
