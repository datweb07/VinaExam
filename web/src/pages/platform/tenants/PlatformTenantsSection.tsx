import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Building2,
  Clock,
  Copy,
  Download,
  ExternalLink,
  Gauge,
  LockOpen,
  MoreHorizontal,
  PauseCircle,
  PlayCircle,
  Search,
  Send,
  ShieldCheck,
  Sliders,
  Tag,
  UserPlus,
  UserSearch,
} from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  Checkbox,
  Dialog,
  DropdownMenu,
  EmptyState,
  IconButton,
  Input,
  Pagination,
  Select,
  Skeleton,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import {
  computeScheduledPurgeDate,
  downloadPlatformCsv,
  formatShortDate,
  formatStorageBytes,
  type CatalogPlan,
  type PlatformTenantSummary,
} from '../shared/types';
import {
  ExtendTrialDialog,
  PreventPurgeDialog,
  SuspendTenantDialog,
  TenantLimitsDialog,
  TenantPlanDialog,
} from './TenantActionDialogs';
import {
  BulkExtendTrialDialog,
  BulkNotifyDialog,
  BulkTagDialog,
  CrossTenantEmailLookupDialog,
} from './PlatformTenantBulkAndLookupDialogs';

const PAGE_SIZE = 15;

export function PlatformTenantsSection() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const queryClient = useQueryClient();
  const { toast } = useToast();
  const [searchParams] = useSearchParams();

  const [search, setSearch] = useState(searchParams.get('q') ?? '');
  const [statusFilter, setStatusFilter] = useState('ALL');
  const [planFilter, setPlanFilter] = useState('ALL');
  const [expiringSoon, setExpiringSoon] = useState(false);
  const [nearLimit, setNearLimit] = useState(false);
  const [sortBy, setSortBy] = useState('createdAt');
  const [sortDesc, setSortDesc] = useState(true);
  const [page, setPage] = useState(1);
  const [exporting, setExporting] = useState(false);

  const [suspendTarget, setSuspendTarget] = useState<PlatformTenantSummary | null>(null);
  const [extendTarget, setExtendTarget] = useState<PlatformTenantSummary | null>(null);
  const [limitsTarget, setLimitsTarget] = useState<PlatformTenantSummary | null>(null);
  const [planTarget, setPlanTarget] = useState<PlatformTenantSummary | null>(null);
  const [purgeTarget, setPurgeTarget] = useState<PlatformTenantSummary | null>(null);

  // Multi-select bulk actions + cross-tenant email lookup
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [bulkExtendOpen, setBulkExtendOpen] = useState(false);
  const [bulkTagOpen, setBulkTagOpen] = useState(false);
  const [bulkNotifyOpen, setBulkNotifyOpen] = useState(false);
  const [emailLookupOpen, setEmailLookupOpen] = useState(false);
  const [inviteAdminOpen, setInviteAdminOpen] = useState(false);
  const [inviteTenantId, setInviteTenantId] = useState('');
  const [inviteEmail, setInviteEmail] = useState('');
  const [inviteFullName, setInviteFullName] = useState('');
  const [generatedInviteLink, setGeneratedInviteLink] = useState<string | null>(null);

  useEffect(() => {
    const q = searchParams.get('q');
    if (q !== null) {
      setSearch(q);
      setPage(1);
    }
  }, [searchParams]);

  const queryParams = useMemo(() => {
    const params = new URLSearchParams();
    if (search.trim()) params.set('search', search.trim());
    if (statusFilter !== 'ALL') params.set('status', statusFilter);
    if (planFilter !== 'ALL') params.set('planCode', planFilter);
    if (expiringSoon) params.set('expiringSoon', 'true');
    if (nearLimit) params.set('nearLimit', 'true');
    if (sortBy) params.set('sortBy', sortBy);
    if (sortDesc) params.set('sortDesc', 'true');
    return params.toString();
  }, [expiringSoon, nearLimit, planFilter, search, sortBy, sortDesc, statusFilter]);

  const tenantsQuery = useQuery({
    queryKey: ['platform-tenants', queryParams],
    queryFn: async () =>
      (await api.get<PlatformTenantSummary[]>(`/platform/tenants${queryParams ? `?${queryParams}` : ''}`)).data,
  });

  const plansQuery = useQuery({
    queryKey: ['public-plans'],
    queryFn: async () => (await api.get<CatalogPlan[]>('/plans')).data,
    staleTime: 300_000,
  });

  const activateMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/platform/tenants/${id}/activate`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      toast({ tone: 'success', title: isEn ? 'Tenant reactivated.' : 'Đã kích hoạt lại trung tâm.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const unlockMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/platform/tenants/${id}/unlock`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      toast({ tone: 'success', title: isEn ? 'Tenant unlocked.' : 'Đã mở khóa trung tâm.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const inviteAdminMutation = useMutation({
    mutationFn: async () =>
      (
        await api.post<string>(`/platform/tenants/${inviteTenantId}/reinvite-admin`, {
          email: inviteEmail.trim(),
          fullName: inviteFullName.trim() || null,
          publicBaseUrl: window.location.origin,
        })
      ).data,
    onSuccess: (link) => {
      setGeneratedInviteLink(link);
      setInviteEmail('');
      setInviteFullName('');
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({
        tone: 'success',
        title: isEn ? 'Center Admin invitation created & emailed.' : 'Đã tạo & gửi thư mời Admin trung tâm.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  async function handleExportCsv() {
    setExporting(true);
    try {
      await downloadPlatformCsv(
        `/platform/tenants/export.csv${queryParams ? `?${queryParams}` : ''}`,
        `vinaexam-tenants-${new Date().toISOString().slice(0, 10)}.csv`
      );
      toast({ tone: 'success', title: isEn ? 'Exported tenants CSV.' : 'Đã xuất danh sách trung tâm (CSV).' });
    } catch (err) {
      toast({ tone: 'danger', title: extractErrorMessage(err) });
    } finally {
      setExporting(false);
    }
  }

  const allRows = tenantsQuery.data ?? [];
  const totalPages = Math.max(1, Math.ceil(allRows.length / PAGE_SIZE));
  const safePage = Math.min(page, totalPages);
  const pageRows = allRows.slice((safePage - 1) * PAGE_SIZE, safePage * PAGE_SIZE);

  return (
    <div className="space-y-4">
      {/* Filter Toolbar */}
      <Card className="space-y-3">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
          <div className="lg:col-span-2">
            <Input
              value={search}
              onChange={(e) => {
                setSearch(e.target.value);
                setPage(1);
              }}
              placeholder={isEn ? 'Search name, slug, contact email...' : 'Tìm theo tên, slug, email liên hệ...'}
              leftIcon={<Search className="h-4 w-4" />}
              aria-label={isEn ? 'Search organizations' : 'Tìm kiếm trung tâm'}
            />
          </div>
          <Select
            value={statusFilter}
            onValueChange={(v) => {
              setStatusFilter(v);
              setPage(1);
            }}
            options={[
              { value: 'ALL', label: isEn ? 'All statuses' : 'Mọi trạng thái' },
              { value: 'Active', label: 'Active' },
              { value: 'Locked', label: 'Locked' },
              { value: 'Suspended', label: 'Suspended' },
            ]}
          />
          <Select
            value={planFilter}
            onValueChange={(v) => {
              setPlanFilter(v);
              setPage(1);
            }}
            options={[
              { value: 'ALL', label: isEn ? 'All plans' : 'Mọi gói dịch vụ' },
              ...(plansQuery.data ?? []).map((p) => ({ value: p.code, label: p.name })),
            ]}
          />
          <Select
            value={`${sortBy}:${sortDesc ? 'desc' : 'asc'}`}
            onValueChange={(v) => {
              const [field, dir] = v.split(':');
              setSortBy(field);
              setSortDesc(dir === 'desc');
              setPage(1);
            }}
            options={[
              { value: 'createdAt:desc', label: isEn ? 'Newest created' : 'Mới tạo nhất' },
              { value: 'createdAt:asc', label: isEn ? 'Oldest created' : 'Tạo lâu nhất' },
              { value: 'name:asc', label: isEn ? 'Name A → Z' : 'Tên A → Z' },
              { value: 'users:desc', label: isEn ? 'Most users' : 'Nhiều người dùng nhất' },
              { value: 'storage:desc', label: isEn ? 'Most storage' : 'Dung lượng cao nhất' },
              { value: 'expiresAt:asc', label: isEn ? 'Expiring soonest' : 'Sắp hết hạn nhất' },
              { value: 'lastActivityAt:desc', label: isEn ? 'Recent activity' : 'Hoạt động gần nhất' },
            ]}
          />
        </div>

        <div className="flex flex-wrap items-center justify-between gap-3 pt-1">
          <div className="flex flex-wrap items-center gap-4">
            <Checkbox
              checked={expiringSoon}
              onCheckedChange={(v) => {
                setExpiringSoon(Boolean(v));
                setPage(1);
              }}
              label={isEn ? 'Expiring within 7 days' : 'Sắp hết hạn (≤ 7 ngày)'}
            />
            <Checkbox
              checked={nearLimit}
              onCheckedChange={(v) => {
                setNearLimit(Boolean(v));
                setPage(1);
              }}
              label={isEn ? 'Near quota limit (≥ 80%)' : 'Gần đầy giới hạn (≥ 80%)'}
            />
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <span className="text-ds-xs text-fg-secondary">
              {isEn ? `${allRows.length} organization(s)` : `${allRows.length} trung tâm`}
            </span>
            <Button
              size="sm"
              variant="secondary"
              leftIcon={<UserPlus className="h-3.5 w-3.5" />}
              onClick={() => {
                setInviteTenantId(allRows[0]?.id ?? '');
                setGeneratedInviteLink(null);
                setInviteAdminOpen(true);
              }}
              disabled={allRows.length === 0}
            >
              {isEn ? 'Add Center Admin' : 'Thêm Admin trung tâm'}
            </Button>
            <Button
              size="sm"
              variant="secondary"
              leftIcon={<UserSearch className="h-3.5 w-3.5" />}
              onClick={() => setEmailLookupOpen(true)}
            >
              {isEn ? 'Email Lookup' : 'Tra cứu Email'}
            </Button>
            <Button
              size="sm"
              variant="secondary"
              leftIcon={<Download className="h-3.5 w-3.5" />}
              loading={exporting}
              onClick={() => void handleExportCsv()}
            >
              {isEn ? 'Export CSV' : 'Xuất CSV'}
            </Button>
          </div>
        </div>

        {selectedIds.length > 0 && (
          <div className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-accent/40 bg-accent-bg/40 px-3 py-2 text-ds-xs">
            <span className="font-semibold text-fg">
              {isEn ? `${selectedIds.length} organization(s) selected` : `Đã chọn ${selectedIds.length} trung tâm`}
            </span>
            <div className="flex flex-wrap items-center gap-1.5">
              <Button size="sm" variant="secondary" leftIcon={<Clock className="h-3.5 w-3.5" />} onClick={() => setBulkExtendOpen(true)}>
                {isEn ? 'Extend Trial' : 'Gia hạn Trial'}
              </Button>
              <Button size="sm" variant="secondary" leftIcon={<Tag className="h-3.5 w-3.5" />} onClick={() => setBulkTagOpen(true)}>
                {isEn ? 'Add Tag' : 'Gắn thẻ'}
              </Button>
              <Button size="sm" variant="secondary" leftIcon={<Send className="h-3.5 w-3.5" />} onClick={() => setBulkNotifyOpen(true)}>
                {isEn ? 'Notify Admins' : 'Gửi thông báo'}
              </Button>
              <Button size="sm" variant="secondary" onClick={() => setSelectedIds([])}>
                {isEn ? 'Clear' : 'Bỏ chọn'}
              </Button>
            </div>
          </div>
        )}
      </Card>

      {/* Table */}
      {tenantsQuery.isLoading ? (
        <div className="space-y-2">
          {Array.from({ length: 5 }).map((_, i) => (
            <Skeleton key={i} className="h-14 w-full" />
          ))}
        </div>
      ) : tenantsQuery.isError ? (
        <Card className="p-6 text-center text-ds-sm text-danger">
          {extractErrorMessage(tenantsQuery.error)}
        </Card>
      ) : pageRows.length === 0 ? (
        <EmptyState
          icon={<Building2 className="h-6 w-6" />}
          title={isEn ? 'No matching organizations' : 'Không tìm thấy trung tâm phù hợp'}
        />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full min-w-[920px] text-left text-ds-sm">
            <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
              <tr>
                <th className="px-3 py-3 w-10">
                  <Checkbox
                    checked={pageRows.length > 0 && pageRows.every((r) => selectedIds.includes(r.id))}
                    onCheckedChange={(checked) => {
                      if (checked) {
                        setSelectedIds((prev) => Array.from(new Set([...prev, ...pageRows.map((r) => r.id)])));
                      } else {
                        const pageSet = new Set(pageRows.map((r) => r.id));
                        setSelectedIds((prev) => prev.filter((id) => !pageSet.has(id)));
                      }
                    }}
                    aria-label={isEn ? 'Select all on page' : 'Chọn tất cả trên trang'}
                  />
                </th>
                <th className="px-4 py-3">{isEn ? 'Organization' : 'Trung tâm'}</th>
                <th className="px-4 py-3">{isEn ? 'Plan' : 'Gói'}</th>
                <th className="px-4 py-3">{isEn ? 'Status' : 'Trạng thái'}</th>
                <th className="px-4 py-3">{isEn ? 'Expiry / Purge' : 'Hết hạn / Purge'}</th>
                <th className="px-4 py-3">{isEn ? 'Users' : 'Người dùng'}</th>
                <th className="px-4 py-3">{isEn ? 'Storage' : 'Dung lượng'}</th>
                <th className="px-4 py-3">{isEn ? 'Created' : 'Ngày tạo'}</th>
                <th className="px-4 py-3">{isEn ? 'Last Activity' : 'Hoạt động cuối'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Actions' : 'Thao tác'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {pageRows.map((tenant) => {
                const userPct = Math.min(100, Math.round((tenant.userCount / Math.max(1, tenant.maxUsers)) * 100));
                const storagePct = Math.min(
                  100,
                  Math.round((tenant.storageUsedBytes / Math.max(1, tenant.maxStorageBytes)) * 100)
                );
                const expiryIso = tenant.planType === 'Trial' ? tenant.trialEndsAt : tenant.planExpiresAt;
                const purgeDate = tenant.status === 'Locked' ? computeScheduledPurgeDate(tenant.lockedAt, 30) : null;

                return (
                  <tr key={tenant.id} className="hover:bg-surface/60">
                    <td className="px-3 py-3">
                      <Checkbox
                        checked={selectedIds.includes(tenant.id)}
                        onCheckedChange={(checked) => {
                          setSelectedIds((prev) =>
                            checked ? Array.from(new Set([...prev, tenant.id])) : prev.filter((id) => id !== tenant.id)
                          );
                        }}
                        aria-label={isEn ? `Select ${tenant.name}` : `Chọn ${tenant.name}`}
                      />
                    </td>
                    <td className="px-4 py-3">
                      <div className="min-w-0">
                        <Link
                          to={to(`/platform/tenants/${tenant.id}`)}
                          className="font-semibold text-fg hover:text-accent hover:underline inline-flex items-center gap-1"
                        >
                          <span className="truncate max-w-[200px]">{tenant.name}</span>
                          <ExternalLink className="h-3 w-3 shrink-0 opacity-60" aria-hidden="true" />
                        </Link>
                        <div className="text-ds-xs text-fg-secondary font-mono truncate max-w-[220px]">
                          /t/{tenant.slug}
                        </div>
                        {tenant.tags && tenant.tags.length > 0 && (
                          <div className="mt-1 flex flex-wrap gap-1">
                            {tenant.tags.slice(0, 3).map((tag) => (
                              <Badge key={tag} tone="neutral">#{tag}</Badge>
                            ))}
                          </div>
                        )}
                      </div>
                    </td>
                    <td className="px-4 py-3 whitespace-nowrap">
                      <Badge tone={tenant.planCode === 'free' || tenant.planType === 'Trial' ? 'warning' : 'neutral'}>
                        {tenant.planName ?? tenant.planType}
                      </Badge>
                    </td>
                    <td className="px-4 py-3 whitespace-nowrap">
                      <div className="flex flex-col items-start gap-1">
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
                        {tenant.preventAutoPurge && (
                          <Badge tone="info">{isEn ? 'Purge Hold' : 'Giữ dữ liệu'}</Badge>
                        )}
                      </div>
                    </td>
                    <td className="px-4 py-3 text-ds-xs whitespace-nowrap">
                      <div>{formatShortDate(expiryIso, i18n.language)}</div>
                      {purgeDate && (
                        <div className={tenant.preventAutoPurge ? 'text-fg-secondary' : 'text-danger font-medium'}>
                          {tenant.preventAutoPurge
                            ? isEn
                              ? 'Purge paused'
                              : 'Tạm hoãn purge'
                            : `${isEn ? 'Purge:' : 'Xóa:'} ${formatShortDate(purgeDate.toISOString(), i18n.language)}`}
                        </div>
                      )}
                    </td>
                    <td className="px-4 py-3 text-ds-xs whitespace-nowrap">
                      <div className="font-medium text-fg">
                        {tenant.userCount.toLocaleString()} / {tenant.maxUsers.toLocaleString()}{' '}
                        <span className="text-fg-secondary">({userPct}%)</span>
                      </div>
                      <div className="mt-1 h-1.5 w-24 rounded-full bg-border overflow-hidden">
                        <div
                          className={
                            userPct >= 90
                              ? 'h-full bg-danger'
                              : userPct >= 80
                                ? 'h-full bg-warning'
                                : 'h-full bg-accent-solid'
                          }
                          style={{ width: `${userPct}%` }}
                        />
                      </div>
                    </td>
                    <td className="px-4 py-3 text-ds-xs whitespace-nowrap">
                      <div className="font-medium text-fg">
                        {formatStorageBytes(tenant.storageUsedBytes)} / {formatStorageBytes(tenant.maxStorageBytes)}{' '}
                        <span className="text-fg-secondary">({storagePct}%)</span>
                      </div>
                      <div className="mt-1 h-1.5 w-24 rounded-full bg-border overflow-hidden">
                        <div
                          className={
                            storagePct >= 90
                              ? 'h-full bg-danger'
                              : storagePct >= 80
                                ? 'h-full bg-warning'
                                : 'h-full bg-accent-solid'
                          }
                          style={{ width: `${storagePct}%` }}
                        />
                      </div>
                    </td>
                    <td className="px-4 py-3 text-ds-xs text-fg-secondary whitespace-nowrap">
                      {formatShortDate(tenant.createdAt, i18n.language)}
                    </td>
                    <td className="px-4 py-3 text-ds-xs text-fg-secondary whitespace-nowrap">
                      {formatShortDate(tenant.lastActivityAt, i18n.language)}
                    </td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <DropdownMenu
                        trigger={
                          <IconButton aria-label={isEn ? `Actions for ${tenant.name}` : `Thao tác cho ${tenant.name}`} size="sm">
                            <MoreHorizontal className="h-4 w-4" aria-hidden="true" />
                          </IconButton>
                        }
                        items={[
                          {
                            label: isEn ? 'Manage Plan (Switch / Direct)' : 'Quản lý gói (Chuyển / Cấp trực tiếp)',
                            icon: <Sliders className="h-4 w-4" />,
                            onSelect: () => setPlanTarget(tenant),
                          },
                          {
                            label: isEn ? 'Edit Quota Limits' : 'Chỉnh giới hạn (Users / Dung lượng)',
                            icon: <Gauge className="h-4 w-4" />,
                            onSelect: () => setLimitsTarget(tenant),
                          },
                          {
                            label: isEn ? 'Extend Trial (1-90d)' : 'Gia hạn dùng thử (1-90 ngày)',
                            icon: <Clock className="h-4 w-4" />,
                            onSelect: () => setExtendTarget(tenant),
                          },
                          {
                            label: isEn ? 'Data Purge Protection' : 'Bảo vệ không tự động xóa dữ liệu',
                            icon: <ShieldCheck className="h-4 w-4" />,
                            onSelect: () => setPurgeTarget(tenant),
                          },
                          ...(tenant.status === 'Active'
                            ? [
                              {
                                label: isEn ? 'Suspend Organization' : 'Tạm khóa trung tâm',
                                icon: <PauseCircle className="h-4 w-4" />,
                                destructive: true,
                                separatorBefore: true,
                                onSelect: () => setSuspendTarget(tenant),
                              },
                            ]
                            : tenant.status === 'Locked'
                              ? [
                                {
                                  label: isEn ? 'Unlock Organization' : 'Mở khóa trung tâm',
                                  icon: <LockOpen className="h-4 w-4" />,
                                  separatorBefore: true,
                                  onSelect: () => unlockMutation.mutate(tenant.id),
                                },
                              ]
                              : [
                                {
                                  label: isEn ? 'Reactivate Organization' : 'Kích hoạt lại trung tâm',
                                  icon: <PlayCircle className="h-4 w-4" />,
                                  separatorBefore: true,
                                  onSelect: () => activateMutation.mutate(tenant.id),
                                },
                              ]),
                        ]}
                      />
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </Card>
      )}

      {totalPages > 1 && (
        <div className="flex justify-end">
          <Pagination page={safePage} totalPages={totalPages} onPageChange={setPage} />
        </div>
      )}

      {/* Action Dialogs */}
      <SuspendTenantDialog tenant={suspendTarget} onClose={() => setSuspendTarget(null)} />
      <ExtendTrialDialog tenant={extendTarget} onClose={() => setExtendTarget(null)} />
      <TenantLimitsDialog tenant={limitsTarget} onClose={() => setLimitsTarget(null)} />
      <TenantPlanDialog tenant={planTarget} catalog={plansQuery.data ?? []} onClose={() => setPlanTarget(null)} />
      <PreventPurgeDialog tenant={purgeTarget} onClose={() => setPurgeTarget(null)} />

      {/* Bulk & Email Lookup Dialogs */}
      <BulkExtendTrialDialog
        open={bulkExtendOpen}
        tenantIds={selectedIds}
        onClose={() => setBulkExtendOpen(false)}
        onCompleted={() => setSelectedIds([])}
      />
      <BulkTagDialog
        open={bulkTagOpen}
        tenantIds={selectedIds}
        onClose={() => setBulkTagOpen(false)}
        onCompleted={() => setSelectedIds([])}
      />
      <BulkNotifyDialog
        open={bulkNotifyOpen}
        tenantIds={selectedIds}
        onClose={() => setBulkNotifyOpen(false)}
        onCompleted={() => setSelectedIds([])}
      />
      <CrossTenantEmailLookupDialog open={emailLookupOpen} onClose={() => setEmailLookupOpen(false)} />

      {/* Add / Invite Center Admin Dialog */}
      <Dialog
        open={inviteAdminOpen}
        onOpenChange={(open) => {
          setInviteAdminOpen(open);
          if (!open) setGeneratedInviteLink(null);
        }}
        title={isEn ? 'Add / Invite Center Admin' : 'Thêm / Mời Admin trung tâm'}
        description={
          isEn
            ? 'Select a target organization and enter the new Admin email. An activation link will be emailed and shown here.'
            : 'Chọn trung tâm cần thêm quản trị viên và nhập email. Hệ thống sẽ gửi thư mời và hiển thị liên kết kích hoạt.'
        }
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!inviteTenantId || !inviteEmail.trim()) return;
            inviteAdminMutation.mutate();
          }}
          className="space-y-4"
        >
          <Select
            label={isEn ? 'Target Organization' : 'Chọn trung tâm'}
            value={inviteTenantId}
            onValueChange={setInviteTenantId}
            options={allRows.map((t) => ({
              value: t.id,
              label: `${t.name} (/t/${t.slug})`,
            }))}
          />
          <Input
            label={isEn ? 'Admin Email (required)' : 'Email Admin trung tâm (bắt buộc)'}
            type="email"
            required
            value={inviteEmail}
            onChange={(e) => setInviteEmail(e.target.value)}
            placeholder="admin@trungtam.edu.vn"
          />
          <Input
            label={isEn ? 'Full Name (optional)' : 'Họ và tên (tùy chọn)'}
            value={inviteFullName}
            onChange={(e) => setInviteFullName(e.target.value)}
            placeholder="Nguyễn Văn A"
          />

          {generatedInviteLink && (
            <div className="rounded-ds-md border border-success/40 bg-success-bg/30 p-3 space-y-2">
              <p className="text-ds-xs font-semibold text-fg">
                {isEn ? 'Invite Link Ready (7 days):' : 'Liên kết mời kích hoạt (hiệu lực 7 ngày):'}
              </p>
              <p className="text-ds-xs font-mono text-fg-secondary break-all">{generatedInviteLink}</p>
              <Button
                type="button"
                size="sm"
                variant="secondary"
                leftIcon={<Copy className="h-3.5 w-3.5" />}
                onClick={() => {
                  void navigator.clipboard.writeText(generatedInviteLink);
                  toast({ tone: 'success', title: isEn ? 'Invite link copied.' : 'Đã sao chép liên kết mời.' });
                }}
              >
                {isEn ? 'Copy Link' : 'Sao chép link'}
              </Button>
            </div>
          )}

          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setInviteAdminOpen(false)}>
              {isEn ? 'Close' : 'Đóng'}
            </Button>
            <Button
              type="submit"
              loading={inviteAdminMutation.isPending}
              disabled={!inviteTenantId || !inviteEmail.trim()}
            >
              {isEn ? 'Send Admin Invitation' : 'Tạo & Gửi lời mời Admin'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
