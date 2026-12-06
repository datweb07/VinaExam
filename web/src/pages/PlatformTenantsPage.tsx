import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Building2, Check, CheckCircle2, Clock, Copy, LockOpen, Mail, PauseCircle, PlayCircle, Plus, ShieldAlert, Sliders, X } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  Dialog,
  EmptyState,
  Input,
  Select,
  Tabs,
  useToast,
} from '../components/ui';
import { api, extractErrorMessage } from '../lib/api';
import type { AuditLogDto, PagedResult } from '../lib/types';

interface PlatformTenantSummary {
  id: string;
  name: string;
  slug: string;
  status: 'Active' | 'Suspended' | 'Locked';
  contactEmail?: string | null;
  contactPhone?: string | null;
  timezone: string;
  defaultLocale: string;
  maxUsers: number;
  maxStorageBytes: number;
  storageUsedBytes: number;
  userCount: number;
  examCount: number;
  createdAt: string;
  planType?: 'Trial' | 'Standard' | 'Enterprise';
  trialEndsAt?: string | null;
}

interface TenantSignupItem {
  id: string;
  referenceCode: string;
  centerName: string;
  organizationType: string;
  expectedStudents: number;
  province: string;
  website?: string | null;
  desiredSlug: string;
  representativeName: string;
  representativeEmail: string;
  representativePhone: string;
  notes?: string | null;
  status: string;
  approvedTenantId?: string | null;
  approvedPlanType?: string | null;
  rejectionReason?: string | null;
  createdAt: string;
  duplicateWarnings: string[];
}

interface CreateTenantResult {
  tenant: PlatformTenantSummary;
  initialAdminInviteLink?: string | null;
}

function formatMb(bytes: number): string {
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function PlatformTenantsPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [createOpen, setCreateOpen] = useState(false);
  const [name, setName] = useState('');
  const [slug, setSlug] = useState('');
  const [contactEmail, setContactEmail] = useState('');
  const [maxUsers, setMaxUsers] = useState('500');
  const [maxStorageMb, setMaxStorageMb] = useState('1024');
  const [initialAdminEmail, setInitialAdminEmail] = useState('');
  const [initialAdminName, setInitialAdminName] = useState('');
  const [lastInviteLink, setLastInviteLink] = useState<string | null>(null);

  const [limitsTarget, setLimitsTarget] = useState<PlatformTenantSummary | null>(null);
  const [editMaxUsers, setEditMaxUsers] = useState('500');
  const [editMaxStorageMb, setEditMaxStorageMb] = useState('1024');

  const [signupStatusFilter, setSignupStatusFilter] = useState('PendingApproval');
  const [approveTarget, setApproveTarget] = useState<TenantSignupItem | null>(null);
  const [approvePlan, setApprovePlan] = useState('Trial');
  const [approveTrialDays, setApproveTrialDays] = useState('7');
  const [approveMaxUsers, setApproveMaxUsers] = useState('200');
  const [rejectTarget, setRejectTarget] = useState<TenantSignupItem | null>(null);
  const [rejectReason, setRejectReason] = useState('');

  const tenantsQuery = useQuery({
    queryKey: ['platform-tenants'],
    queryFn: async () => (await api.get<PlatformTenantSummary[]>('/platform/tenants')).data,
  });

  const signupsQuery = useQuery({
    queryKey: ['platform-signups', signupStatusFilter],
    queryFn: async () => {
      const qs = signupStatusFilter ? `?status=${signupStatusFilter}` : '';
      return (await api.get<{ pendingCount: number; items: TenantSignupItem[] }>(`/platform/signups${qs}`)).data;
    },
  });

  const approveSignupMutation = useMutation({
    mutationFn: async () => {
      if (!approveTarget) return null;
      return (await api.post<{ adminInviteLink: string }>(`/platform/signups/${approveTarget.id}/approve`, {
        planType: approvePlan,
        trialDays: approvePlan === 'Trial' ? Number(approveTrialDays) || 7 : null,
        maxUsers: Number(approveMaxUsers) || 200,
        maxStorageBytes: 1_073_741_824,
        publicBaseUrl: window.location.origin,
      })).data;
    },
    onSuccess: (res) => {
      setApproveTarget(null);
      if (res?.adminInviteLink) setLastInviteLink(res.adminInviteLink);
      void queryClient.invalidateQueries({ queryKey: ['platform-signups'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-pending-signups-count'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({ tone: 'success', title: isEn ? 'Tenant provisioned and invite sent!' : 'Đã duyệt, khởi tạo trung tâm & gửi thư mời!' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const rejectSignupMutation = useMutation({
    mutationFn: async () => {
      if (!rejectTarget) return;
      await api.post(`/platform/signups/${rejectTarget.id}/reject`, {
        reason: rejectReason.trim(),
        publicBaseUrl: window.location.origin,
      });
    },
    onSuccess: () => {
      setRejectTarget(null);
      setRejectReason('');
      void queryClient.invalidateQueries({ queryKey: ['platform-signups'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-pending-signups-count'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({ tone: 'info', title: isEn ? 'Application declined.' : 'Đã từ chối yêu cầu đăng ký.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const resendInviteMutation = useMutation({
    mutationFn: async (id: string) =>
      (await api.post<string>(`/platform/signups/${id}/resend-invite?publicBaseUrl=${encodeURIComponent(window.location.origin)}`)).data,
    onSuccess: (link) => {
      setLastInviteLink(link);
      toast({ tone: 'success', title: isEn ? 'Resent admin invitation.' : 'Đã gửi lại thư mời Admin.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const auditQuery = useQuery({
    queryKey: ['platform-audit-logs'],
    queryFn: async () =>
      (await api.get<PagedResult<AuditLogDto>>('/platform/audit-logs?page=1&pageSize=50')).data,
  });

  const platformInvoicesQuery = useQuery({
    queryKey: ['platform-subscription-invoices'],
    queryFn: async () =>
      (await api.get<Array<{
        id: string;
        tenantName?: string | null;
        tenantSlug?: string | null;
        invoiceCode: string;
        planName: string;
        billingCycle: string;
        amountVnd: number;
        paidAmountVnd: number;
        status: string;
        createdAt: string;
      }>>('/platform-billing/admin/invoices')).data,
  });

  const confirmInvoiceMutation = useMutation({
    mutationFn: async (invoiceId: string) => {
      await api.post(`/platform-billing/admin/invoices/${invoiceId}/confirm`, {
        note: 'Manually reconciled by SuperAdmin',
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-subscription-invoices'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({ tone: 'success', title: isEn ? 'Invoice confirmed & plan activated!' : 'Đã xác nhận thanh toán & kích hoạt gói!' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      const { data } = await api.post<CreateTenantResult>('/platform/tenants', {
        name: name.trim(),
        slug: slug.trim().toLowerCase(),
        contactEmail: contactEmail.trim() || null,
        maxUsers: Number(maxUsers) || 500,
        maxStorageBytes: (Number(maxStorageMb) || 1024) * 1024 * 1024,
        initialAdminEmail: initialAdminEmail.trim() || null,
        initialAdminName: initialAdminName.trim() || null,
        publicBaseUrl: window.location.origin,
      });
      return data;
    },
    onSuccess: (res) => {
      queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      setCreateOpen(false);
      setName('');
      setSlug('');
      setContactEmail('');
      setInitialAdminEmail('');
      setInitialAdminName('');
      if (res.initialAdminInviteLink) {
        setLastInviteLink(res.initialAdminInviteLink);
      }
      toast({ tone: 'success', title: isEn ? 'Organization created successfully.' : 'Đã tạo trung tâm mới thành công.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const suspendMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/platform/tenants/${id}/suspend`, { reason: 'Suspended by SuperAdmin' });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({ tone: 'success', title: isEn ? 'Tenant suspended and sessions revoked.' : 'Đã tạm khóa trung tâm & thu hồi toàn bộ phiên.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const activateMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/platform/tenants/${id}/activate`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({ tone: 'success', title: isEn ? 'Tenant reactivated.' : 'Đã mở khóa trung tâm.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const extendTrialMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/platform/tenants/${id}/extend-trial`, { extraDays: 7 });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({ tone: 'success', title: isEn ? 'Extended trial by 7 days.' : 'Đã gia hạn dùng thử thêm 7 ngày.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const unlockMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/platform/tenants/${id}/unlock`);
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({ tone: 'success', title: isEn ? 'Tenant unlocked.' : 'Đã mở khóa trung tâm.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const updateLimitsMutation = useMutation({
    mutationFn: async () => {
      if (!limitsTarget) return;
      await api.put(`/platform/tenants/${limitsTarget.id}/limits`, {
        maxUsers: Number(editMaxUsers) || 500,
        maxStorageBytes: (Number(editMaxStorageMb) || 1024) * 1024 * 1024,
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      setLimitsTarget(null);
      toast({ tone: 'success', title: isEn ? 'Plan limits updated.' : 'Đã cập nhật giới hạn gói.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  function handleCreate(e: FormEvent) {
    e.preventDefault();
    createMutation.mutate();
  }

  function handleUpdateLimits(e: FormEvent) {
    e.preventDefault();
    updateLimitsMutation.mutate();
  }

  const tenantsTabContent = tenantsQuery.isLoading ? (
    <Card>{isEn ? 'Loading organizations...' : 'Đang tải danh sách trung tâm...'}</Card>
  ) : !tenantsQuery.data?.length ? (
    <EmptyState
      icon={<Building2 className="h-6 w-6" />}
      title={isEn ? 'No organizations yet' : 'Chưa có trung tâm nào'}
    />
  ) : (
    <div className="grid gap-4 md:grid-cols-2">
      {tenantsQuery.data.map((tenant) => {
        const userPct = Math.min(100, Math.round((tenant.userCount / Math.max(1, tenant.maxUsers)) * 100));
        const storagePct = Math.min(
          100,
          Math.round((tenant.storageUsedBytes / Math.max(1, tenant.maxStorageBytes)) * 100)
        );
        return (
          <Card key={tenant.id} className="space-y-4">
            <div className="flex items-start justify-between gap-3">
              <div>
                <div className="flex items-center gap-2 flex-wrap">
                  <h3 className="text-ds-base font-semibold text-fg">{tenant.name}</h3>
                  <Badge
                    tone={
                      tenant.status === 'Active'
                        ? 'success'
                        : tenant.status === 'Locked'
                          ? 'warning'
                          : 'danger'
                    }
                  >
                    {tenant.status}
                  </Badge>
                  {tenant.planType && (
                    <Badge tone={tenant.planType === 'Trial' ? 'warning' : 'neutral'}>
                      {tenant.planType}
                      {tenant.planType === 'Trial' && tenant.trialEndsAt
                        ? ` · ${new Date(tenant.trialEndsAt).toLocaleDateString()}`
                        : ''}
                    </Badge>
                  )}
                </div>
                <p className="text-ds-xs text-fg-secondary font-mono mt-0.5">
                  /t/{tenant.slug} {tenant.contactEmail ? `· ${tenant.contactEmail}` : ''}
                </p>
              </div>
              <div className="flex flex-wrap items-center gap-1.5">
                {(tenant.planType === 'Trial' || tenant.status === 'Locked') && (
                  <Button
                    size="sm"
                    variant="secondary"
                    leftIcon={<Clock className="h-3.5 w-3.5" />}
                    disabled={extendTrialMutation.isPending}
                    onClick={() => extendTrialMutation.mutate(tenant.id)}
                  >
                    {isEn ? '+7d Trial' : '+7 ngày Trial'}
                  </Button>
                )}
                <Button
                  size="sm"
                  variant="secondary"
                  leftIcon={<Sliders className="h-3.5 w-3.5" />}
                  onClick={() => {
                    setLimitsTarget(tenant);
                    setEditMaxUsers(String(tenant.maxUsers));
                    setEditMaxStorageMb(String(Math.round(tenant.maxStorageBytes / (1024 * 1024))));
                  }}
                >
                  {isEn ? 'Limits' : 'Gói'}
                </Button>
                {tenant.status === 'Active' ? (
                  <Button
                    size="sm"
                    variant="danger"
                    leftIcon={<PauseCircle className="h-3.5 w-3.5" />}
                    disabled={suspendMutation.isPending}
                    onClick={() => suspendMutation.mutate(tenant.id)}
                  >
                    {isEn ? 'Suspend' : 'Tạm khóa'}
                  </Button>
                ) : tenant.status === 'Locked' ? (
                  <Button
                    size="sm"
                    variant="primary"
                    leftIcon={<LockOpen className="h-3.5 w-3.5" />}
                    disabled={unlockMutation.isPending}
                    onClick={() => unlockMutation.mutate(tenant.id)}
                  >
                    {isEn ? 'Unlock' : 'Mở khóa'}
                  </Button>
                ) : (
                  <Button
                    size="sm"
                    variant="primary"
                    leftIcon={<PlayCircle className="h-3.5 w-3.5" />}
                    disabled={activateMutation.isPending}
                    onClick={() => activateMutation.mutate(tenant.id)}
                  >
                    {isEn ? 'Activate' : 'Kích hoạt'}
                  </Button>
                )}
              </div>
            </div>

            <div className="grid grid-cols-3 gap-3 text-ds-xs">
              <div className="rounded-control bg-surface p-2.5">
                <p className="text-fg-secondary">{isEn ? 'Users' : 'Người dùng'}</p>
                <p className="text-ds-sm font-semibold text-fg mt-0.5">
                  {tenant.userCount} / {tenant.maxUsers}
                </p>
                <div className="mt-1.5 h-1.5 w-full rounded-full bg-border overflow-hidden">
                  <div className="h-full bg-primary" style={{ width: `${userPct}%` }} />
                </div>
              </div>
              <div className="rounded-control bg-surface p-2.5">
                <p className="text-fg-secondary">{isEn ? 'Exams' : 'Kỳ thi'}</p>
                <p className="text-ds-sm font-semibold text-fg mt-0.5">{tenant.examCount}</p>
              </div>
              <div className="rounded-control bg-surface p-2.5">
                <p className="text-fg-secondary">{isEn ? 'Storage' : 'Dung lượng'}</p>
                <p className="text-ds-sm font-semibold text-fg mt-0.5">
                  {formatMb(tenant.storageUsedBytes)} / {formatMb(tenant.maxStorageBytes)}
                </p>
                <div className="mt-1.5 h-1.5 w-full rounded-full bg-border overflow-hidden">
                  <div className="h-full bg-primary" style={{ width: `${storagePct}%` }} />
                </div>
              </div>
            </div>
          </Card>
        );
      })}
    </div>
  );

  const signupsTabContent = (
    <div className="space-y-4">
      <div className="max-w-xs">
        <Select
          label={isEn ? 'Filter by status' : 'Lọc theo trạng thái'}
          value={signupStatusFilter}
          onValueChange={setSignupStatusFilter}
          options={[
            { value: 'PendingApproval', label: isEn ? 'Pending Approval' : 'Chờ duyệt' },
            { value: 'PendingEmailVerification', label: isEn ? 'Pending Email Verification' : 'Chờ xác thực email' },
            { value: 'Approved', label: isEn ? 'Approved' : 'Đã duyệt' },
            { value: 'Rejected', label: isEn ? 'Rejected' : 'Đã từ chối' },
            { value: 'Expired', label: isEn ? 'Expired' : 'Hết hạn' },
          ]}
        />
      </div>

      {!signupsQuery.data?.items.length ? (
        <EmptyState
          icon={<Building2 className="h-6 w-6" />}
          title={isEn ? 'No signup requests found' : 'Không có yêu cầu đăng ký nào'}
        />
      ) : (
        <div className="space-y-3">
          {signupsQuery.data.items.map((req) => (
            <Card key={req.id} className="space-y-3">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <div className="flex items-center gap-2 flex-wrap">
                    <h3 className="text-ds-base font-semibold text-fg">{req.centerName}</h3>
                    <Badge tone="neutral">{req.referenceCode}</Badge>
                    <Badge
                      tone={
                        req.status === 'Approved'
                          ? 'success'
                          : req.status === 'Rejected' || req.status === 'Expired'
                            ? 'danger'
                            : 'warning'
                      }
                    >
                      {req.status}
                    </Badge>
                  </div>
                  <p className="text-ds-xs text-fg-secondary mt-1">
                    Slug: <span className="font-mono">/t/{req.desiredSlug}</span> · {req.organizationType} ·{' '}
                    {req.expectedStudents} {isEn ? 'students' : 'học viên'} · {req.province}
                  </p>
                  <p className="text-ds-xs text-fg-secondary mt-0.5">
                    {isEn ? 'Representative' : 'Đại diện'}: <strong>{req.representativeName}</strong> ({req.representativeEmail} · {req.representativePhone})
                  </p>
                  {req.notes && <p className="text-ds-xs text-fg mt-1">{req.notes}</p>}
                  {req.rejectionReason && (
                    <p className="text-ds-xs text-danger mt-1">
                      {isEn ? 'Rejection reason' : 'Lý do từ chối'}: {req.rejectionReason}
                    </p>
                  )}
                </div>
                <div className="flex items-center gap-2">
                  {req.status === 'PendingApproval' && (
                    <>
                      <Button
                        size="sm"
                        leftIcon={<Check className="h-3.5 w-3.5" />}
                        onClick={() => {
                          setApproveTarget(req);
                          setApproveMaxUsers(String(Math.max(100, req.expectedStudents)));
                        }}
                      >
                        {isEn ? 'Approve' : 'Duyệt'}
                      </Button>
                      <Button
                        size="sm"
                        variant="danger"
                        leftIcon={<X className="h-3.5 w-3.5" />}
                        onClick={() => setRejectTarget(req)}
                      >
                        {isEn ? 'Reject' : 'Từ chối'}
                      </Button>
                    </>
                  )}
                  {req.status === 'Approved' && (
                    <Button
                      size="sm"
                      variant="secondary"
                      leftIcon={<Mail className="h-3.5 w-3.5" />}
                      loading={resendInviteMutation.isPending}
                      onClick={() => resendInviteMutation.mutate(req.id)}
                    >
                      {isEn ? 'Resend Admin Invite' : 'Gửi lại thư mời'}
                    </Button>
                  )}
                </div>
              </div>

              {req.duplicateWarnings.length > 0 && (
                <div className="rounded-control border border-warning/40 bg-warning-bg/30 p-2.5 text-ds-xs text-warning flex items-start gap-2">
                  <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" />
                  <div>{req.duplicateWarnings.join(' · ')}</div>
                </div>
              )}
            </Card>
          ))}
        </div>
      )}
    </div>
  );

  const billingTabContent = !platformInvoicesQuery.data?.length ? (
    <EmptyState
      icon={<Building2 className="h-6 w-6" />}
      title={isEn ? 'No SaaS subscription invoices yet' : 'Chưa có hóa đơn thanh toán gói SaaS nào'}
    />
  ) : (
    <Card padding="none" className="overflow-x-auto">
      <table className="w-full text-left text-ds-sm">
        <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
          <tr>
            <th className="px-4 py-3">{isEn ? 'Code' : 'Mã CK'}</th>
            <th className="px-4 py-3">{isEn ? 'Organization' : 'Trung tâm'}</th>
            <th className="px-4 py-3">{isEn ? 'Plan' : 'Gói'}</th>
            <th className="px-4 py-3">{isEn ? 'Amount' : 'Số tiền'}</th>
            <th className="px-4 py-3">{isEn ? 'Status' : 'Trạng thái'}</th>
            <th className="px-4 py-3 text-right">{isEn ? 'Actions' : 'Thao tác'}</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-border">
          {platformInvoicesQuery.data.map((inv) => (
            <tr key={inv.id} className="hover:bg-surface/60">
              <td className="px-4 py-2.5 font-mono text-ds-xs font-semibold">{inv.invoiceCode}</td>
              <td className="px-4 py-2.5 text-ds-xs">
                {inv.tenantName ?? '—'} {inv.tenantSlug ? `(/t/${inv.tenantSlug})` : ''}
              </td>
              <td className="px-4 py-2.5 text-ds-xs">
                {inv.planName} ({inv.billingCycle})
              </td>
              <td className="px-4 py-2.5 text-ds-xs font-medium">
                {new Intl.NumberFormat('vi-VN').format(inv.amountVnd)} ₫
              </td>
              <td className="px-4 py-2.5">
                <Badge tone={inv.status === 'Paid' ? 'success' : inv.status === 'Pending' ? 'warning' : 'danger'}>
                  {inv.status}
                </Badge>
              </td>
              <td className="px-4 py-2.5 text-right">
                {(inv.status === 'Pending' || inv.status === 'PartiallyPaid') ? (
                  <Button
                    size="sm"
                    leftIcon={<Check className="h-3.5 w-3.5" />}
                    disabled={confirmInvoiceMutation.isPending}
                    onClick={() => confirmInvoiceMutation.mutate(inv.id)}
                  >
                    {isEn ? 'Confirm Paid' : 'Xác nhận đã thu'}
                  </Button>
                ) : (
                  <span className="text-ds-xs text-fg-secondary">—</span>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );

  const auditTabContent = (
    <Card padding="none" className="overflow-x-auto">
      <table className="w-full text-left text-ds-sm">
        <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
          <tr>
            <th className="px-4 py-3">{isEn ? 'Time' : 'Thời gian'}</th>
            <th className="px-4 py-3">{isEn ? 'Actor' : 'Người thực hiện'}</th>
            <th className="px-4 py-3">{isEn ? 'Action' : 'Hành động'}</th>
            <th className="px-4 py-3">{isEn ? 'Entity' : 'Đối tượng'}</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-border">
          {auditQuery.data?.items.map((log) => (
            <tr key={log.id} className="hover:bg-surface/60">
              <td className="px-4 py-2.5 text-ds-xs text-fg-secondary whitespace-nowrap">
                {new Date(log.occurredAt).toLocaleString()}
              </td>
              <td className="px-4 py-2.5 text-ds-xs">{log.userEmail || 'System'}</td>
              <td className="px-4 py-2.5">
                <Badge tone="neutral">{log.action}</Badge>
              </td>
              <td className="px-4 py-2.5 text-ds-xs font-mono">
                {log.entityName} ({log.entityId.slice(0, 8)})
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {isEn ? 'Platform Tenant Management' : 'Quản lý Trung tâm (SuperAdmin)'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Provision centers, invite initial admins, enforce plan quotas, and inspect platform audit logs.'
              : 'Tạo mới trung tâm, gửi lời mời Admin đầu tiên, tạm khóa/mở khóa và theo dõi nhật ký toàn nền tảng.'}
          </p>
        </div>
        <Button onClick={() => setCreateOpen(true)} leftIcon={<Plus className="h-4 w-4" />}>
          {isEn ? 'New Organization' : 'Tạo trung tâm mới'}
        </Button>
      </div>

      {lastInviteLink && (
        <Card className="border-success/40 bg-success-bg/30 flex flex-wrap items-center justify-between gap-3">
          <div className="space-y-1 min-w-0">
            <p className="text-ds-sm font-semibold text-fg flex items-center gap-2">
              <CheckCircle2 className="h-4 w-4 text-success shrink-0" />
              {isEn ? 'Initial Admin Invite Link (also queued to Outbox email):' : 'Link mời Admin đầu tiên (đã gửi qua Outbox email):'}
            </p>
            <p className="text-ds-xs text-fg-secondary break-all font-mono">{lastInviteLink}</p>
          </div>
          <Button
            variant="secondary"
            size="sm"
            leftIcon={<Copy className="h-3.5 w-3.5" />}
            onClick={() => {
              navigator.clipboard.writeText(lastInviteLink);
              toast({ tone: 'success', title: isEn ? 'Copied invite link.' : 'Đã sao chép link mời.' });
            }}
          >
            {isEn ? 'Copy' : 'Sao chép'}
          </Button>
        </Card>
      )}

      <Tabs
        defaultValue="tenants"
        items={[
          { value: 'tenants', label: isEn ? 'Organizations' : 'Danh sách trung tâm', content: tenantsTabContent },
          {
            value: 'signups',
            label: `${isEn ? 'Signup Requests' : 'Yêu cầu đăng ký'} (${signupsQuery.data?.pendingCount ?? 0})`,
            content: signupsTabContent,
          },
          {
            value: 'billing',
            label: `${isEn ? 'SaaS Billing' : 'Hóa đơn SaaS'} (${platformInvoicesQuery.data?.filter((i) => i.status === 'Pending').length ?? 0})`,
            content: billingTabContent,
          },
          { value: 'audit', label: isEn ? 'Platform Audit Logs' : 'Nhật ký nền tảng', content: auditTabContent },
        ]}
      />

      <Dialog
        open={createOpen}
        onOpenChange={setCreateOpen}
        title={isEn ? 'Create New Organization' : 'Tạo trung tâm mới'}
      >
        <form onSubmit={handleCreate} className="space-y-4">
          <Input
            label={isEn ? 'Organization name' : 'Tên trung tâm'}
            required
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Horizon English Center"
          />
          <Input
            label={isEn ? 'Slug (URL identifier)' : 'Mã định danh (slug)'}
            required
            value={slug}
            onChange={(e) => setSlug(e.target.value.toLowerCase())}
            placeholder="horizon"
          />
          <Input
            label={isEn ? 'Contact email' : 'Email liên hệ'}
            type="email"
            value={contactEmail}
            onChange={(e) => setContactEmail(e.target.value)}
            placeholder="contact@horizon.edu.vn"
          />
          <div className="grid grid-cols-2 gap-3">
            <Input
              label={isEn ? 'Max users' : 'Giới hạn người dùng'}
              type="number"
              min={1}
              value={maxUsers}
              onChange={(e) => setMaxUsers(e.target.value)}
            />
            <Input
              label={isEn ? 'Max storage (MB)' : 'Dung lượng tối đa (MB)'}
              type="number"
              min={10}
              value={maxStorageMb}
              onChange={(e) => setMaxStorageMb(e.target.value)}
            />
          </div>
          <div className="border-t border-border pt-3 space-y-3">
            <p className="text-ds-xs font-medium text-fg-secondary flex items-center gap-1.5">
              <ShieldAlert className="h-3.5 w-3.5" />
              {isEn ? 'Invite first center Admin (optional)' : 'Gửi thư mời Admin đầu tiên (tùy chọn)'}
            </p>
            <Input
              label={isEn ? 'Initial Admin email' : 'Email Admin đầu tiên'}
              type="email"
              value={initialAdminEmail}
              onChange={(e) => setInitialAdminEmail(e.target.value)}
              placeholder="admin@horizon.edu.vn"
            />
            <Input
              label={isEn ? 'Initial Admin name' : 'Họ tên Admin'}
              value={initialAdminName}
              onChange={(e) => setInitialAdminName(e.target.value)}
              placeholder="Nguyễn Văn A"
            />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setCreateOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={createMutation.isPending}>
              {isEn ? 'Create Organization' : 'Tạo trung tâm'}
            </Button>
          </div>
        </form>
      </Dialog>

      <Dialog
        open={!!approveTarget}
        onOpenChange={(open) => !open && setApproveTarget(null)}
        title={isEn ? `Approve - ${approveTarget?.centerName ?? ''}` : `Duyệt trung tâm - ${approveTarget?.centerName ?? ''}`}
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            approveSignupMutation.mutate();
          }}
          className="space-y-4"
        >
          <Select
            label={isEn ? 'Plan' : 'Gói dịch vụ'}
            value={approvePlan}
            onValueChange={setApprovePlan}
            options={[
              { value: 'Trial', label: 'Trial (Dùng thử)' },
              { value: 'Standard', label: 'Standard' },
              { value: 'Enterprise', label: 'Enterprise' },
            ]}
          />
          {approvePlan === 'Trial' && (
            <Input
              label={isEn ? 'Trial days' : 'Số ngày dùng thử'}
              type="number"
              min={1}
              value={approveTrialDays}
              onChange={(e) => setApproveTrialDays(e.target.value)}
            />
          )}
          <Input
            label={isEn ? 'Max users' : 'Giới hạn người dùng'}
            type="number"
            min={1}
            value={approveMaxUsers}
            onChange={(e) => setApproveMaxUsers(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setApproveTarget(null)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={approveSignupMutation.isPending}>
              {isEn ? 'Approve & Provision' : 'Duyệt & Khởi tạo'}
            </Button>
          </div>
        </form>
      </Dialog>

      <Dialog
        open={!!rejectTarget}
        onOpenChange={(open) => !open && setRejectTarget(null)}
        title={isEn ? `Reject - ${rejectTarget?.centerName ?? ''}` : `Từ chối - ${rejectTarget?.centerName ?? ''}`}
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            rejectSignupMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={isEn ? 'Reason (required)' : 'Lý do từ chối (bắt buộc)'}
            required
            value={rejectReason}
            onChange={(e) => setRejectReason(e.target.value)}
            placeholder={isEn ? 'E.g. Incomplete organization details' : 'VD: Thông tin đơn vị chưa đầy đủ'}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setRejectTarget(null)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" variant="danger" loading={rejectSignupMutation.isPending}>
              {isEn ? 'Confirm Reject' : 'Xác nhận từ chối'}
            </Button>
          </div>
        </form>
      </Dialog>

      <Dialog
        open={!!limitsTarget}
        onOpenChange={(open) => !open && setLimitsTarget(null)}
        title={isEn ? `Plan Limits - ${limitsTarget?.name ?? ''}` : `Chỉnh giới hạn gói - ${limitsTarget?.name ?? ''}`}
      >
        <form onSubmit={handleUpdateLimits} className="space-y-4">
          <Input
            label={isEn ? 'Max users' : 'Giới hạn người dùng'}
            type="number"
            min={1}
            required
            value={editMaxUsers}
            onChange={(e) => setEditMaxUsers(e.target.value)}
          />
          <Input
            label={isEn ? 'Max storage (MB)' : 'Dung lượng tối đa (MB)'}
            type="number"
            min={10}
            required
            value={editMaxStorageMb}
            onChange={(e) => setEditMaxStorageMb(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setLimitsTarget(null)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={updateLimitsMutation.isPending}>
              {isEn ? 'Save Limits' : 'Lưu thay đổi'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
