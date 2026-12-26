import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Activity,
  ArrowLeft,
  Clock,
  Copy,
  Gauge,
  Headphones,
  LockOpen,
  Mail,
  PauseCircle,
  PlayCircle,
  Plus,
  Send,
  ShieldAlert,
  ShieldCheck,
  Sliders,
  Sparkles,
  Tag,
  Trash2,
  UserPlus,
} from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router-dom';
import { Badge, Button, Card, Dialog, EmptyState, Input, Skeleton, Textarea, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { ReasonDialog } from '../../../features/center/ReasonDialog';
import { useAction } from '../../../features/center/shared';
import { api, extractErrorMessage } from '../../../lib/api';
import type { AuditLogDto } from '../../../lib/types';
import {
  formatDateTime,
  formatShortDate,
  formatStorageBytes,
  formatVnd,
  type CatalogPlan,
  type PlatformSubscriptionInvoiceItem,
  type PlatformTenantSummary,
} from '../shared/types';
import {
  ExtendTrialDialog,
  PreventPurgeDialog,
  SuspendTenantDialog,
  TenantLimitsDialog,
  TenantPlanDialog,
} from './TenantActionDialogs';
import { CreateTicketDialog, TenantAdoptionCard } from './TenantAdoptionCard';
import { TenantEntitlementOverridesCard } from './TenantEntitlementOverridesCard';

interface TenantProfileResponse {
  overview: {
    id: string;
    name: string;
    slug: string;
    status: 'Active' | 'Suspended' | 'Locked';
    organizationType?: string | null;
    province?: string | null;
    website?: string | null;
    contactEmail?: string | null;
    contactPhone?: string | null;
    timezone: string;
    defaultLocale: string;
    planType: 'Trial' | 'Standard' | 'Enterprise';
    planCode: string;
    planName: string;
    createdAt: string;
    trialEndsAt?: string | null;
    planExpiresAt?: string | null;
    lockedAt?: string | null;
    lockReason?: string | null;
    estimatedPurgeAt?: string | null;
    preventAutoPurge: boolean;
    allowPlatformSupportAccess?: boolean;
    legalHold?: boolean;
    tags: string[];
    customerSuccessOwner?: string | null;
    primaryAdmins: Array<{
      userId: string;
      fullName: string;
      email: string;
      isActive: boolean;
      lastLoginAt?: string | null;
    }>;
  };
  usage: {
    totalUsers: number;
    maxUsers: number;
    adminCount: number;
    teacherCount: number;
    studentCount: number;
    parentCount: number;
    activeUsers30Days: number;
    totalClasses: number;
    totalExams: number;
    totalAttempts: number;
    storageUsedBytes: number;
    maxStorageBytes: number;
    aiUsage: {
      currentMonth: string;
      requestsUsed: number;
      monthlyLimit: number;
      promptTokens: number;
      completionTokens: number;
    };
    monthlyActivity: Array<{
      month: string;
      examsCount: number;
      attemptsCount: number;
    }>;
  };
  billing: {
    totalPaidVnd: number;
    outstandingBalanceVnd: number;
    pendingInvoicesCount: number;
    invoices: PlatformSubscriptionInvoiceItem[];
  };
  health: {
    score: number;
    tier: 'Healthy' | 'Watch' | 'AtRisk' | string;
    factors: Array<{
      key: string;
      score: number;
      maxScore: number;
      detail: string;
    }>;
  };
  notes: Array<{
    id: string;
    tenantId: string;
    content: string;
    authorEmail: string;
    createdAt: string;
  }>;
  recentAuditLogs: AuditLogDto[];
}

export function PlatformTenantDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { t, i18n } = useTranslation();
  const [emergencyOpen, setEmergencyOpen] = useState(false);
  const emergencyLock = useAction((reason: string) => api.post('/platform/security/emergency-lock-tenant', { tenantId: id, reason }), {
    refresh: [['platform-tenant-profile', id], ['platform-tenants']],
    success: t('center.platform.locked'),
    onDone: () => setEmergencyOpen(false),
  });
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const queryClient = useQueryClient();
  const { toast } = useToast();

  // CRM state
  const [tagsInput, setTagsInput] = useState('');
  const [csOwner, setCsOwner] = useState('');
  const [newNote, setNewNote] = useState('');

  // Dialog states
  const [suspendOpen, setSuspendOpen] = useState(false);
  const [extendOpen, setExtendOpen] = useState(false);
  const [limitsOpen, setLimitsOpen] = useState(false);
  const [planOpen, setPlanOpen] = useState(false);
  const [purgeOpen, setPurgeOpen] = useState(false);
  const [isTicketOpen, setIsTicketOpen] = useState(false);
  const [notifyOpen, setNotifyOpen] = useState(false);
  const [notifySubject, setNotifySubject] = useState('');
  const [notifyMessage, setNotifyMessage] = useState('');
  const [reinviteOpen, setReinviteOpen] = useState(false);
  const [reinviteEmail, setReinviteEmail] = useState('');
  const [reinviteName, setReinviteName] = useState('');
  const [generatedInviteLink, setGeneratedInviteLink] = useState<string | null>(null);
  const [supportOpen, setSupportOpen] = useState(false);
  const [supportReason, setSupportReason] = useState('');
  const [supportTicket, setSupportTicket] = useState('');
  const [supportMinutes, setSupportMinutes] = useState('30');
  const [activeSupportSession, setActiveSupportSession] = useState<{
    session: {
      id: string;
      targetAdminEmail: string;
      ticketCode: string;
      isReadOnly: boolean;
      expiresAt: string;
    };
    accessToken: string;
  } | null>(null);

  const profileQuery = useQuery({
    queryKey: ['platform-tenant-profile', id],
    queryFn: async () => (await api.get<TenantProfileResponse>(`/platform/tenants/${id}`)).data,
    enabled: Boolean(id),
  });

  const plansQuery = useQuery({
    queryKey: ['public-plans'],
    queryFn: async () => (await api.get<CatalogPlan[]>('/plans')).data,
    staleTime: 300_000,
  });

  const data = profileQuery.data;

  useEffect(() => {
    if (data) {
      setTagsInput(data.overview.tags.join(', '));
      setCsOwner(data.overview.customerSuccessOwner ?? '');
    }
  }, [data]);

  function invalidateProfile() {
    void queryClient.invalidateQueries({ queryKey: ['platform-tenant-profile', id] });
    void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
    void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
  }

  const saveCrmMutation = useMutation({
    mutationFn: async () => {
      const tags = tagsInput
        .split(',')
        .map((s) => s.trim())
        .filter(Boolean);
      await api.put(`/platform/tenants/${id}/crm`, {
        tags,
        customerSuccessOwner: csOwner.trim() || null,
      });
    },
    onSuccess: () => {
      invalidateProfile();
      toast({ tone: 'success', title: isEn ? 'CRM metadata saved.' : 'Đã lưu thẻ & người phụ trách CS.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const addNoteMutation = useMutation({
    mutationFn: async () => {
      await api.post(`/platform/tenants/${id}/notes`, { content: newNote.trim() });
    },
    onSuccess: () => {
      setNewNote('');
      invalidateProfile();
      toast({ tone: 'success', title: isEn ? 'Internal note added.' : 'Đã thêm ghi chú nội bộ.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const deleteNoteMutation = useMutation({
    mutationFn: async (noteId: string) => {
      await api.delete(`/platform/tenants/${id}/notes/${noteId}`);
    },
    onSuccess: () => {
      invalidateProfile();
      toast({ tone: 'info', title: isEn ? 'Note removed.' : 'Đã xóa ghi chú.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const notifyMutation = useMutation({
    mutationFn: async () =>
      (await api.post<number>(`/platform/tenants/${id}/notify-admins`, {
        subject: notifySubject.trim(),
        message: notifyMessage.trim(),
      })).data,
    onSuccess: (count) => {
      setNotifyOpen(false);
      setNotifySubject('');
      setNotifyMessage('');
      invalidateProfile();
      toast({
        tone: 'success',
        title: isEn
          ? `Sent in-app bell notification & email to ${count} admin(s).`
          : `Đã gửi thông báo chuông nội bộ & email tới ${count} Admin trung tâm.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const reinviteMutation = useMutation({
    mutationFn: async () =>
      (await api.post<string>(`/platform/tenants/${id}/reinvite-admin`, {
        email: reinviteEmail.trim(),
        fullName: reinviteName.trim() || null,
        publicBaseUrl: window.location.origin,
      })).data,
    onSuccess: (link) => {
      setReinviteOpen(false);
      setReinviteEmail('');
      setReinviteName('');
      setGeneratedInviteLink(link);
      invalidateProfile();
      toast({ tone: 'success', title: isEn ? 'Admin invite generated & emailed.' : 'Đã tạo & gửi thư mời Admin.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const unlockMutation = useMutation({
    mutationFn: async () => {
      await api.post(`/platform/tenants/${id}/unlock`);
    },
    onSuccess: () => {
      invalidateProfile();
      toast({ tone: 'success', title: isEn ? 'Tenant unlocked.' : 'Đã mở khóa trung tâm.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const activateMutation = useMutation({
    mutationFn: async () => {
      await api.post(`/platform/tenants/${id}/activate`);
    },
    onSuccess: () => {
      invalidateProfile();
      toast({ tone: 'success', title: isEn ? 'Tenant reactivated.' : 'Đã kích hoạt lại trung tâm.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const startSupportMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<{
          session: {
            id: string;
            targetAdminEmail: string;
            ticketCode: string;
            isReadOnly: boolean;
            expiresAt: string;
          };
          accessToken: string;
        }>('/platform/security/support-sessions', {
          tenantId: id,
          reason: supportReason.trim(),
          ticketCode: supportTicket.trim(),
          durationMinutes: Number(supportMinutes) || 30,
        })
      ).data,
    onSuccess: (res) => {
      setSupportOpen(false);
      setSupportReason('');
      setSupportTicket('');
      setActiveSupportSession(res);
      invalidateProfile();
      toast({
        tone: 'success',
        title: isEn
          ? 'Read-only support access session started & audited.'
          : 'Đã bắt đầu phiên hỗ trợ truy cập (chỉ đọc) và ghi nhật ký 2 phía.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const revokeSupportMutation = useMutation({
    mutationFn: async (sessionId: string) => {
      await api.post(`/platform/security/support-sessions/${sessionId}/revoke`, {
        reason: 'Ended by SuperAdmin from tenant profile',
      });
    },
    onSuccess: () => {
      setActiveSupportSession(null);
      invalidateProfile();
      toast({ tone: 'info', title: isEn ? 'Support session ended.' : 'Đã thoát phiên hỗ trợ truy cập.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  if (profileQuery.isLoading) {
    return (
      <div className="space-y-4">
        <Skeleton className="h-12 w-72" />
        <div className="grid gap-4 md:grid-cols-3">
          <Skeleton className="h-44 w-full" />
          <Skeleton className="h-44 w-full" />
          <Skeleton className="h-44 w-full" />
        </div>
      </div>
    );
  }

  if (profileQuery.isError || !data) {
    return (
      <Card className="p-6 text-center space-y-3">
        <p className="text-ds-sm text-danger">{extractErrorMessage(profileQuery.error)}</p>
        <Link to={to('/platform/tenants')}>
          <Button variant="secondary" size="sm" leftIcon={<ArrowLeft className="h-4 w-4" />}>
            {isEn ? 'Back to Organizations' : 'Quay lại danh sách trung tâm'}
          </Button>
        </Link>
      </Card>
    );
  }

  const { overview, usage, billing, health, notes, recentAuditLogs } = data;
  const tenantSummaryForDialogs: PlatformTenantSummary = {
    id: overview.id,
    name: overview.name,
    slug: overview.slug,
    status: overview.status,
    contactEmail: overview.contactEmail,
    contactPhone: overview.contactPhone,
    timezone: overview.timezone,
    defaultLocale: overview.defaultLocale,
    maxUsers: usage.maxUsers,
    maxStorageBytes: usage.maxStorageBytes,
    storageUsedBytes: usage.storageUsedBytes,
    userCount: usage.totalUsers,
    examCount: usage.totalExams,
    createdAt: overview.createdAt,
    planType: overview.planType,
    trialEndsAt: overview.trialEndsAt,
    planCode: overview.planCode,
    planName: overview.planName,
    planExpiresAt: overview.planExpiresAt,
    preventAutoPurge: overview.preventAutoPurge,
    lockedAt: overview.lockedAt,
    lockReason: overview.lockReason,
  };

  const userPct = Math.min(100, Math.round((usage.totalUsers / Math.max(1, usage.maxUsers)) * 100));
  const storagePct = Math.min(100, Math.round((usage.storageUsedBytes / Math.max(1, usage.maxStorageBytes)) * 100));
  const maxMonthlyAttempts = Math.max(1, ...usage.monthlyActivity.map((m) => m.attemptsCount + m.examsCount));

  return (
    <div className="space-y-6">
      {/* Header & Quick Actions */}
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div className="space-y-1">
          <Link
            to={to('/platform/tenants')}
            className="inline-flex items-center gap-1 text-ds-xs text-fg-secondary hover:text-accent"
          >
            <ArrowLeft className="h-3.5 w-3.5" aria-hidden="true" />
            {isEn ? 'Organizations' : 'Danh sách trung tâm'}
          </Link>
          <div className="flex flex-wrap items-center gap-2">
            <h1 className="text-ds-xl font-semibold text-fg">{overview.name}</h1>
            <Badge
              tone={
                overview.status === 'Active' ? 'success' : overview.status === 'Locked' ? 'warning' : 'danger'
              }
            >
              {overview.status}
            </Badge>
            <Badge tone="neutral">{overview.planName}</Badge>
            {overview.preventAutoPurge && <Badge tone="info">{isEn ? 'Purge Hold' : 'Giữ dữ liệu'}</Badge>}
            {overview.legalHold && <Badge tone="danger">{isEn ? 'Legal Hold' : 'Giữ pháp lý'}</Badge>}
            {overview.allowPlatformSupportAccess && (
              <Badge tone="info">{isEn ? 'Support Opt-in ON' : 'Đã bật cho phép hỗ trợ'}</Badge>
            )}
          </div>
          <p className="text-ds-xs text-fg-secondary font-mono">
            /t/{overview.slug} · {overview.timezone} · {overview.contactEmail ?? '-'}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button size="sm" variant="secondary" leftIcon={<Sliders className="h-3.5 w-3.5" />} onClick={() => setPlanOpen(true)}>
            {isEn ? 'Plan' : 'Đổi gói'}
          </Button>
          <Button size="sm" variant="secondary" leftIcon={<Gauge className="h-3.5 w-3.5" />} onClick={() => setLimitsOpen(true)}>
            {isEn ? 'Limits' : 'Giới hạn'}
          </Button>
          <Button size="sm" variant="secondary" leftIcon={<Clock className="h-3.5 w-3.5" />} onClick={() => setExtendOpen(true)}>
            {isEn ? 'Extend Trial' : 'Gia hạn Trial'}
          </Button>
          <Button size="sm" variant="secondary" leftIcon={<ShieldCheck className="h-3.5 w-3.5" />} onClick={() => setPurgeOpen(true)}>
            {isEn ? 'Purge Hold' : 'Bảo vệ xóa'}
          </Button>
          <Button size="sm" variant="secondary" leftIcon={<Send className="h-3.5 w-3.5" />} onClick={() => setNotifyOpen(true)}>
            {isEn ? 'Notify Admins' : 'Gửi thông báo'}
          </Button>
          <Button size="sm" variant="secondary" leftIcon={<UserPlus className="h-3.5 w-3.5" />} onClick={() => setReinviteOpen(true)}>
            {isEn ? 'Add / Invite Admin' : 'Thêm / Mời Admin'}
          </Button>
          <Button size="sm" variant="secondary" leftIcon={<Plus className="h-3.5 w-3.5" />} onClick={() => setIsTicketOpen(true)}>
            {t('adoption.createTicket')}
          </Button>
          <Button size="sm" variant="secondary" leftIcon={<Headphones className="h-3.5 w-3.5" />} onClick={() => setSupportOpen(true)}>
            {isEn ? 'Support Access' : 'Hỗ trợ truy cập'}
          </Button>
          {overview.status === 'Active' && (
            <Button size="sm" variant="danger" leftIcon={<ShieldAlert className="h-3.5 w-3.5" />} onClick={() => setEmergencyOpen(true)}>
              {t('center.platform.lock')}
            </Button>
          )}
          {overview.status === 'Active' ? (
            <Button size="sm" variant="danger" leftIcon={<PauseCircle className="h-3.5 w-3.5" />} onClick={() => setSuspendOpen(true)}>
              {isEn ? 'Suspend' : 'Tạm khóa'}
            </Button>
          ) : overview.status === 'Locked' ? (
            <Button size="sm" leftIcon={<LockOpen className="h-3.5 w-3.5" />} loading={unlockMutation.isPending} onClick={() => unlockMutation.mutate()}>
              {isEn ? 'Unlock' : 'Mở khóa'}
            </Button>
          ) : (
            <Button size="sm" leftIcon={<PlayCircle className="h-3.5 w-3.5" />} loading={activateMutation.isPending} onClick={() => activateMutation.mutate()}>
              {isEn ? 'Activate' : 'Kích hoạt lại'}
            </Button>
          )}
        </div>
      </div>

      {activeSupportSession && (
        <div
          role="status"
          aria-live="polite"
          className="rounded-ds-lg border-2 border-warning bg-warning-bg/40 p-4 flex flex-wrap items-center justify-between gap-3"
        >
          <div className="space-y-1 min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <ShieldAlert className="h-4 w-4 text-warning shrink-0" aria-hidden="true" />
              <span className="text-ds-sm font-semibold text-fg">
                {isEn ? 'Active Support Access Session (Audited)' : 'Đang trong phiên Hỗ trợ truy cập (Có ghi nhật ký)'}
              </span>
              <Badge tone={activeSupportSession.session.isReadOnly ? 'info' : 'warning'}>
                {activeSupportSession.session.isReadOnly ? (isEn ? 'Read-Only' : 'Chỉ đọc') : isEn ? 'Elevated' : 'Đã nâng quyền ghi'}
              </Badge>
            </div>
            <p className="text-ds-xs text-fg-secondary">
              {isEn ? 'Target Admin:' : 'Admin mục tiêu:'} <strong>{activeSupportSession.session.targetAdminEmail}</strong> ·{' '}
              {isEn ? 'Ticket:' : 'Mã ticket:'} <code>{activeSupportSession.session.ticketCode}</code> ·{' '}
              {isEn ? 'Expires:' : 'Hết hạn:'} {formatDateTime(activeSupportSession.session.expiresAt, i18n.language)}
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <Button
              size="sm"
              variant="secondary"
              leftIcon={<Copy className="h-3.5 w-3.5" />}
              onClick={() => {
                void navigator.clipboard.writeText(activeSupportSession.accessToken);
                toast({ tone: 'success', title: isEn ? 'Scoped support token copied.' : 'Đã sao chép token hỗ trợ ngắn hạn.' });
              }}
            >
              {isEn ? 'Copy Scoped Token' : 'Sao chép Token'}
            </Button>
            <Button
              size="sm"
              variant="danger"
              loading={revokeSupportMutation.isPending}
              onClick={() => revokeSupportMutation.mutate(activeSupportSession.session.id)}
            >
              {isEn ? 'Exit & Revoke' : 'Thoát phiên hỗ trợ'}
            </Button>
          </div>
        </div>
      )}

      {generatedInviteLink && (
        <Card className="border-success/40 bg-success-bg/30 flex flex-wrap items-center justify-between gap-3">
          <div className="min-w-0">
            <p className="text-ds-xs font-semibold text-fg">{isEn ? 'Generated Admin Invite Link:' : 'Liên kết mời Admin vừa tạo:'}</p>
            <p className="text-ds-xs font-mono text-fg-secondary break-all">{generatedInviteLink}</p>
          </div>
          <Button
            size="sm"
            variant="secondary"
            leftIcon={<Copy className="h-3.5 w-3.5" />}
            onClick={() => {
              void navigator.clipboard.writeText(generatedInviteLink);
              toast({ tone: 'success', title: isEn ? 'Copied.' : 'Đã sao chép.' });
            }}
          >
            {isEn ? 'Copy' : 'Sao chép'}
          </Button>
        </Card>
      )}

      {isTicketOpen && <CreateTicketDialog tenantId={overview.id} onClose={() => setIsTicketOpen(false)} />}

      <TenantAdoptionCard tenantId={overview.id} />

      {/* Row 1: Lifecycle Overview + Transparent Health Score */}
      <div className="grid gap-4 lg:grid-cols-3">
        <Card className="lg:col-span-2 space-y-4">
          <h2 className="text-ds-base font-semibold text-fg">{isEn ? 'Organization & Lifecycle' : 'Thông tin tổ chức & Vòng đời'}</h2>
          <div className="grid gap-3 sm:grid-cols-3 text-ds-xs">
            <div className="rounded-control bg-surface p-3">
              <div className="text-fg-secondary">{isEn ? 'Created' : 'Ngày tạo'}</div>
              <div className="font-semibold text-fg mt-0.5">{formatShortDate(overview.createdAt, i18n.language)}</div>
            </div>
            <div className="rounded-control bg-surface p-3">
              <div className="text-fg-secondary">{isEn ? 'Trial / Plan Expiry' : 'Hết hạn Trial / Gói'}</div>
              <div className="font-semibold text-fg mt-0.5">
                {formatShortDate(overview.planType === 'Trial' ? overview.trialEndsAt : overview.planExpiresAt, i18n.language)}
              </div>
            </div>
            <div className="rounded-control bg-surface p-3">
              <div className="text-fg-secondary">{isEn ? 'Estimated Auto-Purge' : 'Dự kiến tự động xóa'}</div>
              <div className="font-semibold text-fg mt-0.5">
                {overview.estimatedPurgeAt
                  ? formatShortDate(overview.estimatedPurgeAt, i18n.language)
                  : overview.preventAutoPurge
                    ? isEn
                      ? 'Paused (Protected)'
                      : 'Tạm hoãn (Đang bảo vệ)'
                    : '-'}
              </div>
            </div>
          </div>

          <div className="space-y-2">
            <p className="text-ds-xs font-semibold text-fg-secondary">
              {isEn ? 'Primary Center Admins (contact metadata only)' : 'Admin chính của trung tâm (chỉ siêu dữ liệu liên hệ)'}
            </p>
            {overview.primaryAdmins.length === 0 ? (
              <p className="text-ds-xs text-fg-secondary">{isEn ? 'No admin users registered yet.' : 'Chưa có tài khoản Admin nào.'}</p>
            ) : (
              <div className="divide-y divide-border rounded-control border border-border">
                {overview.primaryAdmins.map((admin) => (
                  <div key={admin.userId} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-ds-xs">
                    <div>
                      <span className="font-medium text-fg">{admin.fullName}</span>{' '}
                      <span className="text-fg-secondary font-mono">({admin.email})</span>
                    </div>
                    <div className="flex items-center gap-2 text-fg-secondary">
                      <span>{isEn ? 'Last login:' : 'Đăng nhập cuối:'} {formatShortDate(admin.lastLoginAt, i18n.language)}</span>
                      <Badge tone={admin.isActive ? 'success' : 'danger'}>{admin.isActive ? 'Active' : 'Inactive'}</Badge>
                    </div>
                  </div>
                ))}
              </div>
            )}
          </div>
        </Card>

        {/* Transparent Health Score */}
        <Card className="space-y-4">
          <div className="flex items-center justify-between gap-2">
            <h2 className="text-ds-base font-semibold text-fg flex items-center gap-1.5">
              <Activity className="h-4 w-4 text-accent" aria-hidden="true" />
              {isEn ? 'Tenant Health Score' : 'Điểm sức khỏe'}
            </h2>
            <Badge
              tone={health.tier === 'Healthy' ? 'success' : health.tier === 'Watch' ? 'warning' : 'danger'}
            >
              {health.score}/100 · {health.tier}
            </Badge>
          </div>
          <div className="space-y-3">
            {health.factors.map((f) => {
              const pct = Math.round((f.score / Math.max(1, f.maxScore)) * 100);
              return (
                <div key={f.key} className="space-y-1 text-ds-xs">
                  <div className="flex items-center justify-between">
                    <span className="font-medium text-fg">{f.detail}</span>
                    <span className="font-mono text-fg-secondary">
                      {f.score}/{f.maxScore}
                    </span>
                  </div>
                  <div className="h-1.5 w-full rounded-full bg-surface overflow-hidden">
                    <div
                      className={pct >= 70 ? 'h-full bg-success' : pct >= 40 ? 'h-full bg-warning' : 'h-full bg-danger'}
                      style={{ width: `${pct}%` }}
                    />
                  </div>
                </div>
              );
            })}
          </div>
        </Card>
      </div>

      {/* Row 2: Usage, Quotas, AI & 6-Month Activity Chart */}
      <div className="grid gap-4 lg:grid-cols-2">
        <Card className="space-y-4">
          <h2 className="text-ds-base font-semibold text-fg">{isEn ? 'Usage & Quotas' : 'Mức sử dụng & Hạn mức'}</h2>
          <div className="grid grid-cols-2 sm:grid-cols-4 gap-2 text-ds-xs">
            <div className="rounded-control bg-surface p-2.5">
              <div className="text-fg-secondary">Admins</div>
              <div className="text-ds-base font-semibold text-fg">{usage.adminCount}</div>
            </div>
            <div className="rounded-control bg-surface p-2.5">
              <div className="text-fg-secondary">{isEn ? 'Teachers' : 'Giáo viên'}</div>
              <div className="text-ds-base font-semibold text-fg">{usage.teacherCount}</div>
            </div>
            <div className="rounded-control bg-surface p-2.5">
              <div className="text-fg-secondary">{isEn ? 'Students' : 'Học viên'}</div>
              <div className="text-ds-base font-semibold text-fg">{usage.studentCount}</div>
            </div>
            <div className="rounded-control bg-surface p-2.5">
              <div className="text-fg-secondary">{isEn ? 'Parents' : 'Phụ huynh'}</div>
              <div className="text-ds-base font-semibold text-fg">{usage.parentCount}</div>
            </div>
          </div>

          <div className="space-y-2.5 text-ds-xs">
            <div>
              <div className="flex justify-between mb-1">
                <span className="text-fg-secondary">{isEn ? 'Users quota' : 'Giới hạn người dùng'} ({usage.activeUsers30Days} {isEn ? 'active 30d' : 'hoạt động 30 ngày'})</span>
                <span className="font-semibold text-fg">{usage.totalUsers} / {usage.maxUsers} ({userPct}%)</span>
              </div>
              <div className="h-2 rounded-full bg-surface overflow-hidden">
                <div className="h-full bg-accent-solid" style={{ width: `${userPct}%` }} />
              </div>
            </div>
            <div>
              <div className="flex justify-between mb-1">
                <span className="text-fg-secondary">{isEn ? 'Storage quota' : 'Giới hạn dung lượng'}</span>
                <span className="font-semibold text-fg">
                  {formatStorageBytes(usage.storageUsedBytes)} / {formatStorageBytes(usage.maxStorageBytes)} ({storagePct}%)
                </span>
              </div>
              <div className="h-2 rounded-full bg-surface overflow-hidden">
                <div className="h-full bg-accent-solid" style={{ width: `${storagePct}%` }} />
              </div>
            </div>
            <div className="rounded-control border border-border p-3 flex flex-wrap items-center justify-between gap-2">
              <span className="flex items-center gap-1.5 font-medium text-fg">
                <Sparkles className="h-4 w-4 text-accent" aria-hidden="true" />
                AI ({usage.aiUsage.currentMonth})
              </span>
              <span className="text-fg-secondary">
                <strong className="text-fg">{usage.aiUsage.requestsUsed}</strong> / {usage.aiUsage.monthlyLimit} req ·{' '}
                {(usage.aiUsage.promptTokens + usage.aiUsage.completionTokens).toLocaleString()} tokens
              </span>
            </div>
          </div>
        </Card>

        <Card className="space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="text-ds-base font-semibold text-fg">
              {isEn ? '6-Month Exam & Attempt Volume' : 'Kỳ thi & Bài làm 6 tháng gần nhất'}
            </h2>
            <span className="text-ds-xs text-fg-secondary">
              {usage.totalClasses} {isEn ? 'classes' : 'lớp'} · {usage.totalExams} {isEn ? 'exams' : 'kỳ thi'} · {usage.totalAttempts} {isEn ? 'attempts' : 'bài làm'}
            </span>
          </div>

          <div className="flex items-end gap-2 h-28 pt-2" role="img" aria-label="6-month activity chart">
            {usage.monthlyActivity.map((m) => {
              const pct = Math.max(6, Math.round(((m.examsCount + m.attemptsCount) / maxMonthlyAttempts) * 100));
              return (
                <div key={m.month} className="flex-1 flex flex-col items-center gap-1 h-full justify-end">
                  <div className="w-full max-w-[32px] rounded-t-md bg-accent-solid/80" style={{ height: `${pct}%` }} />
                  <span className="text-[11px] font-mono text-fg-secondary">{m.month.slice(5)}</span>
                </div>
              );
            })}
          </div>

          <table className="w-full text-left text-ds-xs">
            <thead className="border-b border-border text-fg-secondary">
              <tr>
                <th className="py-1">{isEn ? 'Month' : 'Tháng'}</th>
                <th className="py-1 text-right">{isEn ? 'Exams' : 'Kỳ thi'}</th>
                <th className="py-1 text-right">{isEn ? 'Attempts' : 'Bài làm'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {usage.monthlyActivity.map((m) => (
                <tr key={m.month}>
                  <td className="py-1 font-mono">{m.month}</td>
                  <td className="py-1 text-right">{m.examsCount}</td>
                  <td className="py-1 text-right">{m.attemptsCount}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      </div>

      {/* Row 3: SaaS Billing + Internal CRM (Tags, CS Owner, Internal Notes) */}
      <div className="grid gap-4 lg:grid-cols-2">
        <Card className="space-y-3">
          <div className="flex items-center justify-between">
            <h2 className="text-ds-base font-semibold text-fg">{isEn ? 'SaaS Billing History' : 'Lịch sử hóa đơn SaaS'}</h2>
            <div className="text-ds-xs text-fg-secondary">
              {isEn ? 'Paid:' : 'Đã thu:'} <strong className="text-fg">{formatVnd(billing.totalPaidVnd)}</strong>
              {billing.outstandingBalanceVnd > 0 && (
                <> · {isEn ? 'Pending:' : 'Công nợ:'} <strong className="text-warning">{formatVnd(billing.outstandingBalanceVnd)}</strong></>
              )}
            </div>
          </div>
          {billing.invoices.length === 0 ? (
            <EmptyState title={isEn ? 'No SaaS invoices yet' : 'Chưa có hóa đơn SaaS nào'} />
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-ds-xs">
                <thead className="border-b border-border text-fg-secondary">
                  <tr>
                    <th className="py-2">{isEn ? 'Code' : 'Mã CK'}</th>
                    <th className="py-2">{isEn ? 'Plan' : 'Gói'}</th>
                    <th className="py-2 text-right">{isEn ? 'Amount' : 'Số tiền'}</th>
                    <th className="py-2 text-right">{isEn ? 'Status' : 'Trạng thái'}</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border">
                  {billing.invoices.map((inv) => (
                    <tr key={inv.id}>
                      <td className="py-2 font-mono font-medium">{inv.invoiceCode}</td>
                      <td className="py-2">{inv.planName} ({inv.billingCycle})</td>
                      <td className="py-2 text-right">{formatVnd(inv.amountVnd)}</td>
                      <td className="py-2 text-right">
                        <Badge tone={inv.status === 'Paid' ? 'success' : inv.status === 'Pending' ? 'warning' : 'danger'}>
                          {inv.status}
                        </Badge>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </Card>

        <Card className="space-y-4">
          <h2 className="text-ds-base font-semibold text-fg flex items-center gap-1.5">
            <Tag className="h-4 w-4 text-accent" aria-hidden="true" />
            {isEn ? 'Internal CRM & Notes (SuperAdmin Only)' : 'CRM nội bộ & Ghi chú (Chỉ SuperAdmin)'}
          </h2>
          <form
            onSubmit={(e: FormEvent) => {
              e.preventDefault();
              saveCrmMutation.mutate();
            }}
            className="grid gap-3 sm:grid-cols-2"
          >
            <Input
              label={isEn ? 'Tags (comma-separated)' : 'Thẻ phân loại (cách nhau dấu phẩy)'}
              value={tagsInput}
              onChange={(e) => setTagsInput(e.target.value)}
              placeholder="vip, ielts, enterprise"
            />
            <Input
              label={isEn ? 'Customer Success Owner' : 'Người phụ trách (CS)'}
              value={csOwner}
              onChange={(e) => setCsOwner(e.target.value)}
              placeholder="cs@vinaexam.vn"
            />
            <div className="sm:col-span-2 flex justify-end">
              <Button size="sm" type="submit" loading={saveCrmMutation.isPending}>
                {isEn ? 'Save Tags & Owner' : 'Lưu thẻ & CS'}
              </Button>
            </div>
          </form>

          <div className="border-t border-border pt-3 space-y-3">
            <form
              onSubmit={(e: FormEvent) => {
                e.preventDefault();
                if (newNote.trim()) addNoteMutation.mutate();
              }}
              className="flex gap-2"
            >
              <Input
                value={newNote}
                onChange={(e) => setNewNote(e.target.value)}
                placeholder={isEn ? 'Add an internal note...' : 'Thêm ghi chú nội bộ về trung tâm...'}
              />
              <Button type="submit" size="sm" leftIcon={<Plus className="h-3.5 w-3.5" />} loading={addNoteMutation.isPending} disabled={!newNote.trim()}>
                {isEn ? 'Add' : 'Thêm'}
              </Button>
            </form>

            {notes.length === 0 ? (
              <p className="text-ds-xs text-fg-secondary">{isEn ? 'No internal notes yet.' : 'Chưa có ghi chú nội bộ nào.'}</p>
            ) : (
              <div className="space-y-2 max-h-56 overflow-y-auto">
                {notes.map((n) => (
                  <div key={n.id} className="rounded-control bg-surface p-2.5 text-ds-xs flex items-start justify-between gap-2">
                    <div className="space-y-0.5 min-w-0">
                      <p className="text-fg whitespace-pre-wrap">{n.content}</p>
                      <p className="text-[11px] text-fg-secondary">
                        {n.authorEmail} · {formatDateTime(n.createdAt, i18n.language)}
                      </p>
                    </div>
                    <button
                      type="button"
                      aria-label={isEn ? 'Delete note' : 'Xóa ghi chú'}
                      onClick={() => deleteNoteMutation.mutate(n.id)}
                      className="text-fg-secondary hover:text-danger transition-colors shrink-0 p-1"
                    >
                      <Trash2 className="h-3.5 w-3.5" aria-hidden="true" />
                    </button>
                  </div>
                ))}
              </div>
            )}
          </div>
        </Card>
      </div>

      {/* Row 3.5: Per-Tenant Entitlement Overrides */}
      <TenantEntitlementOverridesCard tenantId={overview.id} />

      {/* Row 4: Recent SuperAdmin Audit Logs for this Tenant */}
      <Card className="space-y-3">
        <h2 className="text-ds-base font-semibold text-fg">
          {isEn ? 'Recent Platform Audit Activity' : 'Lịch sử thao tác gần đây trên trung tâm'}
        </h2>
        {recentAuditLogs.length === 0 ? (
          <EmptyState title={isEn ? 'No audit entries yet' : 'Chưa có lịch sử thao tác'} />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[600px] text-left text-ds-xs">
              <thead className="border-b border-border text-fg-secondary">
                <tr>
                  <th className="py-2">{isEn ? 'Time' : 'Thời gian'}</th>
                  <th className="py-2">{isEn ? 'Actor' : 'Người thực hiện'}</th>
                  <th className="py-2">{isEn ? 'Action' : 'Hành động'}</th>
                  <th className="py-2">{isEn ? 'Entity' : 'Đối tượng'}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {recentAuditLogs.map((log) => (
                  <tr key={log.id}>
                    <td className="py-2 text-fg-secondary whitespace-nowrap">{formatDateTime(log.occurredAt, i18n.language)}</td>
                    <td className="py-2">{log.userEmail || 'System'}</td>
                    <td className="py-2"><Badge tone="neutral">{log.action}</Badge></td>
                    <td className="py-2 font-mono">{log.entityName} ({log.entityId.slice(0, 8)})</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      {/* Reused Action Dialogs */}
      <SuspendTenantDialog tenant={suspendOpen ? tenantSummaryForDialogs : null} onClose={() => { setSuspendOpen(false); invalidateProfile(); }} />
      <ExtendTrialDialog tenant={extendOpen ? tenantSummaryForDialogs : null} onClose={() => { setExtendOpen(false); invalidateProfile(); }} />
      <TenantLimitsDialog tenant={limitsOpen ? tenantSummaryForDialogs : null} onClose={() => { setLimitsOpen(false); invalidateProfile(); }} />
      <TenantPlanDialog tenant={planOpen ? tenantSummaryForDialogs : null} catalog={plansQuery.data ?? []} onClose={() => { setPlanOpen(false); invalidateProfile(); }} />
      <PreventPurgeDialog tenant={purgeOpen ? tenantSummaryForDialogs : null} onClose={() => { setPurgeOpen(false); invalidateProfile(); }} />

      {/* Notify Admins Dialog */}
      <Dialog open={notifyOpen} onOpenChange={setNotifyOpen} title={isEn ? `Notify Admins - ${overview.name}` : `Gửi thông báo Admin - ${overview.name}`}>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            notifyMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={isEn ? 'Subject (required)' : 'Tiêu đề (bắt buộc)'}
            required
            value={notifySubject}
            onChange={(e) => setNotifySubject(e.target.value)}
          />
          <Textarea
            label={isEn ? 'Message (required)' : 'Nội dung thông báo (bắt buộc)'}
            required
            rows={4}
            value={notifyMessage}
            onChange={(e) => setNotifyMessage(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setNotifyOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" leftIcon={<Mail className="h-3.5 w-3.5" />} loading={notifyMutation.isPending} disabled={!notifySubject.trim() || !notifyMessage.trim()}>
              {isEn ? 'Send Bell & Email Notice' : 'Gửi chuông & Email thông báo'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Support Access (Impersonation) Dialog (ADR-040) */}
      <Dialog
        open={supportOpen}
        onOpenChange={setSupportOpen}
        title={isEn ? `Support Access - ${overview.name}` : `Hỗ trợ truy cập - ${overview.name}`}
        description={
          isEn
            ? 'Time-boxed, read-only by default, non-refreshable session audited on both Platform and Tenant logs.'
            : 'Phiên giới hạn thời gian (tối đa 30 phút), mặc định chỉ đọc, không refresh được và ghi nhật ký cả 2 phía.'
        }
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            startSupportMutation.mutate();
          }}
          className="space-y-4"
        >
          {!overview.allowPlatformSupportAccess && (
            <div className="rounded-ds-md border border-warning/40 bg-warning-bg/30 p-3 text-ds-xs text-fg">
              {isEn
                ? 'This tenant has NOT enabled "Allow VinaExam Support Access". Starting a session will be blocked (SUPPORT_ACCESS_NOT_ENABLED) until their Center Admin opts in.'
                : 'Trung tâm này CHƯA bật tùy chọn "Cho phép nhân viên VinaExam hỗ trợ". Hệ thống sẽ từ chối (SUPPORT_ACCESS_NOT_ENABLED) cho tới khi Admin trung tâm bật.'}
            </div>
          )}
          <Input
            label={isEn ? 'Support Ticket Code (required)' : 'Mã Ticket hỗ trợ (bắt buộc)'}
            required
            value={supportTicket}
            onChange={(e) => setSupportTicket(e.target.value)}
            placeholder="SUP-2026-0042"
          />
          <Textarea
            label={isEn ? 'Audit Reason (required)' : 'Lý do hỗ trợ (bắt buộc)'}
            required
            rows={3}
            value={supportReason}
            onChange={(e) => setSupportReason(e.target.value)}
            placeholder={isEn ? 'Investigating exam publish error per customer ticket...' : 'Kiểm tra lỗi xuất bản đề thi theo yêu cầu khách hàng...'}
          />
          <Input
            label={isEn ? 'Duration (minutes, 5–30)' : 'Thời lượng tối đa (phút, 5–30)'}
            type="number"
            min={5}
            max={30}
            value={supportMinutes}
            onChange={(e) => setSupportMinutes(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setSupportOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button
              type="submit"
              loading={startSupportMutation.isPending}
              disabled={!supportTicket.trim() || !supportReason.trim()}
            >
              {isEn ? 'Start Read-Only Support Session' : 'Bắt đầu phiên hỗ trợ (Chỉ đọc)'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Add / Invite Center Admin Dialog */}
      <Dialog open={reinviteOpen} onOpenChange={setReinviteOpen} title={isEn ? `Add / Invite Center Admin - ${overview.name}` : `Thêm / Mời Admin trung tâm - ${overview.name}`}>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            reinviteMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={isEn ? 'Admin Email (required)' : 'Email Admin (bắt buộc)'}
            type="email"
            required
            value={reinviteEmail}
            onChange={(e) => setReinviteEmail(e.target.value)}
            placeholder={overview.contactEmail ?? 'admin@center.edu.vn'}
          />
          <Input
            label={isEn ? 'Full Name (optional)' : 'Họ tên (tùy chọn)'}
            value={reinviteName}
            onChange={(e) => setReinviteName(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setReinviteOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={reinviteMutation.isPending} disabled={!reinviteEmail.trim()}>
              {isEn ? 'Generate & Send Invite' : 'Tạo & Gửi lời mời'}
            </Button>
          </div>
        </form>
      </Dialog>
      {emergencyOpen && (
        <ReasonDialog
          isDanger
          title={t('center.platform.lock')}
          description={t('center.platform.lockHint')}
          confirmLabel={t('center.platform.lock')}
          isPending={emergencyLock.isPending}
          onConfirm={(reason) => emergencyLock.mutate(reason)}
          onClose={() => setEmergencyOpen(false)}
        />
      )}
    </div>
  );
}
