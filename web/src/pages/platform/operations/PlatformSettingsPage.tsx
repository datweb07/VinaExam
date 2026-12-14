import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save, Settings, ShieldCheck } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Input, Skeleton, useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime } from '../shared/types';

interface PlatformSettingItem {
  key: string;
  effectiveValue: string;
  source: 'Database' | 'Environment' | string;
  defaultValue: string;
  valueType: string;
  updatedAt?: string | null;
  updatedByEmail?: string | null;
}

export function PlatformSettingsPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [draft, setDraft] = useState<Record<string, string>>({});
  const [reason, setReason] = useState('');

  const query = useQuery({
    queryKey: ['platform-settings'],
    queryFn: async () => (await api.get<PlatformSettingItem[]>('/platform/operations/settings')).data,
  });

  useEffect(() => {
    if (query.data) {
      const next: Record<string, string> = {};
      for (const item of query.data) {
        next[item.key] = item.effectiveValue;
      }
      setDraft(next);
    }
  }, [query.data]);

  const saveMutation = useMutation({
    mutationFn: async () => {
      const changed: Record<string, string> = {};
      for (const item of query.data ?? []) {
        if ((draft[item.key] ?? '') !== item.effectiveValue) {
          changed[item.key] = draft[item.key] ?? '';
        }
      }
      if (Object.keys(changed).length === 0) return 0;
      return (await api.put<number>('/platform/operations/settings', {
        settings: changed,
        reason: reason.trim() || null,
      })).data;
    },
    onSuccess: (count) => {
      setReason('');
      void queryClient.invalidateQueries({ queryKey: ['platform-settings'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-ai-monitoring'] });
      toast({
        tone: 'success',
        title: count
          ? isEn
            ? `Saved ${count} platform setting(s).`
            : `Đã lưu ${count} cài đặt nền tảng.`
          : isEn
            ? 'No changes detected.'
            : 'Không có thay đổi nào.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const changedCount = (query.data ?? []).filter((item) => (draft[item.key] ?? '') !== item.effectiveValue).length;

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
          <Settings className="h-5 w-5 text-accent" aria-hidden="true" />
          {isEn ? 'Platform Runtime Settings' : 'Cài đặt Nền tảng'}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {isEn
            ? 'Non-secret operational configuration with live Database vs Environment source tracking. Secrets (JWT, SePay API keys, DB passwords) stay strictly in environment variables.'
            : 'Cấu hình vận hành an toàn (hiển thị rõ nguồn Database hay Environment). Mọi bí mật (JWT, SePay API key, mật khẩu DB) chỉ lưu ở biến môi trường.'}
        </p>
      </div>

      <Card className="border-border bg-surface/60 text-ds-xs text-fg-secondary flex items-center gap-2">
        <ShieldCheck className="h-4 w-4 text-accent shrink-0" aria-hidden="true" />
        <span>
          {isEn
            ? 'Every change is recorded in the Platform Audit Log with before/after values (ADR-039).'
            : 'Mọi thay đổi đều được ghi đầy đủ giá trị trước/sau vào Nhật ký nền tảng (ADR-039).'}
        </span>
      </Card>

      {query.isLoading ? (
        <Skeleton className="h-64 w-full" />
      ) : (
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            saveMutation.mutate();
          }}
          className="space-y-4"
        >
          <Card padding="none" className="overflow-x-auto">
            <table className="w-full min-w-[780px] text-left text-ds-xs">
              <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
                <tr>
                  <th className="px-4 py-3">{isEn ? 'Setting Key' : 'Khóa cấu hình'}</th>
                  <th className="px-4 py-3">{isEn ? 'Effective Value' : 'Giá trị hiệu lực'}</th>
                  <th className="px-4 py-3">{isEn ? 'Source' : 'Nguồn'}</th>
                  <th className="px-4 py-3">{isEn ? 'Env Default' : 'Mặc định Env'}</th>
                  <th className="px-4 py-3">{isEn ? 'Last Updated' : 'Cập nhật cuối'}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {(query.data ?? []).map((item) => (
                  <tr key={item.key}>
                    <td className="px-4 py-2.5 font-mono font-semibold text-fg whitespace-nowrap">
                      {item.key}
                      <span className="ml-1.5 text-[10px] font-normal text-fg-secondary">({item.valueType})</span>
                    </td>
                    <td className="px-4 py-2 min-w-[260px]">
                      <Input
                        value={draft[item.key] ?? ''}
                        onChange={(e) => setDraft((prev) => ({ ...prev, [item.key]: e.target.value }))}
                        aria-label={item.key}
                      />
                    </td>
                    <td className="px-4 py-2.5 whitespace-nowrap">
                      <Badge tone={item.source === 'Database' ? 'info' : 'neutral'}>{item.source}</Badge>
                    </td>
                    <td className="px-4 py-2.5 font-mono text-fg-secondary max-w-[180px] truncate" title={item.defaultValue}>
                      {item.defaultValue || '—'}
                    </td>
                    <td className="px-4 py-2.5 text-fg-secondary whitespace-nowrap">
                      {item.updatedAt
                        ? `${formatDateTime(item.updatedAt, i18n.language)} (${item.updatedByEmail ?? ''})`
                        : '—'}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Card>

          <Card className="flex flex-wrap items-end justify-between gap-3">
            <div className="flex-1 min-w-[240px]">
              <Input
                label={isEn ? 'Audit reason for setting change' : 'Lý do thay đổi cài đặt (ghi nhật ký)'}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder={isEn ? 'E.g. Adjust trial duration & legal entity details' : 'VD: Cập nhật thông tin pháp nhân và ngày dùng thử'}
              />
            </div>
            <Button type="submit" leftIcon={<Save className="h-4 w-4" />} loading={saveMutation.isPending} disabled={changedCount === 0}>
              {isEn ? `Save ${changedCount} Change(s)` : `Lưu ${changedCount} thay đổi`}
            </Button>
          </Card>
        </form>
      )}
    </div>
  );
}
