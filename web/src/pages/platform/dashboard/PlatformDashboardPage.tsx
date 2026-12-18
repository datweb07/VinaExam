import { useQuery } from '@tanstack/react-query';
import {
  Activity,
  AlertTriangle,
  ArrowRight,
  Building2,
  CreditCard,
  Database,
  HelpCircle,
  MailWarning,
  RefreshCw,
  TrendingUp,
  UserCheck,
  Users,
} from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Card, EmptyState, Select, Skeleton, Tooltip } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatStorageBytes, formatVnd } from '../shared/types';
import { PlatformTrendChart } from './PlatformTrendChart';

interface PlatformDashboardResponse {
  rangeDays: number;
  generatedAtUtc: string;
  revenue: {
    mrrVnd: number;
    arrVnd: number;
    revenueThisMonthVnd: number;
    revenueLastMonthVnd: number;
    arpaVnd: number;
    pendingInvoicesCount: number;
    pendingInvoicesAmountVnd: number;
    expiredInvoicesCount: number;
  };
  customers: {
    totalTenants: number;
    activePaidTenants: number;
    activeTrialTenants: number;
    lockedTenants: number;
    suspendedTenants: number;
    newTenantsInRange: number;
    expiringTrialsIn7Days: number;
    expiringPaidPlansIn7Days: number;
    purgeQueueCount: number;
    trialToPaidConversionRatePct: number;
    churnRatePct: number;
  };
  signupFunnel: {
    submitted: number;
    emailVerified: number;
    approved: number;
    firstLogin: number;
    firstExamOrClass: number;
  };
  usage: {
    activeTenants30Days: number;
    totalUsers: number;
    examsInRange: number;
    attemptsInRange: number;
    totalStorageUsedBytes: number;
  };
  actionQueue: {
    pendingSignupsCount: number;
    pendingInvoicesCount: number;
    expiringSoonTenantsCount: number;
    purgeQueueCount: number;
    staleWorkersCount: number;
    failedEmailsCount: number;
  };
  monthlyTrends: Array<{
    month: string;
    newTenants: number;
    paidRevenueVnd: number;
  }>;
  atRiskTenants: Array<{
    tenantId: string;
    name: string;
    slug: string;
    status: string;
    planName: string;
    healthScore: number;
    healthTier: string;
    primaryRiskReason: string;
  }>;
}

function MetricCard({
  label,
  value,
  subtext,
  definition,
  tone = 'default',
}: {
  label: string;
  value: string;
  subtext?: string;
  definition: string;
  tone?: 'default' | 'warning' | 'danger' | 'success';
}) {
  const valueClass =
    tone === 'danger'
      ? 'text-danger'
      : tone === 'warning'
        ? 'text-warning'
        : tone === 'success'
          ? 'text-success'
          : 'text-fg';

  return (
    <Card className="space-y-1.5">
      <div className="flex items-center justify-between gap-2">
        <span className="text-ds-xs font-medium text-fg-secondary">{label}</span>
        <Tooltip content={definition}>
          <button
            type="button"
            aria-label={definition}
            className="text-fg-secondary hover:text-fg transition-colors"
          >
            <HelpCircle className="h-3.5 w-3.5" aria-hidden="true" />
          </button>
        </Tooltip>
      </div>
      <div className={`text-ds-xl font-semibold tracking-tight ${valueClass}`}>{value}</div>
      {subtext && <p className="text-ds-xs text-fg-secondary">{subtext}</p>}
    </Card>
  );
}

export function PlatformDashboardPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const [rangeDays, setRangeDays] = useState('30');

  const query = useQuery({
    queryKey: ['platform-dashboard', rangeDays],
    queryFn: async () =>
      (await api.get<PlatformDashboardResponse>(`/platform/dashboard?rangeDays=${rangeDays}`)).data,
    staleTime: 60_000,
  });

  const data = query.data;

  const funnelSteps = data
    ? [
        { key: 'submitted', label: isEn ? 'Signup Submitted' : 'Gửi yêu cầu đăng ký', count: data.signupFunnel.submitted },
        { key: 'verified', label: isEn ? 'Email Verified' : 'Xác thực email', count: data.signupFunnel.emailVerified },
        { key: 'approved', label: isEn ? 'Approved & Provisioned' : 'Được duyệt & khởi tạo', count: data.signupFunnel.approved },
        { key: 'login', label: isEn ? 'First Login' : 'Có đăng nhập đầu tiên', count: data.signupFunnel.firstLogin },
        { key: 'active', label: isEn ? 'First Exam or Class' : 'Tạo kỳ thi / lớp đầu tiên', count: data.signupFunnel.firstExamOrClass },
      ]
    : [];

  const maxTrendRev = Math.max(1, ...(data?.monthlyTrends.map((m) => m.paidRevenueVnd) ?? [1]));

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {isEn ? 'Platform Overview Dashboard' : 'Dashboard Tổng quan Nền tảng'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Live SaaS revenue, customer health, signup funnel, and operational action queue (metadata aggregates only).'
              : 'Theo dõi doanh thu SaaS, tăng trưởng trung tâm, phễu đăng ký và hàng việc cần xử lý từ dữ liệu thật.'}
          </p>
        </div>
        <div className="flex items-center gap-2">
          <div className="w-40">
            <Select
              value={rangeDays}
              onValueChange={setRangeDays}
              options={[
                { value: '7', label: isEn ? 'Last 7 days' : '7 ngày gần nhất' },
                { value: '30', label: isEn ? 'Last 30 days' : '30 ngày gần nhất' },
                { value: '90', label: isEn ? 'Last 90 days' : '90 ngày gần nhất' },
              ]}
            />
          </div>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
            loading={query.isFetching}
            onClick={() => void query.refetch()}
          >
            {isEn ? 'Refresh' : 'Làm mới'}
          </Button>
        </div>
      </div>

      {query.isLoading ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {Array.from({ length: 8 }).map((_, i) => (
            <Skeleton key={i} className="h-28 w-full" />
          ))}
        </div>
      ) : query.isError || !data ? (
        <Card className="p-6 text-center text-ds-sm text-danger">
          {extractErrorMessage(query.error)}
        </Card>
      ) : (
        <>
          {/* Action Queue Strip */}
          <Card className="space-y-3">
            <div className="flex items-center justify-between">
              <h2 className="text-ds-base font-semibold text-fg flex items-center gap-2">
                <AlertTriangle className="h-4 w-4 text-warning" aria-hidden="true" />
                {isEn ? 'Action Queue' : 'Hàng việc cần xử lý'}
              </h2>
              <span className="text-ds-xs text-fg-secondary">
                {isEn ? 'Updated:' : 'Cập nhật:'} {new Date(data.generatedAtUtc).toLocaleTimeString()}
              </span>
            </div>
            <div className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-5">
              <Link
                to={to('/platform/signups')}
                className="rounded-control border border-border bg-surface p-3 hover:border-accent transition-colors flex items-center justify-between gap-2"
              >
                <div>
                  <div className="text-ds-xs text-fg-secondary">{isEn ? 'Pending Signups' : 'Đăng ký chờ duyệt'}</div>
                  <div className="text-ds-lg font-semibold text-fg">{data.actionQueue.pendingSignupsCount}</div>
                </div>
                <UserCheck className="h-4 w-4 text-fg-secondary shrink-0" aria-hidden="true" />
              </Link>
              <Link
                to={to('/platform/billing')}
                className="rounded-control border border-border bg-surface p-3 hover:border-accent transition-colors flex items-center justify-between gap-2"
              >
                <div>
                  <div className="text-ds-xs text-fg-secondary">{isEn ? 'Pending Invoices' : 'Hóa đơn chờ xác nhận'}</div>
                  <div className="text-ds-lg font-semibold text-fg">{data.actionQueue.pendingInvoicesCount}</div>
                </div>
                <CreditCard className="h-4 w-4 text-fg-secondary shrink-0" aria-hidden="true" />
              </Link>
              <Link
                to={to('/platform/tenants')}
                className="rounded-control border border-border bg-surface p-3 hover:border-accent transition-colors flex items-center justify-between gap-2"
              >
                <div>
                  <div className="text-ds-xs text-fg-secondary">{isEn ? 'Expiring ≤ 7d' : 'Sắp hết hạn ≤ 7 ngày'}</div>
                  <div className="text-ds-lg font-semibold text-fg">{data.actionQueue.expiringSoonTenantsCount}</div>
                </div>
                <Building2 className="h-4 w-4 text-fg-secondary shrink-0" aria-hidden="true" />
              </Link>
              <Link
                to={to('/platform/data-queue')}
                className="rounded-control border border-border bg-surface p-3 hover:border-accent transition-colors flex items-center justify-between gap-2"
              >
                <div>
                  <div className="text-ds-xs text-fg-secondary">{isEn ? 'Purge Queue' : 'Sắp xóa dữ liệu'}</div>
                  <div className="text-ds-lg font-semibold text-fg">{data.actionQueue.purgeQueueCount}</div>
                </div>
                <Database className="h-4 w-4 text-fg-secondary shrink-0" aria-hidden="true" />
              </Link>
              <Link
                to={to('/platform/system')}
                className="rounded-control border border-border bg-surface p-3 hover:border-accent transition-colors flex items-center justify-between gap-2"
              >
                <div>
                  <div className="text-ds-xs text-fg-secondary">{isEn ? 'Worker / Email Alerts' : 'Cảnh báo hệ thống / Email'}</div>
                  <div className="text-ds-lg font-semibold text-fg">
                    {data.actionQueue.staleWorkersCount + data.actionQueue.failedEmailsCount}
                  </div>
                </div>
                <MailWarning className="h-4 w-4 text-fg-secondary shrink-0" aria-hidden="true" />
              </Link>
            </div>
          </Card>

          {/* Six-month trends directly below the action queue. */}
          <section className="grid gap-4 lg:grid-cols-2" aria-label={isEn ? 'Platform trends' : 'Xu hướng nền tảng'}>
            <Card>
              <PlatformTrendChart points={data.monthlyTrends} kind="revenue" isEn={isEn} />
            </Card>
            <Card>
              <PlatformTrendChart points={data.monthlyTrends} kind="tenants" isEn={isEn} />
            </Card>
          </section>

          {/* 1. Revenue KPIs */}
          <section className="space-y-3">
            <h2 className="text-ds-base font-semibold text-fg flex items-center gap-2">
              <TrendingUp className="h-4 w-4 text-accent" aria-hidden="true" />
              {isEn ? 'SaaS Revenue' : 'Doanh thu SaaS'}
            </h2>
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <MetricCard
                label="MRR"
                value={formatVnd(data.revenue.mrrVnd)}
                subtext={`ARR: ${formatVnd(data.revenue.arrVnd)}`}
                definition={
                  isEn
                    ? 'Monthly Recurring Revenue from active paid organizations (annual plans normalized by ÷ 12).'
                    : 'Doanh thu định kỳ hàng tháng từ trung tâm trả phí đang Active (gói năm quy đổi ÷ 12).'
                }
              />
              <MetricCard
                label={isEn ? 'Collected This Month' : 'Thực thu tháng này'}
                value={formatVnd(data.revenue.revenueThisMonthVnd)}
                subtext={`${isEn ? 'Last month:' : 'Tháng trước:'} ${formatVnd(data.revenue.revenueLastMonthVnd)}`}
                definition={
                  isEn
                    ? 'Sum of PaidAmountVnd for Paid SaaS subscription invoices in the current UTC calendar month.'
                    : 'Tổng số tiền thực thu từ các hóa đơn SaaS trạng thái Paid trong tháng hiện tại.'
                }
              />
              <MetricCard
                label="ARPA"
                value={formatVnd(data.revenue.arpaVnd)}
                subtext={`${data.customers.activePaidTenants} ${isEn ? 'active paid centers' : 'trung tâm trả phí'}`}
                definition={
                  isEn
                    ? 'Average Revenue Per Active Paid Account = MRR ÷ Active Paid Organizations.'
                    : 'Doanh thu bình quân mỗi trung tâm trả phí = MRR ÷ Số trung tâm trả phí đang Active.'
                }
              />
              <MetricCard
                label={isEn ? 'Pending / Expired Invoices' : 'Hóa đơn chờ / quá hạn'}
                value={`${data.revenue.pendingInvoicesCount} / ${data.revenue.expiredInvoicesCount}`}
                subtext={`${isEn ? 'Pending value:' : 'Giá trị chờ thu:'} ${formatVnd(data.revenue.pendingInvoicesAmountVnd)}`}
                tone={data.revenue.pendingInvoicesCount > 0 ? 'warning' : 'default'}
                definition={
                  isEn
                    ? 'Pending or PartiallyPaid SaaS invoices awaiting confirmation vs Expired invoices.'
                    : 'Số hóa đơn SaaS đang chờ xác nhận thanh toán so với số hóa đơn đã hết hạn.'
                }
              />
            </div>
          </section>

          {/* 2. Customer & Usage KPIs */}
          <section className="space-y-3">
            <h2 className="text-ds-base font-semibold text-fg flex items-center gap-2">
              <Users className="h-4 w-4 text-accent" aria-hidden="true" />
              {isEn ? 'Customers & Platform Usage' : 'Khách hàng & Mức sử dụng'}
            </h2>
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <MetricCard
                label={isEn ? 'Total Organizations' : 'Tổng số trung tâm'}
                value={data.customers.totalTenants.toLocaleString()}
                subtext={`Paid: ${data.customers.activePaidTenants} · Trial: ${data.customers.activeTrialTenants} · Locked: ${data.customers.lockedTenants} · Suspended: ${data.customers.suspendedTenants}`}
                definition={
                  isEn
                    ? 'Total provisioned organizations broken down by current lifecycle status.'
                    : 'Tổng số trung tâm trên nền tảng phân theo trạng thái Active (Trả phí / Trial), Locked và Suspended.'
                }
              />
              <MetricCard
                label={isEn ? 'Trial → Paid Conversion' : 'Chuyển đổi Trial → Trả phí'}
                value={`${data.customers.trialToPaidConversionRatePct}%`}
                subtext={`Churn: ${data.customers.churnRatePct}% · +${data.customers.newTenantsInRange} ${isEn ? `new (${rangeDays}d)` : `mới (${rangeDays} ngày)`}`}
                definition={
                  isEn
                    ? 'Percentage of organizations that converted to a paid plan; Churn = (Locked + Suspended) ÷ Total.'
                    : 'Tỷ lệ trung tâm đã/đang trả phí trên tổng số trung tâm; Churn = (Locked + Suspended) ÷ Tổng.'
                }
              />
              <MetricCard
                label={isEn ? 'Active Tenants (30d)' : 'Trung tâm hoạt động (30 ngày)'}
                value={`${data.usage.activeTenants30Days} / ${data.customers.totalTenants}`}
                subtext={`${data.usage.totalUsers.toLocaleString()} ${isEn ? 'total users' : 'tổng người dùng'}`}
                definition={
                  isEn
                    ? 'Organizations with at least one user login recorded during the last 30 days.'
                    : 'Số trung tâm có ít nhất 1 lượt đăng nhập người dùng trong 30 ngày gần nhất.'
                }
              />
              <MetricCard
                label={isEn ? `Exams / Attempts (${rangeDays}d)` : `Kỳ thi / Bài làm (${rangeDays} ngày)`}
                value={`${data.usage.examsInRange.toLocaleString()} / ${data.usage.attemptsInRange.toLocaleString()}`}
                subtext={`${isEn ? 'Total storage:' : 'Tổng dung lượng:'} ${formatStorageBytes(data.usage.totalStorageUsedBytes)}`}
                definition={
                  isEn
                    ? 'Aggregate count of exams created and exam attempts started across all tenants in the selected window.'
                    : 'Tổng số kỳ thi được tạo và lượt làm bài bắt đầu trên toàn nền tảng trong khoảng thời gian đã chọn.'
                }
              />
            </div>
          </section>

          {/* 3. Signup Funnel + 6-Month Revenue/Growth Chart */}
          <div className="grid gap-4 lg:grid-cols-2">
            <Card className="space-y-4">
              <div>
                <h2 className="text-ds-base font-semibold text-fg">
                  {isEn ? `Signup Funnel (${rangeDays}d)` : `Phễu đăng ký trung tâm (${rangeDays} ngày)`}
                </h2>
                <p className="text-ds-xs text-fg-secondary">
                  {isEn
                    ? 'Real conversion from signup submission to first exam or class creation.'
                    : 'Tỷ lệ chuyển đổi thực tế từ lúc gửi đăng ký đến khi tạo kỳ thi hoặc lớp đầu tiên.'}
                </p>
              </div>
              {data.signupFunnel.submitted === 0 ? (
                <EmptyState
                  title={isEn ? 'No signup requests in this period' : 'Chưa có yêu cầu đăng ký trong kỳ này'}
                />
              ) : (
                <div className="space-y-2.5">
                  {funnelSteps.map((step) => {
                    const pct = Math.round((step.count / Math.max(1, data.signupFunnel.submitted)) * 100);
                    return (
                      <div key={step.key} className="space-y-1">
                        <div className="flex items-center justify-between text-ds-xs">
                          <span className="font-medium text-fg">{step.label}</span>
                          <span className="text-fg-secondary">
                            <strong className="text-fg">{step.count}</strong> ({pct}%)
                          </span>
                        </div>
                        <div className="h-2 w-full rounded-full bg-surface overflow-hidden">
                          <div className="h-full bg-accent-solid transition-all" style={{ width: `${pct}%` }} />
                        </div>
                      </div>
                    );
                  })}
                </div>
              )}
            </Card>

            <Card className="space-y-4">
              <div>
                <h2 className="text-ds-base font-semibold text-fg">
                  {isEn ? '6-Month Growth & Collected Revenue' : 'Tăng trưởng & Doanh thu 6 tháng gần nhất'}
                </h2>
                <p className="text-ds-xs text-fg-secondary">
                  {isEn
                    ? 'Visual trend with accessible data table below.'
                    : 'Xu hướng thực tế kèm bảng số liệu chi tiết.'}
                </p>
              </div>

              {/* Lightweight Accessible Bar Chart */}
              <div className="flex items-end gap-2 h-32 pt-2" role="img" aria-label={isEn ? '6-month revenue bar chart' : 'Biểu đồ doanh thu 6 tháng'}>
                {data.monthlyTrends.map((point) => {
                  const heightPct = Math.max(6, Math.round((point.paidRevenueVnd / maxTrendRev) * 100));
                  return (
                    <div key={point.month} className="flex-1 flex flex-col items-center gap-1.5 h-full justify-end">
                      <Tooltip content={`${point.month}: ${formatVnd(point.paidRevenueVnd)} · +${point.newTenants} tenants`}>
                        <div
                          className="w-full max-w-[36px] rounded-t-md bg-accent-solid/85 hover:bg-accent-solid transition-colors"
                          style={{ height: `${heightPct}%` }}
                        />
                      </Tooltip>
                      <span className="text-[11px] font-mono text-fg-secondary">{point.month.slice(5)}</span>
                    </div>
                  );
                })}
              </div>

              <div className="overflow-x-auto">
                <table className="w-full text-left text-ds-xs">
                  <thead className="border-b border-border text-fg-secondary">
                    <tr>
                      <th className="py-1.5">{isEn ? 'Month' : 'Tháng'}</th>
                      <th className="py-1.5 text-right">{isEn ? 'New Tenants' : 'Trung tâm mới'}</th>
                      <th className="py-1.5 text-right">{isEn ? 'Paid Revenue' : 'Doanh thu thực thu'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {data.monthlyTrends.map((m) => (
                      <tr key={m.month}>
                        <td className="py-1.5 font-mono">{m.month}</td>
                        <td className="py-1.5 text-right">{m.newTenants}</td>
                        <td className="py-1.5 text-right font-medium">{formatVnd(m.paidRevenueVnd)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </Card>
          </div>

          {/* 4. At-Risk Tenants Watchlist */}
          <Card className="space-y-3">
            <div className="flex items-center justify-between gap-2">
              <div>
                <h2 className="text-ds-base font-semibold text-fg flex items-center gap-2">
                  <Activity className="h-4 w-4 text-warning" aria-hidden="true" />
                  {isEn ? 'At-Risk Organizations (Health Score < 60)' : 'Trung tâm có nguy cơ rời bỏ (Điểm sức khỏe < 60)'}
                </h2>
                <p className="text-ds-xs text-fg-secondary">
                  {isEn
                    ? 'Ranked by transparent 4-factor health score (logins, exams, user adoption, billing standing).'
                    : 'Xếp hạng theo điểm sức khỏe minh bạch 4 yếu tố (đăng nhập, kỳ thi, kích hoạt user, thanh toán).'}
                </p>
              </div>
              <Link to={to('/platform/tenants')}>
                <Button size="sm" variant="secondary" rightIcon={<ArrowRight className="h-3.5 w-3.5" />}>
                  {isEn ? 'All Organizations' : 'Xem tất cả'}
                </Button>
              </Link>
            </div>

            {data.atRiskTenants.length === 0 ? (
              <EmptyState
                title={isEn ? 'All organizations are healthy' : 'Tất cả trung tâm đang hoạt động ổn định'}
              />
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full min-w-[640px] text-left text-ds-sm">
                  <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
                    <tr>
                      <th className="px-3 py-2.5">{isEn ? 'Organization' : 'Trung tâm'}</th>
                      <th className="px-3 py-2.5">{isEn ? 'Plan / Status' : 'Gói / Trạng thái'}</th>
                      <th className="px-3 py-2.5">{isEn ? 'Health Score' : 'Điểm sức khỏe'}</th>
                      <th className="px-3 py-2.5">{isEn ? 'Primary Signal' : 'Tín hiệu rủi ro chính'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {data.atRiskTenants.map((item) => (
                      <tr key={item.tenantId} className="hover:bg-surface/60">
                        <td className="px-3 py-2.5">
                          <Link
                            to={to(`/platform/tenants/${item.tenantId}`)}
                            className="font-semibold text-fg hover:text-accent hover:underline"
                          >
                            {item.name}
                          </Link>
                          <div className="text-ds-xs text-fg-secondary font-mono">/t/{item.slug}</div>
                        </td>
                        <td className="px-3 py-2.5 text-ds-xs whitespace-nowrap">
                          <Badge tone="neutral">{item.planName}</Badge>{' '}
                          <Badge tone={item.status === 'Active' ? 'success' : item.status === 'Locked' ? 'warning' : 'danger'}>
                            {item.status}
                          </Badge>
                        </td>
                        <td className="px-3 py-2.5 whitespace-nowrap">
                          <Badge tone={item.healthScore < 45 ? 'danger' : 'warning'}>
                            {item.healthScore}/100 ({item.healthTier})
                          </Badge>
                        </td>
                        <td className="px-3 py-2.5 text-ds-xs text-fg-secondary">{item.primaryRiskReason}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>
        </>
      )}
    </div>
  );
}
