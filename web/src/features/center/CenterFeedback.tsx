import { useQuery } from '@tanstack/react-query';
import { MessageCircle } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { Badge, Button, Card, Dialog, EmptyState, Input, Select, Textarea } from '../../components/ui';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { cn } from '../../lib/cn';
import { QueryView, useAction, useFormat } from './shared';

type Status = 'New' | 'InProgress' | 'Resolved';
interface Feedback {
  id: string; parentName: string; studentId?: string | null; studentName?: string | null; isComplaint: boolean; subject: string;
  status: Status; createdAt: string; lastMessageAt: string;
}
interface Detail { feedback: Feedback; messages: Array<{ id: string; authorName: string; fromCenter: boolean; body: string; sentAt: string }> }

const TONE = { New: 'warning', InProgress: 'accent', Resolved: 'success' } as const;
const STATUSES: Status[] = ['New', 'InProgress', 'Resolved'];

/** Suggestions and complaints: parents write and follow them, the center answers and sets the status. */
export function CenterFeedback({ students = [] }: { students?: Array<{ id: string; name: string }> }) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { dateTime } = useFormat();
  const isAdmin = user?.role === 'Admin';
  const [params, setParams] = useSearchParams();
  const activeId = params.get('feedback');
  const select = (id: string) => setParams((p) => { p.set('feedback', id); return p; }, { replace: true });
  const [filter, setFilter] = useState('all');
  const [isWriting, setIsWriting] = useState(false);
  const [reply, setReply] = useState('');

  const list = useQuery({
    queryKey: ['center-feedback', user?.id, filter],
    queryFn: async () => (await api.get<Feedback[]>('/center-feedback', { params: filter === 'all' ? {} : { status: filter } })).data,
  });
  const detail = useQuery({
    queryKey: ['center-feedback', user?.id, 'detail', activeId],
    queryFn: async () => (await api.get<Detail>(`/center-feedback/${activeId}`)).data,
    enabled: Boolean(activeId),
  });
  const refresh = [['center-feedback']];
  const send = useAction(() => api.post(`/center-feedback/${activeId}/replies`, { body: reply.trim() }), { refresh, onDone: () => setReply('') });
  const setStatus = useAction((status: Status) => api.put(`/center-feedback/${activeId}/status`, { status }), { refresh, success: t('center.saved') });

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <Select
          className="w-56"
          label={t('common.status')}
          value={filter}
          onValueChange={setFilter}
          options={[{ value: 'all', label: t('common.all') }, ...STATUSES.map((s) => ({ value: s, label: t(`center.feedback.status.${s}`) }))]}
        />
        {!isAdmin && <Button size="sm" onClick={() => setIsWriting(true)}>{t('center.feedback.create')}</Button>}
      </div>
      <QueryView query={list} isEmpty={(d) => d.length === 0} emptyTitle={t('center.feedback.empty')} emptyDescription={isAdmin ? undefined : t('center.feedback.emptyHint')}>
        {(items) => (
          <div className="grid gap-4 lg:grid-cols-12">
            <Card className="overflow-hidden p-0 lg:col-span-5">
              <ul className="divide-y divide-border-subtle">
                {items.map((f) => (
                  <li key={f.id}>
                    <button type="button" onClick={() => select(f.id)} aria-current={activeId === f.id} className={cn('w-full p-4 text-left', activeId === f.id ? 'bg-accent-bg' : 'hover:bg-surface-hover')}>
                      <span className="flex items-start justify-between gap-2">
                        <span className="text-ds-sm font-medium text-fg">{f.subject}</span>
                        <Badge tone={TONE[f.status]}>{t(`center.feedback.status.${f.status}`)}</Badge>
                      </span>
                      <span className="mt-1 block text-ds-xs text-fg-secondary">
                        {[t(f.isComplaint ? 'center.feedback.complaint' : 'center.feedback.suggestion'), isAdmin && f.parentName, f.studentName, dateTime(f.lastMessageAt)].filter(Boolean).join(' · ')}
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
            </Card>
            <Card className="lg:col-span-7">
              {!activeId ? (
                <EmptyState icon={<MessageCircle className="h-5 w-5" />} title={t('center.feedback.choose')} />
              ) : (
                <QueryView query={detail}>
                  {({ feedback, messages }) => (
                    <div className="space-y-4">
                      <div className="flex flex-wrap items-start justify-between gap-3 border-b border-border-subtle pb-3">
                        <h2 className="min-w-0 flex-1 text-ds-base font-semibold text-fg">{feedback.subject}</h2>
                        {isAdmin ? (
                          <Select className="w-44" value={feedback.status} onValueChange={(v) => setStatus.mutate(v as Status)} options={STATUSES.map((s) => ({ value: s, label: t(`center.feedback.status.${s}`) }))} />
                        ) : (
                          <Badge tone={TONE[feedback.status]}>{t(`center.feedback.status.${feedback.status}`)}</Badge>
                        )}
                      </div>
                      <ol className="space-y-3">
                        {messages.map((m) => (
                          <li key={m.id} className={cn('rounded-card border border-border-subtle p-3', m.fromCenter && 'bg-surface-hover')}>
                            <p className="text-ds-xs text-fg-secondary">
                              {m.authorName}{m.fromCenter && ` (${t('center.feedback.center')})`} · {dateTime(m.sentAt)}
                            </p>
                            <p className="mt-1 whitespace-pre-wrap break-words text-ds-sm text-fg">{m.body}</p>
                          </li>
                        ))}
                      </ol>
                      <form className="space-y-2" onSubmit={(e: FormEvent) => { e.preventDefault(); if (reply.trim()) send.mutate(); }}>
                        <Textarea label={t('center.feedback.reply')} value={reply} onChange={(e) => setReply(e.target.value)} maxLength={4000} />
                        <div className="flex justify-end"><Button type="submit" size="sm" loading={send.isPending} disabled={!reply.trim()}>{t('center.feedback.send')}</Button></div>
                      </form>
                    </div>
                  )}
                </QueryView>
              )}
            </Card>
          </div>
        )}
      </QueryView>
      {isWriting && <NewFeedback students={students} onClose={() => setIsWriting(false)} onCreated={select} />}
    </div>
  );
}

function NewFeedback({ students, onClose, onCreated }: { students: Array<{ id: string; name: string }>; onClose: () => void; onCreated: (id: string) => void }) {
  const { t } = useTranslation();
  const [form, setForm] = useState({ kind: 'suggestion', studentId: 'none', subject: '', body: '' });
  const create = useAction(
    async () => (await api.post<{ id: string }>('/center-feedback', {
      studentId: form.studentId === 'none' ? null : form.studentId,
      isComplaint: form.kind === 'complaint',
      subject: form.subject.trim(),
      body: form.body.trim(),
    })).data,
    {
      refresh: [['center-feedback']],
      success: t('center.feedback.sent'),
      onDone: (created) => { onCreated(created.id); onClose(); },
    }
  );
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('center.feedback.create')} description={t('center.feedback.createHint')}>
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); create.mutate(); }}>
        <div className="grid gap-4 sm:grid-cols-2">
          <Select label={t('center.feedback.kind')} value={form.kind} onValueChange={(kind) => setForm({ ...form, kind })} options={['suggestion', 'complaint'].map((k) => ({ value: k, label: t(`center.feedback.${k}`) }))} />
          <Select label={t('center.feedback.about')} value={form.studentId} onValueChange={(studentId) => setForm({ ...form, studentId })} options={[{ value: 'none', label: t('center.feedback.general') }, ...students.map((s) => ({ value: s.id, label: s.name }))]} />
        </div>
        <Input label={t('center.feedback.subject')} required maxLength={200} value={form.subject} onChange={(e) => setForm({ ...form, subject: e.target.value })} />
        <Textarea label={t('center.feedback.body')} required rows={5} maxLength={4000} value={form.body} onChange={(e) => setForm({ ...form, body: e.target.value })} />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" loading={create.isPending} disabled={!form.subject.trim() || !form.body.trim()}>{t('center.feedback.send')}</Button>
        </div>
      </form>
    </Dialog>
  );
}
