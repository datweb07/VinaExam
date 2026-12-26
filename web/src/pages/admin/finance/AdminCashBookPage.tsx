import { useQuery } from '@tanstack/react-query';
import { Plus } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, DataTable, Dialog, Input, Select, Textarea } from '../../../components/ui';
import { isoDate, monthStart, PageHeader, QueryView, useAction, useFormat } from '../../../features/center/shared';
import { api } from '../../../lib/api';
import { useStaffAccess } from '../../../lib/staffAccess';

type Direction = 'Receipt' | 'Payment';
interface Voucher {
  id: string; code: string; direction: Direction; category: string; amount: number; branchId?: string | null; branchName?: string | null;
  occurredOn: string; counterparty?: string | null; description?: string | null; voidedAt?: string | null; voidReason?: string | null;
}
interface CashBook {
  vouchers: Voucher[]; totalReceipts: number; totalPayments: number; tuitionCollected: number;
  byCategory: Array<{ direction: Direction; category: string; amount: number }>;
  balances: Array<{ branchId?: string | null; branchName?: string | null; balance: number }>;
}

const ANY = '__any__';

export function AdminCashBookPage() {
  const { t } = useTranslation();
  const { money, date } = useFormat();
  const { has } = useStaffAccess();
  const canWrite = has('finance.payments.write');
  const [from, setFrom] = useState(monthStart);
  const [to, setTo] = useState(() => isoDate(new Date()));
  const [branchId, setBranchId] = useState(ANY);
  const [isCreating, setIsCreating] = useState(false);
  const [voiding, setVoiding] = useState<Voucher | null>(null);
  const [reason, setReason] = useState('');

  const branches = useBranches();
  const book = useQuery({
    queryKey: ['cash-book', from, to, branchId],
    queryFn: async () => (await api.get<CashBook>('/cash-book', { params: { from, to, ...(branchId !== ANY && { branchId }) } })).data,
    enabled: Boolean(from && to),
  });
  const voidVoucher = useAction(() => api.post(`/cash-book/vouchers/${voiding!.id}/void`, { reason: reason.trim() }), {
    refresh: [['cash-book']],
    success: t('center.cash.voided'),
    onDone: () => setVoiding(null),
  });

  return (
    <div className="space-y-6">
      <PageHeader
        home="/admin"
        title={t('center.cash.title')}
        subtitle={t('center.cash.subtitle')}
        actions={canWrite && <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setIsCreating(true)}>{t('center.cash.create')}</Button>}
      />
      <div className="grid gap-3 sm:grid-cols-3">
        <Input type="date" label={t('center.from')} value={from} max={to} onChange={(e) => setFrom(e.target.value)} />
        <Input type="date" label={t('center.to')} value={to} min={from} onChange={(e) => setTo(e.target.value)} />
        <Select label={t('center.branch')} value={branchId} onValueChange={setBranchId} options={[{ value: ANY, label: t('common.all') }, ...branches.map((b) => ({ value: b.id, label: b.name }))]} />
      </div>
      <QueryView query={book}>
        {(data) => (
          <div className="space-y-6">
            <dl className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              {([['receipts', data.totalReceipts], ['payments', data.totalPayments], ['net', data.totalReceipts - data.totalPayments], ['tuition', data.tuitionCollected]] as const).map(([key, value]) => (
                <Card key={key} padding="md">
                  <dt className="text-ds-xs text-fg-secondary">{t(`center.cash.${key}`)}</dt>
                  <dd className="mt-1 text-ds-lg font-semibold tabular-nums text-fg">{money(value)}</dd>
                </Card>
              ))}
            </dl>
            <p className="text-ds-xs text-fg-secondary">{t('center.cash.tuitionNote')}</p>
            <DataTable
              data={data.vouchers}
              getRowId={(v) => v.id}
              emptyTitle={t('center.cash.empty')}
              columns={[
                { key: 'code', header: t('center.cash.code'), cell: (v) => <span className="font-mono text-ds-xs">{v.code}</span> },
                { key: 'date', header: t('center.cash.date'), cell: (v) => date(v.occurredOn), sortValue: (v) => v.occurredOn },
                { key: 'direction', header: t('center.cash.direction'), cell: (v) => <Badge tone={v.direction === 'Receipt' ? 'success' : 'warning'}>{t(`center.cash.kind.${v.direction}`)}</Badge> },
                { key: 'category', header: t('center.cash.category'), cell: (v) => (
                  <div className="min-w-0">
                    <span>{v.category}</span>
                    <p className="text-ds-xs text-fg-secondary">{[v.counterparty, v.description, v.branchName].filter(Boolean).join(' · ')}</p>
                    {v.voidedAt && <p className="text-ds-xs text-danger">{t('center.cash.voidedBecause', { reason: v.voidReason })}</p>}
                  </div>
                ) },
                { key: 'amount', header: t('center.cash.amount'), align: 'right', sortValue: (v) => v.amount, cell: (v) => <span className={v.voidedAt ? 'tabular-nums line-through' : 'tabular-nums'}>{money(v.amount)}</span> },
              ]}
              rowActions={canWrite ? (v) => v.voidedAt ? null : <Button size="sm" variant="text" onClick={() => { setReason(''); setVoiding(v); }}>{t('center.cash.void')}</Button> : undefined}
            />
            <div className="grid gap-4 lg:grid-cols-2">
              <Totals title={t('center.cash.byCategory')} rows={data.byCategory.map((c) => [`${t(`center.cash.kind.${c.direction}`)}: ${c.category}`, money(c.amount)])} />
              <Totals title={t('center.cash.balances')} rows={data.balances.map((b) => [b.branchName ?? t('center.wholeCenter'), money(b.balance)])} />
            </div>
          </div>
        )}
      </QueryView>
      {isCreating && <VoucherDialog branches={branches} onClose={() => setIsCreating(false)} />}
      <Dialog
        open={voiding !== null}
        onOpenChange={(open) => !open && setVoiding(null)}
        title={t('center.cash.void')}
        description={t('center.cash.voidHint', { code: voiding?.code })}
        footer={
          <>
            <Button variant="secondary" onClick={() => setVoiding(null)}>{t('common.cancel')}</Button>
            <Button variant="danger" loading={voidVoucher.isPending} disabled={!reason.trim()} onClick={() => voidVoucher.mutate()}>{t('center.cash.void')}</Button>
          </>
        }
      >
        <Textarea label={t('center.reason')} required value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} />
      </Dialog>
    </div>
  );
}

/** Branch names for filters. Staff without the branch list simply get no filter. */
function useBranches(): Array<{ id: string; name: string }> {
  return useQuery({ queryKey: ['admin-branches'], queryFn: async () => (await api.get<Array<{ id: string; name: string }>>('/branches')).data, retry: false }).data ?? [];
}

function Totals({ title, rows }: { title: string; rows: Array<[string, string]> }) {
  const { t } = useTranslation();
  return (
    <Card>
      <h2 className="mb-2 text-ds-base font-semibold text-fg">{title}</h2>
      {rows.length === 0 ? <p className="text-ds-sm text-fg-secondary">{t('common.noData')}</p> : (
        <dl className="divide-y divide-border-subtle">
          {rows.map(([label, value]) => (
            <div key={label} className="flex justify-between gap-3 py-2 text-ds-sm">
              <dt className="text-fg-secondary">{label}</dt>
              <dd className="font-medium tabular-nums text-fg">{value}</dd>
            </div>
          ))}
        </dl>
      )}
    </Card>
  );
}

function VoucherDialog({ branches, onClose }: { branches: Array<{ id: string; name: string }>; onClose: () => void }) {
  const { t } = useTranslation();
  const [form, setForm] = useState({ direction: 'Payment' as Direction, category: '', amount: '', branchId: ANY, occurredOn: isoDate(new Date()), counterparty: '', description: '' });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const create = useAction(
    () => api.post('/cash-book/vouchers', {
      direction: form.direction,
      category: form.category.trim(),
      amount: Number(form.amount),
      branchId: form.branchId === ANY ? null : form.branchId,
      occurredOn: form.occurredOn,
      counterparty: form.counterparty.trim() || null,
      description: form.description.trim() || null,
    }),
    { refresh: [['cash-book']], success: t('center.cash.created'), onDone: onClose }
  );
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('center.cash.create')} description={t('center.cash.createHint')}>
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); create.mutate(); }}>
        <div className="grid gap-4 sm:grid-cols-2">
          <Select label={t('center.cash.direction')} value={form.direction} onValueChange={(v) => set({ direction: v as Direction })} options={(['Receipt', 'Payment'] as const).map((d) => ({ value: d, label: t(`center.cash.kind.${d}`) }))} />
          <Input type="date" label={t('center.cash.date')} required value={form.occurredOn} onChange={(e) => set({ occurredOn: e.target.value })} />
          <Input label={t('center.cash.category')} required maxLength={100} value={form.category} onChange={(e) => set({ category: e.target.value })} placeholder={t('center.cash.categoryExample')} />
          <Input type="number" min={1} step={1} label={t('center.cash.amount')} required value={form.amount} onChange={(e) => set({ amount: e.target.value })} />
          <Input label={t('center.cash.counterparty')} maxLength={200} value={form.counterparty} onChange={(e) => set({ counterparty: e.target.value })} />
          <Select label={t('center.branch')} value={form.branchId} onValueChange={(v) => set({ branchId: v })} options={[{ value: ANY, label: t('center.wholeCenter') }, ...branches.map((b) => ({ value: b.id, label: b.name }))]} />
        </div>
        <Textarea label={t('center.cash.description')} maxLength={1000} value={form.description} onChange={(e) => set({ description: e.target.value })} />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" loading={create.isPending} disabled={!form.category.trim() || !(Number(form.amount) > 0)}>{t('center.cash.create')}</Button>
        </div>
      </form>
    </Dialog>
  );
}
