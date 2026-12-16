import { useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Receipt, RefreshCw, Search, Wallet } from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { InvoiceDocumentView, invoiceStatusTone } from '../../components/billing/InvoiceDocumentView';
import { ParentChildSelector } from '../../components/parent/ParentChildSelector';
import { useParentChild } from '../../components/parent/ParentChildContext';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Chip,
  EmptyState,
  ErrorState,
  Input,
  Pagination,
  StatCard,
} from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { cn } from '../../lib/cn';
import type {
  InvoiceDetailDto,
  InvoiceInstallmentDto,
  InvoiceSummaryDto,
  PagedResult,
} from '../../lib/types';

export function ParentInvoicesPage() {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const { selectedChildId } = useParentChild();

  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (amount: number) => `${amount.toLocaleString(intlLocale)} ₫`;

  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [page, setPage] = useState(1);

  const studentParam = selectedChildId === 'all' ? undefined : selectedChildId;

  useEffect(() => {
    setSelectedId(null);
    setPage(1);
  }, [studentParam]);

  const invoicesQuery = useQuery({
    queryKey: ['parent', user?.id, 'invoices', studentParam ?? 'all', page, statusFilter, search],
    queryFn: async () => {
      const params = new URLSearchParams({ page: String(page), pageSize: '15' });
      if (studentParam) params.set('studentId', studentParam);
      if (statusFilter) params.set('status', statusFilter);
      if (search.trim()) params.set('search', search.trim());
      return (await api.get<PagedResult<InvoiceSummaryDto>>(`/invoices?${params}`)).data;
    },
    enabled: !!user?.id,
  });

  const invoices = invoicesQuery.data?.items ?? [];
  const activeId = selectedId && invoices.some((i) => i.id === selectedId) ? selectedId : invoices[0]?.id ?? null;

  const detailQuery = useQuery({
    queryKey: ['parent', user?.id, 'invoice-detail', activeId],
    queryFn: async () => (await api.get<InvoiceDetailDto>(`/invoices/${activeId}`)).data,
    enabled: Boolean(activeId),
    refetchInterval: (query) => {
      const inv = query.state.data;
      return inv && inv.balanceDue > 0 ? 15_000 : false;
    },
  });

  const installmentsQuery = useQuery({
    queryKey: ['parent', user?.id, 'invoice-installments', activeId],
    queryFn: async () => (await api.get<InvoiceInstallmentDto[]>(`/invoices/${activeId}/installments`)).data,
    enabled: Boolean(activeId),
  });

  const summary = useMemo(() => {
    const unpaidCount = invoices.filter((i) => i.balanceDue > 0).length;
    const totalBalanceDue = invoices.reduce((sum, i) => sum + i.balanceDue, 0);
    const totalPaid = invoices.reduce((sum, i) => sum + i.paidAmount, 0);
    return { unpaidCount, totalBalanceDue, totalPaid };
  }, [invoices]);

  function handleRefresh() {
    void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'invoices'] });
    void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'invoice-detail', activeId] });
    void queryClient.invalidateQueries({ queryKey: ['parent', user?.id, 'invoice-installments', activeId] });
    void queryClient.invalidateQueries({ queryKey: ['parent-nav-badges', user?.id] });
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-fg">{t('parent.invoices.title')}</h1>
          <p className="mt-1 text-sm text-fg-secondary">{t('parent.invoices.subtitle')}</p>
        </div>
        <Button variant="secondary" size="sm" onClick={handleRefresh}>
          <RefreshCw className="mr-1.5 h-4 w-4" />
          {t('parent.invoices.refreshStatus')}
        </Button>
      </div>

      <ParentChildSelector allowAll />

      {/* Summary KPIs */}
      <div className="grid gap-4 sm:grid-cols-3">
        <StatCard
          label={t('parent.invoices.kpiUnpaidCount')}
          value={summary.unpaidCount}
          icon={<Receipt className="h-5 w-5" />}
          tone={summary.unpaidCount > 0 ? 'danger' : 'default'}
        />
        <StatCard
          label={t('parent.invoices.kpiBalanceDue')}
          value={formatVnd(summary.totalBalanceDue)}
          icon={<Wallet className="h-5 w-5" />}
          tone={summary.totalBalanceDue > 0 ? 'warning' : 'default'}
        />
        <StatCard
          label={t('parent.invoices.kpiTotalPaid')}
          value={formatVnd(summary.totalPaid)}
          icon={<CheckCircle2 className="h-5 w-5" />}
          tone="success"
        />
      </div>

      {/* Filters */}
      <div className="flex flex-wrap items-center gap-3">
        <div className="relative flex-1 min-w-[220px] max-w-sm">
          <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-fg-muted" />
          <Input
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
            placeholder={t('parent.invoices.searchPlaceholder')}
            className="pl-9"
          />
        </div>
        <div className="flex flex-wrap gap-1.5">
          {[
            { value: '', label: t('common.all') },
            { value: 'Issued', label: t('parent.invoices.statusIssued') },
            { value: 'PartiallyPaid', label: t('parent.invoices.statusPartial') },
            { value: 'Paid', label: t('parent.invoices.statusPaid') },
          ].map((opt) => (
            <Chip
              key={opt.value || 'all'}
              label={opt.label}
              selected={statusFilter === opt.value}
              onClick={() => {
                setStatusFilter(opt.value);
                setPage(1);
              }}
            />
          ))}
        </div>
      </div>

      {invoicesQuery.isLoading ? (
        <CardSkeleton />
      ) : invoicesQuery.isError ? (
        <ErrorState
          title={t('common.errorLoading')}
          description={extractErrorMessage(invoicesQuery.error)}
          onRetry={() => void invoicesQuery.refetch()}
        />
      ) : invoices.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Receipt className="h-10 w-10 text-fg-muted" />}
            title={t('parent.invoices.emptyTitle')}
            description={t('parent.invoices.emptyDescription')}
          />
        </Card>
      ) : (
        <div className="grid gap-6 lg:grid-cols-12">
          {/* Left: Invoice list */}
          <div className="lg:col-span-5 space-y-3">
            <Card className="divide-y divide-border-subtle p-0 overflow-hidden">
              {invoices.map((inv) => {
                const isSelected = activeId === inv.id;
                return (
                  <button
                    key={inv.id}
                    type="button"
                    onClick={() => setSelectedId(inv.id)}
                    className={cn(
                      'w-full p-4 text-left transition-colors',
                      isSelected ? 'bg-accent-soft/40' : 'hover:bg-surface-sunken'
                    )}
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <div className="font-semibold text-sm text-fg">{inv.invoiceCode}</div>
                        <div className="text-xs text-fg-secondary">{inv.studentName}</div>
                      </div>
                      <Badge tone={invoiceStatusTone(inv.status)}>{inv.status}</Badge>
                    </div>
                    <p className="mt-1 line-clamp-1 text-xs text-fg-muted">{inv.description}</p>
                    <div className="mt-2 flex items-center justify-between text-xs">
                      <span className="text-fg-secondary">
                        {t('parent.invoices.dueLabel')}: {inv.dueDate}
                      </span>
                      <span className="font-semibold tabular-nums text-fg">
                        {inv.balanceDue > 0 ? formatVnd(inv.balanceDue) : formatVnd(inv.netAmount)}
                      </span>
                    </div>
                  </button>
                );
              })}
            </Card>

            {(invoicesQuery.data?.totalPages ?? 1) > 1 && (
              <Pagination
                page={page}
                totalPages={invoicesQuery.data?.totalPages ?? 1}
                onPageChange={setPage}
              />
            )}
          </div>

          {/* Right: Full Invoice Document + VietQR + Installments + Ledger */}
          <div className="lg:col-span-7">
            {detailQuery.isLoading ? (
              <CardSkeleton />
            ) : detailQuery.isError || !detailQuery.data ? (
              <ErrorState title={t('common.errorLoading')} onRetry={() => void detailQuery.refetch()} />
            ) : (
              <InvoiceDocumentView
                detail={detailQuery.data}
                installments={installmentsQuery.data}
                showStudentMeta
              />
            )}
          </div>
        </div>
      )}
    </div>
  );
}
