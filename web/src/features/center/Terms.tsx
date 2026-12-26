import { useQuery } from '@tanstack/react-query';
import { CalendarRange, Lock, Pencil, Plus, Trash2, Unlock } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, ConfirmDialog, Dialog, Input, Select } from '../../components/ui';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { QueryView, useAction, useFormat } from './shared';

export interface AcademicTerm {
  id: string;
  schoolYear: string;
  name: string;
  startDate: string;
  endDate: string;
  classCount: number;
  lockedClassCount: number;
}

export function useTerms() {
  return useQuery({ queryKey: ['academic-terms'], queryFn: async () => (await api.get<AcademicTerm[]>('/academic-terms')).data });
}

/** Chooses a school term. Hidden until the center has made one, because terms are optional. */
export function TermSelect({ value, onChange, noneLabel }: { value: string | null; onChange: (id: string | null, term?: AcademicTerm) => void; noneLabel?: string }) {
  const { t } = useTranslation();
  const terms = useTerms().data ?? [];
  if (terms.length === 0) return null;
  return (
    <Select
      label={t('terms.term')}
      value={value ?? 'none'}
      onValueChange={(v) => onChange(v === 'none' ? null : v, terms.find((x) => x.id === v))}
      options={[{ value: 'none', label: noneLabel ?? t('common.all') }, ...terms.map((x) => ({ value: x.id, label: `${x.name} · ${x.schoolYear}` }))]}
    />
  );
}

export function TermsTab() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { date } = useFormat();
  const query = useTerms();
  const [editing, setEditing] = useState<AcademicTerm | 'new' | null>(null);
  const [deleting, setDeleting] = useState<AcademicTerm | null>(null);
  const [locking, setLocking] = useState<{ term: AcademicTerm; isLocked: boolean } | null>(null);
  const refresh = [['academic-terms'], ['class-gradebook'], ['classes']];
  const remove = useAction((id: string) => api.delete(`/academic-terms/${id}`), { refresh, success: t('terms.deleted'), onDone: () => setDeleting(null) });
  const lock = useAction((x: { term: AcademicTerm; isLocked: boolean }) => api.put(`/academic-terms/${x.term.id}/gradebook-lock`, { isLocked: x.isLocked }), {
    refresh, success: t('terms.lockSaved'), onDone: () => setLocking(null),
  });

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="max-w-2xl text-ds-sm text-fg-secondary">{t('terms.hint')}</p>
        <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setEditing('new')}>{t('terms.create')}</Button>
      </div>
      <QueryView query={query} isEmpty={(d) => d.length === 0} emptyTitle={t('terms.empty')} emptyDescription={t('terms.emptyHint')}>
        {(terms) => (
          <ul className="space-y-3">
            {terms.map((term) => (
              <li key={term.id}>
                <Card className="flex flex-wrap items-center justify-between gap-3">
                  <div className="min-w-0">
                    <h3 className="flex flex-wrap items-center gap-2 text-ds-base font-semibold text-fg">
                      <CalendarRange className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                      {term.name}
                      <Badge tone="neutral">{term.schoolYear}</Badge>
                    </h3>
                    <p className="mt-1 text-ds-sm text-fg-secondary">
                      {date(term.startDate)} – {date(term.endDate)} · {t('terms.classes', { count: term.classCount, locked: term.lockedClassCount })}
                    </p>
                  </div>
                  <div className="flex flex-wrap gap-1">
                    {user?.role === 'Admin' && term.classCount > term.lockedClassCount && (
                      <Button size="sm" variant="text" leftIcon={<Lock className="h-4 w-4" />} onClick={() => setLocking({ term, isLocked: true })}>{t('terms.lock')}</Button>
                    )}
                    {user?.role === 'Admin' && term.lockedClassCount > 0 && (
                      <Button size="sm" variant="text" leftIcon={<Unlock className="h-4 w-4" />} onClick={() => setLocking({ term, isLocked: false })}>{t('terms.unlock')}</Button>
                    )}
                    <Button size="sm" variant="text" leftIcon={<Pencil className="h-4 w-4" />} onClick={() => setEditing(term)}>{t('common.edit')}</Button>
                    <Button size="sm" variant="text" className="text-danger hover:bg-danger-bg" disabled={term.classCount > 0} title={term.classCount > 0 ? t('terms.inUse') : undefined} leftIcon={<Trash2 className="h-4 w-4" />} onClick={() => setDeleting(term)}>{t('common.delete')}</Button>
                  </div>
                </Card>
              </li>
            ))}
          </ul>
        )}
      </QueryView>
      {editing && <TermDialog term={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      <ConfirmDialog
        open={Boolean(deleting)}
        onOpenChange={(open) => !open && setDeleting(null)}
        title={t('terms.deleteTitle', { name: deleting?.name ?? '' })}
        description={t('terms.deleteText')}
        confirmLabel={t('common.delete')}
        cancelLabel={t('common.cancel')}
        loading={remove.isPending}
        onConfirm={() => { if (deleting) remove.mutate(deleting.id); }}
      />
      <ConfirmDialog
        open={Boolean(locking)}
        onOpenChange={(open) => !open && setLocking(null)}
        title={t(locking?.isLocked ? 'terms.lockTitle' : 'terms.unlockTitle', { name: locking?.term.name ?? '' })}
        description={t(locking?.isLocked ? 'terms.lockText' : 'terms.unlockText')}
        confirmLabel={t(locking?.isLocked ? 'terms.lock' : 'terms.unlock')}
        cancelLabel={t('common.cancel')}
        loading={lock.isPending}
        onConfirm={() => { if (locking) lock.mutate(locking); }}
      />
    </div>
  );
}

function TermDialog({ term, onClose }: { term: AcademicTerm | null; onClose: () => void }) {
  const { t } = useTranslation();
  const [form, setForm] = useState({ schoolYear: term?.schoolYear ?? '', name: term?.name ?? '', startDate: term?.startDate ?? '', endDate: term?.endDate ?? '' });
  const save = useAction(() => (term ? api.put(`/academic-terms/${term.id}`, form) : api.post('/academic-terms', form)), {
    refresh: [['academic-terms']], success: t('terms.saved'), onDone: onClose,
  });
  const set = (key: keyof typeof form) => (e: { target: { value: string } }) => setForm({ ...form, [key]: e.target.value });
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t(term ? 'terms.edit' : 'terms.create')} size="sm">
      <form className="space-y-3" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
        <Input label={t('terms.schoolYear')} placeholder="2026-2027" required maxLength={20} value={form.schoolYear} onChange={set('schoolYear')} />
        <Input label={t('terms.name')} placeholder={t('terms.namePlaceholder')} required maxLength={100} value={form.name} onChange={set('name')} />
        <div className="grid gap-3 sm:grid-cols-2">
          <Input label={t('terms.start')} type="date" required value={form.startDate} onChange={set('startDate')} />
          <Input label={t('terms.end')} type="date" required min={form.startDate} value={form.endDate} onChange={set('endDate')} />
        </div>
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" loading={save.isPending}>{t('common.save')}</Button>
        </div>
      </form>
    </Dialog>
  );
}
