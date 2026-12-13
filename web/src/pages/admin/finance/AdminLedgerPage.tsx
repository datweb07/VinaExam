import { useQuery } from '@tanstack/react-query';
import { BookText, Download } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  EmptyState,
  ErrorState,
  Input,
  Select,
  type BadgeTone,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { KeysetPageResult, LedgerEntryType, LedgerStreamItemDto } from '../../../lib/types';

function entryTone(type: LedgerEntryType): BadgeTone {
  switch (type) {
    case 'Payment':
      return 'success';
    case 'Discount':
      return 'info';
    case 'Refund':
      return 'danger';
    default:
      return 'neutral';
  }
}

export function AdminLedgerPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [typeFilter, setTypeFilter] = useState('__all__');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [cursorStack, setCursorStack] = useState<string[]>([]);
  const currentCursor = cursorStack[cursorStack.length - 1] ?? '';

  const ledgerQuery = useQuery({
    queryKey: ['admin-ledger', typeFilter, fromDate, toDate, currentCursor],
    queryFn: async () => {
      const params = new URLSearchParams({ pageSize: '30' });
      if (typeFilter !== '__all__') params.set('type', typeFilter);
      if (fromDate) params.set('fromUtc', new Date(`${fromDate}T00:00:00Z`).toISOString());
      if (toDate) params.set('toUtc', new Date(`${toDate}T23:59:59Z`).toISOString());
      if (currentCursor) params.set('cursor', currentCursor);
      return (await api.get<KeysetPageResult<LedgerStreamItemDto>>(`/invoices/ledger?${params}`)).data;
    },
  });

  const items = ledgerQuery.data?.items ?? [];

  function handleExportCsv() {
    const escape = (v: string | number | null | undefined) => `"${String(v ?? '').replace(/"/g, '""')}"`;
    const headers = ['OccurredAt', 'InvoiceCode', 'Type', 'SignedAmountVND', 'IdempotencyKey', 'ExternalRef', 'Note'];
    const rows = items.map((i) => [
      i.occurredAt,
      i.invoiceCode,
      i.type,
      i.signedAmount,
      i.idempotencyKey,
      i.externalTransactionId ?? '',
      i.note ?? '',
    ]);
    const csv = '\uFEFF' + [headers.map(escape).join(','), ...rows.map((r) => r.map(escape).join(','))].join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `vinaexam-ledger-${new Date().toISOString().slice(0, 10)}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.ledger') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.ledger')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('finance.ledgerSubtitle')}</p>
        </div>

        <Button
          variant="secondary"
          size="sm"
          leftIcon={<Download className="h-4 w-4" />}
          onClick={handleExportCsv}
          disabled={items.length === 0}
        >
          {t('finance.exportCsv')}
        </Button>
      </div>

      <Card padding="sm">
        <div className="grid gap-3 sm:grid-cols-3">
          <Select
            label={t('finance.entryType')}
            value={typeFilter}
            onValueChange={(v) => {
              setTypeFilter(v);
              setCursorStack([]);
            }}
            options={[
              { value: '__all__', label: t('common.all') },
              { value: 'Charge', label: 'Charge' },
              { value: 'Discount', label: 'Discount' },
              { value: 'Payment', label: 'Payment' },
              { value: 'Refund', label: 'Refund' },
            ]}
          />
          <Input
            label={t('finance.fromDate')}
            type="date"
            value={fromDate}
            onChange={(e) => {
              setFromDate(e.target.value);
              setCursorStack([]);
            }}
          />
          <Input
            label={t('finance.toDate')}
            type="date"
            value={toDate}
            onChange={(e) => {
              setToDate(e.target.value);
              setCursorStack([]);
            }}
          />
        </div>
      </Card>

      {ledgerQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(ledgerQuery.error)}
          onRetry={() => void ledgerQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : ledgerQuery.isLoading ? (
        <CardSkeleton rows={5} />
      ) : items.length === 0 ? (
        <Card>
          <EmptyState icon={<BookText className="h-5 w-5" />} title={t('common.noData')} />
        </Card>
      ) : (
        <>
          <Card padding="none" className="overflow-x-auto">
            <table className="w-full text-left text-ds-sm">
              <thead className="border-b border-border bg-surface text-ds-xs font-semibold uppercase text-fg-secondary">
                <tr>
                  <th className="px-4 py-3">{t('finance.occurredAt')}</th>
                  <th className="px-4 py-3">{t('finance.invoiceCode')}</th>
                  <th className="px-4 py-3">{t('finance.entryType')}</th>
                  <th className="px-4 py-3 text-right">{t('finance.amount')}</th>
                  <th className="px-4 py-3">{t('finance.reference')}</th>
                  <th className="px-4 py-3">{t('lms.attendanceNote')}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle">
                {items.map((item) => (
                  <tr key={item.id} className="hover:bg-surface-hover/50">
                    <td className="px-4 py-2.5 text-ds-xs font-mono text-fg-secondary whitespace-nowrap">
                      {new Date(item.occurredAt).toLocaleString(intlLocale)}
                    </td>
                    <td className="px-4 py-2.5 font-mono font-medium text-fg">{item.invoiceCode}</td>
                    <td className="px-4 py-2.5">
                      <Badge tone={entryTone(item.type)}>{item.type}</Badge>
                    </td>
                    <td className="px-4 py-2.5 text-right tabular-nums font-semibold text-fg">
                      {item.signedAmount >= 0 ? '+' : ''}
                      {item.signedAmount.toLocaleString(intlLocale)} ₫
                    </td>
                    <td className="px-4 py-2.5 font-mono text-ds-xs text-fg-secondary">
                      {item.externalTransactionId || item.idempotencyKey}
                    </td>
                    <td className="px-4 py-2.5 text-ds-xs text-fg-secondary max-w-xs truncate">
                      {item.note || '—'}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Card>

          <div className="flex items-center justify-between">
            <Button
              variant="secondary"
              size="sm"
              disabled={cursorStack.length === 0}
              onClick={() => setCursorStack((prev) => prev.slice(0, -1))}
            >
              {t('common.previous')}
            </Button>
            <Button
              variant="secondary"
              size="sm"
              disabled={!ledgerQuery.data?.hasNext || !ledgerQuery.data?.nextCursor}
              onClick={() => {
                if (ledgerQuery.data?.nextCursor) {
                  setCursorStack((prev) => [...prev, ledgerQuery.data!.nextCursor!]);
                }
              }}
            >
              {t('common.next')}
            </Button>
          </div>
        </>
      )}
    </div>
  );
}
