import { useQuery } from '@tanstack/react-query';
import { Copy, Plus, Trash2 } from 'lucide-react';
import { useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, ConfirmDialog, Dialog, EmptyState, IconButton, Input, Select, useToast, type BadgeTone } from '../../components/ui';
import { MathText } from '../../components/math/MathText';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import type { CourseDto } from '../../lib/types';
import { QueryView, useAction, useFormat } from './shared';

interface PlacementExam { id: string; title: string; subjectName: string; durationMinutes: number; totalQuestions: number; bandCount: number }
interface PlacementTest {
  id: string;
  examTitle: string;
  status: 'Waiting' | 'Running' | 'Finished' | 'Expired' | 'Revoked';
  expiresAt: string;
  submittedAt?: string | null;
  score?: number | null;
  maxScore?: number | null;
  percent?: number | null;
  hasUngradedAnswers: boolean;
  suggestedCourse?: string | null;
  suggestedClasses: Array<{ id: string; name: string; startDate: string; seatsLeft: number }>;
}
interface PlacementAnswer { order: number; content: string; type: string; answer: string; correctAnswer: string; earnedPoints?: number | null; points: number }
interface Band { minPercent: number; courseId: string }

const tones: Record<PlacementTest['status'], BadgeTone> = { Waiting: 'info', Running: 'warning', Finished: 'success', Expired: 'neutral', Revoked: 'neutral' };

const usePlacementExams = () => useQuery({ queryKey: ['placement-exams'], queryFn: async () => (await api.get<PlacementExam[]>('/placement/exams')).data });

/** Entry tests of one lead: make a link, see the result and the classes it suggests. */
export function LeadPlacement({ leadId }: { leadId: string }) {
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const { toast } = useToast();
  const { date, dateTime } = useFormat();
  const exams = usePlacementExams().data ?? [];
  const [examId, setExamId] = useState('');
  const [validDays, setValidDays] = useState('7');
  const [link, setLink] = useState<string | null>(null);
  const [answersOf, setAnswersOf] = useState<PlacementTest | null>(null);
  const [revoking, setRevoking] = useState<PlacementTest | null>(null);
  const refresh = [['placement-tests', leadId], ['lead-activities', leadId]];
  const query = useQuery({ queryKey: ['placement-tests', leadId], queryFn: async () => (await api.get<PlacementTest[]>(`/leads/${leadId}/placement-tests`)).data });
  const create = useAction(
    async () => (await api.post<{ token: string }>(`/leads/${leadId}/placement-tests`, { examId: examId || exams[0]?.id, validDays: Number(validDays) })).data,
    { refresh, onDone: ({ token }) => setLink(`${window.location.origin}/${i18n.language}/placement/${user?.tenantSlug ?? 'default'}#${token}`) }
  );
  const revoke = useAction((id: string) => api.post(`/placement-tests/${id}/revoke`), { refresh, success: t('placement.revoked'), onDone: () => setRevoking(null) });

  return (
    <section className="space-y-4">
      <h3 className="text-ds-base font-semibold text-fg">{t('placement.section')}</h3>
      {exams.length === 0 ? <p className="text-ds-sm text-fg-secondary">{t('placement.noExams')}</p> : (
        <form className="space-y-3" onSubmit={(e: FormEvent) => { e.preventDefault(); create.mutate(); }}>
          <Select label={t('placement.exam')} value={examId || exams[0].id} onValueChange={setExamId} options={exams.map((x) => ({ value: x.id, label: x.title }))} />
          <div className="flex items-end justify-between gap-3">
            <div className="w-24"><Input label={t('placement.validDays')} type="number" min={1} max={30} required value={validDays} onChange={(e) => setValidDays(e.target.value)} /></div>
            <Button type="submit" className="whitespace-nowrap" loading={create.isPending}>{t('placement.create')}</Button>
          </div>
        </form>
      )}
      {link && (
        <Card padding="sm" className="space-y-2">
          <p className="text-ds-sm text-fg">{t('placement.linkOnce')}</p>
          <div className="flex items-center gap-2">
            <code className="min-w-0 flex-1 break-all text-ds-xs text-fg-secondary">{link}</code>
            <IconButton aria-label={t('placement.copy')} onClick={() => void navigator.clipboard.writeText(link).then(() => toast({ tone: 'success', title: t('placement.copied') }))}><Copy className="h-4 w-4" /></IconButton>
          </div>
        </Card>
      )}
      <QueryView query={query} rows={2} isEmpty={(d) => d.length === 0} emptyTitle={t('placement.none')}>
        {(tests) => (
          <ul className="space-y-3">
            {tests.map((x) => (
              <li key={x.id}>
                <Card padding="sm" className="space-y-2">
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <p className="min-w-0 break-words text-ds-sm font-medium text-fg">{x.examTitle}</p>
                    <Badge tone={tones[x.status]}>{t(`placement.status.${x.status}`)}</Badge>
                  </div>
                  {x.status === 'Waiting' && <p className="text-ds-xs text-fg-secondary">{t('placement.until', { time: dateTime(x.expiresAt) })}</p>}
                  {x.status === 'Finished' && (
                    <div className="space-y-1 text-ds-sm text-fg">
                      <p className="tabular-nums">{x.maxScore ? t('placement.result', { score: x.score, max: x.maxScore, percent: x.percent }) : t('placement.noScore')} · {dateTime(x.submittedAt)}</p>
                      {x.hasUngradedAnswers && <p className="text-ds-xs text-warning">{t('placement.hasEssay')}</p>}
                      <p className="text-ds-xs text-fg-secondary">{x.suggestedCourse ? t('placement.suggest', { course: x.suggestedCourse }) : t('placement.noSuggestion')}</p>
                      {x.suggestedClasses.map((c) => <p key={c.id} className="text-ds-xs text-fg-secondary">• {t('placement.class', { name: c.name, date: date(c.startDate), count: c.seatsLeft })}</p>)}
                      {x.suggestedCourse && x.suggestedClasses.length === 0 && <p className="text-ds-xs text-fg-secondary">{t('placement.noOpenClass')}</p>}
                    </div>
                  )}
                  <div className="flex gap-2">
                    {x.status === 'Finished' && <Button size="sm" variant="secondary" onClick={() => setAnswersOf(x)}>{t('placement.viewAnswers')}</Button>}
                    {(x.status === 'Waiting' || x.status === 'Running') && <Button size="sm" variant="text" className="text-danger hover:bg-danger-bg" onClick={() => setRevoking(x)}>{t('placement.revoke')}</Button>}
                  </div>
                </Card>
              </li>
            ))}
          </ul>
        )}
      </QueryView>
      {answersOf && <AnswersDialog test={answersOf} onClose={() => setAnswersOf(null)} />}
      <ConfirmDialog
        open={Boolean(revoking)}
        onOpenChange={(open) => !open && setRevoking(null)}
        title={t('placement.revokeTitle')}
        description={t('placement.revokeText')}
        confirmLabel={t('placement.revoke')}
        cancelLabel={t('common.cancel')}
        loading={revoke.isPending}
        onConfirm={() => { if (revoking) revoke.mutate(revoking.id); }}
      />
    </section>
  );
}

function AnswersDialog({ test, onClose }: { test: PlacementTest; onClose: () => void }) {
  const { t } = useTranslation();
  const query = useQuery({ queryKey: ['placement-answers', test.id], queryFn: async () => (await api.get<PlacementAnswer[]>(`/placement-tests/${test.id}/answers`)).data });
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={test.examTitle} size="lg">
      <QueryView query={query}>
        {(answers) => (
          <ol className="divide-y divide-border-subtle">
            {answers.map((a) => (
              <li key={a.order} className="space-y-1 py-3 text-ds-sm">
                <div className="flex items-start justify-between gap-3">
                  <div className="min-w-0 break-words text-fg">{a.order}. <MathText>{a.content}</MathText></div>
                  <Badge tone={a.earnedPoints == null ? 'neutral' : a.earnedPoints > 0 ? 'success' : 'danger'}>{a.earnedPoints == null ? t('placement.essay') : `${a.earnedPoints}/${a.points}`}</Badge>
                </div>
                <p className="whitespace-pre-wrap break-words text-fg-secondary">{t('placement.answered')}: {a.answer || t('placement.blank')}</p>
                {a.correctAnswer && <p className="break-words text-fg-secondary">{t('placement.correct')}: {a.correctAnswer}</p>}
              </li>
            ))}
          </ol>
        )}
      </QueryView>
    </Dialog>
  );
}

/** Which course to suggest from which score. Set once per exam. */
export function PlacementSettings() {
  const { t } = useTranslation();
  const exams = usePlacementExams();
  const [chosen, setChosen] = useState('');
  return (
    <QueryView query={exams} isEmpty={(d) => d.length === 0} emptyTitle={t('placement.noExams')} emptyDescription={t('placement.noExamsHint')}>
      {(items) => {
        const exam = items.find((x) => x.id === chosen) ?? items[0];
        return (
          <Card className="max-w-3xl space-y-4">
            <p className="text-ds-sm text-fg-secondary">{t('placement.bandsHint')}</p>
            <Select label={t('placement.exam')} value={exam.id} onValueChange={setChosen} options={items.map((x) => ({ value: x.id, label: `${x.title} (${x.subjectName})` }))} />
            <p className="text-ds-xs text-fg-secondary">{t('placement.info', { minutes: exam.durationMinutes, count: exam.totalQuestions })}</p>
            <BandsForm key={exam.id} examId={exam.id} />
          </Card>
        );
      }}
    </QueryView>
  );
}

function BandsForm({ examId }: { examId: string }) {
  const { t } = useTranslation();
  const courses = useQuery({ queryKey: ['leads-courses'], queryFn: async () => (await api.get<CourseDto[]>('/courses')).data });
  const query = useQuery({ queryKey: ['placement-bands', examId], queryFn: async () => (await api.get<Band[]>(`/placement/exams/${examId}/bands`)).data });
  const [bands, setBands] = useState<Band[]>([]);
  useEffect(() => { if (query.data) setBands(query.data); }, [query.data]);
  const save = useAction(() => api.put(`/placement/exams/${examId}/bands`, { bands }), { refresh: [['placement-bands', examId], ['placement-exams'], ['placement-tests']], success: t('center.saved') });
  const set = (index: number, patch: Partial<Band>) => setBands(bands.map((b, i) => (i === index ? { ...b, ...patch } : b)));
  const options = (courses.data ?? []).map((c) => ({ value: c.id, label: c.name }));
  return (
    <QueryView query={query} rows={2}>
      {() => (
        <form className="space-y-3" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
          {bands.length === 0 && <EmptyState title={t('placement.noBands')} />}
          {bands.map((b, i) => (
            <div key={i} className="grid items-end gap-3 sm:grid-cols-[8rem_1fr_auto]">
              <Input label={t('placement.fromPercent')} type="number" min={0} max={100} required value={b.minPercent} onChange={(e) => set(i, { minPercent: Number(e.target.value) })} />
              <Select label={t('placement.course')} value={b.courseId} onValueChange={(courseId) => set(i, { courseId })} options={options} />
              <IconButton variant="danger" aria-label={t('common.delete')} onClick={() => setBands(bands.filter((_, x) => x !== i))}><Trash2 className="h-4 w-4" /></IconButton>
            </div>
          ))}
          <div className="flex flex-wrap justify-between gap-2">
            <Button variant="secondary" leftIcon={<Plus className="h-4 w-4" />} disabled={options.length === 0 || bands.length >= 20} onClick={() => setBands([...bands, { minPercent: bands.length ? Math.min(100, Math.max(...bands.map((b) => b.minPercent)) + 20) : 0, courseId: options[0].value }])}>{t('placement.addBand')}</Button>
            <Button type="submit" loading={save.isPending}>{t('common.save')}</Button>
          </div>
        </form>
      )}
    </QueryView>
  );
}
