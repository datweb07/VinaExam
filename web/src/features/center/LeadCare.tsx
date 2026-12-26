import { useQuery } from '@tanstack/react-query';
import { ExternalLink } from 'lucide-react';
import { useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Card, DataTable, Drawer, Input, Select, Switch, Textarea } from '../../components/ui';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { LeadPlacement } from './LeadPlacement';
import { isoDate, QueryView, useAction, useFormat } from './shared';

const KINDS = ['Call', 'Message', 'Meeting', 'Note'] as const;
interface Activity { id: string; kind: (typeof KINDS)[number]; content: string; authorName: string; createdAt: string }

export function LeadCareDrawer({ lead, onClose }: { lead: { id: string; fullName: string }; onClose: () => void }) {
  const { t } = useTranslation();
  const { dateTime } = useFormat();
  const [kind, setKind] = useState<string>('Call');
  const [content, setContent] = useState('');
  const [next, setNext] = useState('');
  const query = useQuery({
    queryKey: ['lead-activities', lead.id],
    queryFn: async () => (await api.get<Activity[]>(`/leads/${lead.id}/activities`)).data,
  });
  const add = useAction(
    () => api.post(`/leads/${lead.id}/activities`, { kind, content: content.trim(), nextFollowUpAt: next ? new Date(next).toISOString() : null }),
    { refresh: [['lead-activities', lead.id], ['admin-leads']], success: t('center.saved'), onDone: () => { setContent(''); setNext(''); } }
  );
  return (
    <Drawer open onOpenChange={(open) => !open && onClose()} title={t('center.leads.care', { name: lead.fullName })}>
      <div className="space-y-5">
        <form className="space-y-3" onSubmit={(e: FormEvent) => { e.preventDefault(); if (content.trim()) add.mutate(); }}>
          <Select label={t('center.leads.kind')} value={kind} onValueChange={setKind} options={KINDS.map((k) => ({ value: k, label: t(`center.leads.kinds.${k}`) }))} />
          <Textarea label={t('center.leads.content')} required maxLength={2000} value={content} onChange={(e) => setContent(e.target.value)} />
          <Input type="datetime-local" label={t('center.leads.next')} hint={t('center.leads.nextHint')} value={next} onChange={(e) => setNext(e.target.value)} />
          <div className="flex justify-end"><Button type="submit" size="sm" loading={add.isPending} disabled={!content.trim()}>{t('center.leads.add')}</Button></div>
        </form>
        <QueryView query={query} isEmpty={(d) => d.length === 0} emptyTitle={t('center.leads.noActivity')}>
          {(items) => (
            <ol className="space-y-3 border-l border-border pl-4">
              {items.map((a) => (
                <li key={a.id}>
                  <p className="text-ds-xs text-fg-secondary">{t(`center.leads.kinds.${a.kind}`)} · {a.authorName} · {dateTime(a.createdAt)}</p>
                  <p className="whitespace-pre-wrap break-words text-ds-sm text-fg">{a.content}</p>
                </li>
              ))}
            </ol>
          )}
        </QueryView>
        <LeadPlacement leadId={lead.id} />
      </div>
    </Drawer>
  );
}

interface Row { label: string; total: number; converted: number; lost: number; conversionPercent: number }

export function LeadConversionReport() {
  const { t } = useTranslation();
  const [from, setFrom] = useState(() => isoDate(new Date(new Date().getFullYear(), new Date().getMonth() - 2, 1)));
  const [to, setTo] = useState(() => isoDate(new Date()));
  const query = useQuery({
    queryKey: ['lead-conversion', from, to],
    queryFn: async () => (await api.get<{ bySource: Row[]; byStaff: Row[] }>('/leads/conversion-report', { params: { from, to } })).data,
    enabled: Boolean(from && to),
  });
  return (
    <div className="space-y-4">
      <div className="grid gap-3 sm:max-w-md sm:grid-cols-2">
        <Input type="date" label={t('center.from')} value={from} max={to} onChange={(e) => setFrom(e.target.value)} />
        <Input type="date" label={t('center.to')} value={to} min={from} onChange={(e) => setTo(e.target.value)} />
      </div>
      <QueryView query={query}>
        {(data) => (
          <div className="grid gap-6 xl:grid-cols-2">
            {([['bySource', data.bySource], ['byStaff', data.byStaff]] as const).map(([key, rows]) => (
              <section key={key} className="space-y-2">
                <h2 className="text-ds-base font-semibold text-fg">{t(`center.leads.${key}`)}</h2>
                <DataTable
                  data={rows}
                  getRowId={(r) => r.label}
                  columns={[
                    { key: 'label', header: t(`center.leads.${key}Column`), cell: (r) => r.label || t('center.leads.unassigned'), sortValue: (r) => r.label },
                    { key: 'total', header: t('center.leads.total'), align: 'right', cell: (r) => r.total, sortValue: (r) => r.total },
                    { key: 'converted', header: t('center.leads.converted'), align: 'right', cell: (r) => r.converted, sortValue: (r) => r.converted },
                    { key: 'lost', header: t('center.leads.lost'), align: 'right', cell: (r) => r.lost, sortValue: (r) => r.lost },
                    { key: 'rate', header: t('center.leads.rate'), align: 'right', cell: (r) => `${r.conversionPercent}%`, sortValue: (r) => r.conversionPercent },
                  ]}
                />
              </section>
            ))}
          </div>
        )}
      </QueryView>
    </div>
  );
}

interface AdmissionSettings { isEnabled: boolean; introduction?: string | null; address?: string | null; phone?: string | null; showSchedule: boolean; showTeachers: boolean; showFees: boolean }

export function AdmissionPageSettings() {
  const { t, i18n } = useTranslation();
  const { user } = useAuth();
  const [form, setForm] = useState<AdmissionSettings | null>(null);
  const query = useQuery({ queryKey: ['admission-page'], queryFn: async () => (await api.get<AdmissionSettings>('/admission-page')).data });
  useEffect(() => {
    if (query.data) setForm(query.data);
  }, [query.data]);
  const save = useAction(() => api.put('/admission-page', form), { refresh: [['admission-page']], success: t('center.saved') });
  const url = `${window.location.origin}/${i18n.language}/admission/${user?.tenantSlug ?? 'default'}`;
  return (
    <QueryView query={query}>
      {(saved) => form && (
        <Card className="max-w-3xl">
          <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
            <p className="text-ds-sm text-fg-secondary">{t('center.admission.settingsHint')}</p>
            <Switch checked={form.isEnabled} onCheckedChange={(isEnabled) => setForm({ ...form, isEnabled })} label={t('center.admission.enable')} />
            {saved.isEnabled && (
              <a href={url} target="_blank" rel="noopener noreferrer" className="inline-flex max-w-full items-center gap-1.5 break-all text-ds-sm font-medium text-accent underline">
                {url}<ExternalLink className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
              </a>
            )}
            <Textarea label={t('center.admission.introduction')} rows={5} maxLength={4000} value={form.introduction ?? ''} onChange={(e) => setForm({ ...form, introduction: e.target.value })} />
            <div className="grid gap-4 sm:grid-cols-2">
              <Input label={t('center.admission.address')} maxLength={500} value={form.address ?? ''} onChange={(e) => setForm({ ...form, address: e.target.value })} />
              <Input label={t('center.admission.phone')} type="tel" maxLength={32} value={form.phone ?? ''} onChange={(e) => setForm({ ...form, phone: e.target.value })} />
            </div>
            <fieldset className="space-y-3">
              <legend className="mb-2 text-ds-sm font-medium text-fg">{t('center.admission.show')}</legend>
              <Switch checked={form.showSchedule} onCheckedChange={(showSchedule) => setForm({ ...form, showSchedule })} label={t('center.admission.showSchedule')} />
              <Switch checked={form.showTeachers} onCheckedChange={(showTeachers) => setForm({ ...form, showTeachers })} label={t('center.admission.showTeachers')} />
              <Switch checked={form.showFees} onCheckedChange={(showFees) => setForm({ ...form, showFees })} label={t('center.admission.showFees')} />
            </fieldset>
            <p className="text-ds-xs text-fg-secondary">{t('center.admission.legalNote')}</p>
            <div className="flex justify-end"><Button type="submit" loading={save.isPending}>{t('common.save')}</Button></div>
          </form>
        </Card>
      )}
    </QueryView>
  );
}
