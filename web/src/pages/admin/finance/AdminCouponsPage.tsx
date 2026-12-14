import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus, Tag, Trash2 } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Select,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { DiscountCouponDto, DiscountType } from '../../../lib/types';

export function AdminCouponsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [createOpen, setCreateOpen] = useState(false);
  const [deleteTarget, setDeleteTarget] = useState<DiscountCouponDto | null>(null);

  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [discountType, setDiscountType] = useState<DiscountType>('Percent');
  const [value, setValue] = useState(10);
  const [maxDiscount, setMaxDiscount] = useState('');
  const [minOrder, setMinOrder] = useState('');
  const [maxRedemptions, setMaxRedemptions] = useState('');
  const [validFrom, setValidFrom] = useState('');
  const [validTo, setValidTo] = useState('');

  const couponsQuery = useQuery({
    queryKey: ['admin-coupons'],
    queryFn: async () => (await api.get<DiscountCouponDto[]>('/invoices/coupons')).data,
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      await api.post('/invoices/coupons', {
        code: code.trim().toUpperCase(),
        name: name.trim(),
        discountType,
        value,
        maxDiscountAmount: maxDiscount ? Number(maxDiscount) : null,
        minOrderAmount: minOrder ? Number(minOrder) : null,
        maxRedemptions: maxRedemptions ? Number(maxRedemptions) : null,
        validFrom: validFrom ? new Date(validFrom).toISOString() : null,
        validTo: validTo ? new Date(validTo).toISOString() : null,
      });
    },
    onSuccess: () => {
      setCreateOpen(false);
      setCode('');
      setName('');
      setMaxDiscount('');
      setMinOrder('');
      setMaxRedemptions('');
      setValidFrom('');
      setValidTo('');
      toast({ tone: 'success', title: t('finance.couponCreated') });
      void queryClient.invalidateQueries({ queryKey: ['admin-coupons'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteMutation = useMutation({
    mutationFn: async (couponId: string) => {
      await api.delete(`/invoices/coupons/${couponId}`);
    },
    onSuccess: () => {
      setDeleteTarget(null);
      toast({ tone: 'info', title: t('finance.couponDeactivated') });
      void queryClient.invalidateQueries({ queryKey: ['admin-coupons'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const coupons = couponsQuery.data ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.coupons') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.coupons')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('finance.couponsSubtitle')}</p>
        </div>

        <Button
          variant="accent"
          size="sm"
          leftIcon={<Plus className="h-4 w-4" />}
          onClick={() => setCreateOpen(true)}
        >
          {t('finance.createCoupon')}
        </Button>
      </div>

      {couponsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(couponsQuery.error)}
          onRetry={() => void couponsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : couponsQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : coupons.length === 0 ? (
        <Card>
          <EmptyState icon={<Tag className="h-5 w-5" />} title={t('common.noData')} />
        </Card>
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full text-left text-ds-sm">
            <thead className="border-b border-border bg-surface text-ds-xs font-semibold uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3">{t('finance.couponCode')}</th>
                <th className="px-4 py-3">{t('finance.couponName')}</th>
                <th className="px-4 py-3">{t('finance.discountValue')}</th>
                <th className="px-4 py-3">{t('finance.redemptions')}</th>
                <th className="px-4 py-3">{t('finance.validity')}</th>
                <th className="px-4 py-3">{t('common.status')}</th>
                <th className="px-4 py-3 text-right">{t('common.actions')}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border-subtle">
              {coupons.map((c) => (
                <tr key={c.id} className="hover:bg-surface-hover/50">
                  <td className="px-4 py-3 font-mono font-semibold text-fg">{c.code}</td>
                  <td className="px-4 py-3 text-fg">{c.name}</td>
                  <td className="px-4 py-3 tabular-nums font-medium text-fg">
                    {c.discountType === 'Percent'
                      ? `${c.value}%${c.maxDiscountAmount ? ` (max ${c.maxDiscountAmount.toLocaleString(intlLocale)} ₫)` : ''}`
                      : `${c.value.toLocaleString(intlLocale)} ₫`}
                  </td>
                  <td className="px-4 py-3 tabular-nums text-fg-secondary">
                    {c.redeemedCount}
                    {c.maxRedemptions ? ` / ${c.maxRedemptions}` : ' / ∞'}
                  </td>
                  <td className="px-4 py-3 text-ds-xs text-fg-secondary">
                    {c.validFrom ? new Date(c.validFrom).toLocaleDateString(intlLocale) : '-'}
                    {' → '}
                    {c.validTo ? new Date(c.validTo).toLocaleDateString(intlLocale) : '-'}
                  </td>
                  <td className="px-4 py-3">
                    <Badge tone={c.isActive ? 'success' : 'neutral'}>
                      {c.isActive ? t('finance.active') : t('finance.inactive')}
                    </Badge>
                  </td>
                  <td className="px-4 py-3 text-right">
                    {c.isActive && (
                      <Button
                        size="sm"
                        variant="text"
                        className="text-danger hover:bg-danger-bg"
                        leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                        onClick={() => setDeleteTarget(c)}
                      >
                        {t('finance.deactivate')}
                      </Button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}

      {/* Create Coupon Dialog */}
      <Dialog open={createOpen} onOpenChange={setCreateOpen} title={t('finance.createCoupon')} size="md">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createMutation.mutate();
          }}
          className="space-y-3"
        >
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={t('finance.couponCode')}
              required
              placeholder="SCHOLARSHIP20"
              value={code}
              onChange={(e) => setCode(e.target.value)}
            />
            <Input label={t('finance.couponName')} required value={name} onChange={(e) => setName(e.target.value)} />
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <Select
              label={t('finance.discountType')}
              value={discountType}
              onValueChange={(v) => setDiscountType(v as DiscountType)}
              options={[
                { value: 'Percent', label: t('finance.percentType') },
                { value: 'FixedAmount', label: t('finance.fixedType') },
              ]}
            />
            <Input
              label={t('finance.discountValue')}
              type="number"
              min={1}
              max={discountType === 'Percent' ? 100 : undefined}
              required
              value={value}
              onChange={(e) => setValue(Number(e.target.value))}
            />
          </div>
          <div className="grid gap-3 sm:grid-cols-3">
            <Input
              label={t('finance.maxDiscountOptional')}
              type="number"
              min={0}
              value={maxDiscount}
              onChange={(e) => setMaxDiscount(e.target.value)}
            />
            <Input
              label={t('finance.minOrderOptional')}
              type="number"
              min={0}
              value={minOrder}
              onChange={(e) => setMinOrder(e.target.value)}
            />
            <Input
              label={t('finance.maxRedemptionsOptional')}
              type="number"
              min={1}
              value={maxRedemptions}
              onChange={(e) => setMaxRedemptions(e.target.value)}
            />
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={t('finance.validFromOptional')}
              type="datetime-local"
              value={validFrom}
              onChange={(e) => setValidFrom(e.target.value)}
            />
            <Input
              label={t('finance.validToOptional')}
              type="datetime-local"
              value={validTo}
              onChange={(e) => setValidTo(e.target.value)}
            />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCreateOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onOpenChange={(open) => !open && setDeleteTarget(null)}
        title={t('finance.deactivateCouponTitle')}
        description={t('finance.deactivateCouponDesc', { code: deleteTarget?.code ?? '' })}
        confirmLabel={t('finance.deactivate')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={deleteMutation.isPending}
        onConfirm={() => {
          if (deleteTarget) deleteMutation.mutate(deleteTarget.id);
        }}
      />
    </div>
  );
}
