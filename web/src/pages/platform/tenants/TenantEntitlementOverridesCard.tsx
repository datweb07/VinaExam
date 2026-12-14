import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus, Sliders, Trash2 } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Dialog, Input, Select, useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatShortDate } from '../shared/types';

interface OverrideItem {
  id: string;
  tenantId: string;
  overrideType: 'FeatureEnable' | 'FeatureDisable' | 'MaxUsers' | 'MaxStorageBytes' | 'AiMonthlyRequests';
  featureKey?: string | null;
  numericValue?: number | null;
  reason: string;
  expiresAt?: string | null;
  isActive: boolean;
  createdByEmail: string;
  createdAt: string;
}

interface FeatureCatalogItem {
  key: string;
  nameVi: string;
  nameEn: string;
}

export function TenantEntitlementOverridesCard({ tenantId }: { tenantId: string }) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [open, setOpen] = useState(false);
  const [overrideType, setOverrideType] = useState<OverrideItem['overrideType']>('FeatureEnable');
  const [featureKey, setFeatureKey] = useState('ai.question_gen');
  const [numericValue, setNumericValue] = useState('1000');
  const [expiresAt, setExpiresAt] = useState('');
  const [reason, setReason] = useState('');

  const overridesQuery = useQuery({
    queryKey: ['platform-tenant-overrides', tenantId],
    queryFn: async () => (await api.get<OverrideItem[]>(`/platform/tenants/${tenantId}/overrides`)).data,
  });

  const catalogQuery = useQuery({
    queryKey: ['platform-feature-catalog'],
    queryFn: async () => (await api.get<FeatureCatalogItem[]>('/platform/plans/feature-catalog')).data,
    staleTime: 300_000,
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      const isFeature = overrideType === 'FeatureEnable' || overrideType === 'FeatureDisable';
      const parsedNum = overrideType === 'MaxStorageBytes'
        ? Math.round((Number(numericValue) || 1) * 1024 * 1024 * 1024)
        : Number(numericValue);
      await api.post(`/platform/tenants/${tenantId}/overrides`, {
        overrideType,
        featureKey: isFeature ? featureKey : null,
        numericValue: isFeature ? null : parsedNum,
        reason: reason.trim(),
        expiresAt: expiresAt ? new Date(`${expiresAt}T23:59:59Z`).toISOString() : null,
      });
    },
    onSuccess: () => {
      setOpen(false);
      setReason('');
      void queryClient.invalidateQueries({ queryKey: ['platform-tenant-overrides', tenantId] });
      toast({ tone: 'success', title: isEn ? 'Tenant override applied.' : 'Đã áp dụng ghi đè cho trung tâm.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const revokeMutation = useMutation({
    mutationFn: async (overrideId: string) => {
      await api.delete(`/platform/tenants/${tenantId}/overrides/${overrideId}?reason=Revoked+by+SuperAdmin`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-tenant-overrides', tenantId] });
      toast({ tone: 'info', title: isEn ? 'Override revoked.' : 'Đã thu hồi ghi đè.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const isFeatureMode = overrideType === 'FeatureEnable' || overrideType === 'FeatureDisable';

  return (
    <Card className="space-y-3">
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-ds-base font-semibold text-fg flex items-center gap-1.5">
          <Sliders className="h-4 w-4 text-accent" aria-hidden="true" />
          {isEn ? 'Per-Tenant Entitlement Overrides' : 'Ghi đè tính năng & hạn mức riêng'}
        </h2>
        <Button size="sm" variant="secondary" leftIcon={<Plus className="h-3.5 w-3.5" />} onClick={() => setOpen(true)}>
          {isEn ? 'Add Override' : 'Thêm ghi đè'}
        </Button>
      </div>

      {!overridesQuery.data?.length ? (
        <p className="text-ds-xs text-fg-secondary">
          {isEn ? 'No custom overrides. Tenant inherits its catalog plan.' : 'Chưa có ghi đè riêng. Trung tâm đang dùng đúng cấu hình gói.'}
        </p>
      ) : (
        <div className="divide-y divide-border rounded-control border border-border">
          {overridesQuery.data.map((ov) => (
            <div key={ov.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-ds-xs">
              <div className="space-y-0.5">
                <div className="flex items-center gap-1.5 flex-wrap">
                  <Badge tone={ov.isActive ? 'info' : 'neutral'}>{ov.overrideType}</Badge>
                  <span className="font-mono font-semibold text-fg">
                    {ov.featureKey ?? ov.numericValue?.toLocaleString()}
                  </span>
                  {ov.expiresAt && (
                    <span className="text-fg-secondary">
                      · {isEn ? 'Expires' : 'Hết hạn'}: {formatShortDate(ov.expiresAt, i18n.language)}
                    </span>
                  )}
                </div>
                <p className="text-fg-secondary">{ov.reason} ({ov.createdByEmail})</p>
              </div>
              {ov.isActive && (
                <Button size="sm" variant="secondary" leftIcon={<Trash2 className="h-3.5 w-3.5" />} onClick={() => revokeMutation.mutate(ov.id)}>
                  {isEn ? 'Revoke' : 'Thu hồi'}
                </Button>
              )}
            </div>
          ))}
        </div>
      )}

      <Dialog open={open} onOpenChange={setOpen} title={isEn ? 'Add Entitlement Override' : 'Thêm ghi đè tính năng / hạn mức'}>
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createMutation.mutate();
          }}
          className="space-y-4"
        >
          <Select
            label={isEn ? 'Override Type' : 'Loại ghi đè'}
            value={overrideType}
            onValueChange={(v) => setOverrideType(v as OverrideItem['overrideType'])}
            options={[
              { value: 'FeatureEnable', label: isEn ? 'Enable Feature' : 'Bật thêm tính năng' },
              { value: 'FeatureDisable', label: isEn ? 'Disable Feature' : 'Tắt tính năng' },
              { value: 'MaxUsers', label: isEn ? 'Temporary Max Users' : 'Nới giới hạn Users' },
              { value: 'MaxStorageBytes', label: isEn ? 'Temporary Max Storage (GB)' : 'Nới dung lượng (GB)' },
              { value: 'AiMonthlyRequests', label: isEn ? 'Temporary AI Quota / mo' : 'Nới hạn mức AI / tháng' },
            ]}
          />
          {isFeatureMode ? (
            <Select
              label={isEn ? 'Feature Key (FeatureCatalog)' : 'Tính năng (FeatureCatalog)'}
              value={featureKey}
              onValueChange={setFeatureKey}
              options={(catalogQuery.data ?? []).map((f) => ({
                value: f.key,
                label: `${isEn ? f.nameEn : f.nameVi} (${f.key})`,
              }))}
            />
          ) : (
            <Input
              label={overrideType === 'MaxStorageBytes' ? 'Storage (GB)' : isEn ? 'Numeric Limit' : 'Giá trị giới hạn'}
              type="number"
              min={1}
              required
              value={numericValue}
              onChange={(e) => setNumericValue(e.target.value)}
            />
          )}
          <Input
            label={isEn ? 'Expires on (optional)' : 'Ngày hết hạn (tùy chọn)'}
            type="date"
            value={expiresAt}
            onChange={(e) => setExpiresAt(e.target.value)}
          />
          <Input
            label={isEn ? 'Reason (required)' : 'Lý do ghi đè (bắt buộc)'}
            required
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            placeholder={isEn ? 'E.g. 14-day AI pilot for center' : 'VD: Cấp thử nghiệm AI 14 ngày'}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={createMutation.isPending} disabled={reason.trim().length < 3}>
              {isEn ? 'Apply Override' : 'Áp dụng ghi đè'}
            </Button>
          </div>
        </form>
      </Dialog>
    </Card>
  );
}
