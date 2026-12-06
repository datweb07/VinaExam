import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Building2, CheckCircle2, Copy, PauseCircle, PlayCircle, Plus, ShieldAlert, Sliders } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  Dialog,
  EmptyState,
  Input,
  Tabs,
  useToast,
} from '../components/ui';
import { api, extractErrorMessage } from '../lib/api';
import type { AuditLogDto, PagedResult } from '../lib/types';

interface PlatformTenantSummary {
  id: string;
  name: string;
  slug: string;
  status: 'Active' | 'Suspended';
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

  const tenantsQuery = useQuery({
    queryKey: ['platform-tenants'],
    queryFn: async () => (await api.get<PlatformTenantSummary[]>('/platform/tenants')).data,
  });

  const auditQuery = useQuery({
    queryKey: ['platform-audit-logs'],
    queryFn: async () =>
      (await api.get<PagedResult<AuditLogDto>>('/platform/audit-logs?page=1&pageSize=50')).data,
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
                <div className="flex items-center gap-2">
                  <h3 className="text-ds-base font-semibold text-fg">{tenant.name}</h3>
                  <Badge tone={tenant.status === 'Active' ? 'success' : 'danger'}>
                    {tenant.status}
                  </Badge>
                </div>
                <p className="text-ds-xs text-fg-secondary font-mono mt-0.5">
                  /t/{tenant.slug} {tenant.contactEmail ? `· ${tenant.contactEmail}` : ''}
                </p>
              </div>
              <div className="flex items-center gap-1.5">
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
                ) : (
                  <Button
                    size="sm"
                    variant="primary"
                    leftIcon={<PlayCircle className="h-3.5 w-3.5" />}
                    disabled={activateMutation.isPending}
                    onClick={() => activateMutation.mutate(tenant.id)}
                  >
                    {isEn ? 'Activate' : 'Mở khóa'}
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
        open={!!limitsTarget}
        onOpenChange={(open) => !open && setLimitsTarget(null)}
        title={isEn ? `Plan Limits — ${limitsTarget?.name ?? ''}` : `Chỉnh giới hạn gói — ${limitsTarget?.name ?? ''}`}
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
