import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  BookOpen,
  CalendarOff,
  CheckCircle2,
  Download,
  ExternalLink,
  FileText,
  Megaphone,
  MessageCircle,
  MessageSquareText,
  Pin,
  Plus,
  Send,
  Table2,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ClassDiscussionsPanel, ClassSelfServicePanel } from '../components/student/ClassSelfServiceTabs';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Checkbox,
  Dialog,
  EmptyState,
  Input,
  Progress,
  Select,
  Tabs,
  Textarea,
  useToast,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import type {
  AssignmentDto,
  ClassAnnouncementDto,
  ClassGradebookDto,
  ClassGroupDto,
  ClassSessionProgressDto,
  ContactBookEntryDto,
  LearningMaterialDto,
  MaterialType,
} from '../lib/types';

export function ClassWorkspacePage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const isStaff = user?.role === 'Admin' || user?.role === 'Teacher';
  const isStudent = user?.role === 'Student';
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [selectedClassId, setSelectedClassId] = useState('');

  // Dialogs
  const [annOpen, setAnnOpen] = useState(false);
  const [annTitle, setAnnTitle] = useState('');
  const [annContent, setAnnContent] = useState('');
  const [annPinned, setAnnPinned] = useState(false);

  const [matOpen, setMatOpen] = useState(false);
  const [matChapter, setMatChapter] = useState('Chapter 1');
  const [matTitle, setMatTitle] = useState('');
  const [matType, setMatType] = useState<MaterialType>('Link');
  const [matUrl, setMatUrl] = useState('');

  const [asgOpen, setAsgOpen] = useState(false);
  const [asgTitle, setAsgTitle] = useState('');
  const [asgDesc, setAsgDesc] = useState('');
  const [asgDueAt, setAsgDueAt] = useState(() => {
    const d = new Date();
    d.setDate(d.getDate() + 7);
    return d.toISOString().slice(0, 16);
  });
  const [asgMaxScore, setAsgMaxScore] = useState(10);
  const [asgAllowLate, setAsgAllowLate] = useState(true);

  const [submitTarget, setSubmitTarget] = useState<AssignmentDto | null>(null);
  const [subText, setSubText] = useState('');

  const classesQuery = useQuery({
    queryKey: ['workspace-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];
  const activeClassId = selectedClassId || classes[0]?.id || '';

  const announcementsQuery = useQuery({
    queryKey: ['class-announcements', activeClassId],
    queryFn: async () => (await api.get<ClassAnnouncementDto[]>(`/classes/${activeClassId}/announcements`)).data,
    enabled: Boolean(activeClassId),
  });

  const materialsQuery = useQuery({
    queryKey: ['class-materials', activeClassId],
    queryFn: async () => (await api.get<LearningMaterialDto[]>(`/classes/${activeClassId}/materials`)).data,
    enabled: Boolean(activeClassId),
  });

  const assignmentsQuery = useQuery({
    queryKey: ['class-assignments', activeClassId],
    queryFn: async () => (await api.get<AssignmentDto[]>(`/classes/${activeClassId}/assignments`)).data,
    enabled: Boolean(activeClassId),
  });

  const gradebookQuery = useQuery({
    queryKey: ['class-gradebook', activeClassId],
    queryFn: async () => (await api.get<ClassGradebookDto>(`/classes/${activeClassId}/gradebook`)).data,
    enabled: Boolean(activeClassId) && isStaff,
  });

  const sessionProgressQuery = useQuery({
    queryKey: ['class-session-progress', activeClassId],
    queryFn: async () =>
      (await api.get<ClassSessionProgressDto>(`/classes/${activeClassId}/session-progress`)).data,
    enabled: Boolean(activeClassId),
  });

  const contactBookQuery = useQuery({
    queryKey: ['class-contact-book', activeClassId],
    queryFn: async () =>
      (await api.get<ContactBookEntryDto[]>(`/classes/${activeClassId}/contact-book`)).data,
    enabled: Boolean(activeClassId) && isStudent,
  });

  const acknowledgeContactBookMutation = useMutation({
    mutationFn: async (entryId: string) => {
      await api.post(`/contact-book/${entryId}/acknowledge`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['class-contact-book', activeClassId] });
      toast({ tone: 'success', title: t('studentWorkspace.acknowledgedSuccess') });
    },
    onError: (err) => {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    },
  });

  const postAnnMutation = useMutation({
    mutationFn: async () => {
      await api.post(`/classes/${activeClassId}/announcements`, {
        title: annTitle.trim(),
        content: annContent.trim(),
        isPinned: annPinned,
      });
    },
    onSuccess: () => {
      setAnnOpen(false);
      setAnnTitle('');
      setAnnContent('');
      setAnnPinned(false);
      void queryClient.invalidateQueries({ queryKey: ['class-announcements', activeClassId] });
      toast({ tone: 'success', title: t('common.save') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const addMaterialMutation = useMutation({
    mutationFn: async () => {
      await api.post(`/classes/${activeClassId}/materials`, {
        chapterName: matChapter.trim(),
        title: matTitle.trim(),
        type: matType,
        url: matUrl.trim(),
        description: null,
      });
    },
    onSuccess: () => {
      setMatOpen(false);
      setMatTitle('');
      setMatUrl('');
      void queryClient.invalidateQueries({ queryKey: ['class-materials', activeClassId] });
      toast({ tone: 'success', title: t('common.save') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const createAsgMutation = useMutation({
    mutationFn: async () => {
      await api.post(`/classes/${activeClassId}/assignments`, {
        title: asgTitle.trim(),
        description: asgDesc.trim() || null,
        dueAt: new Date(asgDueAt).toISOString(),
        maxScore: asgMaxScore,
        allowLateSubmission: asgAllowLate,
      });
    },
    onSuccess: () => {
      setAsgOpen(false);
      setAsgTitle('');
      setAsgDesc('');
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
      toast({ tone: 'success', title: t('common.save') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const submitAsgMutation = useMutation({
    mutationFn: async () => {
      if (!submitTarget) return;
      await api.post(`/assignments/${submitTarget.id}/submissions`, {
        textContent: subText.trim(),
        fileUrl: null,
      });
    },
    onSuccess: () => {
      setSubmitTarget(null);
      setSubText('');
      void queryClient.invalidateQueries({ queryKey: ['class-assignments', activeClassId] });
      toast({ tone: 'success', title: t('workspace.submittedSuccess') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  async function handleExportGradebookCsv() {
    if (!activeClassId) return;
    try {
      const res = await api.get<Blob>(`/classes/${activeClassId}/gradebook/csv`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `gradebook-${activeClassId}.csv`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    }
  }

  const tabs = [
    {
      value: 'announcements',
      label: t('workspace.announcementsTab'),
      icon: <Megaphone className="h-4 w-4" />,
      content: (
        <div className="space-y-4">
          {isStaff && (
            <div className="flex justify-end">
              <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setAnnOpen(true)}>
                {t('workspace.newAnnouncement')}
              </Button>
            </div>
          )}
          {announcementsQuery.isLoading ? (
            <CardSkeleton rows={3} />
          ) : (announcementsQuery.data?.length ?? 0) === 0 ? (
            <EmptyState icon={<Megaphone className="h-5 w-5" />} title={t('common.noData')} />
          ) : (
            <div className="space-y-3">
              {announcementsQuery.data!.map((a) => (
                <Card key={a.id} padding="md" className="space-y-2">
                  <div className="flex items-start justify-between gap-2">
                    <div className="flex items-center gap-2">
                      {a.isPinned && <Pin className="h-3.5 w-3.5 text-warning" aria-hidden="true" />}
                      <h3 className="text-ds-base font-semibold text-fg">{a.title}</h3>
                    </div>
                    <span className="text-ds-xs text-fg-secondary">
                      {a.authorName} · {new Date(a.createdAt).toLocaleDateString(intlLocale)}
                    </span>
                  </div>
                  <p className="text-ds-sm text-fg whitespace-pre-wrap">{a.content}</p>
                </Card>
              ))}
            </div>
          )}
        </div>
      ),
    },
    {
      value: 'materials',
      label: t('workspace.materialsTab'),
      icon: <BookOpen className="h-4 w-4" />,
      content: (
        <div className="space-y-4">
          {isStaff && (
            <div className="flex justify-end">
              <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setMatOpen(true)}>
                {t('workspace.newMaterial')}
              </Button>
            </div>
          )}
          {materialsQuery.isLoading ? (
            <CardSkeleton rows={3} />
          ) : (materialsQuery.data?.length ?? 0) === 0 ? (
            <EmptyState icon={<BookOpen className="h-5 w-5" />} title={t('common.noData')} />
          ) : (
            <div className="space-y-2.5">
              {materialsQuery.data!.map((m) => (
                <Card key={m.id} padding="sm" className="flex flex-wrap items-center justify-between gap-3">
                  <div>
                    <div className="flex items-center gap-2">
                      <Badge tone="neutral">{m.chapterName}</Badge>
                      <Badge tone="info">{m.type}</Badge>
                    </div>
                    <div className="mt-1 text-ds-sm font-medium text-fg">{m.title}</div>
                  </div>
                  <a
                    href={m.url}
                    target="_blank"
                    rel="noreferrer"
                    className="inline-flex items-center gap-1 text-ds-xs font-medium text-info hover:underline"
                  >
                    <span>Open</span>
                    <ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />
                  </a>
                </Card>
              ))}
            </div>
          )}
        </div>
      ),
    },
    {
      value: 'assignments',
      label: t('workspace.assignmentsTab'),
      icon: <FileText className="h-4 w-4" />,
      content: (
        <div className="space-y-4">
          {isStaff && (
            <div className="flex justify-end">
              <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setAsgOpen(true)}>
                {t('workspace.newAssignment')}
              </Button>
            </div>
          )}
          {assignmentsQuery.isLoading ? (
            <CardSkeleton rows={3} />
          ) : (assignmentsQuery.data?.length ?? 0) === 0 ? (
            <EmptyState icon={<FileText className="h-5 w-5" />} title={t('common.noData')} />
          ) : (
            <div className="space-y-3">
              {assignmentsQuery.data!.map((asg) => (
                <Card key={asg.id} padding="md" className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <h3 className="text-ds-base font-semibold text-fg">{asg.title}</h3>
                    {asg.description && <p className="mt-1 text-ds-sm text-fg-secondary">{asg.description}</p>}
                    <div className="mt-2 flex flex-wrap gap-3 text-ds-xs text-fg-secondary">
                      <span>{t('workspace.dueAt')}: {new Date(asg.dueAt).toLocaleString(intlLocale)}</span>
                      <span>Max: {asg.maxScore}</span>
                      <span>{t('workspace.submissions')}: {asg.submissionCount}</span>
                    </div>
                  </div>
                  <div className="flex items-center gap-2">
                    {!isStaff && asg.myStatus && (
                      <Badge tone={asg.myStatus === 'Graded' ? 'success' : asg.myStatus === 'Late' ? 'warning' : 'neutral'}>
                        {asg.myStatus}
                        {asg.myScore !== null && asg.myScore !== undefined ? ` (${asg.myScore}/${asg.maxScore})` : ''}
                      </Badge>
                    )}
                    {!isStaff && asg.myStatus === 'NotSubmitted' && (
                      <Button size="sm" leftIcon={<Send className="h-3.5 w-3.5" />} onClick={() => setSubmitTarget(asg)}>
                        {t('workspace.submitWork')}
                      </Button>
                    )}
                  </div>
                </Card>
              ))}
            </div>
          )}
        </div>
      ),
    },
  ];

  if (isStaff) {
    tabs.push({
      value: 'gradebook',
      label: t('workspace.gradebookTab'),
      icon: <Table2 className="h-4 w-4" />,
      content: gradebookQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : gradebookQuery.data ? (
        <div className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex flex-wrap gap-2 text-ds-xs text-fg-secondary">
              <Badge tone="neutral">{t('workspace.attendanceCol')}: {gradebookQuery.data.weights.attendanceWeight}%</Badge>
              <Badge tone="neutral">{t('workspace.assignmentCol')}: {gradebookQuery.data.weights.assignmentWeight}%</Badge>
              <Badge tone="neutral">{t('workspace.examCol')}: {gradebookQuery.data.weights.examWeight}%</Badge>
              <Badge tone="neutral">{t('workspace.progressCol')}: {gradebookQuery.data.weights.progressWeight}%</Badge>
            </div>
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Download className="h-3.5 w-3.5" />}
              onClick={() => void handleExportGradebookCsv()}
            >
              {t('workspace.gradebookExport')}
            </Button>
          </div>

          {gradebookQuery.data.rows.length === 0 ? (
            <EmptyState icon={<Table2 className="h-5 w-5" />} title={t('common.noData')} />
          ) : (
            <div className="overflow-x-auto rounded-card border border-border bg-bg">
              <table className="w-full text-left text-ds-sm">
                <thead className="bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
                  <tr>
                    <th className="px-4 py-2.5">{t('lms.studentLabel')}</th>
                    <th className="px-4 py-2.5 text-right">{t('workspace.attendanceCol')}</th>
                    <th className="px-4 py-2.5 text-right">{t('workspace.assignmentCol')}</th>
                    <th className="px-4 py-2.5 text-right">{t('workspace.examCol')}</th>
                    <th className="px-4 py-2.5 text-right">{t('workspace.progressCol')}</th>
                    <th className="px-4 py-2.5 text-right">{t('workspace.finalCol')}</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border-subtle tabular-nums">
                  {gradebookQuery.data.rows.map((r) => (
                    <tr key={r.studentId} className="hover:bg-surface">
                      <td className="px-4 py-2.5">
                        <div className="font-medium text-fg">{r.studentName}</div>
                        <div className="text-ds-xs text-fg-secondary">{r.studentEmail}</div>
                      </td>
                      <td className="px-4 py-2.5 text-right">{r.attendanceScore10}</td>
                      <td className="px-4 py-2.5 text-right">{r.assignmentScore10}</td>
                      <td className="px-4 py-2.5 text-right">{r.examScore10}</td>
                      <td className="px-4 py-2.5 text-right">{r.progressScore10}</td>
                      <td className="px-4 py-2.5 text-right font-semibold text-fg">{r.finalScore10}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      ) : (
        <EmptyState title={t('common.noData')} />
      ),
    });
  }

  if (isStudent) {
    tabs.push({
      value: 'contact-book',
      label: t('studentWorkspace.contactBookTab'),
      icon: <MessageSquareText className="h-4 w-4" />,
      content: contactBookQuery.isLoading ? (
        <CardSkeleton rows={3} />
      ) : (contactBookQuery.data?.length ?? 0) === 0 ? (
        <EmptyState
          icon={<MessageSquareText className="h-5 w-5" />}
          title={t('studentWorkspace.noContactBookTitle')}
          description={t('studentWorkspace.noContactBookDesc')}
        />
      ) : (
        <div className="space-y-3">
          {contactBookQuery.data!.map((entry) => (
            <Card key={entry.id} padding="md" className="space-y-2.5">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="flex flex-wrap items-center gap-2">
                  <Badge
                    tone={
                      entry.category === 'Praise'
                        ? 'success'
                        : entry.category === 'Warning'
                          ? 'warning'
                          : 'info'
                    }
                  >
                    {t(`studentWorkspace.contactCategory.${entry.category}`, {
                      defaultValue: entry.category,
                    })}
                  </Badge>
                  <span className="text-ds-xs text-fg-secondary">
                    {entry.authorName} · {new Date(entry.createdAt).toLocaleString(intlLocale)}
                  </span>
                </div>

                {entry.parentAcknowledgedAt ? (
                  <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                    {t('studentWorkspace.acknowledgedAt', {
                      date: new Date(entry.parentAcknowledgedAt).toLocaleDateString(intlLocale),
                    })}
                  </Badge>
                ) : (
                  <Button
                    variant="secondary"
                    size="sm"
                    loading={
                      acknowledgeContactBookMutation.isPending &&
                      acknowledgeContactBookMutation.variables === entry.id
                    }
                    leftIcon={<CheckCircle2 className="h-3.5 w-3.5" />}
                    onClick={() => acknowledgeContactBookMutation.mutate(entry.id)}
                  >
                    {t('studentWorkspace.acknowledgeButton')}
                  </Button>
                )}
              </div>
              <p className="text-ds-sm text-fg whitespace-pre-wrap break-words">{entry.content}</p>
            </Card>
          ))}
        </div>
      ),
    });
  }

  if (activeClassId) {
    tabs.push({
      value: 'discussions',
      label: t('studentLms.discussionsTab'),
      icon: <MessageCircle className="h-4 w-4" />,
      content: <ClassDiscussionsPanel classId={activeClassId} isStaff={isStaff} />,
    });
  }

  if (isStudent && activeClassId) {
    tabs.push({
      value: 'self-service',
      label: t('studentLms.selfServiceTab'),
      icon: <CalendarOff className="h-4 w-4" />,
      content: <ClassSelfServicePanel classId={activeClassId} />,
    });
  }

  const sessionProgress = sessionProgressQuery.data;
  const progressPercent =
    sessionProgress && sessionProgress.plannedTotalSessions > 0
      ? Math.min(100, Math.round((sessionProgress.completedCount / sessionProgress.plannedTotalSessions) * 100))
      : 0;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb items={[{ label: t('nav.dashboard'), to: to('/') }, { label: t('workspace.title') }]} />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('workspace.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('workspace.subtitle')}</p>
        </div>

        <div className="w-full sm:w-72">
          <Select
            label={t('lms.classLabel')}
            value={activeClassId}
            onValueChange={setSelectedClassId}
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
        </div>
      </div>

      {sessionProgress && (
        <Card padding="sm" className="space-y-2.5">
          <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs">
            <span className="font-semibold text-fg">{t('studentWorkspace.sessionProgressTitle')}</span>
            <span className="tabular-nums text-fg-secondary">
              {t('studentWorkspace.sessionProgressCount', {
                completed: sessionProgress.completedCount,
                total: sessionProgress.plannedTotalSessions,
              })}
            </span>
          </div>
          <Progress value={progressPercent} />
          <div className="flex flex-wrap gap-x-4 gap-y-1 text-[11px] text-fg-secondary tabular-nums">
            <span>{t('studentWorkspace.remainingSessions', { count: sessionProgress.remainingSessions })}</span>
            <span>{t('studentWorkspace.scheduledSessions', { count: sessionProgress.scheduledCount })}</span>
            {sessionProgress.makeupCount > 0 && (
              <span>{t('studentWorkspace.makeupSessions', { count: sessionProgress.makeupCount })}</span>
            )}
            {sessionProgress.cancelledCount > 0 && (
              <span className="text-danger">
                {t('studentWorkspace.cancelledSessions', { count: sessionProgress.cancelledCount })}
              </span>
            )}
          </div>
        </Card>
      )}

      {classesQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : !activeClassId ? (
        <EmptyState title={t('common.noData')} />
      ) : (
        <Tabs items={tabs} />
      )}

      {/* New Announcement Dialog */}
      <Dialog open={annOpen} onOpenChange={setAnnOpen} title={t('workspace.newAnnouncement')} size="md">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            postAnnMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input label={t('lms.name')} required value={annTitle} onChange={(e) => setAnnTitle(e.target.value)} />
          <Textarea label={t('questions.content')} required rows={4} value={annContent} onChange={(e) => setAnnContent(e.target.value)} />
          <Checkbox checked={annPinned} onCheckedChange={setAnnPinned} label={t('workspace.pinAnnouncement')} />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setAnnOpen(false)}>{t('common.cancel')}</Button>
            <Button type="submit" loading={postAnnMutation.isPending}>{t('common.save')}</Button>
          </div>
        </form>
      </Dialog>

      {/* New Material Dialog */}
      <Dialog open={matOpen} onOpenChange={setMatOpen} title={t('workspace.newMaterial')} size="md">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            addMaterialMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input label={t('workspace.chapter')} required value={matChapter} onChange={(e) => setMatChapter(e.target.value)} />
          <Input label={t('lms.name')} required value={matTitle} onChange={(e) => setMatTitle(e.target.value)} />
          <Select
            label={t('questions.type')}
            value={matType}
            onValueChange={(v) => setMatType(v as MaterialType)}
            options={[
              { value: 'Link', label: 'Link' },
              { value: 'Video', label: 'Video' },
              { value: 'File', label: 'File' },
            ]}
          />
          <Input label={t('workspace.url')} type="url" required value={matUrl} onChange={(e) => setMatUrl(e.target.value)} />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setMatOpen(false)}>{t('common.cancel')}</Button>
            <Button type="submit" loading={addMaterialMutation.isPending}>{t('common.save')}</Button>
          </div>
        </form>
      </Dialog>

      {/* New Assignment Dialog */}
      <Dialog open={asgOpen} onOpenChange={setAsgOpen} title={t('workspace.newAssignment')} size="md">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            createAsgMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input label={t('lms.name')} required value={asgTitle} onChange={(e) => setAsgTitle(e.target.value)} />
          <Textarea label={t('exams.teacher.description')} value={asgDesc} onChange={(e) => setAsgDesc(e.target.value)} />
          <div className="grid grid-cols-2 gap-3">
            <Input label={t('workspace.dueAt')} type="datetime-local" required value={asgDueAt} onChange={(e) => setAsgDueAt(e.target.value)} />
            <Input label={t('lms.gradeMaxScore')} type="number" min={1} value={asgMaxScore} onChange={(e) => setAsgMaxScore(Number(e.target.value))} />
          </div>
          <Checkbox checked={asgAllowLate} onCheckedChange={setAsgAllowLate} label={t('workspace.allowLate')} />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setAsgOpen(false)}>{t('common.cancel')}</Button>
            <Button type="submit" loading={createAsgMutation.isPending}>{t('common.save')}</Button>
          </div>
        </form>
      </Dialog>

      {/* Submit Assignment Dialog (Student) */}
      <Dialog
        open={Boolean(submitTarget)}
        onOpenChange={(open) => !open && setSubmitTarget(null)}
        title={submitTarget?.title ?? t('workspace.submitWork')}
        size="md"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            submitAsgMutation.mutate();
          }}
          className="space-y-4"
        >
          <Textarea
            label={t('workspace.submissionText')}
            required
            rows={5}
            value={subText}
            onChange={(e) => setSubText(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setSubmitTarget(null)}>{t('common.cancel')}</Button>
            <Button type="submit" loading={submitAsgMutation.isPending}>{t('workspace.submitWork')}</Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
