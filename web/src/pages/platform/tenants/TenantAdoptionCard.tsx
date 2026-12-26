import { useQuery } from '@tanstack/react-query';
import { CheckCircle2, Circle } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, CardHeader, Dialog, Input, Select, Textarea } from '../../../components/ui';
import { QueryView, useAction } from '../../../features/center/shared';
import { api } from '../../../lib/api';

interface Adoption {
  features: Array<{ key: string; total: number; last30Days: number }>;
  setup: Array<{ key: string; isDone: boolean }>;
  hasDemoData: boolean;
}

/** Which features the center uses and what it has not set up yet. Counts only, no names or content. */
export function TenantAdoptionCard({ tenantId }: { tenantId: string }) {
  const { t } = useTranslation();
  const query = useQuery({
    queryKey: ['platform-tenant-adoption', tenantId],
    queryFn: async () => (await api.get<Adoption>(`/platform/tenants/${tenantId}/adoption`)).data,
  });
  return (
    <QueryView query={query}>
      {(data) => (
        <Card className="space-y-5">
          <CardHeader
            title={t('adoption.title')}
            description={t('adoption.hint')}
            action={data.hasDemoData ? <Badge tone="warning">{t('adoption.demo')}</Badge> : undefined}
          />
          <div className="grid gap-6 lg:grid-cols-[1fr_2fr]">
            <section className="space-y-2">
              <h3 className="text-ds-sm font-semibold text-fg">{t('adoption.setup', { done: data.setup.filter((s) => s.isDone).length, total: data.setup.length })}</h3>
              <ul className="space-y-1.5">
                {data.setup.map((s) => (
                  <li key={s.key} className="flex items-center gap-2 text-ds-sm text-fg">
                    {s.isDone ? <CheckCircle2 className="h-4 w-4 shrink-0 text-success" aria-hidden="true" /> : <Circle className="h-4 w-4 shrink-0 text-fg-secondary" aria-hidden="true" />}
                    {t(`adoption.steps.${s.key}`)}
                    <span className="sr-only">{t(s.isDone ? 'adoption.done' : 'adoption.missing')}</span>
                  </li>
                ))}
              </ul>
            </section>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-ds-sm">
                <thead className="border-b border-border text-ds-xs text-fg-secondary">
                  <tr>
                    <th scope="col" className="py-2 font-medium">{t('adoption.feature')}</th>
                    <th scope="col" className="py-2 text-right font-medium">{t('adoption.total')}</th>
                    <th scope="col" className="py-2 text-right font-medium">{t('adoption.recent')}</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border-subtle tabular-nums">
                  {data.features.map((f) => (
                    <tr key={f.key} className={f.total === 0 ? 'text-fg-secondary' : 'text-fg'}>
                      <th scope="row" className="py-1.5 font-normal">{t(`adoption.features.${f.key}`)}</th>
                      <td className="py-1.5 text-right">{f.total}</td>
                      <td className="py-1.5 text-right">{f.last30Days}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </Card>
      )}
    </QueryView>
  );
}

const categories = ['General', 'Billing', 'Technical', 'Account'];
const priorities = ['Low', 'Normal', 'High', 'Urgent'];

/** Opens a support ticket on behalf of the center, for example after a phone call. */
export function CreateTicketDialog({ tenantId, onClose }: { tenantId: string; onClose: () => void }) {
  const { t } = useTranslation();
  const [form, setForm] = useState({ subject: '', category: 'General', priority: 'Normal', initialMessage: '', reporterEmail: '' });
  const create = useAction(
    () => api.post('/platform/growth/tickets', { ...form, tenantId, reporterEmail: form.reporterEmail.trim() || null }),
    { refresh: [['platform-support-tickets'], ['platform-nav-badges']], success: t('adoption.ticketCreated'), onDone: onClose }
  );
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('adoption.createTicket')} size="md">
      <form className="space-y-3" onSubmit={(e: FormEvent) => { e.preventDefault(); create.mutate(); }}>
        <Input label={t('adoption.subject')} required maxLength={200} value={form.subject} onChange={(e) => setForm({ ...form, subject: e.target.value })} />
        <div className="grid gap-3 sm:grid-cols-2">
          <Select label={t('center.support.category')} value={form.category} onValueChange={(category) => setForm({ ...form, category })} options={categories.map((c) => ({ value: c, label: t(`center.support.categories.${c}`) }))} />
          <Select label={t('adoption.priority')} value={form.priority} onValueChange={(priority) => setForm({ ...form, priority })} options={priorities.map((p) => ({ value: p, label: t(`adoption.priorities.${p}`) }))} />
        </div>
        <Input label={t('adoption.reporter')} hint={t('adoption.reporterHint')} type="email" maxLength={256} value={form.reporterEmail} onChange={(e) => setForm({ ...form, reporterEmail: e.target.value })} />
        <Textarea label={t('adoption.message')} required rows={4} maxLength={4000} value={form.initialMessage} onChange={(e) => setForm({ ...form, initialMessage: e.target.value })} />
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" loading={create.isPending}>{t('adoption.createTicket')}</Button>
        </div>
      </form>
    </Dialog>
  );
}
