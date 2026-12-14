import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, Download, Eye, ExternalLink, Plus, Receipt, RotateCcw, Search, XCircle } from 'lucide-react';
import { FormEvent, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  Dialog,
  EmptyState,
  Input,
  Pagination,
  Select,
  Skeleton,
  Tabs,
  useToast,
} from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import {
  formatDateTime,
  formatVnd,
  type CatalogPlan,
  type PlatformSubscriptionInvoiceItem,
  type PlatformTenantSummary,
} from '../shared/types';
import { PlatformDunningTab, PlatformRevenueReportTab, PlatformWebhooksTab } from './PlatformBillingOperationsTabs';

const PAGE_SIZE = 15;

export function PlatformBillingSection() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [statusFilter, setStatusFilter] = useState('ALL');
  const [tenantFilter, setTenantFilter] = useState('ALL');
  const [search, setSearch] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [page, setPage] = useState(1);

  const [detailTarget, setDetailTarget] = useState<PlatformSubscriptionInvoiceItem | null>(null);
  const [confirmTarget, setConfirmTarget] = useState<PlatformSubscriptionInvoiceItem | null>(null);
  const [bankTransactionRef, setBankTransactionRef] = useState('');
  const [confirmNote, setConfirmNote] = useState('');
  const [confirmIdempotencyKey, setConfirmIdempotencyKey] = useState('');

  // Phase 3.3: Create manual invoice, cancel pending invoice, refund/credit note
  const [createManualOpen, setCreateManualOpen] = useState(false);
  const [manualTenantId, setManualTenantId] = useState('');
  const [manualPlanCode, setManualPlanCode] = useState('pro');
  const [manualCycle, setManualCycle] = useState('Monthly');
  const [manualCustomAmount, setManualCustomAmount] = useState('');
  const [manualNote, setManualNote] = useState('');

  const [cancelTarget, setCancelTarget] = useState<PlatformSubscriptionInvoiceItem | null>(null);
  const [cancelReason, setCancelReason] = useState('');

  const [adjustTarget, setAdjustTarget] = useState<PlatformSubscriptionInvoiceItem | null>(null);
  const [adjustType, setAdjustType] = useState<'Refund' | 'CreditNote'>('CreditNote');
  const [adjustAmount, setAdjustAmount] = useState('');
  const [adjustReason, setAdjustReason] = useState('');
  const [adjustRef, setAdjustRef] = useState('');

  const plansQuery = useQuery({
    queryKey: ['public-plans'],
    queryFn: async () => (await api.get<CatalogPlan[]>('/plans')).data,
    staleTime: 300_000,
  });

  const createManualMutation = useMutation({
    mutationFn: async () => {
      await api.post('/platform-billing/admin/invoices', {
        tenantId: manualTenantId,
        planCode: manualPlanCode,
        billingCycle: manualCycle,
        customAmountVnd: manualCustomAmount ? Number(manualCustomAmount) : null,
        expiresInHours: 72,
        note: manualNote.trim() || null,
      });
    },
    onSuccess: () => {
      setCreateManualOpen(false);
      setManualCustomAmount('');
      setManualNote('');
      void queryClient.invalidateQueries({ queryKey: ['platform-subscription-invoices'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      toast({ tone: 'success', title: isEn ? 'Manual invoice created.' : 'Đã tạo hóa đơn thủ công.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const cancelMutation = useMutation({
    mutationFn: async () => {
      if (!cancelTarget) return;
      await api.post(`/platform-billing/admin/invoices/${cancelTarget.id}/cancel`, {
        reason: cancelReason.trim(),
        notifyTenant: true,
      });
    },
    onSuccess: () => {
      setCancelTarget(null);
      setCancelReason('');
      void queryClient.invalidateQueries({ queryKey: ['platform-subscription-invoices'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      toast({ tone: 'info', title: isEn ? 'Invoice cancelled.' : 'Đã hủy hóa đơn.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const adjustMutation = useMutation({
    mutationFn: async () => {
      if (!adjustTarget) return;
      await api.post(`/platform-billing/admin/invoices/${adjustTarget.id}/adjustments`, {
        adjustmentType: adjustType,
        amountVnd: Number(adjustAmount),
        reason: adjustReason.trim(),
        referenceCode: adjustRef.trim() || null,
      });
    },
    onSuccess: () => {
      setAdjustTarget(null);
      setAdjustAmount('');
      setAdjustReason('');
      setAdjustRef('');
      void queryClient.invalidateQueries({ queryKey: ['platform-revenue-report'] });
      toast({
        tone: 'success',
        title: isEn ? 'Accounting adjustment recorded.' : 'Đã ghi nhận bút toán hoàn tiền / ghi có.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  async function downloadReceiptPdf(invoiceId: string, invoiceCode: string) {
    try {
      const res = await api.get<Blob>(`/platform-billing/invoices/${invoiceId}/receipt.pdf`, {
        responseType: 'blob',
      });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = `vinaexam-receipt-${invoiceCode}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
    } catch (err) {
      toast({ tone: 'danger', title: extractErrorMessage(err) });
    }
  }

  const tenantsQuery = useQuery({
    queryKey: ['platform-tenants'],
    queryFn: async () => (await api.get<PlatformTenantSummary[]>('/platform/tenants')).data,
    staleTime: 60_000,
  });

  const queryParams = useMemo(() => {
    const params = new URLSearchParams();
    if (statusFilter !== 'ALL') params.set('status', statusFilter);
    if (tenantFilter !== 'ALL') params.set('tenantId', tenantFilter);
    if (search.trim()) params.set('search', search.trim());
    if (fromDate) params.set('fromUtc', new Date(`${fromDate}T00:00:00Z`).toISOString());
    if (toDate) params.set('toUtc', new Date(`${toDate}T23:59:59Z`).toISOString());
    return params.toString();
  }, [fromDate, search, statusFilter, tenantFilter, toDate]);

  const invoicesQuery = useQuery({
    queryKey: ['platform-subscription-invoices', queryParams],
    queryFn: async () =>
      (
        await api.get<PlatformSubscriptionInvoiceItem[]>(
          `/platform-billing/admin/invoices${queryParams ? `?${queryParams}` : ''}`
        )
      ).data,
  });

  const confirmMutation = useMutation({
    mutationFn: async () => {
      if (!confirmTarget) return;
      await api.post(
        `/platform-billing/admin/invoices/${confirmTarget.id}/confirm`,
        {
          note: confirmNote.trim(),
          bankTransactionRef: bankTransactionRef.trim(),
          idempotencyKey: confirmIdempotencyKey,
        },
        {
          headers: { 'Idempotency-Key': confirmIdempotencyKey },
        }
      );
    },
    onSuccess: () => {
      setConfirmTarget(null);
      setBankTransactionRef('');
      setConfirmNote('');
      void queryClient.invalidateQueries({ queryKey: ['platform-subscription-invoices'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      toast({
        tone: 'success',
        title: isEn
          ? 'Invoice confirmed & subscription plan activated!'
          : 'Đã xác nhận thanh toán & kích hoạt gói dịch vụ!',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  function openConfirmDialog(inv: PlatformSubscriptionInvoiceItem) {
    setConfirmTarget(inv);
    setBankTransactionRef(inv.externalTransactionId ?? '');
    setConfirmNote('');
    setConfirmIdempotencyKey(`confirm-${inv.id}-${Date.now()}`);
  }

  async function openReceipt(invoiceId: string) {
    try {
      const res = await api.get<string>(`/platform-billing/invoices/${invoiceId}/receipt`, {
        responseType: 'text',
      });
      const win = window.open('', '_blank', 'noopener,noreferrer');
      if (win) {
        win.document.write(res.data);
        win.document.close();
      }
    } catch (err) {
      toast({ tone: 'danger', title: extractErrorMessage(err) });
    }
  }

  const rows = invoicesQuery.data ?? [];
  const totalPages = Math.max(1, Math.ceil(rows.length / PAGE_SIZE));
  const safePage = Math.min(page, totalPages);
  const pageRows = rows.slice((safePage - 1) * PAGE_SIZE, safePage * PAGE_SIZE);

  const canConfirm =
    Boolean(confirmTarget) &&
    bankTransactionRef.trim().length >= 3 &&
    confirmNote.trim().length >= 3 &&
    !confirmMutation.isPending;

  const invoicesContent = (
    <div className="space-y-4">
      <div className="flex justify-end">
        <Button size="sm" leftIcon={<Plus className="h-3.5 w-3.5" />} onClick={() => setCreateManualOpen(true)}>
          {isEn ? 'Create Manual Invoice' : 'Tạo hóa đơn thủ công'}
        </Button>
      </div>
      <Card className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
        <Input
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPage(1);
          }}
          placeholder={isEn ? 'Code, tenant, bank ref...' : 'Mã hóa đơn, trung tâm, mã GD...'}
          leftIcon={<Search className="h-4 w-4" />}
        />
        <Select
          value={statusFilter}
          onValueChange={(v) => {
            setStatusFilter(v);
            setPage(1);
          }}
          options={[
            { value: 'ALL', label: isEn ? 'All statuses' : 'Mọi trạng thái' },
            { value: 'Pending', label: 'Pending' },
            { value: 'PartiallyPaid', label: 'PartiallyPaid' },
            { value: 'Paid', label: 'Paid' },
            { value: 'Expired', label: 'Expired' },
            { value: 'Cancelled', label: 'Cancelled' },
          ]}
        />
        <Select
          value={tenantFilter}
          onValueChange={(v) => {
            setTenantFilter(v);
            setPage(1);
          }}
          options={[
            { value: 'ALL', label: isEn ? 'All organizations' : 'Mọi trung tâm' },
            ...(tenantsQuery.data ?? []).map((t) => ({ value: t.id, label: `${t.name} (/t/${t.slug})` })),
          ]}
        />
        <Input
          type="date"
          aria-label={isEn ? 'From date' : 'Từ ngày'}
          value={fromDate}
          onChange={(e) => {
            setFromDate(e.target.value);
            setPage(1);
          }}
        />
        <Input
          type="date"
          aria-label={isEn ? 'To date' : 'Đến ngày'}
          value={toDate}
          onChange={(e) => {
            setToDate(e.target.value);
            setPage(1);
          }}
        />
      </Card>

      {invoicesQuery.isLoading ? (
        <div className="space-y-2">
          {Array.from({ length: 5 }).map((_, i) => (
            <Skeleton key={i} className="h-12 w-full" />
          ))}
        </div>
      ) : pageRows.length === 0 ? (
        <EmptyState
          icon={<Receipt className="h-6 w-6" />}
          title={isEn ? 'No SaaS subscription invoices found' : 'Không có hóa đơn SaaS phù hợp'}
        />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full min-w-[820px] text-left text-ds-sm">
            <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3">{isEn ? 'Code' : 'Mã CK'}</th>
                <th className="px-4 py-3">{isEn ? 'Organization' : 'Trung tâm'}</th>
                <th className="px-4 py-3">{isEn ? 'Plan' : 'Gói'}</th>
                <th className="px-4 py-3">{isEn ? 'Amount' : 'Số tiền'}</th>
                <th className="px-4 py-3">{isEn ? 'Status' : 'Trạng thái'}</th>
                <th className="px-4 py-3">{isEn ? 'Created' : 'Ngày tạo'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Actions' : 'Thao tác'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {pageRows.map((inv) => (
                <tr key={inv.id} className="hover:bg-surface/60">
                  <td className="px-4 py-2.5 font-mono text-ds-xs font-semibold whitespace-nowrap">
                    {inv.invoiceCode}
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs">
                    <div className="font-medium text-fg">{inv.tenantName ?? '-'}</div>
                    {inv.tenantSlug && <div className="font-mono text-fg-secondary">/t/{inv.tenantSlug}</div>}
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs whitespace-nowrap">
                    {inv.planName} ({inv.billingCycle})
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs whitespace-nowrap">
                    <div className="font-medium text-fg">{formatVnd(inv.amountVnd)}</div>
                    {inv.paidAmountVnd > 0 && inv.paidAmountVnd < inv.amountVnd && (
                      <div className="text-fg-secondary">
                        {isEn ? 'Paid:' : 'Đã thu:'} {formatVnd(inv.paidAmountVnd)}
                      </div>
                    )}
                  </td>
                  <td className="px-4 py-2.5 whitespace-nowrap">
                    <Badge
                      tone={
                        inv.status === 'Paid'
                          ? 'success'
                          : inv.status === 'Pending' || inv.status === 'PartiallyPaid'
                            ? 'warning'
                            : 'danger'
                      }
                    >
                      {inv.status}
                    </Badge>
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs text-fg-secondary whitespace-nowrap">
                    {formatDateTime(inv.createdAt, i18n.language)}
                  </td>
                  <td className="px-4 py-2.5 text-right whitespace-nowrap">
                    <div className="inline-flex items-center gap-1.5">
                      <Button
                        size="sm"
                        variant="secondary"
                        leftIcon={<Eye className="h-3.5 w-3.5" />}
                        onClick={() => setDetailTarget(inv)}
                      >
                        {isEn ? 'Details' : 'Chi tiết'}
                      </Button>
                      {(inv.status === 'Pending' || inv.status === 'PartiallyPaid') && (
                        <>
                          <Button
                            size="sm"
                            leftIcon={<Check className="h-3.5 w-3.5" />}
                            onClick={() => openConfirmDialog(inv)}
                          >
                            {isEn ? 'Confirm Paid' : 'Xác nhận thu'}
                          </Button>
                          <Button
                            size="sm"
                            variant="danger"
                            leftIcon={<XCircle className="h-3.5 w-3.5" />}
                            onClick={() => setCancelTarget(inv)}
                          >
                            {isEn ? 'Cancel' : 'Hủy'}
                          </Button>
                        </>
                      )}
                      {inv.status === 'Paid' && (
                        <Button
                          size="sm"
                          variant="secondary"
                          leftIcon={<RotateCcw className="h-3.5 w-3.5" />}
                          onClick={() => {
                            setAdjustTarget(inv);
                            setAdjustAmount(String(inv.paidAmountVnd));
                          }}
                        >
                          {isEn ? 'Refund / Credit' : 'Hoàn / Ghi có'}
                        </Button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}

      {totalPages > 1 && (
        <div className="flex justify-end">
          <Pagination page={safePage} totalPages={totalPages} onPageChange={setPage} />
        </div>
      )}

      {/* Invoice Details Dialog */}
      <Dialog
        open={Boolean(detailTarget)}
        onOpenChange={(open) => !open && setDetailTarget(null)}
        title={isEn ? `Invoice ${detailTarget?.invoiceCode ?? ''}` : `Chi tiết hóa đơn ${detailTarget?.invoiceCode ?? ''}`}
      >
        {detailTarget && (
          <div className="space-y-3 text-ds-xs">
            <div className="grid grid-cols-2 gap-2 rounded-control bg-surface p-3">
              <div>
                <span className="text-fg-secondary">{isEn ? 'Organization' : 'Trung tâm'}</span>
                <p className="font-semibold text-fg">{detailTarget.tenantName ?? '-'}</p>
              </div>
              <div>
                <span className="text-fg-secondary">{isEn ? 'Status' : 'Trạng thái'}</span>
                <p className="font-semibold text-fg">{detailTarget.status}</p>
              </div>
              <div>
                <span className="text-fg-secondary">{isEn ? 'Plan & Cycle' : 'Gói & Chu kỳ'}</span>
                <p className="font-semibold text-fg">
                  {detailTarget.planName} ({detailTarget.billingCycle})
                </p>
              </div>
              <div>
                <span className="text-fg-secondary">{isEn ? 'Amount / Paid' : 'Tổng tiền / Đã thu'}</span>
                <p className="font-semibold text-fg">
                  {formatVnd(detailTarget.amountVnd)} / {formatVnd(detailTarget.paidAmountVnd)}
                </p>
              </div>
              <div>
                <span className="text-fg-secondary">{isEn ? 'Bank Transaction Ref' : 'Mã giao dịch ngân hàng'}</span>
                <p className="font-mono text-fg">{detailTarget.externalTransactionId ?? '-'}</p>
              </div>
              <div>
                <span className="text-fg-secondary">{isEn ? 'Gateway' : 'Kênh thanh toán'}</span>
                <p className="text-fg">{detailTarget.paymentGateway ?? '-'}</p>
              </div>
              <div>
                <span className="text-fg-secondary">{isEn ? 'Created at' : 'Ngày tạo'}</span>
                <p className="text-fg">{formatDateTime(detailTarget.createdAt, i18n.language)}</p>
              </div>
              <div>
                <span className="text-fg-secondary">{isEn ? 'Paid at' : 'Ngày thanh toán'}</span>
                <p className="text-fg">{formatDateTime(detailTarget.paidAt, i18n.language)}</p>
              </div>
            </div>

            {detailTarget.notes && (
              <div className="rounded-control border border-border p-3">
                <span className="text-fg-secondary">{isEn ? 'Reconciliation Notes' : 'Ghi chú đối soát'}</span>
                <p className="mt-1 text-fg whitespace-pre-wrap">{detailTarget.notes}</p>
              </div>
            )}

            <div className="flex justify-end gap-2 pt-2">
              {detailTarget.status === 'Paid' && (
                <>
                  <Button
                    size="sm"
                    variant="secondary"
                    leftIcon={<Download className="h-3.5 w-3.5" />}
                    onClick={() => void downloadReceiptPdf(detailTarget.id, detailTarget.invoiceCode)}
                  >
                    {isEn ? 'Download PDF' : 'Tải biên nhận PDF'}
                  </Button>
                  <Button
                    size="sm"
                    variant="secondary"
                    leftIcon={<ExternalLink className="h-3.5 w-3.5" />}
                    onClick={() => void openReceipt(detailTarget.id)}
                  >
                    {isEn ? 'Printable HTML' : 'Bản in HTML'}
                  </Button>
                </>
              )}
              <Button size="sm" onClick={() => setDetailTarget(null)}>
                {isEn ? 'Close' : 'Đóng'}
              </Button>
            </div>
          </div>
        )}
      </Dialog>

      {/* Manual Confirmation Dialog (Mandatory Bank Ref + Note) */}
      <Dialog
        open={Boolean(confirmTarget)}
        onOpenChange={(open) => !open && setConfirmTarget(null)}
        title={
          isEn
            ? `Manual Confirm - ${confirmTarget?.invoiceCode ?? ''}`
            : `Xác nhận thu thủ công - ${confirmTarget?.invoiceCode ?? ''}`
        }
      >
        {confirmTarget && (
          <form
            onSubmit={(e: FormEvent) => {
              e.preventDefault();
              if (canConfirm) confirmMutation.mutate();
            }}
            className="space-y-4"
          >
            <div className="rounded-control bg-surface p-3 text-ds-xs space-y-1">
              <p className="text-fg">
                <strong>{confirmTarget.tenantName}</strong> · {confirmTarget.planName} ({confirmTarget.billingCycle})
              </p>
              <p className="text-fg-secondary">
                {isEn ? 'Amount to mark paid:' : 'Số tiền xác nhận:'}{' '}
                <strong className="text-fg">{formatVnd(confirmTarget.amountVnd)}</strong>
              </p>
            </div>

            <Input
              label={isEn ? 'Bank transaction reference (required)' : 'Mã giao dịch ngân hàng (bắt buộc)'}
              required
              value={bankTransactionRef}
              onChange={(e) => setBankTransactionRef(e.target.value)}
              placeholder="VD: FT26348123456789"
            />

            <Input
              label={isEn ? 'Reconciliation note (required)' : 'Ghi chú đối soát (bắt buộc)'}
              required
              value={confirmNote}
              onChange={(e) => setConfirmNote(e.target.value)}
              placeholder={
                isEn ? 'E.g. Verified on VCB bank statement 14/12' : 'VD: Đã đối chiếu sao kê VCB ngày 14/12'
              }
            />

            <div className="flex justify-end gap-2 pt-2">
              <Button
                type="button"
                variant="secondary"
                onClick={() => setConfirmTarget(null)}
                disabled={confirmMutation.isPending}
              >
                {isEn ? 'Cancel' : 'Hủy'}
              </Button>
              <Button type="submit" loading={confirmMutation.isPending} disabled={!canConfirm}>
                {isEn ? 'Confirm Paid & Activate Plan' : 'Xác nhận đã thu & Kích hoạt gói'}
              </Button>
            </div>
          </form>
        )}
      </Dialog>

      {/* Create Manual Invoice Dialog */}
      <Dialog open={createManualOpen} onOpenChange={setCreateManualOpen} title={isEn ? 'Create Manual SaaS Invoice' : 'Tạo hóa đơn SaaS thủ công'}>
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createManualMutation.mutate();
          }}
          className="space-y-4"
        >
          <Select
            label={isEn ? 'Organization' : 'Trung tâm'}
            value={manualTenantId}
            onValueChange={setManualTenantId}
            options={(tenantsQuery.data ?? []).map((t) => ({ value: t.id, label: `${t.name} (/t/${t.slug})` }))}
          />
          <div className="grid grid-cols-2 gap-3">
            <Select
              label={isEn ? 'Plan' : 'Gói dịch vụ'}
              value={manualPlanCode}
              onValueChange={setManualPlanCode}
              options={(plansQuery.data ?? []).map((p) => ({ value: p.code, label: p.name }))}
            />
            <Select
              label={isEn ? 'Billing Cycle' : 'Chu kỳ'}
              value={manualCycle}
              onValueChange={setManualCycle}
              options={[
                { value: 'Monthly', label: 'Monthly' },
                { value: 'Yearly', label: 'Yearly' },
              ]}
            />
          </div>
          <Input
            label={isEn ? 'Custom Amount VND (optional, blank = plan price)' : 'Số tiền tùy chỉnh VND (trống = theo giá gói)'}
            type="number"
            min={1000}
            value={manualCustomAmount}
            onChange={(e) => setManualCustomAmount(e.target.value)}
          />
          <Input
            label={isEn ? 'Note (optional)' : 'Ghi chú (tùy chọn)'}
            value={manualNote}
            onChange={(e) => setManualNote(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setCreateManualOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={createManualMutation.isPending} disabled={!manualTenantId}>
              {isEn ? 'Create Invoice' : 'Tạo hóa đơn'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Cancel Pending Invoice Dialog */}
      <Dialog open={Boolean(cancelTarget)} onOpenChange={(v) => !v && setCancelTarget(null)} title={isEn ? `Cancel Invoice — ${cancelTarget?.invoiceCode ?? ''}` : `Hủy hóa đơn — ${cancelTarget?.invoiceCode ?? ''}`}>
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            cancelMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={isEn ? 'Reason for cancellation (required)' : 'Lý do hủy hóa đơn (bắt buộc)'}
            required
            value={cancelReason}
            onChange={(e) => setCancelReason(e.target.value)}
            placeholder={isEn ? 'E.g. Duplicate checkout request' : 'VD: Trung tâm tạo nhầm 2 hóa đơn'}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setCancelTarget(null)}>
              {isEn ? 'Close' : 'Đóng'}
            </Button>
            <Button type="submit" variant="danger" loading={cancelMutation.isPending} disabled={cancelReason.trim().length < 3}>
              {isEn ? 'Confirm Cancel' : 'Xác nhận hủy'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Refund / Credit Note Dialog (Append-Only) */}
      <Dialog open={Boolean(adjustTarget)} onOpenChange={(v) => !v && setAdjustTarget(null)} title={isEn ? `Refund / Credit Note — ${adjustTarget?.invoiceCode ?? ''}` : `Hoàn tiền / Ghi có — ${adjustTarget?.invoiceCode ?? ''}`}>
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            adjustMutation.mutate();
          }}
          className="space-y-4"
        >
          <p className="text-ds-xs text-fg-secondary">
            {isEn
              ? 'Paid invoices are immutable. This records an append-only accounting entry.'
              : 'Hóa đơn đã thu không thể sửa/xóa. Thao tác này ghi nhận bút toán kế toán bổ sung (append-only).'}
          </p>
          <div className="grid grid-cols-2 gap-3">
            <Select
              label={isEn ? 'Adjustment Type' : 'Loại bút toán'}
              value={adjustType}
              onValueChange={(v) => setAdjustType(v as 'Refund' | 'CreditNote')}
              options={[
                { value: 'CreditNote', label: 'Credit Note (Ghi có)' },
                { value: 'Refund', label: 'Refund (Hoàn tiền)' },
              ]}
            />
            <Input
              label={isEn ? 'Amount (VND)' : 'Số tiền (VND)'}
              type="number"
              min={1000}
              required
              value={adjustAmount}
              onChange={(e) => setAdjustAmount(e.target.value)}
            />
          </div>
          <Input
            label={isEn ? 'Bank / Accounting Reference (optional)' : 'Mã tham chiếu kế toán / ngân hàng'}
            value={adjustRef}
            onChange={(e) => setAdjustRef(e.target.value)}
          />
          <Input
            label={isEn ? 'Reason (required)' : 'Lý do hoàn tiền / ghi có (bắt buộc)'}
            required
            value={adjustReason}
            onChange={(e) => setAdjustReason(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setAdjustTarget(null)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={adjustMutation.isPending} disabled={Number(adjustAmount) <= 0 || adjustReason.trim().length < 3}>
              {isEn ? 'Record Entry' : 'Ghi nhận bút toán'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );

  return (
    <Tabs
      defaultValue="invoices"
      items={[
        { value: 'invoices', label: isEn ? 'Invoices' : 'Hóa đơn SaaS', content: invoicesContent },
        { value: 'webhooks', label: isEn ? 'SePay Webhooks' : 'Nhật ký Webhook SePay', content: <PlatformWebhooksTab /> },
        { value: 'dunning', label: isEn ? 'Dunning Queue' : 'Hàng đợi Nhắc nợ', content: <PlatformDunningTab /> },
        { value: 'revenue', label: isEn ? 'Revenue Report' : 'Báo cáo Doanh thu', content: <PlatformRevenueReportTab /> },
      ]}
    />
  );
}
