import { useQuery } from '@tanstack/react-query';
import { Plus } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Dialog, Input, Select, Switch, Tabs, Textarea, type BadgeTone } from '../../../components/ui';
import { PageHeader, QueryView, useAction, useFormat } from '../../../features/center/shared';
import { api } from '../../../lib/api';

type Status = 'Open' | 'InProgress' | 'WaitingCustomer' | 'Resolved' | 'Closed';
interface Ticket { id: string; ticketCode: string; subject: string; category: string; status: Status; createdAt: string; updatedAt: string }
interface TicketDetail { ticket: Ticket; messages: Array<{ id: string; authorEmail: string; isPlatformStaff: boolean; body: string; createdAt: string }> }
interface Governance {
  allowPlatformSupportAccess: boolean;
  legalDocuments: Array<{ id: string; docType: string; version: string; summary: string; effectiveAt: string; acceptedAt?: string | null; acceptedByEmail?: string | null }>;
}

const TONES: Record<Status, BadgeTone> = { Open: 'info', InProgress: 'info', WaitingCustomer: 'warning', Resolved: 'success', Closed: 'neutral' };
const CATEGORIES = ['General', 'Billing', 'Technical', 'Account'];
const TICKETS = ['tenant-support-tickets'];
const GOVERNANCE = ['tenant-governance'];

export function AdminSupportPage() {
  const { t } = useTranslation();
  const [creating, setCreating] = useState(false);
  return (
    <div className="space-y-6">
      <PageHeader
        home="/admin"
        title={t('center.support.title')}
        subtitle={t('center.support.subtitle')}
        actions={<Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setCreating(true)}>{t('center.support.create')}</Button>}
      />
      <Tabs items={[
        { value: 'tickets', label: t('center.support.tickets'), content: <Tickets /> },
        { value: 'access', label: t('center.support.access'), content: <GovernancePanel /> },
      ]} />
      {creating && <CreateTicketDialog onClose={() => setCreating(false)} />}
    </div>
  );
}

function Tickets() {
  const { t } = useTranslation();
  const { dateTime } = useFormat();
  const [openId, setOpenId] = useState<string | null>(null);
  const query = useQuery({ queryKey: TICKETS, queryFn: async () => (await api.get<Ticket[]>('/tenants/support-tickets')).data });
  return (
    <>
      <QueryView query={query} isEmpty={(d) => d.length === 0} emptyTitle={t('center.support.empty')}>
        {(tickets) => (
          <Card padding="none">
            <ul className="divide-y divide-border-subtle">
              {tickets.map((ticket) => (
                <li key={ticket.id}>
                  <button type="button" onClick={() => setOpenId(ticket.id)} className="flex w-full flex-wrap items-center justify-between gap-2 px-4 py-3 text-left hover:bg-surface-hover">
                    <span className="min-w-0">
                      <span className="block text-ds-sm font-medium text-fg">{ticket.subject}</span>
                      <span className="text-ds-xs text-fg-secondary">{ticket.ticketCode} · {dateTime(ticket.updatedAt)}</span>
                    </span>
                    <Badge tone={TONES[ticket.status]}>{t(`center.support.status.${ticket.status}`)}</Badge>
                  </button>
                </li>
              ))}
            </ul>
          </Card>
        )}
      </QueryView>
      {openId && <TicketDialog id={openId} onClose={() => setOpenId(null)} />}
    </>
  );
}

function TicketDialog({ id, onClose }: { id: string; onClose: () => void }) {
  const { t } = useTranslation();
  const { dateTime } = useFormat();
  const [body, setBody] = useState('');
  const key = ['tenant-support-ticket', id];
  const query = useQuery({ queryKey: key, queryFn: async () => (await api.get<TicketDetail>(`/tenants/support-tickets/${id}`)).data });
  const reply = useAction(() => api.post(`/tenants/support-tickets/${id}/reply`, { body: body.trim() }), { refresh: [key, TICKETS], onDone: () => setBody('') });
  return (
    <Dialog open size="lg" onOpenChange={(open) => !open && onClose()} title={query.data?.ticket.subject ?? t('center.support.title')}>
      <QueryView query={query}>
        {(detail) => (
          <div className="space-y-4">
            <ol className="max-h-[45vh] space-y-3 overflow-y-auto">
              {detail.messages.map((m) => (
                <li key={m.id} className="rounded-control border border-border p-3">
                  <p className="text-ds-xs text-fg-secondary">{m.isPlatformStaff ? t('center.support.staff') : m.authorEmail} · {dateTime(m.createdAt)}</p>
                  <p className="mt-1 whitespace-pre-wrap break-words text-ds-sm text-fg">{m.body}</p>
                </li>
              ))}
            </ol>
            {detail.ticket.status === 'Closed' ? (
              <p className="text-ds-sm text-fg-secondary">{t('center.support.closed')}</p>
            ) : (
              <form className="space-y-2" onSubmit={(e: FormEvent) => { e.preventDefault(); if (body.trim()) reply.mutate(); }}>
                <Textarea label={t('center.support.reply')} rows={3} maxLength={4000} value={body} onChange={(e) => setBody(e.target.value)} />
                <div className="flex justify-end"><Button type="submit" size="sm" loading={reply.isPending} disabled={!body.trim()}>{t('center.feedback.send')}</Button></div>
              </form>
            )}
          </div>
        )}
      </QueryView>
    </Dialog>
  );
}

function CreateTicketDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation();
  const [form, setForm] = useState({ subject: '', category: 'General', message: '' });
  const create = useAction(
    () => api.post('/tenants/support-tickets', { subject: form.subject.trim(), category: form.category, priority: 'Normal', initialMessage: form.message.trim() }),
    { refresh: [TICKETS], success: t('center.support.sent'), onDone: onClose }
  );
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('center.support.create')}>
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); create.mutate(); }}>
        <Input label={t('center.support.subject')} required maxLength={200} value={form.subject} onChange={(e) => setForm({ ...form, subject: e.target.value })} />
        <Select label={t('center.support.category')} value={form.category} onValueChange={(category) => setForm({ ...form, category })} options={CATEGORIES.map((c) => ({ value: c, label: t(`center.support.categories.${c}`) }))} />
        <Textarea label={t('center.support.message')} required rows={5} maxLength={4000} value={form.message} onChange={(e) => setForm({ ...form, message: e.target.value })} />
        <div className="flex justify-end"><Button type="submit" loading={create.isPending} disabled={!form.subject.trim() || !form.message.trim()}>{t('center.feedback.send')}</Button></div>
      </form>
    </Dialog>
  );
}

function GovernancePanel() {
  const { t } = useTranslation();
  const { date } = useFormat();
  const query = useQuery({ queryKey: GOVERNANCE, queryFn: async () => (await api.get<Governance>('/tenants/settings/governance')).data });
  const access = useAction((allowPlatformSupportAccess: boolean) => api.put('/tenants/settings/support-access', { allowPlatformSupportAccess }), { refresh: [GOVERNANCE], success: t('center.saved') });
  const accept = useAction((documentVersionId: string) => api.post('/tenants/legal/accept', { documentVersionId }), { refresh: [GOVERNANCE], success: t('center.support.accepted') });
  return (
    <QueryView query={query}>
      {(data) => (
        <div className="max-w-3xl space-y-6">
          <Card>
            <Switch checked={data.allowPlatformSupportAccess} disabled={access.isPending} onCheckedChange={(on) => access.mutate(on)} label={t('center.support.allowAccess')} description={t('center.support.allowAccessHint')} />
          </Card>
          <section className="space-y-3">
            <h2 className="text-ds-base font-semibold text-fg">{t('center.support.legal')}</h2>
            {data.legalDocuments.length === 0 ? <p className="text-ds-sm text-fg-secondary">{t('center.support.noLegal')}</p> : (
              <Card padding="none">
                <ul className="divide-y divide-border-subtle">
                  {data.legalDocuments.map((d) => (
                    <li key={d.id} className="flex flex-wrap items-center justify-between gap-3 px-4 py-3">
                      <div className="min-w-0 max-w-xl">
                        <p className="text-ds-sm font-medium text-fg">{t(`center.support.docs.${d.docType}`, { defaultValue: d.docType })} {d.version}</p>
                        <p className="text-ds-xs text-fg-secondary">{d.summary}</p>
                      </div>
                      {d.acceptedAt
                        ? <span className="text-ds-xs text-fg-secondary">{t('center.support.acceptedOn', { date: date(d.acceptedAt), by: d.acceptedByEmail })}</span>
                        : <Button size="sm" loading={accept.isPending && accept.variables === d.id} onClick={() => accept.mutate(d.id)}>{t('center.support.accept')}</Button>}
                    </li>
                  ))}
                </ul>
              </Card>
            )}
          </section>
        </div>
      )}
    </QueryView>
  );
}
