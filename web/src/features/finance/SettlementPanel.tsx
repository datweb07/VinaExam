import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Skeleton, Switch } from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';
import { useStaffAccess } from '../../lib/staffAccess';
import { useFormat } from '../center/shared';

interface SettlementDto {
  tuitionAmount: number;
  paidAmount: number;
  totalSessions: number;
  excusedSessions: number;
  chargedSessions: number;
  remainingSessions: number;
  pricePerSession: number;
  usedAmount: number;
  balance: number;
}

/** Shows how the value of a hold, transfer or refund is worked out. It changes nothing. */
export function SettlementPanel({ enrollmentId }: { enrollmentId: string }) {
  const { t } = useTranslation();
  const { money } = useFormat();
  const { has } = useStaffAccess();
  const canSee = has('finance.invoices.read');
  const [chargeExcused, setChargeExcused] = useState(true);
  const query = useQuery({
    queryKey: ['settlement', enrollmentId, chargeExcused],
    queryFn: async () => (await api.get<SettlementDto>(`/enrollments/${enrollmentId}/settlement`, { params: { chargeExcused } })).data,
    enabled: canSee,
    retry: false,
  });
  if (!canSee) return null;
  const data = query.data;
  return (
    <div className="space-y-3 rounded-card border border-border bg-surface p-4 text-ds-sm">
      <h3 className="font-semibold text-fg">{t('settlement.title')}</h3>
      {query.isLoading && <Skeleton className="h-20 w-full" />}
      {query.isError && <p className="text-fg-secondary">{extractErrorMessage(query.error)}</p>}
      {data && (
        <>
          <dl className="space-y-1.5">
            <Row label={t('settlement.paid')} value={money(data.paidAmount)} />
            <Row
              label={t('settlement.used', { charged: data.chargedSessions, total: data.totalSessions, price: money(data.pricePerSession) })}
              value={`- ${money(data.usedAmount)}`}
            />
            <div className="border-t border-border pt-1.5">
              <Row isStrong label={t(data.balance >= 0 ? 'settlement.credit' : 'settlement.owes', { count: data.remainingSessions })} value={money(Math.abs(data.balance))} />
            </div>
          </dl>
          {(data.excusedSessions > 0 || !chargeExcused) && (
            <Switch checked={chargeExcused} onCheckedChange={setChargeExcused} label={t('settlement.chargeExcused', { count: data.excusedSessions })} />
          )}
          <p className="text-ds-xs text-fg-secondary">{t('settlement.note', { tuition: money(data.tuitionAmount) })}</p>
        </>
      )}
    </div>
  );
}

function Row({ label, value, isStrong }: { label: string; value: string; isStrong?: boolean }) {
  return (
    <div className="flex items-baseline justify-between gap-4">
      <dt className={isStrong ? 'font-semibold text-fg' : 'text-fg-secondary'}>{label}</dt>
      <dd className={`shrink-0 tabular-nums text-fg ${isStrong ? 'font-semibold' : ''}`}>{value}</dd>
    </div>
  );
}
