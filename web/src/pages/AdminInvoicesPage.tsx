import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  BarChart3,
  CalendarClock,
  CheckCircle2,
  Copy,
  CreditCard,
  Percent,
  Plus,
  Printer,
  QrCode,
  Receipt,
  RefreshCw,
  RotateCcw,
  Search,
  Tag,
  Users,
  Wallet,
} from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Chip,
  Dialog,
  EmptyState,
  ErrorState,
  IconButton,
  Input,
  Pagination,
  Select,
  StatCard,
  Tabs,
  useToast,
  type BadgeTone,
} from '../components/ui';
import { useLocale } from '../i18n/useLocale';
import { api, extractErrorMessage } from '../lib/api';
import { useAuth } from '../lib/auth';
import { cn } from '../lib/cn';
import type {
  ClassGroupDto,
  FinancialSummaryDto,
  InvoiceDetailDto,
  InvoiceInstallmentDto,
  InvoiceSummaryDto,
  PagedResult,
  RefundApprovalRequestDto,
  UserDto,
} from '../lib/types';
import {
  ApplyCouponDialog,
  BatchClassInvoicesDialog,
  CounterCashPaymentDialog,
} from './admin/finance/InvoiceProDialogs';
import { ReceiptButton } from '../features/finance/ReceiptButton';

function invoiceStatusTone(status: string): BadgeTone {
  switch (status) {
    case 'Paid':
      return 'success';
    case 'PartiallyPaid':
      return 'warning';
    case 'Overdue':
    case 'Cancelled':
    case 'Refunded':
      return 'danger';
    default:
      return 'info';
  }
}

export function AdminInvoicesPage() {
  const { user } = useAuth();
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const [searchParams] = useSearchParams();

  const isAdmin = user?.role === 'Admin';
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (amount: number) => `${amount.toLocaleString(intlLocale)} ₫`;

  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [search, setSearch] = useState(searchParams.get('q') ?? '');
  const [statusFilter, setStatusFilter] = useState('');
  const [page, setPage] = useState(1);

  // Admin action dialogs
  const [createOpen, setCreateOpen] = useState(false);
  const [batchOpen, setBatchOpen] = useState(false);
  const [couponOpen, setCouponOpen] = useState(false);
  const [cashOpen, setCashOpen] = useState(false);
  const [discountOpen, setDiscountOpen] = useState(false);
  const [paymentOpen, setPaymentOpen] = useState(false);
  const [refundOpen, setRefundOpen] = useState(false);
  const [installmentOpen, setInstallmentOpen] = useState(false);
  const [instCount, setInstCount] = useState(3);
  const [instInterval, setInstInterval] = useState(30);
  const [instFirstDate, setInstFirstDate] = useState(() => new Date().toISOString().slice(0, 10));

  // Create invoice fields
  const [cStudentId, setCStudentId] = useState('');
  const [cClassId, setCClassId] = useState('');
  const [cDesc, setCDesc] = useState('');
  const [cOriginalAmount, setCOriginalAmount] = useState(3000000);
  const [cDiscountAmount, setCDiscountAmount] = useState(0);
  const [cDueDate, setCDueDate] = useState(() => {
    const d = new Date();
    d.setDate(d.getDate() + 14);
    return d.toISOString().slice(0, 10);
  });

  // Discount / Payment / Refund fields
  const [dAmount, setDAmount] = useState(200000);
  const [dReason, setDReason] = useState('');

  const [pAmount, setPAmount] = useState(0);
  const [pRef, setPRef] = useState('');
  const [pNote, setPNote] = useState('');

  const [rfAmount, setRfAmount] = useState(0);
  const [rfReason, setRfReason] = useState('');
  const [rfRef, setRfRef] = useState('');

  const invoicesQuery = useQuery({
    queryKey: ['invoices', page, statusFilter, search],
    queryFn: async () => {
      const params = new URLSearchParams({ page: String(page), pageSize: '15' });
      if (statusFilter) params.set('status', statusFilter);
      if (search.trim()) params.set('search', search.trim());
      return (await api.get<PagedResult<InvoiceSummaryDto>>(`/invoices?${params}`)).data;
    },
  });

  const invoices = invoicesQuery.data?.items ?? [];
  const activeId = selectedId ?? invoices[0]?.id ?? null;

  // Auto-refresh unpaid invoice every 15s to reflect real-time webhook confirmations.
  const detailQuery = useQuery({
    queryKey: ['invoice-detail', activeId],
    queryFn: async () => (await api.get<InvoiceDetailDto>(`/invoices/${activeId}`)).data,
    enabled: Boolean(activeId),
    refetchInterval: (query) => {
      const inv = query.state.data;
      return inv && inv.balanceDue > 0 ? 15000 : false;
    },
  });

  const studentsQuery = useQuery({
    queryKey: ['billing-students'],
    queryFn: async () => (await api.get<PagedResult<UserDto>>('/users?page=1&pageSize=100&role=Student')).data,
    enabled: isAdmin,
  });

  const classesQuery = useQuery({
    queryKey: ['billing-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
    enabled: isAdmin,
  });

  const financialQuery = useQuery({
    queryKey: ['billing-financial-summary'],
    queryFn: async () => (await api.get<FinancialSummaryDto>('/invoices/financial-summary')).data,
    enabled: isAdmin,
  });

  const installmentsQuery = useQuery({
    queryKey: ['invoice-installments', activeId],
    queryFn: async () => (await api.get<InvoiceInstallmentDto[]>(`/invoices/${activeId}/installments`)).data,
    enabled: Boolean(activeId),
  });

  const refundRequestsQuery = useQuery({
    queryKey: ['refund-requests'],
    queryFn: async () => (await api.get<RefundApprovalRequestDto[]>('/invoices/refund-requests')).data,
    enabled: isAdmin,
  });

  const createInstallmentMutation = useMutation({
    mutationFn: async () => {
      if (!detail) return;
      await api.post(`/invoices/${detail.id}/installments`, {
        installmentCount: instCount,
        firstDueDate: instFirstDate,
        intervalDays: instInterval,
      });
    },
    onSuccess: () => {
      setInstallmentOpen(false);
      toast({ tone: 'success', title: t('billing.installmentCreated') });
      void queryClient.invalidateQueries({ queryKey: ['invoice-installments', activeId] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const resolveRefundReqMutation = useMutation({
    mutationFn: async ({ id, approve }: { id: string; approve: boolean }) => {
      await api.post(`/invoices/refund-requests/${id}/resolve`, { approve, reviewNote: null });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('billing.refundResolved') });
      void queryClient.invalidateQueries({ queryKey: ['refund-requests'] });
      invalidateBilling();
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const students = studentsQuery.data?.items ?? [];
  const classes = classesQuery.data ?? [];
  const detail = detailQuery.data;

  function invalidateBilling() {
    void queryClient.invalidateQueries({ queryKey: ['invoices'] });
    void queryClient.invalidateQueries({ queryKey: ['invoice-detail', activeId] });
  }

  const createInvoiceMutation = useMutation({
    mutationFn: async () => {
      const sid = cStudentId || students[0]?.id;
      if (!sid) throw new Error('Student is required.');
      const res = await api.post<InvoiceDetailDto>('/invoices', {
        studentId: sid,
        classGroupId: cClassId || null,
        description: cDesc.trim(),
        originalAmount: cOriginalAmount,
        discountAmount: cDiscountAmount,
        dueDate: cDueDate,
      });
      return res.data;
    },
    onSuccess: (created) => {
      setCreateOpen(false);
      setCDesc('');
      setCDiscountAmount(0);
      setSelectedId(created.id);
      toast({ tone: 'success', title: t('billing.invoiceCreated') });
      invalidateBilling();
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const discountMutation = useMutation({
    mutationFn: async () => {
      if (!detail) return;
      await api.post(`/invoices/${detail.id}/discount`, {
        amount: dAmount,
        reason: dReason.trim(),
      });
    },
    onSuccess: () => {
      setDiscountOpen(false);
      setDReason('');
      toast({ tone: 'success', title: t('billing.discountApplied') });
      invalidateBilling();
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const paymentMutation = useMutation({
    mutationFn: async () => {
      if (!detail) return;
      await api.post(`/invoices/${detail.id}/payments`, {
        amount: pAmount,
        referenceCode: pRef.trim() || null,
        note: pNote.trim() || null,
      });
    },
    onSuccess: () => {
      setPaymentOpen(false);
      setPRef('');
      setPNote('');
      toast({ tone: 'success', title: t('billing.paymentRecorded') });
      invalidateBilling();
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const refundMutation = useMutation({
    mutationFn: async () => {
      if (!detail) return;
      await api.post(`/invoices/${detail.id}/refunds`, {
        amount: rfAmount,
        reason: rfReason.trim(),
        referenceCode: rfRef.trim() || null,
      });
    },
    onSuccess: () => {
      setRefundOpen(false);
      setRfReason('');
      setRfRef('');
      toast({ tone: 'success', title: t('billing.refundRecorded') });
      invalidateBilling();
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  function copyText(value: string) {
    void navigator.clipboard?.writeText(value);
    toast({ tone: 'info', title: t('common.copied'), description: value });
  }

  const homePath = user?.role === 'Admin' ? '/admin' : user?.role === 'Parent' ? '/parent' : '/student';

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb items={[{ label: t('nav.dashboard'), to: to(homePath) }, { label: t('billing.title') }]} />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('billing.title')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isAdmin ? t('billing.subtitle') : t('billing.studentSubtitle')}
          </p>
        </div>

        <div className="flex items-center gap-2">
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
            onClick={invalidateBilling}
          >
            {t('common.refresh')}
          </Button>
          {isAdmin && (
            <>
              <Button
                variant="secondary"
                size="sm"
                leftIcon={<Users className="h-4 w-4" />}
                onClick={() => setBatchOpen(true)}
                disabled={classes.length === 0}
              >
                {t('finance.batchGenerateBtn')}
              </Button>
              <Button
                variant="primary"
                size="sm"
                leftIcon={<Plus className="h-4 w-4" />}
                onClick={() => setCreateOpen(true)}
                disabled={students.length === 0}
              >
                {t('billing.createInvoice')}
              </Button>
            </>
          )}
        </div>
      </div>

      {/* Filters */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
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
          action={
            isAdmin ? (
              <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setCreateOpen(true)}>
                {t('billing.createInvoice')}
              </Button>
            ) : undefined
          }
        />
      ) : (
        <div className="grid gap-6 lg:grid-cols-[1fr_1.2fr] items-start [&>*]:min-w-0">
          {/* Left: Invoice List */}
          <div className="space-y-3">
            <Card padding="none" className="divide-y divide-border-subtle overflow-hidden">
              {invoices.map((inv) => {
                const selected = activeId === inv.id;
                return (
                  <button
                    key={inv.id}
                    type="button"
                    onClick={() => setSelectedId(inv.id)}
                    className={cn(
                      'w-full text-left p-4 transition-colors',
                      selected ? 'bg-surface' : 'bg-bg hover:bg-surface/60'
                    )}
                  >
                    <div className="flex items-start justify-between gap-3">
                      <div className="min-w-0">
                        <div className="font-mono text-ds-xs font-semibold text-fg-secondary">{inv.invoiceCode}</div>
                        <div className="text-ds-sm font-semibold text-fg truncate mt-0.5">{inv.studentName}</div>
                        <div className="text-ds-xs text-fg-secondary truncate">{inv.description}</div>
                      </div>
                      <Badge
                        tone={invoiceStatusTone(inv.status)}
                        icon={inv.status === 'Paid' ? <CheckCircle2 className="h-3 w-3" /> : undefined}
                      >
                        {t(`status.${inv.status}`, { defaultValue: inv.status })}
                      </Badge>
                    </div>
                    <div className="mt-2.5 flex flex-wrap gap-4 text-ds-xs text-fg-secondary tabular-nums">
                      <span>{t('billing.netAmount')}: <strong className="text-fg">{formatVnd(inv.netAmount)}</strong></span>
                      <span>{t('billing.paidAmount')}: {formatVnd(inv.paidAmount)}</span>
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

          {/* Right: Real Invoice Document & VietQR */}
          {detailQuery.isLoading ? (
            <CardSkeleton rows={6} />
          ) : detail ? (
            <Card padding="lg" className="space-y-6">
              {/* Header */}
              <div className="flex flex-wrap items-start justify-between gap-4 pb-4 border-b border-border-subtle">
                <div>
                  <div className="text-ds-xs font-medium uppercase tracking-wide text-fg-secondary">
                    {t('billing.invoiceCode')}
                  </div>
                  <h2 className="mt-0.5 font-mono text-ds-lg font-semibold text-fg">{detail.invoiceCode}</h2>
                  <div className="mt-1 text-ds-sm text-fg">{detail.studentName}</div>
                  <div className="text-ds-xs text-fg-secondary">
                    {detail.studentEmail} · {t('billing.dueDate')}: {detail.dueDate}
                  </div>
                </div>
                <div className="flex items-center gap-2">
                  <Button
                    variant="secondary"
                    size="sm"
                    leftIcon={<Printer className="h-3.5 w-3.5" />}
                    onClick={() => window.print()}
                    className="print:hidden"
                  >
                    {t('billing.printPdf')}
                  </Button>
                  <Badge
                    tone={invoiceStatusTone(detail.status)}
                    icon={detail.status === 'Paid' ? <CheckCircle2 className="h-3.5 w-3.5" /> : undefined}
                  >
                    {t(`status.${detail.status}`, { defaultValue: detail.status })}
                  </Badge>
                </div>
              </div>

              {/* Financial Breakdown */}
              <div className="rounded-control border border-border bg-surface/50 p-4 space-y-2 text-ds-sm tabular-nums">
                <div className="text-ds-sm font-medium text-fg pb-2 border-b border-border-subtle">
                  {detail.description}
                </div>
                <div className="flex justify-between text-fg-secondary">
                  <span>{t('billing.originalAmount')}</span>
                  <span>{formatVnd(detail.originalAmount)}</span>
                </div>
                {detail.discountAmount > 0 && (
                  <div className="flex justify-between text-success">
                    <span>{t('billing.discountAmount')}</span>
                    <span>-{formatVnd(detail.discountAmount)}</span>
                  </div>
                )}
                <div className="flex justify-between font-semibold text-fg pt-1 border-t border-border-subtle">
                  <span>{t('billing.netAmount')}</span>
                  <span>{formatVnd(detail.netAmount)}</span>
                </div>
                <div className="flex justify-between text-fg-secondary">
                  <span>{t('billing.paidAmount')}</span>
                  <span>{formatVnd(detail.paidAmount)}</span>
                </div>
                {detail.refundedAmount > 0 && (
                  <div className="flex justify-between text-warning">
                    <span>{t('billing.refundedAmount')}</span>
                    <span>{formatVnd(detail.refundedAmount)}</span>
                  </div>
                )}
                <div className="flex justify-between text-ds-base font-bold pt-2 border-t border-border-subtle">
                  <span>{t('billing.balanceDue')}</span>
                  <span className={detail.balanceDue > 0 ? 'text-danger' : 'text-success'}>
                    {formatVnd(detail.balanceDue)}
                  </span>
                </div>
              </div>

              {/* Admin real billing actions (NO mock SePay button!) */}
              {isAdmin && (
                <div className="flex flex-wrap gap-2">
                  {detail.balanceDue > 0 && (
                    <>
                      <Button
                        variant="accent"
                        size="sm"
                        leftIcon={<Wallet className="h-3.5 w-3.5" />}
                        onClick={() => setCashOpen(true)}
                      >
                        {t('finance.counterCashBtn')}
                      </Button>
                      <Button
                        variant="primary"
                        size="sm"
                        leftIcon={<CreditCard className="h-3.5 w-3.5" />}
                        onClick={() => {
                          setPAmount(detail.balanceDue);
                          setPaymentOpen(true);
                        }}
                      >
                        {t('billing.recordPayment')}
                      </Button>
                      <Button
                        variant="secondary"
                        size="sm"
                        leftIcon={<Tag className="h-3.5 w-3.5" />}
                        onClick={() => setCouponOpen(true)}
                      >
                        {t('finance.applyCouponBtn')}
                      </Button>
                      <Button
                        variant="secondary"
                        size="sm"
                        leftIcon={<Percent className="h-3.5 w-3.5" />}
                        onClick={() => setDiscountOpen(true)}
                      >
                        {t('billing.applyDiscount')}
                      </Button>
                      {(installmentsQuery.data?.length ?? 0) === 0 && (
                        <Button
                          variant="secondary"
                          size="sm"
                          leftIcon={<CalendarClock className="h-3.5 w-3.5" />}
                          onClick={() => setInstallmentOpen(true)}
                        >
                          {t('billing.createInstallmentPlan')}
                        </Button>
                      )}
                    </>
                  )}
                  {detail.paidAmount > detail.refundedAmount && (
                    <Button
                      variant="secondary"
                      size="sm"
                      leftIcon={<RotateCcw className="h-3.5 w-3.5" />}
                      onClick={() => {
                        setRfAmount(detail.paidAmount - detail.refundedAmount);
                        setRefundOpen(true);
                      }}
                    >
                      {t('billing.recordRefund')}
                    </Button>
                  )}
                </div>
              )}

              {/* VietQR Block */}
              {detail.vietQr && (
                <div className="rounded-card border border-border bg-surface/40 p-4 space-y-3">
                  <div className="flex items-center gap-2 text-ds-sm font-semibold text-fg">
                    <QrCode className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
                    {t('billing.vietQrTitle')}
                  </div>
                  <div className="flex flex-col sm:flex-row items-center gap-4">
                    {/* Intentional pure-white quiet zone so banking apps can scan VietQR reliably in dark mode. */}
                    <img
                      src={detail.vietQr.qrImageUrl}
                      alt={`VietQR ${detail.invoiceCode}`}
                      className="h-44 w-44 rounded-control border border-border bg-white p-1.5 object-contain shrink-0"
                    />
                    <dl className="flex-1 w-full space-y-1.5 text-ds-xs">
                      <div className="flex justify-between gap-2">
                        <dt className="text-fg-secondary">{t('billing.bank')}</dt>
                        <dd className="font-semibold text-fg">{detail.vietQr.bankCode}</dd>
                      </div>
                      <div className="flex justify-between items-center gap-2">
                        <dt className="text-fg-secondary">{t('billing.accountNumber')}</dt>
                        <dd className="inline-flex items-center gap-1 font-mono font-semibold text-fg">
                          {detail.vietQr.accountNumber}
                          <IconButton
                            aria-label={t('common.copy')}
                            size="sm"
                            onClick={() => copyText(detail.vietQr!.accountNumber)}
                          >
                            <Copy className="h-3 w-3" />
                          </IconButton>
                        </dd>
                      </div>
                      <div className="flex justify-between gap-2">
                        <dt className="text-fg-secondary">{t('billing.accountName')}</dt>
                        <dd className="font-semibold text-fg">{detail.vietQr.accountName}</dd>
                      </div>
                      <div className="flex justify-between gap-2">
                        <dt className="text-fg-secondary">{t('billing.amount')}</dt>
                        <dd className="font-semibold tabular-nums text-fg">{formatVnd(detail.vietQr.amount)}</dd>
                      </div>
                      <div className="flex justify-between items-center gap-2 pt-1 border-t border-border-subtle">
                        <dt className="text-fg-secondary">{t('billing.transferContent')}</dt>
                        <dd className="inline-flex items-center gap-1 font-mono font-semibold text-info">
                          {detail.vietQr.transferContent}
                          <IconButton
                            aria-label={t('common.copy')}
                            size="sm"
                            onClick={() => copyText(detail.vietQr!.transferContent)}
                          >
                            <Copy className="h-3 w-3" />
                          </IconButton>
                        </dd>
                      </div>
                    </dl>
                  </div>
                  <p className="text-[11px] text-fg-secondary">{t('billing.autoRefreshNote')}</p>
                </div>
              )}

              {/* Installment Plan */}
              {(installmentsQuery.data?.length ?? 0) > 0 && (
                <div>
                  <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary mb-2.5">
                    {t('billing.installmentsTitle')}
                  </h3>
                  <div className="divide-y divide-border-subtle rounded-control border border-border text-ds-xs">
                    {installmentsQuery.data!.map((inst) => (
                      <div key={inst.id} className="flex items-center justify-between gap-3 px-3.5 py-2.5">
                        <div>
                          <span className="font-semibold text-fg">#{inst.installmentNumber}</span>
                          <span className="text-fg-secondary ml-2">{inst.dueDate}</span>
                        </div>
                        <div className="flex items-center gap-2">
                          <span className="font-mono font-semibold tabular-nums text-fg">{formatVnd(inst.amount)}</span>
                          <Badge tone={inst.status === 'Paid' ? 'success' : inst.status === 'Overdue' ? 'danger' : 'neutral'}>
                            {t(`status.${inst.status}`, { defaultValue: inst.status })}
                          </Badge>
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {/* Immutable Ledger */}
              <div>
                <h3 className="text-ds-xs font-semibold uppercase tracking-wide text-fg-secondary mb-2.5">
                  {t('billing.ledgerTitle')}
                </h3>
                <div className="divide-y divide-border-subtle rounded-control border border-border text-ds-xs">
                  {detail.ledgerEntries.map((entry) => (
                    <div key={entry.id} className="flex items-start justify-between gap-3 px-3.5 py-2.5">
                      <div className="min-w-0">
                        <div className="font-medium text-fg">
                          {t(`billing.ledgerTypes.${entry.type}`, { defaultValue: entry.type })}
                        </div>
                        {entry.note && <div className="text-fg-secondary truncate">{entry.note}</div>}
                        <div className="text-[11px] text-fg-disabled tabular-nums mt-0.5">
                          {new Date(entry.occurredAt).toLocaleString(intlLocale)}
                        </div>
                        {entry.type === 'Payment' && <ReceiptButton invoiceId={detail.id} entryId={entry.id} invoiceCode={detail.invoiceCode} />}
                      </div>
                      <span
                        className={cn(
                          'font-mono font-semibold tabular-nums shrink-0',
                          entry.signedAmount < 0 ? 'text-success' : 'text-fg'
                        )}
                      >
                        {entry.signedAmount > 0
                          ? `+${formatVnd(entry.signedAmount)}`
                          : formatVnd(entry.signedAmount)}
                      </span>
                    </div>
                  ))}
                </div>
              </div>
            </Card>
          ) : (
            <EmptyState icon={<Receipt className="h-5 w-5" />} title={t('billing.selectInvoicePrompt')} />
          )}
        </div>
      )}

      {/* Admin Financial Summary & Refund Approvals */}
      {isAdmin && financialQuery.data && (
        <Tabs
          items={[
            {
              value: 'summary',
              label: t('billing.financialDashboard'),
              icon: <BarChart3 className="h-4 w-4" />,
              content: (
                <div className="space-y-4">
                  <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
                    <StatCard label={t('billing.totalBilled')} value={formatVnd(financialQuery.data.totalBilled)} />
                    <StatCard label={t('billing.netRevenue')} value={formatVnd(financialQuery.data.netRevenue)} tone="success" />
                    <StatCard label={t('billing.balanceDue')} value={formatVnd(financialQuery.data.totalOutstanding)} tone="warning" />
                    <StatCard
                      label={t('billing.overdueCount')}
                      value={financialQuery.data.overdueInvoicesCount}
                      tone={financialQuery.data.overdueInvoicesCount > 0 ? 'danger' : 'default'}
                    />
                  </div>
                  {financialQuery.data.revenueByClass.length > 0 && (
                    <Card>
                      <CardHeader title={t('billing.revenueByClass')} />
                      <div className="mt-3 overflow-x-auto">
                        <table className="w-full text-left text-ds-sm">
                          <thead className="border-b border-border text-ds-xs text-fg-secondary">
                            <tr>
                              <th className="py-2 pr-4">{t('lms.classLabel')}</th>
                              <th className="py-2 px-4 text-right">{t('billing.totalBilled')}</th>
                              <th className="py-2 px-4 text-right">{t('billing.paidAmount')}</th>
                              <th className="py-2 pl-4 text-right">{t('billing.balanceDue')}</th>
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-border-subtle tabular-nums">
                            {financialQuery.data.revenueByClass.map((c) => (
                              <tr key={c.className}>
                                <td className="py-2 pr-4 font-medium text-fg">{c.className}</td>
                                <td className="py-2 px-4 text-right">{formatVnd(c.billedAmount)}</td>
                                <td className="py-2 px-4 text-right text-success">{formatVnd(c.collectedAmount)}</td>
                                <td className="py-2 pl-4 text-right text-danger">{formatVnd(c.outstandingAmount)}</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                    </Card>
                  )}
                </div>
              ),
            },
            {
              value: 'refunds',
              label: `${t('billing.refundApprovals')} (${(refundRequestsQuery.data ?? []).filter((r) => r.status === 'Pending').length})`,
              icon: <RotateCcw className="h-4 w-4" />,
              content:
                (refundRequestsQuery.data?.length ?? 0) === 0 ? (
                  <EmptyState icon={<RotateCcw className="h-5 w-5" />} title={t('billing.noRefundRequests')} />
                ) : (
                  <div className="space-y-2.5">
                    {refundRequestsQuery.data!.map((req) => (
                      <Card key={req.id} padding="sm" className="flex flex-wrap items-center justify-between gap-3">
                        <div>
                          <div className="text-ds-sm font-semibold text-fg">
                            {req.invoiceCode} · {req.studentName} - {formatVnd(req.amount)}
                          </div>
                          <div className="text-ds-xs text-fg-secondary">{req.reason}</div>
                        </div>
                        <div className="flex items-center gap-2">
                          <Badge tone={req.status === 'Approved' ? 'success' : req.status === 'Rejected' ? 'danger' : 'warning'}>
                            {t(`status.${req.status}`, { defaultValue: req.status })}
                          </Badge>
                          {req.status === 'Pending' && (
                            <>
                              <Button
                                size="sm"
                                variant="danger"
                                loading={resolveRefundReqMutation.isPending}
                                onClick={() => resolveRefundReqMutation.mutate({ id: req.id, approve: false })}
                              >
                                {t('grading.reject')}
                              </Button>
                              <Button
                                size="sm"
                                loading={resolveRefundReqMutation.isPending}
                                onClick={() => resolveRefundReqMutation.mutate({ id: req.id, approve: true })}
                              >
                                {t('grading.approve')}
                              </Button>
                            </>
                          )}
                        </div>
                      </Card>
                    ))}
                  </div>
                ),
            },
          ]}
        />
      )}

      {/* Create Installment Plan Dialog */}
      <Dialog
        open={installmentOpen}
        onOpenChange={setInstallmentOpen}
        title={t('billing.createInstallmentPlan')}
        size="sm"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            createInstallmentMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input
            label={t('billing.installmentCount')}
            type="number"
            min={2}
            max={24}
            required
            value={instCount}
            onChange={(e) => setInstCount(Number(e.target.value))}
          />
          <Input
            label={t('lms.firstDate')}
            type="date"
            required
            value={instFirstDate}
            onChange={(e) => setInstFirstDate(e.target.value)}
          />
          <Input
            label={t('billing.intervalDays')}
            type="number"
            min={7}
            max={90}
            required
            value={instInterval}
            onChange={(e) => setInstInterval(Number(e.target.value))}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setInstallmentOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createInstallmentMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Create Invoice Dialog (Admin) */}
      <Dialog open={createOpen} onOpenChange={setCreateOpen} title={t('billing.createInvoice')} size="md">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createInvoiceMutation.mutate();
          }}
          className="space-y-4"
        >
          <Select
            label={t('billing.student')}
            value={cStudentId || students[0]?.id || ''}
            onValueChange={setCStudentId}
            options={students.map((st) => ({ value: st.id, label: `${st.fullName} (${st.email})` }))}
          />
          <Select
            label={`${t('lms.classLabel')} (${t('common.optional')})`}
            value={cClassId}
            onValueChange={setCClassId}
            placeholder="-"
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
          <Input
            label={t('billing.description')}
            required
            value={cDesc}
            onChange={(e) => setCDesc(e.target.value)}
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={t('billing.originalAmount')}
              type="number"
              min={1000}
              step={1000}
              required
              value={cOriginalAmount}
              onChange={(e) => setCOriginalAmount(Number(e.target.value))}
            />
            <Input
              label={t('billing.discountAmount')}
              type="number"
              min={0}
              step={1000}
              value={cDiscountAmount}
              onChange={(e) => setCDiscountAmount(Number(e.target.value))}
            />
          </div>
          <Input
            label={t('billing.dueDate')}
            type="date"
            required
            value={cDueDate}
            onChange={(e) => setCDueDate(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCreateOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createInvoiceMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Apply Discount Dialog */}
      <Dialog open={discountOpen} onOpenChange={setDiscountOpen} title={t('billing.applyDiscount')} size="sm">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            discountMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input
            label={t('billing.amount')}
            type="number"
            min={1000}
            step={1000}
            required
            value={dAmount}
            onChange={(e) => setDAmount(Number(e.target.value))}
          />
          <Input
            label={t('billing.reason')}
            required
            value={dReason}
            onChange={(e) => setDReason(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setDiscountOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={discountMutation.isPending}>
              {t('common.confirm')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Record Manual Payment Dialog */}
      <Dialog open={paymentOpen} onOpenChange={setPaymentOpen} title={t('billing.recordPayment')} size="sm">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            paymentMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input
            label={t('billing.amount')}
            type="number"
            min={1000}
            step={1000}
            required
            value={pAmount}
            onChange={(e) => setPAmount(Number(e.target.value))}
          />
          <Input
            label={t('billing.referenceCode')}
            value={pRef}
            onChange={(e) => setPRef(e.target.value)}
          />
          <Input
            label={t('billing.note')}
            value={pNote}
            onChange={(e) => setPNote(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setPaymentOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={paymentMutation.isPending}>
              {t('common.confirm')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Record Refund Dialog */}
      <Dialog open={refundOpen} onOpenChange={setRefundOpen} title={t('billing.recordRefund')} size="sm">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            refundMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input
            label={t('billing.amount')}
            type="number"
            min={1000}
            step={1000}
            required
            value={rfAmount}
            onChange={(e) => setRfAmount(Number(e.target.value))}
          />
          <Input
            label={t('billing.reason')}
            required
            value={rfReason}
            onChange={(e) => setRfReason(e.target.value)}
          />
          <Input
            label={t('billing.referenceCode')}
            value={rfRef}
            onChange={(e) => setRfRef(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setRefundOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" variant="danger" loading={refundMutation.isPending}>
              {t('common.confirm')}
            </Button>
          </div>
        </form>
      </Dialog>

      {isAdmin && (
        <>
          <BatchClassInvoicesDialog
            open={batchOpen}
            onOpenChange={setBatchOpen}
            classes={classes}
            onGenerated={invalidateBilling}
          />
          <ApplyCouponDialog
            invoice={detail ?? null}
            open={couponOpen}
            onOpenChange={setCouponOpen}
            onApplied={invalidateBilling}
          />
          <CounterCashPaymentDialog
            invoice={detail ?? null}
            open={cashOpen}
            onOpenChange={setCashOpen}
            onRecorded={invalidateBilling}
          />
        </>
      )}
    </div>
  );
}
