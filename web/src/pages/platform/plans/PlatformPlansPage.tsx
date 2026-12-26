import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Archive, CheckCircle2, CreditCard, Edit, Plus, Sparkles } from 'lucide-react';
import { FormEvent, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  Checkbox,
  Dialog,
  EmptyState,
  Input,
  Select,
  Skeleton,
  Switch,
  useToast,
} from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatStorageBytes, formatVnd } from '../shared/types';
import { FeatureRollouts } from '../../../features/center/FeatureRollouts';

interface FeatureCatalogItem {
  key: string;
  nameVi: string;
  nameEn: string;
  descriptionVi: string;
  descriptionEn: string;
  group: string;
}

interface PlatformPlanAdminItem {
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
  isActive: boolean;
  displayOrder: number;
  activeTenantCount: number;
}

interface PlanAffectedTenant {
  tenantId: string;
  name: string;
  slug: string;
  status: string;
}

export function PlatformPlansPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [editorOpen, setEditorOpen] = useState(false);
  const [editingPlan, setEditingPlan] = useState<PlatformPlanAdminItem | null>(null);

  // Form fields
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [planType, setPlanType] = useState<'Trial' | 'Standard' | 'Enterprise'>('Standard');
  const [monthlyPriceVnd, setMonthlyPriceVnd] = useState('499000');
  const [yearlyPriceVnd, setYearlyPriceVnd] = useState('4790000');
  const [monthlyPriceUsd, setMonthlyPriceUsd] = useState('19');
  const [yearlyPriceUsd, setYearlyPriceUsd] = useState('182');
  const [trialDays, setTrialDays] = useState('7');
  const [maxUsers, setMaxUsers] = useState('500');
  const [maxStorageGb, setMaxStorageGb] = useState('10');
  const [aiMonthlyRequests, setAiMonthlyRequests] = useState('0');
  const [selectedFeatures, setSelectedFeatures] = useState<string[]>(['exam.core', 'lms.core', 'billing.vietqr']);
  const [isPopular, setIsPopular] = useState(false);
  const [isActive, setIsActive] = useState(true);
  const [displayOrder, setDisplayOrder] = useState('10');
  const [applyLimitsToExisting, setApplyLimitsToExisting] = useState(false);
  const [reason, setReason] = useState('');

  const plansQuery = useQuery({
    queryKey: ['platform-plans-admin'],
    queryFn: async () => (await api.get<PlatformPlanAdminItem[]>('/platform/plans')).data,
  });

  const catalogQuery = useQuery({
    queryKey: ['platform-feature-catalog'],
    queryFn: async () => (await api.get<FeatureCatalogItem[]>('/platform/plans/feature-catalog')).data,
    staleTime: 300_000,
  });

  const impactQuery = useQuery({
    queryKey: ['platform-plan-impact', editingPlan?.id],
    queryFn: async () =>
      (await api.get<PlanAffectedTenant[]>(`/platform/plans/${editingPlan!.id}/impact`)).data,
    enabled: Boolean(editingPlan?.id) && editorOpen,
  });

  const featuresByGroup = useMemo(() => {
    const groups = new Map<string, FeatureCatalogItem[]>();
    for (const item of catalogQuery.data ?? []) {
      const list = groups.get(item.group) ?? [];
      list.push(item);
      groups.set(item.group, list);
    }
    return Array.from(groups.entries());
  }, [catalogQuery.data]);

  function openCreate() {
    setEditingPlan(null);
    setCode('');
    setName('');
    setPlanType('Standard');
    setMonthlyPriceVnd('499000');
    setYearlyPriceVnd('4790000');
    setMonthlyPriceUsd('19');
    setYearlyPriceUsd('182');
    setTrialDays('7');
    setMaxUsers('500');
    setMaxStorageGb('10');
    setAiMonthlyRequests('0');
    setSelectedFeatures(['exam.core', 'lms.core', 'billing.vietqr']);
    setIsPopular(false);
    setIsActive(true);
    setDisplayOrder(String((plansQuery.data?.length ?? 3) + 1));
    setApplyLimitsToExisting(false);
    setReason('');
    setEditorOpen(true);
  }

  function openEdit(plan: PlatformPlanAdminItem) {
    setEditingPlan(plan);
    setCode(plan.code);
    setName(plan.name);
    setPlanType(plan.planType);
    setMonthlyPriceVnd(String(plan.monthlyPriceVnd));
    setYearlyPriceVnd(String(plan.yearlyPriceVnd));
    setMonthlyPriceUsd(String(plan.monthlyPriceUsd));
    setYearlyPriceUsd(String(plan.yearlyPriceUsd));
    setTrialDays(String(plan.trialDays));
    setMaxUsers(String(plan.maxUsers));
    setMaxStorageGb(String(Math.max(1, Math.round(plan.maxStorageBytes / (1024 * 1024 * 1024)))));
    setAiMonthlyRequests(String(plan.aiMonthlyRequests));
    setSelectedFeatures(plan.features);
    setIsPopular(plan.isPopular);
    setIsActive(plan.isActive);
    setDisplayOrder(String(plan.displayOrder));
    setApplyLimitsToExisting(false);
    setReason('');
    setEditorOpen(true);
  }

  function toggleFeature(key: string) {
    setSelectedFeatures((prev) =>
      prev.includes(key) ? prev.filter((k) => k !== key) : [...prev, key]
    );
  }

  const saveMutation = useMutation({
    mutationFn: async () => {
      const maxStorageBytes = Math.max(1, Math.round((Number(maxStorageGb) || 1) * 1024 * 1024 * 1024));
      if (editingPlan) {
        await api.put(`/platform/plans/${editingPlan.id}`, {
          name: name.trim(),
          planType,
          monthlyPriceVnd: Number(monthlyPriceVnd) || 0,
          yearlyPriceVnd: Number(yearlyPriceVnd) || 0,
          monthlyPriceUsd: Number(monthlyPriceUsd) || 0,
          yearlyPriceUsd: Number(yearlyPriceUsd) || 0,
          trialDays: Number(trialDays) || 0,
          maxUsers: Number(maxUsers) || 50,
          maxStorageBytes,
          aiMonthlyRequests: Number(aiMonthlyRequests) || 0,
          features: selectedFeatures,
          isPopular,
          isActive,
          displayOrder: Number(displayOrder) || 1,
          applyLimitsToExistingTenants: applyLimitsToExisting,
          reason: reason.trim() || null,
        });
      } else {
        await api.post('/platform/plans', {
          code: code.trim().toLowerCase(),
          name: name.trim(),
          planType,
          monthlyPriceVnd: Number(monthlyPriceVnd) || 0,
          yearlyPriceVnd: Number(yearlyPriceVnd) || 0,
          monthlyPriceUsd: Number(monthlyPriceUsd) || 0,
          yearlyPriceUsd: Number(yearlyPriceUsd) || 0,
          trialDays: Number(trialDays) || 0,
          maxUsers: Number(maxUsers) || 50,
          maxStorageBytes,
          aiMonthlyRequests: Number(aiMonthlyRequests) || 0,
          features: selectedFeatures,
          isPopular,
          displayOrder: Number(displayOrder) || 1,
        });
      }
    },
    onSuccess: () => {
      setEditorOpen(false);
      void queryClient.invalidateQueries({ queryKey: ['platform-plans-admin'] });
      void queryClient.invalidateQueries({ queryKey: ['public-plans'] });
      toast({
        tone: 'success',
        title: editingPlan
          ? isEn
            ? 'Plan updated & public pricing cache refreshed.'
            : 'Đã cập nhật gói & làm mới bảng giá công khai.'
          : isEn
            ? 'New plan created.'
            : 'Đã tạo gói dịch vụ mới.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const toggleActiveMutation = useMutation({
    mutationFn: async (plan: PlatformPlanAdminItem) => {
      await api.post(`/platform/plans/${plan.id}/active`, {
        isActive: !plan.isActive,
        reason: plan.isActive ? 'Archived from public catalog' : 'Re-enabled in public catalog',
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-plans-admin'] });
      void queryClient.invalidateQueries({ queryKey: ['public-plans'] });
      toast({ tone: 'success', title: isEn ? 'Plan visibility updated.' : 'Đã cập nhật trạng thái hiển thị gói.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {isEn ? 'Plans, Pricing & Feature Catalog' : 'Gói dịch vụ, Bảng giá & Danh mục tính năng'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Manage public SaaS plans, validated feature entitlements, and grandfathering rules. Changes sync automatically with /plans and landing pricing.'
              : 'Quản lý bảng giá SaaS, danh mục tính năng chuẩn hóa và chính sách áp dụng kỳ mới. Tự động đồng bộ với /plans và trang bảng giá.'}
          </p>
        </div>
        <Button onClick={openCreate} leftIcon={<Plus className="h-4 w-4" />}>
          {isEn ? 'New Plan' : 'Tạo gói mới'}
        </Button>
      </div>

      {plansQuery.isLoading ? (
        <div className="grid gap-4 md:grid-cols-3">
          {Array.from({ length: 3 }).map((_, i) => (
            <Skeleton key={i} className="h-64 w-full" />
          ))}
        </div>
      ) : !plansQuery.data?.length ? (
        <EmptyState icon={<CreditCard className="h-6 w-6" />} title={isEn ? 'No plans configured' : 'Chưa có gói dịch vụ'} />
      ) : (
        <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
          {plansQuery.data.map((plan) => (
            <Card key={plan.id} className="flex flex-col justify-between space-y-4">
              <div className="space-y-3">
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <div className="flex items-center gap-1.5 flex-wrap">
                      <h2 className="text-ds-base font-semibold text-fg">{plan.name}</h2>
                      <Badge tone="neutral">{plan.code}</Badge>
                      {plan.isPopular && <Badge tone="info">{isEn ? 'Popular' : 'Phổ biến'}</Badge>}
                    </div>
                    <p className="text-ds-xs text-fg-secondary mt-0.5">
                      {plan.planType} · #{plan.displayOrder} · {plan.activeTenantCount} {isEn ? 'tenants' : 'trung tâm'}
                    </p>
                  </div>
                  <Badge tone={plan.isActive ? 'success' : 'danger'}>
                    {plan.isActive ? (isEn ? 'Public' : 'Công khai') : isEn ? 'Archived' : 'Lưu trữ'}
                  </Badge>
                </div>

                <div className="rounded-control bg-surface p-3 space-y-1 text-ds-xs">
                  <div className="flex justify-between">
                    <span className="text-fg-secondary">{isEn ? 'Monthly:' : 'Theo tháng:'}</span>
                    <strong className="text-fg">
                      {formatVnd(plan.monthlyPriceVnd)} (${plan.monthlyPriceUsd})
                    </strong>
                  </div>
                  <div className="flex justify-between">
                    <span className="text-fg-secondary">{isEn ? 'Yearly:' : 'Theo năm:'}</span>
                    <strong className="text-fg">
                      {formatVnd(plan.yearlyPriceVnd)} (${plan.yearlyPriceUsd})
                    </strong>
                  </div>
                </div>

                <div className="grid grid-cols-3 gap-2 text-ds-xs">
                  <div className="rounded-control border border-border p-2">
                    <div className="text-fg-secondary">Users</div>
                    <div className="font-semibold text-fg">{plan.maxUsers.toLocaleString()}</div>
                  </div>
                  <div className="rounded-control border border-border p-2">
                    <div className="text-fg-secondary">Storage</div>
                    <div className="font-semibold text-fg">{formatStorageBytes(plan.maxStorageBytes)}</div>
                  </div>
                  <div className="rounded-control border border-border p-2">
                    <div className="text-fg-secondary">AI / mo</div>
                    <div className="font-semibold text-fg">{plan.aiMonthlyRequests}</div>
                  </div>
                </div>

                <div className="flex flex-wrap gap-1">
                  {plan.features.map((f) => (
                    <Badge key={f} tone="neutral">
                      {f}
                    </Badge>
                  ))}
                </div>
              </div>

              <div className="flex items-center justify-end gap-2 border-t border-border pt-3">
                <Button size="sm" variant="secondary" leftIcon={<Edit className="h-3.5 w-3.5" />} onClick={() => openEdit(plan)}>
                  {isEn ? 'Edit' : 'Chỉnh sửa'}
                </Button>
                <Button
                  size="sm"
                  variant={plan.isActive ? 'secondary' : 'primary'}
                  leftIcon={plan.isActive ? <Archive className="h-3.5 w-3.5" /> : <CheckCircle2 className="h-3.5 w-3.5" />}
                  loading={toggleActiveMutation.isPending}
                  onClick={() => toggleActiveMutation.mutate(plan)}
                >
                  {plan.isActive ? (isEn ? 'Archive' : 'Lưu trữ') : isEn ? 'Restore' : 'Hiển thị lại'}
                </Button>
              </div>
            </Card>
          ))}
        </div>
      )}

      {/* Create / Edit Plan Dialog */}
      <Dialog
        open={editorOpen}
        onOpenChange={setEditorOpen}
        size="lg"
        title={
          editingPlan
            ? isEn
              ? `Edit Plan - ${editingPlan.name}`
              : `Chỉnh sửa gói - ${editingPlan.name}`
            : isEn
              ? 'Create Subscription Plan'
              : 'Tạo gói dịch vụ mới'
        }
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            saveMutation.mutate();
          }}
          className="space-y-4"
        >
          <div className="grid gap-3 sm:grid-cols-3">
            <Input
              label={isEn ? 'Code (slug)' : 'Mã gói (code)'}
              required
              disabled={Boolean(editingPlan)}
              value={code}
              onChange={(e) => setCode(e.target.value.toLowerCase())}
              placeholder="pro-plus"
            />
            <Input
              label={isEn ? 'Display Name' : 'Tên hiển thị'}
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Pro Plus"
            />
            <Select
              label={isEn ? 'Plan Tier' : 'Phân hạng'}
              value={planType}
              onValueChange={(v) => setPlanType(v as 'Trial' | 'Standard' | 'Enterprise')}
              options={[
                { value: 'Trial', label: 'Trial' },
                { value: 'Standard', label: 'Standard' },
                { value: 'Enterprise', label: 'Enterprise' },
              ]}
            />
          </div>

          <div className="grid gap-3 sm:grid-cols-4">
            <Input label="Monthly (VND)" type="number" min={0} value={monthlyPriceVnd} onChange={(e) => setMonthlyPriceVnd(e.target.value)} />
            <Input label="Yearly (VND)" type="number" min={0} value={yearlyPriceVnd} onChange={(e) => setYearlyPriceVnd(e.target.value)} />
            <Input label="Monthly (USD)" type="number" min={0} value={monthlyPriceUsd} onChange={(e) => setMonthlyPriceUsd(e.target.value)} />
            <Input label="Yearly (USD)" type="number" min={0} value={yearlyPriceUsd} onChange={(e) => setYearlyPriceUsd(e.target.value)} />
          </div>

          <div className="grid gap-3 sm:grid-cols-4">
            <Input label={isEn ? 'Trial days' : 'Ngày Trial'} type="number" min={0} max={90} value={trialDays} onChange={(e) => setTrialDays(e.target.value)} />
            <Input label="Max Users" type="number" min={1} value={maxUsers} onChange={(e) => setMaxUsers(e.target.value)} />
            <Input label="Storage (GB)" type="number" min={1} value={maxStorageGb} onChange={(e) => setMaxStorageGb(e.target.value)} />
            <Input label="AI Req/mo" type="number" min={0} value={aiMonthlyRequests} onChange={(e) => setAiMonthlyRequests(e.target.value)} />
          </div>

          <div className="grid gap-3 sm:grid-cols-3 items-center">
            <Input label={isEn ? 'Display Order' : 'Thứ tự hiển thị'} type="number" value={displayOrder} onChange={(e) => setDisplayOrder(e.target.value)} />
            <div className="flex items-center gap-2 pt-5">
              <Switch checked={isPopular} onCheckedChange={setIsPopular} />
              <span className="text-ds-xs text-fg">{isEn ? 'Popular badge' : 'Gắn nhãn Phổ biến'}</span>
            </div>
            <div className="flex items-center gap-2 pt-5">
              <Switch checked={isActive} onCheckedChange={setIsActive} />
              <span className="text-ds-xs text-fg">{isEn ? 'Publicly visible' : 'Hiển thị công khai'}</span>
            </div>
          </div>

          {/* Validated FeatureCatalog Picker */}
          <div className="space-y-2 border-t border-border pt-3">
            <p className="text-ds-xs font-semibold text-fg flex items-center gap-1.5">
              <Sparkles className="h-3.5 w-3.5 text-accent" aria-hidden="true" />
              {isEn ? 'Validated Feature Entitlements (FeatureCatalog)' : 'Danh mục tính năng chuẩn hóa (FeatureCatalog)'}
            </p>
            <div className="grid gap-3 sm:grid-cols-2 max-h-60 overflow-y-auto rounded-control border border-border p-3 bg-surface/40">
              {featuresByGroup.map(([group, defs]) => (
                <div key={group} className="space-y-1.5">
                  <div className="text-[11px] font-semibold uppercase tracking-wider text-fg-secondary">{group}</div>
                  {defs.map((f) => (
                    <Checkbox
                      key={f.key}
                      checked={selectedFeatures.includes(f.key)}
                      onCheckedChange={() => toggleFeature(f.key)}
                      label={`${isEn ? f.nameEn : f.nameVi} (${f.key})`}
                    />
                  ))}
                </div>
              ))}
            </div>
          </div>

          {/* Impact Preview & Grandfathering Policy on Edit */}
          {editingPlan && (
            <div className="rounded-control border border-warning/40 bg-warning/10 p-3 text-ds-xs space-y-2">
              <p className="font-semibold text-warning flex items-center gap-1.5">
                <AlertTriangle className="h-4 w-4 shrink-0" aria-hidden="true" />
                {isEn
                  ? `Affected Organizations: ${impactQuery.data?.length ?? editingPlan.activeTenantCount}`
                  : `Số trung tâm đang dùng gói này: ${impactQuery.data?.length ?? editingPlan.activeTenantCount}`}
              </p>
              {impactQuery.data && impactQuery.data.length > 0 && (
                <p className="text-fg-secondary">
                  {impactQuery.data.slice(0, 6).map((t) => `${t.name} (/t/${t.slug})`).join(', ')}
                  {impactQuery.data.length > 6 ? ` +${impactQuery.data.length - 6}` : ''}
                </p>
              )}
              <p className="text-fg">
                {isEn
                  ? 'Price changes apply only to future renewals/checkouts (already-issued invoices are never altered).'
                  : 'Thay đổi giá chỉ áp dụng cho kỳ thanh toán tiếp theo (không làm sai lệch hóa đơn đã phát hành).'}
              </p>
              <Checkbox
                checked={applyLimitsToExisting}
                onCheckedChange={(v) => setApplyLimitsToExisting(Boolean(v))}
                label={
                  isEn
                    ? 'Also propagate new MaxUsers/MaxStorage limits to existing tenants on this plan'
                    : 'Đồng bộ ngay giới hạn MaxUsers/Dung lượng mới xuống các trung tâm đang dùng gói này'
                }
              />
              <Input
                label={isEn ? 'Change reason (audit)' : 'Lý do thay đổi (ghi audit)'}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder={isEn ? 'E.g. Q1 pricing update' : 'VD: Điều chỉnh bảng giá Quý 1'}
              />
            </div>
          )}

          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setEditorOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={saveMutation.isPending}>
              {editingPlan ? (isEn ? 'Save Plan Changes' : 'Lưu thay đổi gói') : isEn ? 'Create Plan' : 'Tạo gói'}
            </Button>
          </div>
        </form>
      </Dialog>

      {catalogQuery.data && <FeatureRollouts features={catalogQuery.data} />}
    </div>
  );
}
