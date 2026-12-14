import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus, Tag } from 'lucide-react';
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
  Skeleton,
  useToast,
} from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatShortDate, formatVnd } from '../shared/types';

interface PlatformCouponItem {
  id: string;
  code: string;
  name: string;
  discountType: 'Percent' | 'FixedVnd';
  discountValue: number;
  maxDiscountVnd?: number | null;
  applicablePlanCodesCsv?: string | null;
  applicableBillingCycle?: 'Monthly' | 'Yearly' | null;
  validFrom?: string | null;
  validUntil?: string | null;
  maxRedemptions?: number | null;
  maxRedemptionsPerTenant: number;
  redemptionCount: number;
  isActive: boolean;
  createdAt: string;
}

export function PlatformCouponsPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [createOpen, setCreateOpen] = useState(false);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [discountType, setDiscountType] = useState<'Percent' | 'FixedVnd'>('Percent');
  const [discountValue, setDiscountValue] = useState('15');
  const [maxDiscountVnd, setMaxDiscountVnd] = useState('');
  const [applicablePlans, setApplicablePlans] = useState('');
  const [cycle, setCycle] = useState('ALL');
  const [validUntil, setValidUntil] = useState('');
  const [maxRedemptions, setMaxRedemptions] = useState('');
  const [maxPerTenant, setMaxPerTenant] = useState('1');

  const couponsQuery = useQuery({
    queryKey: ['platform-coupons'],
    queryFn: async () => (await api.get<PlatformCouponItem[]>('/platform-billing/admin/coupons')).data,
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      await api.post('/platform-billing/admin/coupons', {
        code: code.trim().toUpperCase(),
        name: name.trim(),
        discountType,
        discountValue: Number(discountValue),
        maxDiscountVnd: maxDiscountVnd ? Number(maxDiscountVnd) : null,
        applicablePlanCodesCsv: applicablePlans.trim() || null,
        applicableBillingCycle: cycle === 'ALL' ? null : cycle,
        validUntil: validUntil ? new Date(`${validUntil}T23:59:59Z`).toISOString() : null,
        maxRedemptions: maxRedemptions ? Number(maxRedemptions) : null,
        maxRedemptionsPerTenant: Number(maxPerTenant) || 1,
      });
    },
    onSuccess: () => {
      setCreateOpen(false);
      setCode('');
      setName('');
      void queryClient.invalidateQueries({ queryKey: ['platform-coupons'] });
      toast({ tone: 'success', title: isEn ? 'Promo code created.' : 'Đã tạo mã khuyến mãi nền tảng.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const toggleMutation = useMutation({
    mutationFn: async (c: PlatformCouponItem) => {
      await api.post(`/platform-billing/admin/coupons/${c.id}/active`, { isActive: !c.isActive });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-coupons'] });
      toast({ tone: 'success', title: isEn ? 'Promo code status updated.' : 'Đã cập nhật trạng thái mã.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">
            {isEn ? 'Platform Promo Codes' : 'Mã khuyến mãi nền tảng'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Create percentage or fixed VND promo codes applied at SaaS subscription checkout.'
              : 'Tạo mã giảm giá % hoặc VND cố định áp dụng khi trung tâm thanh toán nâng cấp gói SaaS.'}
          </p>
        </div>
        <Button onClick={() => setCreateOpen(true)} leftIcon={<Plus className="h-4 w-4" />}>
          {isEn ? 'New Promo Code' : 'Tạo mã khuyến mãi'}
        </Button>
      </div>

      {couponsQuery.isLoading ? (
        <Skeleton className="h-48 w-full" />
      ) : !couponsQuery.data?.length ? (
        <EmptyState icon={<Tag className="h-6 w-6" />} title={isEn ? 'No promo codes yet' : 'Chưa có mã khuyến mãi nào'} />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full min-w-[780px] text-left text-ds-sm">
            <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3">{isEn ? 'Code' : 'Mã'}</th>
                <th className="px-4 py-3">{isEn ? 'Campaign' : 'Chương trình'}</th>
                <th className="px-4 py-3">{isEn ? 'Discount' : 'Mức giảm'}</th>
                <th className="px-4 py-3">{isEn ? 'Scope' : 'Phạm vi'}</th>
                <th className="px-4 py-3">{isEn ? 'Usage' : 'Lượt dùng'}</th>
                <th className="px-4 py-3">{isEn ? 'Expires' : 'Hạn dùng'}</th>
                <th className="px-4 py-3">{isEn ? 'Status' : 'Trạng thái'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Action' : 'Thao tác'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {couponsQuery.data.map((c) => (
                <tr key={c.id} className="hover:bg-surface/60">
                  <td className="px-4 py-2.5 font-mono text-ds-xs font-semibold">{c.code}</td>
                  <td className="px-4 py-2.5 text-ds-xs">{c.name}</td>
                  <td className="px-4 py-2.5 text-ds-xs font-medium">
                    {c.discountType === 'Percent'
                      ? `${c.discountValue}%${c.maxDiscountVnd ? ` (max ${formatVnd(c.maxDiscountVnd)})` : ''}`
                      : formatVnd(c.discountValue)}
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs text-fg-secondary">
                    {c.applicablePlanCodesCsv || (isEn ? 'All plans' : 'Mọi gói')} ·{' '}
                    {c.applicableBillingCycle || (isEn ? 'All cycles' : 'Mọi chu kỳ')}
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs">
                    {c.redemptionCount} / {c.maxRedemptions ?? '∞'} ({c.maxRedemptionsPerTenant}/tenant)
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs text-fg-secondary">
                    {formatShortDate(c.validUntil, i18n.language)}
                  </td>
                  <td className="px-4 py-2.5">
                    <Badge tone={c.isActive ? 'success' : 'danger'}>
                      {c.isActive ? (isEn ? 'Active' : 'Đang bật') : isEn ? 'Inactive' : 'Đã tắt'}
                    </Badge>
                  </td>
                  <td className="px-4 py-2.5 text-right">
                    <Button size="sm" variant="secondary" onClick={() => toggleMutation.mutate(c)}>
                      {c.isActive ? (isEn ? 'Deactivate' : 'Tắt') : isEn ? 'Activate' : 'Bật lại'}
                    </Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}

      <Dialog open={createOpen} onOpenChange={setCreateOpen} title={isEn ? 'Create Platform Promo Code' : 'Tạo mã khuyến mãi nền tảng'}>
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createMutation.mutate();
          }}
          className="space-y-4"
        >
          <div className="grid grid-cols-2 gap-3">
            <Input label={isEn ? 'Code' : 'Mã giảm giá'} required value={code} onChange={(e) => setCode(e.target.value.toUpperCase())} placeholder="LAUNCH20" />
            <Input label={isEn ? 'Name' : 'Tên chương trình'} required value={name} onChange={(e) => setName(e.target.value)} placeholder="Ưu đãi khai trương" />
          </div>
          <div className="grid grid-cols-3 gap-3">
            <Select
              label={isEn ? 'Type' : 'Loại giảm'}
              value={discountType}
              onValueChange={(v) => setDiscountType(v as 'Percent' | 'FixedVnd')}
              options={[
                { value: 'Percent', label: '%' },
                { value: 'FixedVnd', label: 'VND' },
              ]}
            />
            <Input label={isEn ? 'Value' : 'Mức giảm'} type="number" min={1} required value={discountValue} onChange={(e) => setDiscountValue(e.target.value)} />
            <Input label={isEn ? 'Max cap (VND)' : 'Giảm tối đa (VND)'} type="number" min={0} value={maxDiscountVnd} onChange={(e) => setMaxDiscountVnd(e.target.value)} />
          </div>
          <div className="grid grid-cols-2 gap-3">
            <Input label={isEn ? 'Plans (csv, blank=all)' : 'Gói áp dụng (vd: pro,max)'} value={applicablePlans} onChange={(e) => setApplicablePlans(e.target.value)} placeholder="pro,max" />
            <Select
              label={isEn ? 'Billing Cycle' : 'Chu kỳ'}
              value={cycle}
              onValueChange={setCycle}
              options={[
                { value: 'ALL', label: isEn ? 'All cycles' : 'Mọi chu kỳ' },
                { value: 'Monthly', label: 'Monthly' },
                { value: 'Yearly', label: 'Yearly' },
              ]}
            />
          </div>
          <div className="grid grid-cols-3 gap-3">
            <Input label={isEn ? 'Expires on' : 'Hạn dùng'} type="date" value={validUntil} onChange={(e) => setValidUntil(e.target.value)} />
            <Input label={isEn ? 'Total cap' : 'Tổng lượt dùng'} type="number" min={1} value={maxRedemptions} onChange={(e) => setMaxRedemptions(e.target.value)} />
            <Input label={isEn ? 'Per tenant' : 'Tối đa/trung tâm'} type="number" min={1} value={maxPerTenant} onChange={(e) => setMaxPerTenant(e.target.value)} />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setCreateOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={createMutation.isPending}>
              {isEn ? 'Create Promo Code' : 'Tạo mã'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
