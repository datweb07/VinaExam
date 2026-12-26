import { useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Receipt, RefreshCw, Search, Wallet } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router-dom';
import { InvoiceDocumentView, invoiceStatusTone } from '../../components/billing/InvoiceDocumentView';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Chip,
  EmptyState,
  ErrorState,
  Input,
  Pagination,
  StatCard,
  Textarea,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { useAction } from '../../features/center/shared';
import { api, extractErrorMessage } from '../../lib/api';
import { cn } from '../../lib/cn';
import type {
  InvoiceDetailDto,
  InvoiceInstallmentDto,
  InvoiceSummaryDto,
  PagedResult,
} from '../../lib/types';

export function StudentInvoicesPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (amount: number) => `${amount.toLocaleString(intlLocale)} ₫`;

  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [search, setSearch] = useState(searchParams.get('q') ?? '');
  const [statusFilter, setStatusFilter] = useState('');
  const [page, setPage] = useState(1);

  const invoicesQuery = useQuery({
    queryKey: ['student-invoices', page, statusFilter, search],
    queryFn: async () => {
      const params = new URLSearchParams({ page: String(page), pageSize: '15' });
      if (statusFilter) params.set('status', statusFilter);
      if (search.trim()) params.set('search', search.trim());
      return (await api.get<PagedResult<InvoiceSummaryDto>>(`/invoices?${params}`)).data;
    },
  });

  const invoices = invoicesQuery.data?.items ?? [];
  const activeId = selectedId ?? invoices[0]?.id ?? null;

  const detailQuery = useQuery({
    queryKey: ['student-invoice-detail', activeId],
    queryFn: async () => (await api.get<InvoiceDetailDto>(`/invoices/${activeId}`)).data,
    enabled: Boolean(activeId),
    refetchInterval: (query) => {
      const inv = query.state.data;
      return inv && inv.balanceDue > 0 ? 15000 : false;
    },
  });

  const installmentsQuery = useQuery({
    queryKey: ['student-invoice-installments', activeId],
    queryFn: async () => (await api.get<InvoiceInstallmentDto[]>(`/invoices/${activeId}/installments`)).data,
    enabled: Boolean(activeId),
  });

  const [refund, setRefund] = useState({ amount: '', reason: '' });
  const selectedInvoice = invoices.find((i) => i.id === activeId);
  const refundable = (selectedInvoice?.paidAmount ?? 0) - (selectedInvoice?.refundedAmount ?? 0);
  const requestRefund = useAction(
    () => api.post(`/invoices/${activeId}/refund-requests`, { amount: Number(refund.amount), reason: refund.reason.trim() }),
    { success: t('center.refund.sent'), onDone: () => setRefund({ amount: '', reason: '' }) }
  );

  const summary = useMemo(() => {
    const unpaidCount = invoices.filter((i) => i.balanceDue > 0).length;
    const totalBalanceDue = invoices.reduce((sum, i) => sum + i.balanceDue, 0);
    const totalPaid = invoices.reduce((sum, i) => sum + i.paidAmount, 0);
    return { unpaidCount, totalBalanceDue, totalPaid };
  }, [invoices]);

  function handleRefresh() {
    void queryClient.invalidateQueries({ queryKey: ['student-invoices'] });
    void queryClient.invalidateQueries({ queryKey: ['student-invoice-detail', activeId] });
    void queryClient.invalidateQueries({ queryKey: ['student-invoice-installments', activeId] });
    void queryClient.invalidateQueries({ queryKey: ['student-nav-badges'] });
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[
              { label: t('nav.dashboard'), to: to('/student') },
              { label: t('nav.studentInvoices') },
            ]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('studentInvoices.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('billing.studentSubtitle')}</p>
        </div>

        <Button
          variant="secondary"
          size="sm"
          leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
          onClick={handleRefresh}
          className="print:hidden"
        >
          {t('common.refresh')}
        </Button>
      </div>

      {/* Personal Tuition Summary */}
      {!invoicesQuery.isLoading && !invoicesQuery.isError && invoices.length > 0 && (
        <div className="grid gap-4 sm:grid-cols-2 print:hidden">
          <StatCard
            label={t('studentInvoices.balanceDueSummary')}
            value={formatVnd(summary.totalBalanceDue)}
            tone={summary.totalBalanceDue > 0 ? 'warning' : 'success'}
            icon={<Wallet className="h-4 w-4" />}
          />
          <StatCard
            label={t('studentInvoices.paidSummary')}
            value={formatVnd(summary.totalPaid)}
            tone="success"
            icon={<CheckCircle2 className="h-4 w-4" />}
          />
        </div>
      )}

      {/* Filters */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 print:hidden">
        <div className="w-full sm:max-w-xs">
          <Input
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
            placeholder={t('billing.searchPlaceholder')}
            leftIcon={<Search className="h-4 w-4" />}
          />
        </div>
        <div className="flex flex-wrap gap-1.5">
          {(['', 'Issued', 'PartiallyPaid', 'Overdue', 'Paid', 'Refunded'] as const).map((st) => (
            <Chip
              key={st || 'all'}
              label={st ? t(`status.${st}`) : t('common.all')}
              selected={statusFilter === st}
              onClick={() => {
                setStatusFilter(st);
                setPage(1);
              }}
            />
          ))}
        </div>
      </div>

      {invoicesQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(invoicesQuery.error)}
          onRetry={() => void invoicesQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : invoicesQuery.isLoading ? (
        <div className="grid gap-6 lg:grid-cols-2">
          <CardSkeleton rows={5} />
          <CardSkeleton rows={5} />
        </div>
      ) : invoices.length === 0 ? (
        <EmptyState
          icon={<Receipt className="h-5 w-5" />}
          title={t('billing.noInvoices')}
          description={t('studentInvoices.emptyDescription')}
          action={
            <Link to={to('/student/courses')}>
              <Button variant="secondary" size="sm">
                {t('nav.student.classes')}
              </Button>
            </Link>
          }
        />
      ) : (
        <div className="grid gap-6 lg:grid-cols-[1fr_1.2fr] items-start [&>*]:min-w-0">
          {/* Left: Student's own invoice list */}
          <div className="space-y-3 print:hidden">
            <Card padding="none" className="divide-y divide-border-subtle overflow-hidden">
              {invoices.map((inv) => {
                const selected = activeId === inv.id;
                return (
                  <button
                    key={inv.id}
                    type="button"
                    onClick={() => setSelectedId(inv.id)}
                    aria-current={selected ? 'true' : undefined}
                    className={cn(
                      'w-full text-left p-4 transition-colors',
                      selected ? 'bg-accent-bg/40 border-l-2 border-l-accent' : 'bg-bg hover:bg-surface/60'
                    )}
                  >
                    <div className="flex items-start justify-between gap-3">
                      <div className="min-w-0">
                        <div className="font-mono text-ds-xs font-semibold text-fg-secondary">
                          {inv.invoiceCode}
                        </div>
                        <div className="text-ds-sm font-semibold text-fg truncate mt-0.5">
                          {inv.description}
                        </div>
                        <div className="text-ds-xs text-fg-secondary mt-0.5">
                          {t('billing.dueDate')}: {inv.dueDate}
                        </div>
                      </div>
                      <Badge
                        tone={invoiceStatusTone(inv.status)}
                        icon={inv.status === 'Paid' ? <CheckCircle2 className="h-3 w-3" /> : undefined}
                      >
                        {t(`status.${inv.status}`, { defaultValue: inv.status })}
                      </Badge>
                    </div>
                    <div className="mt-2.5 flex flex-wrap gap-x-4 gap-y-1 text-ds-xs text-fg-secondary tabular-nums">
                      <span>
                        {t('billing.netAmount')}: <strong className="text-fg">{formatVnd(inv.netAmount)}</strong>
                      </span>
                      <span>
                        {t('billing.paidAmount')}: {formatVnd(inv.paidAmount)}
                      </span>
                      {inv.balanceDue > 0 && (
                        <span className="font-semibold text-danger">
                          {t('billing.balanceDue')}: {formatVnd(inv.balanceDue)}
                        </span>
                      )}
                    </div>
                  </button>
                );
              })}
            </Card>

            {invoicesQuery.data && invoicesQuery.data.totalPages > 1 && (
              <Pagination
                page={page}
                totalPages={invoicesQuery.data.totalPages}
                onPageChange={setPage}
                previousLabel={t('common.previous')}
                nextLabel={t('common.next')}
                pageLabel={t('common.page')}
                ofLabel={t('common.of')}
              />
            )}
          </div>

          {/* Right: Invoice Detail, VietQR, Installments & Ledger */}
          {detailQuery.isLoading ? (
            <CardSkeleton rows={6} />
          ) : detailQuery.isError ? (
            <ErrorState
              title={t('common.somethingWentWrong')}
              description={extractErrorMessage(detailQuery.error)}
              onRetry={() => void detailQuery.refetch()}
              retryLabel={t('common.retry')}
            />
          ) : detailQuery.data ? (
            <div className="min-w-0 space-y-4">
              <InvoiceDocumentView
                detail={detailQuery.data}
                installments={installmentsQuery.data}
                showStudentMeta={false}
              />
              {refundable > 0 && (
                <details className="rounded-card border border-border p-4 print:hidden">
                  <summary className="cursor-pointer text-ds-sm font-medium text-fg">{t('center.refund.title')}</summary>
                  <form className="mt-3 space-y-3" onSubmit={(e) => { e.preventDefault(); requestRefund.mutate(); }}>
                    <p className="text-ds-xs text-fg-secondary">{t('center.refund.hint', { max: formatVnd(refundable) })}</p>
                    <Input type="number" required min={1000} max={refundable} label={t('center.refund.amount')} value={refund.amount} onChange={(e) => setRefund({ ...refund, amount: e.target.value })} />
                    <Textarea required rows={2} maxLength={500} label={t('center.reason')} value={refund.reason} onChange={(e) => setRefund({ ...refund, reason: e.target.value })} />
                    <Button type="submit" size="sm" variant="secondary" loading={requestRefund.isPending}>{t('center.refund.send')}</Button>
                  </form>
                </details>
              )}
            </div>
          ) : (
            <EmptyState icon={<Receipt className="h-5 w-5" />} title={t('billing.selectInvoicePrompt')} />
          )}
        </div>
      )}
    </div>
  );
}
