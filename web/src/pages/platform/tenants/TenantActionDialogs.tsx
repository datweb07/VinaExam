import { useMutation, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Calendar, ShieldCheck, ShieldOff } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Checkbox, Dialog, Input, Select, Switch, useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import {
  computeScheduledPurgeDate,
  formatShortDate,
  formatStorageBytes,
  formatVnd,
  type CatalogPlan,
  type PlatformTenantSummary,
} from '../shared/types';

function toDateInputValue(iso?: string | null): string {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  return d.toISOString().slice(0, 10);
}

/* -------------------------------------------------------------------------- */
/* 1. Suspend Tenant Dialog (mandatory reason + impact preview + notifyAdmins)*/
/* -------------------------------------------------------------------------- */
export function SuspendTenantDialog({
  tenant,
  onClose,
}: {
  tenant: PlatformTenantSummary | null;
  onClose: () => void;
}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [reason, setReason] = useState('');
  const [notifyAdmins, setNotifyAdmins] = useState(true);
  const [confirmSlug, setConfirmSlug] = useState('');

  useEffect(() => {
    if (tenant) {
      setReason('');
      setNotifyAdmins(true);
      setConfirmSlug('');
    }
  }, [tenant]);

  const mutation = useMutation({
    mutationFn: async () => {
      if (!tenant) return;
      await api.post(`/platform/tenants/${tenant.id}/suspend`, {
        reason: reason.trim(),
        notifyAdmins,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      onClose();
      toast({
        tone: 'success',
        title: isEn
          ? 'Tenant suspended and all active sessions revoked.'
          : 'Đã tạm khóa trung tâm & thu hồi toàn bộ phiên đăng nhập.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const slugMatches = tenant ? confirmSlug.trim().toLowerCase() === tenant.slug.toLowerCase() : false;
  const canSubmit = Boolean(tenant) && reason.trim().length >= 3 && slugMatches && !mutation.isPending;

  return (
    <Dialog
      open={Boolean(tenant)}
      onOpenChange={(open) => !open && onClose()}
      title={isEn ? `Suspend Organization — ${tenant?.name ?? ''}` : `Tạm khóa trung tâm — ${tenant?.name ?? ''}`}
    >
      {tenant && (
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (canSubmit) mutation.mutate();
          }}
          className="space-y-4"
        >
          <div className="rounded-control border border-danger/40 bg-danger/10 p-3 text-ds-xs space-y-1.5">
            <p className="font-semibold text-danger flex items-center gap-1.5">
              <AlertTriangle className="h-4 w-4 shrink-0" aria-hidden="true" />
              {isEn ? 'Impact Preview' : 'Xem trước tác động'}
            </p>
            <ul className="list-disc pl-4 space-y-1 text-fg">
              <li>
                {isEn
                  ? `All active sessions for ${tenant.userCount} user(s) will be revoked immediately.`
                  : `Thu hồi ngay lập tức toàn bộ phiên đăng nhập của ${tenant.userCount} người dùng.`}
              </li>
              <li>
                {isEn
                  ? 'All users (including Center Admins) will receive 403 TENANT_SUSPENDED until reactivated.'
                  : 'Mọi tài khoản (kể cả Admin trung tâm) sẽ không thể truy cập cho tới khi được kích hoạt lại.'}
              </li>
              <li>
                {isEn
                  ? 'All tenant data remains intact and can be restored by reactivating the tenant.'
                  : 'Dữ liệu trung tâm được giữ nguyên và có thể khôi phục bằng thao tác Kích hoạt lại.'}
              </li>
            </ul>
          </div>

          <Input
            label={isEn ? 'Reason for suspension (required)' : 'Lý do tạm khóa (bắt buộc)'}
            required
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            placeholder={isEn ? 'E.g. Policy violation / Unpaid overdue contract' : 'VD: Vi phạm chính sách / Quá hạn thanh toán hợp đồng'}
          />

          <Checkbox
            checked={notifyAdmins}
            onCheckedChange={(checked) => setNotifyAdmins(Boolean(checked))}
            label={
              isEn
                ? 'Send suspension notification email to active Center Admins'
                : 'Gửi email thông báo tạm khóa tới Admin của trung tâm'
            }
          />

          <Input
            label={
              isEn
                ? `Type tenant slug "${tenant.slug}" to confirm`
                : `Nhập mã định danh "${tenant.slug}" để xác nhận`
            }
            required
            value={confirmSlug}
            onChange={(e) => setConfirmSlug(e.target.value)}
            placeholder={tenant.slug}
          />

          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={onClose} disabled={mutation.isPending}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" variant="danger" loading={mutation.isPending} disabled={!canSubmit}>
              {isEn ? 'Confirm Suspend' : 'Xác nhận tạm khóa'}
            </Button>
          </div>
        </form>
      )}
    </Dialog>
  );
}

/* -------------------------------------------------------------------------- */
/* 2. Extend Trial Dialog (1-90 days + mandatory reason)                      */
/* -------------------------------------------------------------------------- */
export function ExtendTrialDialog({
  tenant,
  onClose,
}: {
  tenant: PlatformTenantSummary | null;
  onClose: () => void;
}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [days, setDays] = useState('14');
  const [reason, setReason] = useState('');

  useEffect(() => {
    if (tenant) {
      setDays('14');
      setReason('');
    }
  }, [tenant]);

  const parsedDays = Number(days);
  const validDays = Number.isInteger(parsedDays) && parsedDays >= 1 && parsedDays <= 90;

  const mutation = useMutation({
    mutationFn: async () => {
      if (!tenant) return;
      await api.post(`/platform/tenants/${tenant.id}/extend-trial`, {
        extraDays: parsedDays,
        reason: reason.trim(),
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      onClose();
      toast({
        tone: 'success',
        title: isEn
          ? `Extended trial by ${parsedDays} day(s).`
          : `Đã gia hạn dùng thử thêm ${parsedDays} ngày.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const canSubmit = Boolean(tenant) && validDays && reason.trim().length >= 3 && !mutation.isPending;

  return (
    <Dialog
      open={Boolean(tenant)}
      onOpenChange={(open) => !open && onClose()}
      title={isEn ? `Extend Trial — ${tenant?.name ?? ''}` : `Gia hạn dùng thử — ${tenant?.name ?? ''}`}
    >
      {tenant && (
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (canSubmit) mutation.mutate();
          }}
          className="space-y-4"
        >
          <div className="rounded-control bg-surface p-3 text-ds-xs flex flex-wrap items-center justify-between gap-2">
            <span className="text-fg-secondary">{isEn ? 'Current trial end:' : 'Hạn dùng thử hiện tại:'}</span>
            <strong className="text-fg">{formatShortDate(tenant.trialEndsAt, i18n.language)}</strong>
          </div>

          <div className="space-y-2">
            <div className="flex flex-wrap gap-1.5">
              {[7, 14, 30, 60, 90].map((preset) => (
                <Button
                  key={preset}
                  type="button"
                  size="sm"
                  variant={parsedDays === preset ? 'primary' : 'secondary'}
                  onClick={() => setDays(String(preset))}
                >
                  +{preset} {isEn ? 'days' : 'ngày'}
                </Button>
              ))}
            </div>
            <Input
              label={isEn ? 'Additional trial days (1–90)' : 'Số ngày gia hạn thêm (1–90)'}
              type="number"
              min={1}
              max={90}
              required
              value={days}
              onChange={(e) => setDays(e.target.value)}
            />
          </div>

          <Input
            label={isEn ? 'Reason (required)' : 'Lý do gia hạn (bắt buộc)'}
            required
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            placeholder={isEn ? 'E.g. Center evaluating exam workflow' : 'VD: Trung tâm cần thêm thời gian chạy thử kỳ thi'}
          />

          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={onClose} disabled={mutation.isPending}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={mutation.isPending} disabled={!canSubmit}>
              {isEn ? 'Extend Trial' : 'Xác nhận gia hạn'}
            </Button>
          </div>
        </form>
      )}
    </Dialog>
  );
}

/* -------------------------------------------------------------------------- */
/* 3. Tenant Limits Dialog (PUT /platform/tenants/{id}/limits)                */
/* -------------------------------------------------------------------------- */
export function TenantLimitsDialog({
  tenant,
  onClose,
}: {
  tenant: PlatformTenantSummary | null;
  onClose: () => void;
}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [maxUsers, setMaxUsers] = useState('500');
  const [maxStorageMb, setMaxStorageMb] = useState('1024');
  const [reason, setReason] = useState('');

  useEffect(() => {
    if (tenant) {
      setMaxUsers(String(tenant.maxUsers));
      setMaxStorageMb(String(Math.max(1, Math.round(tenant.maxStorageBytes / (1024 * 1024)))));
      setReason('');
    }
  }, [tenant]);

  const parsedUsers = Number(maxUsers);
  const parsedStorageBytes = Math.round((Number(maxStorageMb) || 0) * 1024 * 1024);

  const lowerThanUsers = tenant ? parsedUsers > 0 && parsedUsers < tenant.userCount : false;
  const lowerThanStorage = tenant ? parsedStorageBytes > 0 && parsedStorageBytes < tenant.storageUsedBytes : false;

  const userPct = tenant ? Math.min(100, Math.round((tenant.userCount / Math.max(1, tenant.maxUsers)) * 100)) : 0;
  const storagePct = tenant
    ? Math.min(100, Math.round((tenant.storageUsedBytes / Math.max(1, tenant.maxStorageBytes)) * 100))
    : 0;

  const mutation = useMutation({
    mutationFn: async () => {
      if (!tenant) return;
      await api.put(`/platform/tenants/${tenant.id}/limits`, {
        maxUsers: parsedUsers,
        maxStorageBytes: parsedStorageBytes,
        reason: reason.trim(),
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      onClose();
      toast({
        tone: 'success',
        title: isEn ? 'Tenant quota limits updated.' : 'Đã cập nhật giới hạn tài nguyên của trung tâm.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const canSubmit =
    Boolean(tenant) &&
    Number.isInteger(parsedUsers) &&
    parsedUsers > 0 &&
    parsedStorageBytes > 0 &&
    reason.trim().length >= 3 &&
    !mutation.isPending;

  return (
    <Dialog
      open={Boolean(tenant)}
      onOpenChange={(open) => !open && onClose()}
      title={isEn ? `Quota Limits — ${tenant?.name ?? ''}` : `Giới hạn tài nguyên — ${tenant?.name ?? ''}`}
    >
      {tenant && (
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (canSubmit) mutation.mutate();
          }}
          className="space-y-4"
        >
          <div className="grid grid-cols-2 gap-3 text-ds-xs">
            <div className="rounded-control bg-surface p-3 space-y-1.5">
              <div className="flex justify-between">
                <span className="text-fg-secondary">{isEn ? 'Users used' : 'Người dùng hiện tại'}</span>
                <span className="font-semibold text-fg">{userPct}%</span>
              </div>
              <p className="text-ds-sm font-semibold text-fg">
                {tenant.userCount.toLocaleString()} / {tenant.maxUsers.toLocaleString()}
              </p>
              <div className="h-1.5 w-full rounded-full bg-border overflow-hidden">
                <div
                  className={userPct >= 90 ? 'h-full bg-danger' : userPct >= 80 ? 'h-full bg-warning' : 'h-full bg-accent-solid'}
                  style={{ width: `${userPct}%` }}
                />
              </div>
            </div>

            <div className="rounded-control bg-surface p-3 space-y-1.5">
              <div className="flex justify-between">
                <span className="text-fg-secondary">{isEn ? 'Storage used' : 'Dung lượng hiện tại'}</span>
                <span className="font-semibold text-fg">{storagePct}%</span>
              </div>
              <p className="text-ds-sm font-semibold text-fg">
                {formatStorageBytes(tenant.storageUsedBytes)} / {formatStorageBytes(tenant.maxStorageBytes)}
              </p>
              <div className="h-1.5 w-full rounded-full bg-border overflow-hidden">
                <div
                  className={storagePct >= 90 ? 'h-full bg-danger' : storagePct >= 80 ? 'h-full bg-warning' : 'h-full bg-accent-solid'}
                  style={{ width: `${storagePct}%` }}
                />
              </div>
            </div>
          </div>

          <div className="grid grid-cols-2 gap-3">
            <Input
              label={isEn ? 'Max users' : 'Giới hạn người dùng mới'}
              type="number"
              min={1}
              required
              value={maxUsers}
              onChange={(e) => setMaxUsers(e.target.value)}
            />
            <Input
              label={isEn ? 'Max storage (MB)' : 'Dung lượng tối đa mới (MB)'}
              type="number"
              min={1}
              required
              value={maxStorageMb}
              onChange={(e) => setMaxStorageMb(e.target.value)}
            />
          </div>

          {(lowerThanUsers || lowerThanStorage) && (
            <div className="rounded-control border border-warning/50 bg-warning/10 p-3 text-ds-xs space-y-1">
              <p className="font-semibold text-warning flex items-center gap-1.5">
                <AlertTriangle className="h-4 w-4 shrink-0" aria-hidden="true" />
                {isEn ? 'New limit is below current usage' : 'Cảnh báo: Giới hạn mới thấp hơn mức đang sử dụng'}
              </p>
              {lowerThanUsers && (
                <p className="text-fg">
                  {isEn
                    ? `Current users (${tenant.userCount}) exceed the new limit (${parsedUsers}). Existing users stay active, but creating/inviting new users will be blocked.`
                    : `Trung tâm hiện có ${tenant.userCount} người dùng (cao hơn mức mới ${parsedUsers}). Tài khoản cũ vẫn hoạt động, nhưng sẽ chặn thêm người dùng mới.`}
                </p>
              )}
              {lowerThanStorage && (
                <p className="text-fg">
                  {isEn
                    ? `Current storage (${formatStorageBytes(tenant.storageUsedBytes)}) exceeds the new limit (${formatStorageBytes(parsedStorageBytes)}). New uploads will be blocked.`
                    : `Dung lượng đang dùng (${formatStorageBytes(tenant.storageUsedBytes)}) cao hơn mức mới (${formatStorageBytes(parsedStorageBytes)}). Sẽ chặn tải tệp mới.`}
                </p>
              )}
            </div>
          )}

          <Input
            label={isEn ? 'Reason (required)' : 'Lý do thay đổi giới hạn (bắt buộc)'}
            required
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            placeholder={isEn ? 'E.g. Temporary boost for entrance exam' : 'VD: Nới tạm giới hạn phục vụ kỳ thi tuyển sinh'}
          />

          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={onClose} disabled={mutation.isPending}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button
              type="submit"
              variant={lowerThanUsers || lowerThanStorage ? 'danger' : 'primary'}
              loading={mutation.isPending}
              disabled={!canSubmit}
            >
              {isEn ? 'Save Limits' : 'Lưu giới hạn'}
            </Button>
          </div>
        </form>
      )}
    </Dialog>
  );
}

/* -------------------------------------------------------------------------- */
/* 4. Tenant Plan Dialog: Switch Catalog Plan vs Direct Plan Override         */
/* -------------------------------------------------------------------------- */
export function TenantPlanDialog({
  tenant,
  catalog,
  onClose,
}: {
  tenant: PlatformTenantSummary | null;
  catalog: CatalogPlan[];
  onClose: () => void;
}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [mode, setMode] = useState<'switch' | 'direct'>('switch');

  // Switch-plan state (POST /switch-plan)
  const [selectedPlanCode, setSelectedPlanCode] = useState('pro');
  const [durationDays, setDurationDays] = useState('30');
  const [switchReason, setSwitchReason] = useState('');

  // Direct plan state (PUT /plan)
  const [directPlanType, setDirectPlanType] = useState<'Trial' | 'Standard' | 'Enterprise'>('Standard');
  const [directExpiryDate, setDirectExpiryDate] = useState('');
  const [directMaxUsers, setDirectMaxUsers] = useState('500');
  const [directMaxStorageMb, setDirectMaxStorageMb] = useState('1024');
  const [directReason, setDirectReason] = useState('');

  useEffect(() => {
    if (tenant) {
      const currentCode =
        tenant.planCode ??
        (tenant.planType === 'Trial' ? 'free' : tenant.planType === 'Enterprise' ? 'max' : 'pro');
      setMode('switch');
      setSelectedPlanCode(currentCode);
      setDurationDays(currentCode === 'free' ? '7' : '30');
      setSwitchReason('');

      setDirectPlanType(tenant.planType ?? 'Standard');
      setDirectExpiryDate(
        toDateInputValue(tenant.planType === 'Trial' ? tenant.trialEndsAt : tenant.planExpiresAt)
      );
      setDirectMaxUsers(String(tenant.maxUsers));
      setDirectMaxStorageMb(String(Math.max(1, Math.round(tenant.maxStorageBytes / (1024 * 1024)))));
      setDirectReason('');
    }
  }, [tenant]);

  const switchMutation = useMutation({
    mutationFn: async () => {
      if (!tenant) return null;
      const { data } = await api.post<{ newPlanName: string; isDowngrade: boolean; warnings: string[] }>(
        `/platform/tenants/${tenant.id}/switch-plan`,
        {
          planCode: selectedPlanCode,
          durationDays: Number(durationDays) || null,
          reason: switchReason.trim(),
        }
      );
      return data;
    },
    onSuccess: (res) => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      onClose();
      toast({
        tone: res?.warnings?.length ? 'info' : 'success',
        title: isEn
          ? `Switched plan to ${res?.newPlanName ?? selectedPlanCode}.`
          : `Đã chuyển sang gói ${res?.newPlanName ?? selectedPlanCode} thành công.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const directMutation = useMutation({
    mutationFn: async () => {
      if (!tenant) return;
      const parsedDate = directExpiryDate ? new Date(`${directExpiryDate}T23:59:59Z`).toISOString() : null;
      await api.put(`/platform/tenants/${tenant.id}/plan`, {
        planType: directPlanType,
        trialEndsAt: directPlanType === 'Trial' ? parsedDate : null,
        planExpiresAt: directPlanType !== 'Trial' ? parsedDate : null,
        maxUsers: Number(directMaxUsers),
        maxStorageBytes: Math.round((Number(directMaxStorageMb) || 1) * 1024 * 1024),
        reason: directReason.trim(),
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      onClose();
      toast({
        tone: 'success',
        title: isEn ? 'Direct plan grant applied.' : 'Đã cập nhật cấp gói trực tiếp thành công.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  if (!tenant) return null;

  const currentCode =
    tenant.planCode ??
    (tenant.planType === 'Trial' ? 'free' : tenant.planType === 'Enterprise' ? 'max' : 'pro');
  const orderMap: Record<string, number> = { free: 1, pro: 2, max: 3 };
  const selectedPlan = catalog.find((p) => p.code === selectedPlanCode) ?? catalog[0] ?? null;
  const isDowngrade = (orderMap[selectedPlanCode] ?? 2) < (orderMap[currentCode] ?? 2);
  const overUserCap = selectedPlan ? tenant.userCount > selectedPlan.maxUsers : false;
  const overStorageCap = selectedPlan ? tenant.storageUsedBytes > selectedPlan.maxStorageBytes : false;

  return (
    <Dialog
      open={Boolean(tenant)}
      onOpenChange={(open) => !open && onClose()}
      size="lg"
      title={isEn ? `Plan Management — ${tenant.name}` : `Quản lý gói dịch vụ — ${tenant.name}`}
    >
      <div className="space-y-4">
        {/* Mode Switcher with Clear Explanation */}
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
          <button
            type="button"
            onClick={() => setMode('switch')}
            className={`rounded-card border p-3 text-left transition-colors ${
              mode === 'switch'
                ? 'border-accent bg-accent-bg/60'
                : 'border-border bg-bg hover:bg-surface'
            }`}
          >
            <div className="text-ds-sm font-semibold text-fg">
              {isEn ? 'Catalog Plan Switch (Standard)' : 'Chuyển gói theo danh mục (Chuẩn)'}
            </div>
            <p className="mt-1 text-ds-xs text-fg-secondary">
              {isEn
                ? 'Links to a catalog plan (Free/Pro/Max), auto-applies features & quotas, and auto-unlocks expired Locked tenants.'
                : 'Gắn trực tiếp với gói trong bảng giá (Free/Pro/Max), tự áp bộ tính năng & hạn mức, dùng khi nâng/hạ gói chuẩn hoặc gia hạn.'}
            </p>
          </button>
          <button
            type="button"
            onClick={() => setMode('direct')}
            className={`rounded-card border p-3 text-left transition-colors ${
              mode === 'direct'
                ? 'border-accent bg-accent-bg/60'
                : 'border-border bg-bg hover:bg-surface'
            }`}
          >
            <div className="text-ds-sm font-semibold text-fg">
              {isEn ? 'Direct Plan Grant / Custom' : 'Cấp gói trực tiếp / Khuyến mãi'}
            </div>
            <p className="mt-1 text-ds-xs text-fg-secondary">
              {isEn
                ? 'Directly sets PlanType, exact expiry date, and custom limits without issuing an invoice (for promos/partners).'
                : 'Chỉnh trực tiếp loại gói, ngày hết hạn cụ thể và hạn mức riêng mà không qua hóa đơn (dùng cho đối tác/khuyến mãi).'}
            </p>
          </button>
        </div>

        {mode === 'switch' ? (
          <form
            onSubmit={(e: FormEvent) => {
              e.preventDefault();
              switchMutation.mutate();
            }}
            className="space-y-4"
          >
            <div className="grid gap-2.5 sm:grid-cols-3">
              {catalog.map((plan) => {
                const isSelected = plan.code === selectedPlanCode;
                const isCurrent = plan.code === currentCode;
                return (
                  <button
                    key={plan.id}
                    type="button"
                    onClick={() => {
                      setSelectedPlanCode(plan.code);
                      setDurationDays(plan.code === 'free' ? String(plan.trialDays || 7) : '30');
                    }}
                    className={`rounded-card border p-3 text-left transition-colors space-y-1 ${
                      isSelected
                        ? 'border-accent bg-accent-bg/50 ring-1 ring-accent'
                        : 'border-border bg-bg hover:bg-surface'
                    }`}
                  >
                    <div className="flex items-center justify-between gap-1">
                      <span className="text-ds-sm font-semibold text-fg">{plan.name}</span>
                      {isCurrent && <Badge tone="neutral">{isEn ? 'Current' : 'Hiện tại'}</Badge>}
                    </div>
                    <p className="text-ds-xs font-medium text-accent">
                      {plan.monthlyPriceVnd === 0
                        ? isEn
                          ? '0 ₫ / Trial'
                          : 'Miễn phí (Trial)'
                        : `${formatVnd(plan.monthlyPriceVnd)}/th`}
                    </p>
                    <p className="text-[11px] text-fg-secondary">
                      {plan.maxUsers.toLocaleString()} users · {formatStorageBytes(plan.maxStorageBytes)}
                    </p>
                  </button>
                );
              })}
            </div>

            {(isDowngrade || overUserCap || overStorageCap) && (
              <div className="rounded-control border border-warning/40 bg-warning/10 p-3 text-ds-xs space-y-1">
                <p className="font-semibold text-warning flex items-center gap-1.5">
                  <AlertTriangle className="h-4 w-4 shrink-0" aria-hidden="true" />
                  {isEn ? 'Soft-Cap Downgrade Notice' : 'Lưu ý hạ gói an toàn (Không mất dữ liệu)'}
                </p>
                {overUserCap && selectedPlan && (
                  <p className="text-fg">
                    {isEn
                      ? `Current users (${tenant.userCount}) exceed ${selectedPlan.maxUsers}. Existing users keep working; new user creation is paused.`
                      : `Hiện có ${tenant.userCount} người dùng (vượt ${selectedPlan.maxUsers}). Tài khoản cũ hoạt động bình thường; tạm chặn tạo thêm user.`}
                  </p>
                )}
                {overStorageCap && selectedPlan && (
                  <p className="text-fg">
                    {isEn
                      ? `Current storage (${formatStorageBytes(tenant.storageUsedBytes)}) exceeds ${formatStorageBytes(selectedPlan.maxStorageBytes)}. New uploads are paused.`
                      : `Dung lượng đang dùng (${formatStorageBytes(tenant.storageUsedBytes)}) vượt ${formatStorageBytes(selectedPlan.maxStorageBytes)}. Tạm chặn upload mới.`}
                  </p>
                )}
              </div>
            )}

            <div className="grid gap-3 sm:grid-cols-2">
              <Select
                label={isEn ? 'Effective duration' : 'Thời hạn hiệu lực'}
                value={durationDays}
                onValueChange={setDurationDays}
                options={
                  selectedPlanCode === 'free'
                    ? [
                        { value: '7', label: isEn ? '7 days' : '7 ngày' },
                        { value: '14', label: isEn ? '14 days' : '14 ngày' },
                        { value: '30', label: isEn ? '30 days' : '30 ngày' },
                      ]
                    : [
                        { value: '30', label: isEn ? '30 days (1 month)' : '30 ngày (1 tháng)' },
                        { value: '90', label: isEn ? '90 days (3 months)' : '90 ngày (3 tháng)' },
                        { value: '365', label: isEn ? '365 days (1 year)' : '365 ngày (1 năm)' },
                      ]
                }
              />
              <Input
                label={isEn ? 'Reason (required)' : 'Lý do chuyển gói (bắt buộc)'}
                required
                value={switchReason}
                onChange={(e) => setSwitchReason(e.target.value)}
                placeholder={isEn ? 'E.g. Partner upgrade / Downgrade request' : 'VD: Hỗ trợ nâng gói / Khách yêu cầu hạ gói'}
              />
            </div>

            <div className="flex justify-end gap-2 pt-2">
              <Button type="button" variant="secondary" onClick={onClose} disabled={switchMutation.isPending}>
                {isEn ? 'Cancel' : 'Hủy'}
              </Button>
              <Button
                type="submit"
                variant={isDowngrade ? 'danger' : 'primary'}
                loading={switchMutation.isPending}
                disabled={!selectedPlan || switchReason.trim().length < 3}
              >
                {isEn ? `Apply ${selectedPlan?.name ?? ''}` : `Xác nhận chuyển gói ${selectedPlan?.name ?? ''}`}
              </Button>
            </div>
          </form>
        ) : (
          <form
            onSubmit={(e: FormEvent) => {
              e.preventDefault();
              directMutation.mutate();
            }}
            className="space-y-4"
          >
            <div className="grid gap-3 sm:grid-cols-2">
              <Select
                label={isEn ? 'Plan tier (PlanType)' : 'Phân hạng gói (PlanType)'}
                value={directPlanType}
                onValueChange={(v) => setDirectPlanType(v as 'Trial' | 'Standard' | 'Enterprise')}
                options={[
                  { value: 'Trial', label: 'Trial (Dùng thử)' },
                  { value: 'Standard', label: 'Standard (Pro)' },
                  { value: 'Enterprise', label: 'Enterprise (Max)' },
                ]}
              />
              <Input
                label={
                  directPlanType === 'Trial'
                    ? isEn
                      ? 'Trial ends on (UTC date)'
                      : 'Ngày hết hạn Trial'
                    : isEn
                      ? 'Plan expires on (UTC date)'
                      : 'Ngày hết hạn gói'
                }
                type="date"
                value={directExpiryDate}
                onChange={(e) => setDirectExpiryDate(e.target.value)}
              />
            </div>

            <div className="grid gap-3 sm:grid-cols-2">
              <Input
                label={isEn ? 'Max users' : 'Giới hạn người dùng'}
                type="number"
                min={1}
                required
                value={directMaxUsers}
                onChange={(e) => setDirectMaxUsers(e.target.value)}
              />
              <Input
                label={isEn ? 'Max storage (MB)' : 'Dung lượng tối đa (MB)'}
                type="number"
                min={1}
                required
                value={directMaxStorageMb}
                onChange={(e) => setDirectMaxStorageMb(e.target.value)}
              />
            </div>

            <Input
              label={isEn ? 'Reason for direct grant (required)' : 'Lý do cấp gói trực tiếp (bắt buộc)'}
              required
              value={directReason}
              onChange={(e) => setDirectReason(e.target.value)}
              placeholder={isEn ? 'E.g. Strategic partner sponsorship 6 months' : 'VD: Tài trợ đối tác chiến lược 6 tháng'}
            />

            <div className="flex justify-end gap-2 pt-2">
              <Button type="button" variant="secondary" onClick={onClose} disabled={directMutation.isPending}>
                {isEn ? 'Cancel' : 'Hủy'}
              </Button>
              <Button
                type="submit"
                loading={directMutation.isPending}
                disabled={directReason.trim().length < 3 || Number(directMaxUsers) <= 0 || Number(directMaxStorageMb) <= 0}
              >
                {isEn ? 'Save Direct Grant' : 'Lưu cấp gói trực tiếp'}
              </Button>
            </div>
          </form>
        )}
      </div>
    </Dialog>
  );
}

/* -------------------------------------------------------------------------- */
/* 5. Prevent Auto-Purge Dialog (POST /platform/tenants/{id}/prevent-purge)   */
/* -------------------------------------------------------------------------- */
export function PreventPurgeDialog({
  tenant,
  onClose,
}: {
  tenant: PlatformTenantSummary | null;
  onClose: () => void;
}) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [preventAutoPurge, setPreventAutoPurge] = useState(false);
  const [reason, setReason] = useState('');
  const [reviewDate, setReviewDate] = useState('');

  useEffect(() => {
    if (tenant) {
      setPreventAutoPurge(Boolean(tenant.preventAutoPurge));
      setReason('');
      const defaultReview = new Date(Date.now() + 30 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
      setReviewDate(defaultReview);
    }
  }, [tenant]);

  const mutation = useMutation({
    mutationFn: async () => {
      if (!tenant) return;
      await api.post(`/platform/tenants/${tenant.id}/prevent-purge`, {
        preventAutoPurge,
        reason: reason.trim(),
        reviewDate: reviewDate ? new Date(`${reviewDate}T00:00:00Z`).toISOString() : null,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      onClose();
      toast({
        tone: 'success',
        title: preventAutoPurge
          ? isEn
            ? 'Auto-purge protection enabled.'
            : 'Đã bật bảo vệ không tự động xóa dữ liệu.'
          : isEn
            ? 'Auto-purge protection disabled.'
            : 'Đã tắt bảo vệ không tự động xóa dữ liệu.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  if (!tenant) return null;

  const scheduledPurge = computeScheduledPurgeDate(tenant.lockedAt, 30);
  const canSubmit = reason.trim().length >= 3 && !mutation.isPending;

  return (
    <Dialog
      open={Boolean(tenant)}
      onOpenChange={(open) => !open && onClose()}
      title={isEn ? `Data Retention Hold — ${tenant.name}` : `Bảo vệ xóa dữ liệu — ${tenant.name}`}
    >
      <form
        onSubmit={(e: FormEvent) => {
          e.preventDefault();
          if (canSubmit) mutation.mutate();
        }}
        className="space-y-4"
      >
        <div className="rounded-control bg-surface p-3 text-ds-xs space-y-1.5">
          <div className="flex items-center justify-between gap-2">
            <span className="text-fg-secondary">{isEn ? 'Current tenant status:' : 'Trạng thái trung tâm:'}</span>
            <Badge
              tone={
                tenant.status === 'Active' ? 'success' : tenant.status === 'Locked' ? 'warning' : 'danger'
              }
            >
              {tenant.status}
            </Badge>
          </div>
          <div className="flex items-center justify-between gap-2">
            <span className="text-fg-secondary flex items-center gap-1">
              <Calendar className="h-3.5 w-3.5" aria-hidden="true" />
              {isEn ? 'Estimated auto-purge date (30d after Lock):' : 'Ngày dự kiến tự động purge (sau khi khóa 30 ngày):'}
            </span>
            <strong className="text-fg">
              {tenant.status === 'Locked' && scheduledPurge
                ? preventAutoPurge
                  ? isEn
                    ? 'Paused (Protected)'
                    : 'Đang tạm hoãn (Được bảo vệ)'
                  : formatShortDate(scheduledPurge.toISOString(), i18n.language)
                : isEn
                  ? 'Not scheduled (Not Locked)'
                  : 'Chưa lên lịch (Không ở trạng thái Locked)'}
            </strong>
          </div>
        </div>

        <div className="rounded-control border border-border p-3 flex items-center justify-between gap-3">
          <div className="space-y-0.5">
            <p className="text-ds-sm font-medium text-fg flex items-center gap-1.5">
              {preventAutoPurge ? (
                <ShieldCheck className="h-4 w-4 text-success" aria-hidden="true" />
              ) : (
                <ShieldOff className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
              )}
              {isEn ? 'Prevent automatic data purge' : 'Không tự động xóa dữ liệu (Prevent Auto-Purge)'}
            </p>
            <p className="text-ds-xs text-fg-secondary">
              {isEn
                ? 'When enabled, the lifecycle worker skips this tenant after the 30-day retention window.'
                : 'Khi bật, worker lưu giữ dữ liệu sẽ bỏ qua trung tâm này sau hạn 30 ngày khóa.'}
            </p>
          </div>
          <Switch checked={preventAutoPurge} onCheckedChange={setPreventAutoPurge} />
        </div>

        <Input
          label={isEn ? 'Reason (required — recorded in audit log)' : 'Lý do (bắt buộc — lưu vào nhật ký nền tảng)'}
          required
          value={reason}
          onChange={(e) => setReason(e.target.value)}
          placeholder={isEn ? 'E.g. Pending contract renewal / Legal review' : 'VD: Đang thương thảo gia hạn hợp đồng / Giữ đối chiếu'}
        />

        <Input
          label={isEn ? 'Review date (optional)' : 'Ngày xem xét lại (tùy chọn)'}
          type="date"
          value={reviewDate}
          onChange={(e) => setReviewDate(e.target.value)}
        />

        <div className="flex justify-end gap-2 pt-2">
          <Button type="button" variant="secondary" onClick={onClose} disabled={mutation.isPending}>
            {isEn ? 'Cancel' : 'Hủy'}
          </Button>
          <Button type="submit" loading={mutation.isPending} disabled={!canSubmit}>
            {isEn ? 'Save Hold Setting' : 'Lưu cấu hình bảo vệ'}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
