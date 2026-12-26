import { useQuery } from '@tanstack/react-query';
import { ClipboardCheck, MessageCircle, Plus } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { Badge, Button, Card, ConfirmDialog, Dialog, Input, Select, Tabs, Textarea } from '../../../components/ui';
import { CenterFeedback } from '../../../features/center/CenterFeedback';
import { PageHeader, QueryView, useAction, useFormat } from '../../../features/center/shared';
import { api } from '../../../lib/api';
import type { ClassGroupDto } from '../../../lib/types';

interface ConsentForm {
  id: string; classGroupId?: string | null; className?: string | null; title: string; body: string; purpose: string; closesAt?: string | null;
  isOpen: boolean; agreed: number; declined: number; createdAt: string;
}
interface Answer { studentId: string; studentName: string; parentName?: string | null; agreed?: boolean | null; note?: string | null; respondedAt?: string | null }

export function AdminParentCarePage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  return (
    <div className="space-y-6">
      <PageHeader home="/admin" title={t('center.care.title')} subtitle={t('center.care.subtitle')} />
      <Tabs
        value={params.get('tab') ?? 'feedback'}
        onValueChange={(tab) => setParams({ tab }, { replace: true })}
        items={[
          { value: 'feedback', label: t('center.feedback.title'), icon: <MessageCircle className="h-4 w-4" />, content: <CenterFeedback /> },
          { value: 'consents', label: t('center.consent.title'), icon: <ClipboardCheck className="h-4 w-4" />, content: <ConsentForms /> },
        ]}
      />
    </div>
  );
}

function ConsentForms() {
  const { t } = useTranslation();
  const { dateTime } = useFormat();
  const [isCreating, setIsCreating] = useState(false);
  const [viewing, setViewing] = useState<ConsentForm | null>(null);
  const [closing, setClosing] = useState<ConsentForm | null>(null);
  const forms = useQuery({ queryKey: ['consent-forms'], queryFn: async () => (await api.get<ConsentForm[]>('/consent-forms')).data });
  const close = useAction(() => api.post(`/consent-forms/${closing!.id}/close`), { refresh: [['consent-forms']], success: t('center.saved'), onDone: () => setClosing(null) });

  return (
    <div className="space-y-4">
      <div className="flex justify-end">
        <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setIsCreating(true)}>{t('center.consent.create')}</Button>
      </div>
      <QueryView query={forms} isEmpty={(d) => d.length === 0} emptyTitle={t('center.consent.empty')} emptyDescription={t('center.consent.emptyHint')}>
        {(items) => (
          <ul className="grid gap-4 md:grid-cols-2">
            {items.map((f) => (
              <li key={f.id}>
                <Card className="flex h-full flex-col gap-3">
                  <div className="flex items-start justify-between gap-2">
                    <h2 className="text-ds-base font-semibold text-fg">{f.title}</h2>
                    <Badge tone={f.isOpen ? 'success' : 'neutral'}>{t(f.isOpen ? 'center.consent.open' : 'center.consent.closed')}</Badge>
                  </div>
                  <p className="text-ds-sm text-fg-secondary">{t('center.consent.purpose')}: {f.purpose}</p>
                  <p className="text-ds-xs text-fg-secondary">{f.className ?? t('center.wholeCenter')} · {t('center.consent.closesAt')}: {dateTime(f.closesAt)}</p>
                  <p className="text-ds-sm text-fg">{t('center.consent.counts', { agreed: f.agreed, declined: f.declined })}</p>
                  <div className="mt-auto flex gap-2 border-t border-border-subtle pt-3">
                    <Button size="sm" variant="secondary" onClick={() => setViewing(f)}>{t('center.consent.answers')}</Button>
                    {f.isOpen && <Button size="sm" variant="text" onClick={() => setClosing(f)}>{t('center.consent.close')}</Button>}
                  </div>
                </Card>
              </li>
            ))}
          </ul>
        )}
      </QueryView>
      {isCreating && <ConsentEditor onClose={() => setIsCreating(false)} />}
      {viewing && <Answers form={viewing} onClose={() => setViewing(null)} />}
      <ConfirmDialog
        open={closing !== null}
        onOpenChange={(open) => !open && setClosing(null)}
        title={t('center.consent.close')}
        description={t('center.consent.closeHint')}
        confirmLabel={t('center.consent.close')}
        cancelLabel={t('common.cancel')}
        loading={close.isPending}
        onConfirm={() => close.mutate()}
      />
    </div>
  );
}

function ConsentEditor({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation();
  const [form, setForm] = useState({ classId: 'all', title: '', purpose: '', body: '', closesAt: '' });
  const classes = useQuery({ queryKey: ['classes'], queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data });
  const create = useAction(
    () => api.post('/consent-forms', {
      classGroupId: form.classId === 'all' ? null : form.classId,
      title: form.title.trim(),
      body: form.body.trim(),
      purpose: form.purpose.trim(),
      closesAt: form.closesAt ? new Date(form.closesAt).toISOString() : null,
    }),
    { refresh: [['consent-forms']], success: t('center.consent.sent'), onDone: onClose }
  );
  return (
    <Dialog size="lg" open onOpenChange={(open) => !open && onClose()} title={t('center.consent.create')} description={t('center.consent.createHint')}>
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); create.mutate(); }}>
        <Input label={t('center.consent.name')} required maxLength={200} value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} />
        <div className="grid gap-4 sm:grid-cols-2">
          <Select label={t('center.consent.audience')} value={form.classId} onValueChange={(classId) => setForm({ ...form, classId })} options={[{ value: 'all', label: t('center.wholeCenter') }, ...(classes.data ?? []).map((c) => ({ value: c.id, label: c.name }))]} />
          <Input type="datetime-local" label={t('center.consent.closesAt')} value={form.closesAt} onChange={(e) => setForm({ ...form, closesAt: e.target.value })} />
        </div>
        <Textarea label={t('center.consent.purpose')} hint={t('center.consent.purposeHint')} required rows={2} maxLength={1000} value={form.purpose} onChange={(e) => setForm({ ...form, purpose: e.target.value })} />
        <Textarea label={t('center.consent.body')} required rows={5} maxLength={4000} value={form.body} onChange={(e) => setForm({ ...form, body: e.target.value })} />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" loading={create.isPending} disabled={!form.title.trim() || !form.purpose.trim() || !form.body.trim()}>{t('center.consent.send')}</Button>
        </div>
      </form>
    </Dialog>
  );
}

function Answers({ form, onClose }: { form: ConsentForm; onClose: () => void }) {
  const { t } = useTranslation();
  const { dateTime } = useFormat();
  const query = useQuery({ queryKey: ['consent-forms', form.id, 'answers'], queryFn: async () => (await api.get<Answer[]>(`/consent-forms/${form.id}/answers`)).data });
  return (
    <Dialog size="lg" open onOpenChange={(open) => !open && onClose()} title={form.title} description={t('center.consent.answersHint')}>
      <QueryView query={query} isEmpty={(d) => d.length === 0}>
        {(answers) => (
          <ul className="max-h-[60vh] divide-y divide-border-subtle overflow-y-auto">
            {answers.map((a) => (
              <li key={a.studentId} className="flex flex-wrap items-start justify-between gap-2 py-2.5 text-ds-sm">
                <div className="min-w-0">
                  <p className="font-medium text-fg">{a.studentName}</p>
                  {a.respondedAt && <p className="text-ds-xs text-fg-secondary">{a.parentName} · {dateTime(a.respondedAt)}</p>}
                  {a.note && <p className="text-ds-xs text-fg-secondary">{a.note}</p>}
                </div>
                <Badge tone={a.agreed == null ? 'neutral' : a.agreed ? 'success' : 'danger'}>
                  {t(a.agreed == null ? 'center.consent.waiting' : a.agreed ? 'center.consent.agreed' : 'center.consent.declined')}
                </Badge>
              </li>
            ))}
          </ul>
        )}
      </QueryView>
    </Dialog>
  );
}
