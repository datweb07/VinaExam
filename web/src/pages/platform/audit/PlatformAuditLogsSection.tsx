import { useQuery } from '@tanstack/react-query';
import { Download, Eye, Search, ShieldCheck } from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  Dialog,
  EmptyState,
  Input,
  Pagination,
  Select,
  Skeleton,
  useToast,
} from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import type { AuditLogDto, PagedResult } from '../../../lib/types';
import {
  downloadPlatformCsv,
  formatDateTime,
  formatJsonPretty,
  type PlatformTenantSummary,
} from '../shared/types';

const PAGE_SIZE = 25;

export function PlatformAuditLogsSection() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { toast } = useToast();

  const [actionFilter, setActionFilter] = useState('');
  const [tenantFilter, setTenantFilter] = useState('ALL');
  const [actorEmail, setActorEmail] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [page, setPage] = useState(1);
  const [exporting, setExporting] = useState(false);
  const [detailLog, setDetailLog] = useState<AuditLogDto | null>(null);

  const tenantsQuery = useQuery({
    queryKey: ['platform-tenants'],
    queryFn: async () => (await api.get<PlatformTenantSummary[]>('/platform/tenants')).data,
    staleTime: 60_000,
  });

  const filterParams = useMemo(() => {
    const params = new URLSearchParams();
    if (tenantFilter !== 'ALL') params.set('tenantId', tenantFilter);
    if (actionFilter.trim()) params.set('action', actionFilter.trim());
    if (actorEmail.trim()) params.set('actorEmail', actorEmail.trim());
    if (fromDate) params.set('fromUtc', new Date(`${fromDate}T00:00:00Z`).toISOString());
    if (toDate) params.set('toUtc', new Date(`${toDate}T23:59:59Z`).toISOString());
    return params;
  }, [actionFilter, actorEmail, fromDate, tenantFilter, toDate]);

  const auditQuery = useQuery({
    queryKey: ['platform-audit-logs', filterParams.toString(), page],
    queryFn: async () => {
      const params = new URLSearchParams(filterParams);
      params.set('page', String(page));
      params.set('pageSize', String(PAGE_SIZE));
      return (await api.get<PagedResult<AuditLogDto>>(`/platform/audit-logs?${params.toString()}`)).data;
    },
  });

  async function handleExportCsv() {
    setExporting(true);
    try {
      const qs = filterParams.toString();
      await downloadPlatformCsv(
        `/platform/audit-logs/export.csv${qs ? `?${qs}` : ''}`,
        `vinaexam-platform-audit-${new Date().toISOString().slice(0, 10)}.csv`
      );
      toast({ tone: 'success', title: isEn ? 'Exported platform audit logs.' : 'Đã xuất nhật ký nền tảng (CSV).' });
    } catch (err) {
      toast({ tone: 'danger', title: extractErrorMessage(err) });
    } finally {
      setExporting(false);
    }
  }

  const items = auditQuery.data?.items ?? [];
  const totalCount = auditQuery.data?.totalCount ?? 0;
  const totalPages = Math.max(1, Math.ceil(Math.max(totalCount, items.length) / PAGE_SIZE));

  return (
    <div className="space-y-4">
      <Card className="space-y-3">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
          <Input
            value={actionFilter}
            onChange={(e) => {
              setActionFilter(e.target.value);
              setPage(1);
            }}
            placeholder={isEn ? 'Action (e.g. TenantSuspended)' : 'Hành động (VD: TenantSuspended)'}
            leftIcon={<Search className="h-4 w-4" />}
          />
          <Input
            value={actorEmail}
            onChange={(e) => {
              setActorEmail(e.target.value);
              setPage(1);
            }}
            placeholder={isEn ? 'Actor email...' : 'Email người thực hiện...'}
          />
          <Select
            value={tenantFilter}
            onValueChange={(v) => {
              setTenantFilter(v);
              setPage(1);
            }}
            options={[
              { value: 'ALL', label: isEn ? 'All tenants & platform' : 'Toàn nền tảng & mọi trung tâm' },
              ...(tenantsQuery.data ?? []).map((t) => ({ value: t.id, label: `${t.name} (/t/${t.slug})` })),
            ]}
          />
          <Input
            type="date"
            aria-label={isEn ? 'From date' : 'Từ ngày'}
            value={fromDate}
            onChange={(e) => {
              setFromDate(e.target.value);
              setPage(1);
            }}
          />
          <Input
            type="date"
            aria-label={isEn ? 'To date' : 'Đến ngày'}
            value={toDate}
            onChange={(e) => {
              setToDate(e.target.value);
              setPage(1);
            }}
          />
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2 pt-1">
          <span className="text-ds-xs text-fg-secondary">
            {totalCount >= 0
              ? isEn
                ? `${totalCount.toLocaleString()} log entries`
                : `${totalCount.toLocaleString()} bản ghi nhật ký`
              : ''}
          </span>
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
      </Card>

      {auditQuery.isLoading ? (
        <div className="space-y-2">
          {Array.from({ length: 6 }).map((_, i) => (
            <Skeleton key={i} className="h-11 w-full" />
          ))}
        </div>
      ) : items.length === 0 ? (
        <EmptyState
          icon={<ShieldCheck className="h-6 w-6" />}
          title={isEn ? 'No audit logs match your filters' : 'Không có bản ghi nhật ký phù hợp'}
        />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full min-w-[760px] text-left text-ds-sm">
            <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3">{isEn ? 'Time' : 'Thời gian'}</th>
                <th className="px-4 py-3">{isEn ? 'Actor' : 'Người thực hiện'}</th>
                <th className="px-4 py-3">{isEn ? 'Action' : 'Hành động'}</th>
                <th className="px-4 py-3">{isEn ? 'Entity' : 'Đối tượng'}</th>
                <th className="px-4 py-3">{isEn ? 'IP' : 'Địa chỉ IP'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Diff' : 'Chi tiết'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {items.map((log) => (
                <tr key={log.id} className="hover:bg-surface/60">
                  <td className="px-4 py-2.5 text-ds-xs text-fg-secondary whitespace-nowrap">
                    {formatDateTime(log.occurredAt, i18n.language)}
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs">{log.userEmail || 'System'}</td>
                  <td className="px-4 py-2.5 whitespace-nowrap">
                    <Badge tone="neutral">{log.action}</Badge>
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs font-mono whitespace-nowrap">
                    {log.entityName} ({log.entityId.slice(0, 8)})
                  </td>
                  <td className="px-4 py-2.5 text-ds-xs font-mono text-fg-secondary whitespace-nowrap">
                    {log.ipAddress ?? '-'}
                  </td>
                  <td className="px-4 py-2.5 text-right whitespace-nowrap">
                    <Button
                      size="sm"
                      variant="secondary"
                      leftIcon={<Eye className="h-3.5 w-3.5" />}
                      onClick={() => setDetailLog(log)}
                    >
                      {isEn ? 'View' : 'Xem'}
                    </Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}

      {totalPages > 1 && (
        <div className="flex justify-end">
          <Pagination page={page} totalPages={totalPages} onPageChange={setPage} />
        </div>
      )}

      {/* Before/After Diff Dialog */}
      <Dialog
        open={Boolean(detailLog)}
        onOpenChange={(open) => !open && setDetailLog(null)}
        size="lg"
        title={isEn ? `Audit Detail - ${detailLog?.action ?? ''}` : `Chi tiết nhật ký - ${detailLog?.action ?? ''}`}
      >
        {detailLog && (
          <div className="space-y-4 text-ds-xs">
            <div className="grid grid-cols-2 gap-2 rounded-control bg-surface p-3">
              <div>
                <span className="text-fg-secondary">{isEn ? 'Occurred at' : 'Thời điểm'}</span>
                <p className="font-medium text-fg">{formatDateTime(detailLog.occurredAt, i18n.language)}</p>
              </div>
              <div>
                <span className="text-fg-secondary">{isEn ? 'Actor' : 'Người thực hiện'}</span>
                <p className="font-medium text-fg">{detailLog.userEmail || 'System'}</p>
              </div>
              <div>
                <span className="text-fg-secondary">{isEn ? 'Entity' : 'Đối tượng'}</span>
                <p className="font-mono text-fg">
                  {detailLog.entityName} / {detailLog.entityId}
                </p>
              </div>
              <div>
                <span className="text-fg-secondary">Trace ID / IP</span>
                <p className="font-mono text-fg truncate">
                  {detailLog.traceId ?? '-'} · {detailLog.ipAddress ?? '-'}
                </p>
              </div>
            </div>

            <div className="grid gap-3 md:grid-cols-2">
              <div className="space-y-1">
                <p className="font-semibold text-fg-secondary">{isEn ? 'Before (Old Values)' : 'Giá trị trước (Old)'}</p>
                <pre className="max-h-64 overflow-auto rounded-control border border-border bg-surface p-3 font-mono text-[11px] text-fg whitespace-pre-wrap break-all">
                  {formatJsonPretty(detailLog.oldValues)}
                </pre>
              </div>
              <div className="space-y-1">
                <p className="font-semibold text-fg-secondary">{isEn ? 'After (New Values)' : 'Giá trị sau (New)'}</p>
                <pre className="max-h-64 overflow-auto rounded-control border border-border bg-surface p-3 font-mono text-[11px] text-fg whitespace-pre-wrap break-all">
                  {formatJsonPretty(detailLog.newValues)}
                </pre>
              </div>
            </div>

            <div className="flex justify-end">
              <Button size="sm" onClick={() => setDetailLog(null)}>
                {isEn ? 'Close' : 'Đóng'}
              </Button>
            </div>
          </div>
        )}
      </Dialog>
    </div>
  );
}
