import { useQuery } from '@tanstack/react-query';
import { AlertTriangle, Download, Receipt } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  EmptyState,
  ErrorState,
  StatCard,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { AgingReceivablesReportDto, InvoiceSummaryDto, PagedResult } from '../../../lib/types';

function exportCsv(filename: string, headers: string[], rows: Array<Array<string | number>>) {
  const escape = (v: string | number) => `"${String(v).replace(/"/g, '""')}"`;
  const csv = '\uFEFF' + [headers.map(escape).join(','), ...rows.map((r) => r.map(escape).join(','))].join('\n');
  const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  a.click();
  URL.revokeObjectURL(url);
}

export function AdminAgingPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (n: number) => `${n.toLocaleString(intlLocale)} ₫`;

  const agingQuery = useQuery({
    queryKey: ['admin-aging-report'],
    queryFn: async () => (await api.get<AgingReceivablesReportDto>('/invoices/aging-report')).data,
  });

  const overdueQuery = useQuery({
    queryKey: ['admin-overdue-invoices-list'],
    queryFn: async () =>
      (await api.get<PagedResult<InvoiceSummaryDto>>('/invoices?status=Overdue&page=1&pageSize=50')).data,
  });

  const report = agingQuery.data;
  const overdueInvoices = overdueQuery.data?.items ?? [];

  function handleExportCsv() {
    if (!report) return;
    exportCsv(
      `vinaexam-aging-${report.asOfDate}.csv`,
      ['Bucket', 'InvoiceCount', 'TotalBalanceVND'],
      report.buckets.map((b) => [b.bucket, b.invoiceCount, b.totalBalance])
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.aging') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.aging')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('finance.agingSubtitle')}</p>
        </div>

        <Button
          variant="secondary"
          size="sm"
          leftIcon={<Download className="h-4 w-4" />}
          onClick={handleExportCsv}
          disabled={!report}
        >
          {t('finance.exportCsv')}
        </Button>
      </div>

      {agingQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(agingQuery.error)}
          onRetry={() => void agingQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : agingQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : report ? (
        <>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
            <StatCard
              label={t('finance.totalReceivable')}
              value={formatVnd(report.totalReceivable)}
              hint={`${t('finance.asOf')} ${report.asOfDate}`}
            />
            {report.buckets.map((b) => (
              <StatCard
                key={b.bucket}
                label={t(`finance.buckets.${b.bucket}`, { defaultValue: b.bucket })}
                value={formatVnd(b.totalBalance)}
                hint={t('finance.invoiceCountHint', { count: b.invoiceCount })}
              />
            ))}
          </div>

          <Card>
            <CardHeader
              title={`${t('finance.overdueInvoicesTitle')} (${overdueInvoices.length})`}
              description={t('finance.overdueReminderNote')}
              action={
                <Link to={to('/admin/invoices')}>
                  <Button variant="secondary" size="sm" leftIcon={<Receipt className="h-3.5 w-3.5" />}>
                    {t('nav.admin.invoices')}
                  </Button>
                </Link>
              }
            />
            <div className="mt-4">
              {overdueQuery.isLoading ? (
                <CardSkeleton rows={3} />
              ) : overdueInvoices.length === 0 ? (
                <EmptyState icon={<AlertTriangle className="h-5 w-5" />} title={t('finance.noOverdueInvoices')} />
              ) : (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-ds-sm">
                    <thead className="border-b border-border text-ds-xs font-semibold uppercase text-fg-secondary">
                      <tr>
                        <th className="pb-2 pr-3">{t('finance.invoiceCode')}</th>
                        <th className="pb-2 pr-3">{t('lms.studentLabel')}</th>
                        <th className="pb-2 pr-3">{t('billing.dueDate')}</th>
                        <th className="pb-2 pr-3 text-right">{t('billing.balanceDue')}</th>
                        <th className="pb-2 text-right">{t('common.status')}</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-border-subtle">
                      {overdueInvoices.map((inv) => (
                        <tr key={inv.id}>
                          <td className="py-2.5 pr-3 font-mono font-medium text-fg">{inv.invoiceCode}</td>
                          <td className="py-2.5 pr-3 text-fg">{inv.studentName}</td>
                          <td className="py-2.5 pr-3 font-mono text-ds-xs text-danger">{inv.dueDate}</td>
                          <td className="py-2.5 pr-3 text-right tabular-nums font-semibold text-danger">
                            {formatVnd(inv.balanceDue)}
                          </td>
                          <td className="py-2.5 text-right">
                            <Badge tone="danger">{t(`status.${inv.status}`, { defaultValue: inv.status })}</Badge>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          </Card>
        </>
      ) : null}
    </div>
  );
}
