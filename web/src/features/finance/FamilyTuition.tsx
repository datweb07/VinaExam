import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Card } from '../../components/ui';
import { api } from '../../lib/api';
import { QueryView, useFormat } from '../center/shared';
import { ReceiptButton } from './ReceiptButton';

interface FamilyTuitionDto {
  balanceDue: number;
  overdueAmount: number;
  paid: number;
  children: Array<{ studentId: string; studentName: string; balanceDue: number; overdueAmount: number; paid: number; nextDueDate?: string | null }>;
  payments: Array<{ entryId: string; invoiceId: string; invoiceCode: string; studentName: string; description: string; type: 'Payment' | 'Refund'; amount: number; occurredAt: string }>;
}

const FIRST = 5;

export function FamilyTuition() {
  const { t } = useTranslation();
  const { money, date, dateTime } = useFormat();
  const [isAll, setIsAll] = useState(false);
  const query = useQuery({ queryKey: ['family-tuition'], queryFn: async () => (await api.get<FamilyTuitionDto>('/parents/me/tuition')).data });
  return (
    <QueryView query={query} rows={3}>
      {(data) => (
        <Card className="space-y-5">
          <div className="flex flex-wrap items-end justify-between gap-4">
            <div>
              <h2 className="text-ds-sm font-medium text-fg-secondary">{t('tuition.familyDue')}</h2>
              <p className="text-ds-2xl font-semibold tabular-nums text-fg">{money(data.balanceDue)}</p>
              {data.overdueAmount > 0 && <p className="text-ds-sm text-danger">{t('tuition.overdue', { amount: money(data.overdueAmount) })}</p>}
            </div>
            <p className="text-ds-sm text-fg-secondary">{t('tuition.paidTotal')} <span className="font-semibold tabular-nums text-fg">{money(data.paid)}</span></p>
          </div>

          <ul className="divide-y divide-border-subtle border-y border-border-subtle">
            {data.children.map((c) => (
              <li key={c.studentId} className="flex flex-wrap items-center justify-between gap-2 py-3 text-ds-sm">
                <span className="font-medium text-fg">{c.studentName}</span>
                <span className="text-right">
                  <span className="font-semibold tabular-nums text-fg">{money(c.balanceDue)}</span>
                  {c.nextDueDate && <span className="block text-ds-xs text-fg-secondary">{t('tuition.nextDue', { date: date(c.nextDueDate) })}</span>}
                </span>
              </li>
            ))}
          </ul>
          <p className="text-ds-xs text-fg-secondary">{t('tuition.separateCodes')}</p>

          <div>
            <h3 className="text-ds-sm font-semibold text-fg">{t('tuition.history')}</h3>
            {data.payments.length === 0 ? (
              <p className="mt-1 text-ds-sm text-fg-secondary">{t('tuition.noPayments')}</p>
            ) : (
              <ul className="divide-y divide-border-subtle">
                {(isAll ? data.payments : data.payments.slice(0, FIRST)).map((p) => (
                  <li key={p.entryId} className="flex flex-wrap items-center justify-between gap-2 py-2.5 text-ds-sm">
                    <span className="min-w-0">
                      <span className="block text-fg">{p.description || p.invoiceCode}</span>
                      <span className="text-ds-xs text-fg-secondary">{p.studentName}, {dateTime(p.occurredAt)}</span>
                    </span>
                    <span className="flex items-center gap-2">
                      <span className="font-semibold tabular-nums text-fg">{p.type === 'Refund' ? t('tuition.refunded', { amount: money(p.amount) }) : money(p.amount)}</span>
                      {p.type === 'Payment' && <ReceiptButton invoiceId={p.invoiceId} entryId={p.entryId} invoiceCode={p.invoiceCode} />}
                    </span>
                  </li>
                ))}
              </ul>
            )}
            {!isAll && data.payments.length > FIRST && <Button variant="text" size="sm" onClick={() => setIsAll(true)}>{t('tuition.showAll', { count: data.payments.length })}</Button>}
          </div>
        </Card>
      )}
    </QueryView>
  );
}
