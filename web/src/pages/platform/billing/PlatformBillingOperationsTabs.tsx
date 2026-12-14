import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BellRing, Download, Link2, Search, TrendingUp, Webhook } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  Dialog,
  EmptyState,
  Input,
  Select,
  Skeleton,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import {
  downloadPlatformCsv,
  formatDateTime,
  formatShortDate,
  formatVnd,
  type PlatformSubscriptionInvoiceItem,
} from '../shared/types';

interface WebhookEventItem {
  id: string;
  provider: string;
  externalTransactionId: string;
  transferAmount: number;
  maskedAccountNumber?: string | null;
  content: string;
  gateway?: string | null;
  outcome: string;
  matchedInvoiceId?: string | null;
  matchedInvoiceCode?: string | null;
  message: string;
  receivedAt: string;
  reconciledByEmail?: string | null;
  reconciledAt?: string | null;
}

export function PlatformWebhooksTab() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [outcomeFilter, setOutcomeFilter] = useState('ALL');
  const [search, setSearch] = useState('');
  const [reconcileTarget, setReconcileTarget] = useState<WebhookEventItem | null>(null);
  const [selectedInvoiceId, setSelectedInvoiceId] = useState('');
  const [reason, setReason] = useState('');

  const webhooksQuery = useQuery({
    queryKey: ['platform-webhooks', outcomeFilter, search],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (outcomeFilter !== 'ALL') params.set('outcome', outcomeFilter);
      if (search.trim()) params.set('search', search.trim());
      const qs = params.toString();
      return (await api.get<WebhookEventItem[]>(`/platform-billing/admin/webhooks${qs ? `?${qs}` : ''}`)).data;
    },
  });

  const pendingInvoicesQuery = useQuery({
    queryKey: ['platform-subscription-invoices', 'status=Pending'],
    queryFn: async () =>
      (await api.get<PlatformSubscriptionInvoiceItem[]>('/platform-billing/admin/invoices?status=Pending')).data,
    enabled: Boolean(reconcileTarget),
  });

  const reconcileMutation = useMutation({
    mutationFn: async () => {
      if (!reconcileTarget || !selectedInvoiceId) return;
      await api.post(`/platform-billing/admin/webhooks/${reconcileTarget.id}/reconcile`, {
        invoiceId: selectedInvoiceId,
        reason: reason.trim(),
      });
    },
    onSuccess: () => {
      setReconcileTarget(null);
      setSelectedInvoiceId('');
      setReason('');
      void queryClient.invalidateQueries({ queryKey: ['platform-webhooks'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-subscription-invoices'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      toast({ tone: 'success', title: isEn ? 'Webhook reconciled to invoice.' : 'Đã đối soát giao dịch vào hóa đơn.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  return (
    <div className="space-y-4">
      <Card className="grid gap-3 sm:grid-cols-3">
        <div className="sm:col-span-2">
          <Input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder={isEn ? 'Search transaction ID, transfer content, invoice code...' : 'Tìm mã GD, nội dung chuyển khoản, mã hóa đơn...'}
            leftIcon={<Search className="h-4 w-4" />}
          />
        </div>
        <Select
          value={outcomeFilter}
          onValueChange={setOutcomeFilter}
          options={[
            { value: 'ALL', label: isEn ? 'All outcomes' : 'Mọi kết quả' },
            { value: 'Unmatched', label: 'Unmatched' },
            { value: 'AmountMismatch', label: 'AmountMismatch' },
            { value: 'Matched', label: 'Matched' },
            { value: 'ManuallyReconciled', label: 'ManuallyReconciled' },
            { value: 'Duplicate', label: 'Duplicate' },
            { value: 'Invalid', label: 'Invalid' },
          ]}
        />
      </Card>

      {webhooksQuery.isLoading ? (
        <Skeleton className="h-40 w-full" />
      ) : !webhooksQuery.data?.length ? (
        <EmptyState icon={<Webhook className="h-6 w-6" />} title={isEn ? 'No SePay webhook events recorded' : 'Chưa có sự kiện webhook SePay nào'} />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full min-w-[820px] text-left text-ds-xs">
            <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3">{isEn ? 'Received' : 'Thời điểm'}</th>
                <th className="px-4 py-3">{isEn ? 'Tx ID / Gateway' : 'Mã GD / Kênh'}</th>
                <th className="px-4 py-3">{isEn ? 'Amount' : 'Số tiền'}</th>
                <th className="px-4 py-3">{isEn ? 'Transfer Content' : 'Nội dung CK'}</th>
                <th className="px-4 py-3">{isEn ? 'Outcome' : 'Kết quả'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Action' : 'Thao tác'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {webhooksQuery.data.map((w) => (
                <tr key={w.id} className="hover:bg-surface/60">
                  <td className="px-4 py-2.5 text-fg-secondary whitespace-nowrap">
                    {formatDateTime(w.receivedAt, i18n.language)}
                  </td>
                  <td className="px-4 py-2.5">
                    <div className="font-mono font-semibold text-fg">{w.externalTransactionId}</div>
                    <div className="text-fg-secondary">
                      {w.gateway ?? 'SePay'} {w.maskedAccountNumber ? `· ${w.maskedAccountNumber}` : ''}
                    </div>
                  </td>
                  <td className="px-4 py-2.5 font-medium whitespace-nowrap">{formatVnd(w.transferAmount)}</td>
                  <td className="px-4 py-2.5 max-w-[260px] truncate" title={w.content}>
                    {w.content}
                    {w.matchedInvoiceCode && (
                      <div className="font-mono text-accent">{w.matchedInvoiceCode}</div>
                    )}
                  </td>
                  <td className="px-4 py-2.5 whitespace-nowrap">
                    <Badge
                      tone={
                        w.outcome === 'Matched' || w.outcome === 'ManuallyReconciled'
                          ? 'success'
                          : w.outcome === 'Unmatched' || w.outcome === 'AmountMismatch'
                            ? 'warning'
                            : 'neutral'
                      }
                    >
                      {w.outcome}
                    </Badge>
                  </td>
                  <td className="px-4 py-2.5 text-right whitespace-nowrap">
                    {(w.outcome === 'Unmatched' || w.outcome === 'AmountMismatch') && (
                      <Button
                        size="sm"
                        variant="secondary"
                        leftIcon={<Link2 className="h-3.5 w-3.5" />}
                        onClick={() => setReconcileTarget(w)}
                      >
                        {isEn ? 'Reconcile' : 'Gán hóa đơn'}
                      </Button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}

      <Dialog
        open={Boolean(reconcileTarget)}
        onOpenChange={(v) => !v && setReconcileTarget(null)}
        title={isEn ? 'Manual Webhook Reconciliation' : 'Đối soát thủ công giao dịch webhook'}
      >
        {reconcileTarget && (
          <form
            onSubmit={(e: FormEvent) => {
              e.preventDefault();
              reconcileMutation.mutate();
            }}
            className="space-y-4"
          >
            <div className="rounded-control bg-surface p-3 text-ds-xs space-y-1">
              <p className="font-mono font-semibold text-fg">{reconcileTarget.externalTransactionId}</p>
              <p className="text-fg">{formatVnd(reconcileTarget.transferAmount)} · {reconcileTarget.content}</p>
            </div>
            <Select
              label={isEn ? 'Select Pending Invoice' : 'Chọn hóa đơn đang chờ thanh toán'}
              value={selectedInvoiceId}
              onValueChange={setSelectedInvoiceId}
              options={(pendingInvoicesQuery.data ?? []).map((inv) => ({
                value: inv.id,
                label: `${inv.invoiceCode} — ${inv.tenantName ?? ''} (${formatVnd(inv.amountVnd)})`,
              }))}
            />
            <Input
              label={isEn ? 'Reconciliation reason (required)' : 'Lý do đối soát (bắt buộc)'}
              required
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder={isEn ? 'E.g. Customer typed wrong transfer code' : 'VD: Khách nhập sai mã CK, đã xác minh sao kê'}
            />
            <div className="flex justify-end gap-2">
              <Button type="button" variant="secondary" onClick={() => setReconcileTarget(null)}>
                {isEn ? 'Cancel' : 'Hủy'}
              </Button>
              <Button type="submit" loading={reconcileMutation.isPending} disabled={!selectedInvoiceId || reason.trim().length < 3}>
                {isEn ? 'Confirm Match' : 'Xác nhận đối soát'}
              </Button>
            </div>
          </form>
        )}
      </Dialog>
    </div>
  );
}

interface DunningItem {
  tenantId: string;
  tenantName: string;
  tenantSlug: string;
  status: string;
  planType: string;
  expiryAt?: string | null;
  daysToExpiry: number;
  stage: string;
  remindersSentMask: number;
  lastReminderSentAt?: string | null;
}

export function PlatformDunningTab() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();

  const query = useQuery({
    queryKey: ['platform-dunning'],
    queryFn: async () => (await api.get<DunningItem[]>('/platform-billing/admin/dunning')).data,
  });

  if (query.isLoading) return <Skeleton className="h-40 w-full" />;
  if (!query.data?.length) {
    return (
      <EmptyState
        icon={<BellRing className="h-6 w-6" />}
        title={isEn ? 'No upcoming renewals or overdue accounts' : 'Không có trung tâm sắp hết hạn hoặc quá hạn'}
      />
    );
  }

  return (
    <Card padding="none" className="overflow-x-auto">
      <table className="w-full min-w-[720px] text-left text-ds-xs">
        <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
          <tr>
            <th className="px-4 py-3">{isEn ? 'Organization' : 'Trung tâm'}</th>
            <th className="px-4 py-3">{isEn ? 'Status / Plan' : 'Trạng thái / Gói'}</th>
            <th className="px-4 py-3">{isEn ? 'Expiry' : 'Ngày hết hạn'}</th>
            <th className="px-4 py-3">{isEn ? 'Dunning Stage' : 'Giai đoạn nhắc nợ'}</th>
            <th className="px-4 py-3">{isEn ? 'Last Reminder' : 'Lần nhắc gần nhất'}</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-border">
          {query.data.map((d) => (
            <tr key={d.tenantId} className="hover:bg-surface/60">
              <td className="px-4 py-2.5">
                <Link to={to(`/platform/tenants/${d.tenantId}`)} className="font-semibold text-fg hover:text-accent hover:underline">
                  {d.tenantName}
                </Link>
                <div className="font-mono text-fg-secondary">/t/{d.tenantSlug}</div>
              </td>
              <td className="px-4 py-2.5">
                <Badge tone={d.status === 'Locked' ? 'danger' : 'warning'}>{d.status}</Badge>{' '}
                <Badge tone="neutral">{d.planType}</Badge>
              </td>
              <td className="px-4 py-2.5 whitespace-nowrap">
                {formatShortDate(d.expiryAt, i18n.language)} ({d.daysToExpiry}d)
              </td>
              <td className="px-4 py-2.5">
                <Badge tone={d.daysToExpiry <= 1 ? 'danger' : 'warning'}>{d.stage}</Badge>
              </td>
              <td className="px-4 py-2.5 text-fg-secondary whitespace-nowrap">
                {formatDateTime(d.lastReminderSentAt, i18n.language)}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );
}

interface RevenueReportResponse {
  totalGrossVnd: number;
  totalAdjustmentsVnd: number;
  totalNetVnd: number;
  totalPaidInvoices: number;
  rows: Array<{
    month: string;
    planCode: string;
    planName: string;
    billingCycle: string;
    paidInvoiceCount: number;
    grossCollectedVnd: number;
    refundsAndCreditsVnd: number;
    netRevenueVnd: number;
  }>;
}

export function PlatformRevenueReportTab() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { toast } = useToast();
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [exporting, setExporting] = useState(false);

  const params = new URLSearchParams();
  if (fromDate) params.set('fromUtc', new Date(`${fromDate}T00:00:00Z`).toISOString());
  if (toDate) params.set('toUtc', new Date(`${toDate}T23:59:59Z`).toISOString());
  const qs = params.toString();

  const reportQuery = useQuery({
    queryKey: ['platform-revenue-report', qs],
    queryFn: async () =>
      (await api.get<RevenueReportResponse>(`/platform-billing/admin/revenue-report${qs ? `?${qs}` : ''}`)).data,
  });

  async function handleExport() {
    setExporting(true);
    try {
      await downloadPlatformCsv(
        `/platform-billing/admin/revenue-report/export.csv${qs ? `?${qs}` : ''}`,
        `vinaexam-revenue-${new Date().toISOString().slice(0, 10)}.csv`
      );
      toast({ tone: 'success', title: isEn ? 'Exported revenue CSV.' : 'Đã xuất báo cáo doanh thu CSV.' });
    } catch (err) {
      toast({ tone: 'danger', title: extractErrorMessage(err) });
    } finally {
      setExporting(false);
    }
  }

  const data = reportQuery.data;

  return (
    <div className="space-y-4">
      <Card className="flex flex-wrap items-end justify-between gap-3">
        <div className="flex flex-wrap items-end gap-3">
          <Input type="date" label={isEn ? 'From' : 'Từ ngày'} value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
          <Input type="date" label={isEn ? 'To' : 'Đến ngày'} value={toDate} onChange={(e) => setToDate(e.target.value)} />
        </div>
        <Button size="sm" variant="secondary" leftIcon={<Download className="h-3.5 w-3.5" />} loading={exporting} onClick={() => void handleExport()}>
          {isEn ? 'Export Accounting CSV' : 'Xuất CSV kế toán'}
        </Button>
      </Card>

      {data && (
        <div className="grid gap-3 sm:grid-cols-3">
          <Card>
            <div className="text-ds-xs text-fg-secondary">{isEn ? 'Gross Collected' : 'Tổng doanh thu gộp'}</div>
            <div className="text-ds-lg font-semibold text-fg mt-1">{formatVnd(data.totalGrossVnd)}</div>
          </Card>
          <Card>
            <div className="text-ds-xs text-fg-secondary">{isEn ? 'Refunds & Credit Notes' : 'Hoàn tiền & Ghi có'}</div>
            <div className="text-ds-lg font-semibold text-warning mt-1">{formatVnd(data.totalAdjustmentsVnd)}</div>
          </Card>
          <Card>
            <div className="text-ds-xs text-fg-secondary">{isEn ? 'Net Revenue' : 'Doanh thu ròng'}</div>
            <div className="text-ds-lg font-semibold text-success mt-1">{formatVnd(data.totalNetVnd)}</div>
          </Card>
        </div>
      )}

      {reportQuery.isLoading ? (
        <Skeleton className="h-40 w-full" />
      ) : !data?.rows.length ? (
        <EmptyState icon={<TrendingUp className="h-6 w-6" />} title={isEn ? 'No paid revenue in selected period' : 'Chưa có doanh thu thực thu trong kỳ'} />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full min-w-[680px] text-left text-ds-xs">
            <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3">{isEn ? 'Month' : 'Tháng'}</th>
                <th className="px-4 py-3">{isEn ? 'Plan' : 'Gói'}</th>
                <th className="px-4 py-3">{isEn ? 'Cycle' : 'Chu kỳ'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Invoices' : 'Số HĐ'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Gross' : 'Tổng thu'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Refund/Credit' : 'Hoàn/Ghi có'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Net' : 'Ròng'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {data.rows.map((r, idx) => (
                <tr key={`${r.month}-${r.planCode}-${r.billingCycle}-${idx}`}>
                  <td className="px-4 py-2.5 font-mono">{r.month}</td>
                  <td className="px-4 py-2.5 font-medium">{r.planName}</td>
                  <td className="px-4 py-2.5">{r.billingCycle}</td>
                  <td className="px-4 py-2.5 text-right">{r.paidInvoiceCount}</td>
                  <td className="px-4 py-2.5 text-right">{formatVnd(r.grossCollectedVnd)}</td>
                  <td className="px-4 py-2.5 text-right text-warning">{formatVnd(r.refundsAndCreditsVnd)}</td>
                  <td className="px-4 py-2.5 text-right font-semibold text-fg">{formatVnd(r.netRevenueVnd)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}
    </div>
  );
}
