import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, CheckCircle2, Copy, CreditCard, Printer, QrCode, RefreshCw, Sparkles } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, EmptyState, useToast } from '../components/ui';
import { api, extractErrorMessage } from '../lib/api';

interface PublicPlanDto {
  id: string;
  code: string;
  name: string;
  planType: 'Trial' | 'Standard' | 'Enterprise';
  monthlyPriceVnd: number;
  yearlyPriceVnd: number;
  monthlyPriceUsd: number;
  yearlyPriceUsd: number;
  trialDays: number;
  maxUsers: number;
  maxStorageBytes: number;
  aiMonthlyRequests: number;
  features: string[];
  isPopular: boolean;
}

interface EntitlementSnapshot {
  tenantStatus: 'Active' | 'Suspended' | 'Locked';
  lockReason?: string | null;
  planCode: string;
  planName: string;
  planType: 'Trial' | 'Standard' | 'Enterprise';
  trialEndsAt?: string | null;
  planExpiresAt?: string | null;
  daysRemaining?: number | null;
  maxUsers: number;
  maxStorageBytes: number;
  aiMonthlyRequests: number;
  features: string[];
}

interface SubscriptionInvoiceDto {
  id: string;
  invoiceCode: string;
  planCode: string;
  planName: string;
  billingCycle: 'Monthly' | 'Yearly';
  amountVnd: number;
  paidAmountVnd: number;
  remainingAmountVnd: number;
  status: 'Pending' | 'PartiallyPaid' | 'Paid' | 'Expired' | 'Cancelled';
  qrImageUrl: string;
  bankCode: string;
  accountNumber: string;
  accountName: string;
  expiresAt: string;
  paidAt?: string | null;
  externalTransactionId?: string | null;
  paymentGateway?: string | null;
  createdAt: string;
}

function formatVnd(amount: number): string {
  return `${new Intl.NumberFormat('vi-VN').format(Math.round(amount))} ₫`;
}

function formatGb(bytes: number): string {
  const gb = bytes / (1024 * 1024 * 1024);
  return gb >= 1 ? `${gb.toFixed(0)} GB` : `${Math.round(bytes / (1024 * 1024))} MB`;
}

export function AdminBillingPage() {
  const { t, i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [billingCycle, setBillingCycle] = useState<'Monthly' | 'Yearly'>('Monthly');
  const [activeInvoiceId, setActiveInvoiceId] = useState<string | null>(null);

  const entitlementsQuery = useQuery({
    queryKey: ['tenant-entitlements-detail'],
    queryFn: async () => (await api.get<EntitlementSnapshot>('/tenants/entitlements')).data,
  });

  const plansQuery = useQuery({
    queryKey: ['public-plans'],
    queryFn: async () => (await api.get<PublicPlanDto[]>('/plans')).data,
  });

  const invoicesQuery = useQuery({
    queryKey: ['tenant-subscription-invoices'],
    queryFn: async () => (await api.get<SubscriptionInvoiceDto[]>('/platform-billing/invoices')).data,
    refetchInterval: (query) => {
      const list = query.state.data;
      const hasPending = list?.some((inv) => inv.status === 'Pending' || inv.status === 'PartiallyPaid');
      return hasPending ? 5000 : false;
    },
  });

  const checkoutMutation = useMutation({
    mutationFn: async (planCode: string) => {
      const { data } = await api.post<SubscriptionInvoiceDto>('/platform-billing/checkout', {
        planCode,
        billingCycle,
      });
      return data;
    },
    onSuccess: (invoice) => {
      setActiveInvoiceId(invoice.id);
      void queryClient.invalidateQueries({ queryKey: ['tenant-subscription-invoices'] });
      toast({
        tone: 'success',
        title: isEn ? `VietQR invoice ${invoice.invoiceCode} created.` : `Đã tạo mã VietQR ${invoice.invoiceCode}.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  async function handleOpenReceipt(invoiceId: string) {
    try {
      const { data: html } = await api.get<string>(`/platform-billing/invoices/${invoiceId}/receipt`, {
        responseType: 'text',
      });
      const win = window.open('', '_blank', 'noopener,noreferrer');
      if (win) {
        win.document.open();
        win.document.write(html);
        win.document.close();
      }
    } catch (err) {
      toast({ tone: 'danger', title: extractErrorMessage(err) });
    }
  }

  const entitlements = entitlementsQuery.data;
  const invoices = invoicesQuery.data ?? [];
  const activeInvoice =
    invoices.find((i) => i.id === activeInvoiceId) ??
    invoices.find((i) => i.status === 'Pending' || i.status === 'PartiallyPaid') ??
    null;

  const paidPlans = (plansQuery.data ?? []).filter((p) => p.monthlyPriceVnd > 0);

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {isEn ? 'Plan & Subscription Billing' : 'Gói dịch vụ & Thanh toán SaaS'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Upgrade or renew your center subscription via VietQR. SePay webhook reconciles and activates your plan automatically.'
              : 'Nâng cấp hoặc gia hạn gói trung tâm qua VietQR. SePay tự động đối soát giao dịch và kích hoạt gói ngay lập tức.'}
          </p>
        </div>
        <Button
          variant="secondary"
          size="sm"
          leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
          onClick={() => {
            void queryClient.invalidateQueries({ queryKey: ['tenant-entitlements'] });
            void queryClient.invalidateQueries({ queryKey: ['tenant-entitlements-detail'] });
            void queryClient.invalidateQueries({ queryKey: ['tenant-subscription-invoices'] });
          }}
        >
          {isEn ? 'Refresh status' : 'Cập nhật trạng thái'}
        </Button>
      </div>

      {/* Current plan overview */}
      {entitlements && (
        <Card className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2.5 flex-wrap">
              <span className="text-ds-base font-semibold text-fg">
                {isEn ? 'Current Plan:' : 'Gói hiện tại:'} {entitlements.planName}
              </span>
              <Badge
                tone={
                  entitlements.tenantStatus === 'Active'
                    ? 'success'
                    : entitlements.tenantStatus === 'Locked'
                      ? 'warning'
                      : 'danger'
                }
              >
                {entitlements.tenantStatus}
              </Badge>
              {typeof entitlements.daysRemaining === 'number' && (
                <Badge tone={entitlements.daysRemaining <= 3 ? 'warning' : 'neutral'}>
                  {isEn
                    ? `${entitlements.daysRemaining} day(s) remaining`
                    : `Còn ${entitlements.daysRemaining} ngày`}
                </Badge>
              )}
            </div>
            {(entitlements.planExpiresAt || entitlements.trialEndsAt) && (
              <span className="text-ds-xs text-fg-secondary">
                {isEn ? 'Valid until:' : 'Hiệu lực đến:'}{' '}
                <strong>
                  {new Date(entitlements.planExpiresAt ?? entitlements.trialEndsAt!).toLocaleDateString()}
                </strong>
              </span>
            )}
          </div>

          <div className="grid gap-3 sm:grid-cols-3 text-ds-xs">
            <div className="rounded-control bg-surface p-3">
              <p className="text-fg-secondary">{isEn ? 'Max Users' : 'Giới hạn người dùng'}</p>
              <p className="mt-1 text-ds-base font-semibold text-fg">{entitlements.maxUsers.toLocaleString()}</p>
            </div>
            <div className="rounded-control bg-surface p-3">
              <p className="text-fg-secondary">{isEn ? 'Storage Quota' : 'Dung lượng lưu trữ'}</p>
              <p className="mt-1 text-ds-base font-semibold text-fg">{formatGb(entitlements.maxStorageBytes)}</p>
            </div>
            <div className="rounded-control bg-surface p-3">
              <p className="text-fg-secondary">{isEn ? 'Monthly AI Quota' : 'Hạn mức AI / tháng'}</p>
              <p className="mt-1 text-ds-base font-semibold text-fg">
                {entitlements.aiMonthlyRequests > 0
                  ? `${entitlements.aiMonthlyRequests} ${isEn ? 'requests' : 'lượt'}`
                  : isEn
                    ? 'Max plan only'
                    : 'Chỉ có ở gói Max'}
              </p>
            </div>
          </div>
        </Card>
      )}

      {/* Active VietQR Checkout */}
      {activeInvoice && (activeInvoice.status === 'Pending' || activeInvoice.status === 'PartiallyPaid') && (
        <Card className="border-primary/40 bg-primary/5 space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <QrCode className="h-5 w-5 text-primary" />
              <h2 className="text-ds-base font-semibold text-fg">
                {isEn ? 'Scan VietQR to complete payment' : 'Quét mã VietQR để hoàn tất thanh toán'}
              </h2>
            </div>
            <Badge tone="warning">
              {isEn ? 'Auto-checking every 5s...' : 'Tự động đối soát mỗi 5 giây...'}
            </Badge>
          </div>

          <div className="grid gap-6 md:grid-cols-[220px_1fr] items-start">
            {/* Intentional pure-white quiet zone so banking apps can scan VietQR reliably in dark mode. */}
            <div className="rounded-card border border-border bg-white p-3 flex items-center justify-center">
              <img
                src={activeInvoice.qrImageUrl}
                alt={`VietQR ${activeInvoice.invoiceCode}`}
                className="h-48 w-48 object-contain"
              />
            </div>

            <div className="space-y-2.5 text-ds-sm">
              <div className="flex flex-wrap justify-between gap-2 border-b border-border pb-2">
                <span className="text-fg-secondary">{isEn ? 'Plan' : 'Gói đăng ký'}</span>
                <span className="font-semibold text-fg">
                  {activeInvoice.planName} ({activeInvoice.billingCycle === 'Yearly' ? (isEn ? 'Yearly' : 'Năm') : (isEn ? 'Monthly' : 'Tháng')})
                </span>
              </div>
              <div className="flex flex-wrap justify-between gap-2 border-b border-border pb-2">
                <span className="text-fg-secondary">{isEn ? 'Amount Due' : 'Số tiền cần chuyển'}</span>
                <span className="font-semibold text-primary text-ds-base">
                  {formatVnd(activeInvoice.remainingAmountVnd)}
                </span>
              </div>
              <div className="flex flex-wrap justify-between gap-2 border-b border-border pb-2">
                <span className="text-fg-secondary">{isEn ? 'Bank / Account' : 'Ngân hàng / Số TK'}</span>
                <span className="font-mono text-fg">
                  {activeInvoice.bankCode} · {activeInvoice.accountNumber} ({activeInvoice.accountName})
                </span>
              </div>
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="text-fg-secondary">{isEn ? 'Transfer Content (exact)' : 'Nội dung chuyển khoản (chính xác)'}</span>
                <div className="flex items-center gap-2">
                  <code className="rounded bg-surface px-2 py-1 font-mono font-semibold text-fg">
                    {activeInvoice.invoiceCode}
                  </code>
                  <Button
                    size="sm"
                    variant="secondary"
                    leftIcon={<Copy className="h-3.5 w-3.5" />}
                    onClick={() => {
                      navigator.clipboard.writeText(activeInvoice.invoiceCode);
                      toast({ tone: 'success', title: isEn ? 'Copied transfer code.' : 'Đã sao chép nội dung CK.' });
                    }}
                  >
                    {isEn ? 'Copy' : 'Sao chép'}
                  </Button>
                </div>
              </div>
            </div>
          </div>
        </Card>
      )}

      {/* Upgrade Plans */}
      <div className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 className="text-ds-lg font-semibold text-fg">
            {isEn ? 'Upgrade or Renew Plan' : 'Chọn gói nâng cấp / gia hạn'}
          </h2>
          <div className="inline-flex rounded-pill border border-border bg-surface p-0.5 text-ds-xs">
            {(['Monthly', 'Yearly'] as const).map((cycle) => (
              <button
                key={cycle}
                type="button"
                onClick={() => setBillingCycle(cycle)}
                className={`rounded-pill px-3 py-1 font-medium transition-colors ${billingCycle === cycle ? 'bg-primary text-primary-fg' : 'text-fg-secondary hover:text-fg'
                  }`}
              >
                {cycle === 'Monthly'
                  ? isEn
                    ? 'Monthly'
                    : 'Theo tháng'
                  : isEn
                    ? 'Yearly (-20%)'
                    : 'Theo năm (-20%)'}
              </button>
            ))}
          </div>
        </div>

        <div className="grid gap-4 md:grid-cols-2">
          {paidPlans.map((plan) => {
            const price = billingCycle === 'Yearly' ? plan.yearlyPriceVnd : plan.monthlyPriceVnd;
            return (
              <Card
                key={plan.id}
                className={`flex flex-col justify-between space-y-4 ${plan.isPopular ? 'border-primary/60' : ''}`}
              >
                <div className="space-y-3">
                  <div className="flex items-center justify-between gap-2">
                    <h3 className="text-ds-lg font-semibold text-fg flex items-center gap-2">
                      {plan.code === 'max' && <Sparkles className="h-4 w-4 text-primary" />}
                      {plan.name}
                    </h3>
                    {plan.isPopular && <Badge tone="success">{isEn ? 'Popular' : 'Phổ biến'}</Badge>}
                  </div>
                  <p className="text-2xl font-bold text-fg">
                    {formatVnd(price)}
                    <span className="text-ds-xs font-normal text-fg-secondary">
                      {' '}
                      / {billingCycle === 'Yearly' ? (isEn ? 'year' : 'năm') : isEn ? 'month' : 'tháng'}
                    </span>
                  </p>
                  <ul className="space-y-1.5 text-ds-xs text-fg-secondary">
                    <li className="flex items-center gap-2">
                      <Check className="h-3.5 w-3.5 text-success shrink-0" />
                      {isEn ? `Up to ${plan.maxUsers.toLocaleString()} users` : `Tối đa ${plan.maxUsers.toLocaleString()} người dùng`}
                    </li>
                    <li className="flex items-center gap-2">
                      <Check className="h-3.5 w-3.5 text-success shrink-0" />
                      {formatGb(plan.maxStorageBytes)} {isEn ? 'storage' : 'lưu trữ'}
                    </li>
                    <li className="flex items-center gap-2">
                      <Check className="h-3.5 w-3.5 text-success shrink-0" />
                      {plan.aiMonthlyRequests > 0
                        ? isEn
                          ? `${plan.aiMonthlyRequests} AI requests / month`
                          : `${plan.aiMonthlyRequests} lượt AI / tháng`
                        : isEn
                          ? 'White-label branding, PDF certificates & SePay tuition webhook'
                          : 'Thương hiệu riêng, chứng chỉ PDF & SePay học phí'}
                    </li>
                  </ul>
                </div>

                <Button
                  leftIcon={<CreditCard className="h-4 w-4" />}
                  loading={checkoutMutation.isPending}
                  onClick={() => checkoutMutation.mutate(plan.code)}
                >
                  {isEn ? `Pay ${plan.name} via VietQR` : `Thanh toán gói ${plan.name} qua VietQR`}
                </Button>
              </Card>
            );
          })}
        </div>
      </div>

      {/* Invoice history */}
      <div className="space-y-3">
        <h2 className="text-ds-lg font-semibold text-fg">
          {isEn ? 'Subscription Invoices & Receipts' : 'Lịch sử hóa đơn & Biên lai'}
        </h2>
        {!invoices.length ? (
          <EmptyState
            icon={<CreditCard className="h-6 w-6" />}
            title={isEn ? 'No subscription invoices yet' : 'Chưa có hóa đơn thanh toán gói nào'}
          />
        ) : (
          <Card padding="none" className="overflow-x-auto">
            <table className="w-full text-left text-ds-sm">
              <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
                <tr>
                  <th className="px-4 py-3">{isEn ? 'Code' : 'Mã hóa đơn'}</th>
                  <th className="px-4 py-3">{isEn ? 'Plan' : 'Gói'}</th>
                  <th className="px-4 py-3">{isEn ? 'Amount' : 'Số tiền'}</th>
                  <th className="px-4 py-3">{isEn ? 'Status' : 'Trạng thái'}</th>
                  <th className="px-4 py-3 text-right">{isEn ? 'Actions' : 'Thao tác'}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {invoices.map((inv) => (
                  <tr key={inv.id} className="hover:bg-surface/60">
                    <td className="px-4 py-2.5 font-mono text-ds-xs font-semibold text-fg">{inv.invoiceCode}</td>
                    <td className="px-4 py-2.5 text-ds-xs">
                      {inv.planName} ({inv.billingCycle})
                    </td>
                    <td className="px-4 py-2.5 text-ds-xs font-medium">{formatVnd(inv.amountVnd)}</td>
                    <td className="px-4 py-2.5">
                      <Badge
                        tone={
                          inv.status === 'Paid'
                            ? 'success'
                            : inv.status === 'Pending' || inv.status === 'PartiallyPaid'
                              ? 'warning'
                              : 'danger'
                        }
                      >
                        {t(`status.${inv.status}`, { defaultValue: inv.status })}
                      </Badge>
                    </td>
                    <td className="px-4 py-2.5 text-right">
                      {inv.status === 'Paid' ? (
                        <Button
                          size="sm"
                          variant="secondary"
                          leftIcon={<Printer className="h-3.5 w-3.5" />}
                          onClick={() => void handleOpenReceipt(inv.id)}
                        >
                          {isEn ? 'Receipt' : 'Biên lai'}
                        </Button>
                      ) : (inv.status === 'Pending' || inv.status === 'PartiallyPaid') ? (
                        <Button
                          size="sm"
                          variant="secondary"
                          leftIcon={<QrCode className="h-3.5 w-3.5" />}
                          onClick={() => setActiveInvoiceId(inv.id)}
                        >
                          {isEn ? 'Show QR' : 'Xem QR'}
                        </Button>
                      ) : (
                        <span className="text-ds-xs text-fg-secondary">-</span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Card>
        )}
      </div>

      {invoices.some((i) => i.status === 'Paid') && (
        <div className="flex items-center gap-2 text-ds-xs text-fg-secondary">
          <CheckCircle2 className="h-4 w-4 text-success shrink-0" />
          <span>
            {isEn
              ? 'Receipts are also emailed automatically via the platform Outbox upon payment confirmation.'
              : 'Biên lai cũng được gửi tự động qua email Outbox ngay khi giao dịch được đối soát thành công.'}
          </span>
        </div>
      )}
    </div>
  );
}
