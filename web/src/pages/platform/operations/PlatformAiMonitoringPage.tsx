import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bot, Sparkles } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Card, EmptyState, Input, Skeleton, Switch, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';

interface AiMonitoringResponse {
  yearMonth: string;
  totalRequests: number;
  succeededRequests: number;
  failedRequests: number;
  totalPromptTokens: number;
  totalCompletionTokens: number;
  estimatedTotalCostUsd: number;
  publicChatEnabled: boolean;
  publicChatDailyLimit: number;
  byModel: Array<{
    model: string;
    requests: number;
    failedRequests: number;
    promptTokens: number;
    completionTokens: number;
    estimatedCostUsd: number;
  }>;
  topTenants: Array<{
    tenantId: string;
    tenantName: string;
    tenantSlug: string;
    requestsUsed: number;
    monthlyLimit: number;
    utilizationPct: number;
    totalTokens: number;
    estimatedCostUsd: number;
  }>;
}

export function PlatformAiMonitoringPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [yearMonth, setYearMonth] = useState(new Date().toISOString().slice(0, 7));
  const [chatEnabled, setChatEnabled] = useState(true);
  const [chatDailyLimit, setChatDailyLimit] = useState('500');

  const query = useQuery({
    queryKey: ['platform-ai-monitoring', yearMonth],
    queryFn: async () =>
      (await api.get<AiMonitoringResponse>(`/platform/operations/ai-monitoring?yearMonth=${yearMonth}`)).data,
  });

  useEffect(() => {
    if (query.data) {
      setChatEnabled(query.data.publicChatEnabled);
      setChatDailyLimit(String(query.data.publicChatDailyLimit));
    }
  }, [query.data]);

  const updateChatMutation = useMutation({
    mutationFn: async () => {
      await api.put('/platform/operations/settings', {
        settings: {
          'public_chat.enabled': chatEnabled ? 'true' : 'false',
          'public_chat.daily_request_limit': String(Math.max(10, Number(chatDailyLimit) || 500)),
        },
        reason: 'Updated PublicAssistant runtime controls from AI Monitoring',
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-ai-monitoring'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-settings'] });
      toast({ tone: 'success', title: isEn ? 'Public chatbot controls saved.' : 'Đã lưu cấu hình chatbot công khai.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const data = query.data;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg">{isEn ? 'AI Usage & Cost Monitoring' : 'Giám sát AI & Chi phí'}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Aggregated token usage, estimated model cost, quota utilization, and emergency controls for the public chatbot.'
              : 'Tổng hợp lượt gọi/token theo model và trung tâm, ước tính chi phí và công tắc khẩn cấp cho chatbot công khai.'}
          </p>
        </div>
        <div className="w-40">
          <Input type="month" value={yearMonth} onChange={(e) => setYearMonth(e.target.value)} aria-label="Month" />
        </div>
      </div>

      {query.isLoading ? (
        <Skeleton className="h-48 w-full" />
      ) : !data ? (
        <Card className="p-6 text-center text-ds-sm text-danger">{extractErrorMessage(query.error)}</Card>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Card>
              <div className="text-ds-xs text-fg-secondary">{isEn ? 'Total AI Requests' : 'Tổng yêu cầu AI'}</div>
              <div className="text-ds-xl font-semibold text-fg mt-1">{data.totalRequests.toLocaleString()}</div>
              <div className="text-ds-xs text-fg-secondary">
                OK: {data.succeededRequests} · Failed: {data.failedRequests}
              </div>
            </Card>
            <Card>
              <div className="text-ds-xs text-fg-secondary">{isEn ? 'Prompt Tokens' : 'Input Tokens'}</div>
              <div className="text-ds-xl font-semibold text-fg mt-1">{data.totalPromptTokens.toLocaleString()}</div>
            </Card>
            <Card>
              <div className="text-ds-xs text-fg-secondary">{isEn ? 'Completion Tokens' : 'Output Tokens'}</div>
              <div className="text-ds-xl font-semibold text-fg mt-1">{data.totalCompletionTokens.toLocaleString()}</div>
            </Card>
            <Card>
              <div className="text-ds-xs text-fg-secondary">{isEn ? 'Estimated Cost (USD)' : 'Ước tính chi phí (USD)'}</div>
              <div className="text-ds-xl font-semibold text-accent mt-1">${data.estimatedTotalCostUsd.toFixed(4)}</div>
            </Card>
          </div>

          {/* PublicAssistant Emergency Controls */}
          <Card className="space-y-3">
            <h2 className="text-ds-base font-semibold text-fg flex items-center gap-2">
              <Bot className="h-4 w-4 text-accent" aria-hidden="true" />
              {isEn ? 'Public Landing Chatbot Controls (Zero-Deploy)' : 'Điều khiển Chatbot công khai (Không cần deploy)'}
            </h2>
            <form
              onSubmit={(e: FormEvent) => {
                e.preventDefault();
                updateChatMutation.mutate();
              }}
              className="flex flex-wrap items-end gap-4"
            >
              <div className="flex items-center gap-2 pb-2">
                <Switch checked={chatEnabled} onCheckedChange={setChatEnabled} />
                <span className="text-ds-sm text-fg">
                  {chatEnabled ? (isEn ? 'Enabled' : 'Đang bật') : isEn ? 'Disabled (Emergency Off)' : 'Đang tắt khẩn cấp'}
                </span>
              </div>
              <div className="w-48">
                <Input
                  label={isEn ? 'Daily global request cap' : 'Trần yêu cầu / ngày'}
                  type="number"
                  min={10}
                  value={chatDailyLimit}
                  onChange={(e) => setChatDailyLimit(e.target.value)}
                />
              </div>
              <Button type="submit" size="sm" loading={updateChatMutation.isPending}>
                {isEn ? 'Save Controls' : 'Lưu cấu hình'}
              </Button>
            </form>
          </Card>

          <div className="grid gap-4 lg:grid-cols-2">
            <Card className="space-y-3">
              <h2 className="text-ds-base font-semibold text-fg flex items-center gap-1.5">
                <Sparkles className="h-4 w-4 text-accent" aria-hidden="true" />
                {isEn ? 'Breakdown by Model' : 'Chi tiết theo Model'}
              </h2>
              {data.byModel.length === 0 ? (
                <EmptyState title={isEn ? 'No AI usage recorded this month' : 'Chưa có lượt gọi AI trong tháng này'} />
              ) : (
                <table className="w-full text-left text-ds-xs">
                  <thead className="border-b border-border text-fg-secondary">
                    <tr>
                      <th className="py-2">Model</th>
                      <th className="py-2 text-right">Requests</th>
                      <th className="py-2 text-right">Tokens</th>
                      <th className="py-2 text-right">Est. USD</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {data.byModel.map((m) => (
                      <tr key={m.model}>
                        <td className="py-2 font-mono">{m.model}</td>
                        <td className="py-2 text-right">{m.requests}</td>
                        <td className="py-2 text-right">{(m.promptTokens + m.completionTokens).toLocaleString()}</td>
                        <td className="py-2 text-right font-semibold">${m.estimatedCostUsd.toFixed(4)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </Card>

            <Card className="space-y-3">
              <h2 className="text-ds-base font-semibold text-fg">{isEn ? 'Top Tenants by AI Usage' : 'Top trung tâm dùng AI nhiều nhất'}</h2>
              {data.topTenants.length === 0 ? (
                <EmptyState title={isEn ? 'No tenant AI activity' : 'Chưa có trung tâm nào dùng AI trong tháng'} />
              ) : (
                <table className="w-full text-left text-ds-xs">
                  <thead className="border-b border-border text-fg-secondary">
                    <tr>
                      <th className="py-2">{isEn ? 'Organization' : 'Trung tâm'}</th>
                      <th className="py-2 text-right">{isEn ? 'Quota' : 'Hạn mức'}</th>
                      <th className="py-2 text-right">Est. USD</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {data.topTenants.map((t) => (
                      <tr key={t.tenantId}>
                        <td className="py-2">
                          <Link to={to(`/platform/tenants/${t.tenantId}`)} className="font-semibold text-fg hover:text-accent hover:underline">
                            {t.tenantName}
                          </Link>
                        </td>
                        <td className="py-2 text-right">
                          {t.requestsUsed} / {t.monthlyLimit}{' '}
                          {t.utilizationPct >= 80 && <Badge tone="warning">{t.utilizationPct}%</Badge>}
                        </td>
                        <td className="py-2 text-right font-mono">${t.estimatedCostUsd.toFixed(4)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </Card>
          </div>
        </>
      )}
    </div>
  );
}
