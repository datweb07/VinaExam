import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, KeyRound, Link2, ShieldAlert, ShieldCheck, XCircle } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Dialog, EmptyState, Input, Skeleton, Tabs, useToast } from '../../../components/ui';
import { ReasonDialog } from '../../../features/center/ReasonDialog';
import { useAction } from '../../../features/center/shared';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime } from '../shared/types';

interface SecurityEventItem {
  auditLogId: string;
  occurredAt: string;
  action: string;
  actorEmail?: string | null;
  entityName: string;
  entityId: string;
  ipAddress?: string | null;
  isResolved: boolean;
  resolutionNote?: string | null;
  resolvedByEmail?: string | null;
}

interface SupportSessionItem {
  id: string;
  impersonatorEmail: string;
  targetTenantSlug: string;
  targetAdminEmail: string;
  reason: string;
  ticketCode: string;
  isReadOnly: boolean;
  startedAt: string;
  expiresAt: string;
  revokedAt?: string | null;
  revokedReason?: string | null;
  isActive: boolean;
}

interface AuditChainEntry {
  sequenceNumber: number;
  action: string;
  actorEmail: string;
  entityName: string;
  entityId: string;
  entryHash: string;
  occurredAt: string;
}

interface ChainVerifyResult {
  isValid: boolean;
  totalEntriesChecked: number;
  brokenAtSequence?: number | null;
  verifiedAtUtc: string;
}

export function PlatformSecurityCenterPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [resolveTarget, setResolveTarget] = useState<SecurityEventItem | null>(null);
  const [resolutionNote, setResolutionNote] = useState('');

  const { t } = useTranslation();
  const [elevateId, setElevateId] = useState<string | null>(null);
  const elevate = useAction(
    (reason: string) => api.post(`/platform/security/support-sessions/${elevateId}/elevate`, { reason }),
    { refresh: [['platform-support-sessions']], success: t('center.platform.elevated'), onDone: () => setElevateId(null) }
  );

  const eventsQuery = useQuery({
    queryKey: ['platform-security-events'],
    queryFn: async () => (await api.get<SecurityEventItem[]>('/platform/security/events')).data,
  });

  const sessionsQuery = useQuery({
    queryKey: ['platform-support-sessions'],
    queryFn: async () => (await api.get<SupportSessionItem[]>('/platform/security/support-sessions')).data,
  });

  const chainQuery = useQuery({
    queryKey: ['platform-audit-chain'],
    queryFn: async () => (await api.get<AuditChainEntry[]>('/platform/security/audit-chain')).data,
  });

  const verifyChainQuery = useQuery({
    queryKey: ['platform-audit-chain-verify'],
    queryFn: async () => (await api.get<ChainVerifyResult>('/platform/security/audit-chain/verify')).data,
  });

  const resolveMutation = useMutation({
    mutationFn: async () => {
      if (!resolveTarget) return;
      await api.post(`/platform/security/events/${resolveTarget.auditLogId}/resolve`, {
        resolutionNote: resolutionNote.trim(),
      });
    },
    onSuccess: () => {
      setResolveTarget(null);
      setResolutionNote('');
      void queryClient.invalidateQueries({ queryKey: ['platform-security-events'] });
      toast({ tone: 'success', title: isEn ? 'Security event marked resolved.' : 'Đã đánh dấu sự kiện bảo mật đã xử lý.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const revokeSessionMutation = useMutation({
    mutationFn: async (sessionId: string) => {
      await api.post(`/platform/security/support-sessions/${sessionId}/revoke`, {
        reason: 'Revoked from Security Center',
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-support-sessions'] });
      toast({ tone: 'info', title: isEn ? 'Support session revoked.' : 'Đã thu hồi phiên hỗ trợ.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const revokeAllMutation = useMutation({
    mutationFn: async () =>
      (await api.post<number>('/platform/security/support-sessions/revoke-all', {
        reason: 'Emergency revoke-all from Security Center',
      })).data,
    onSuccess: (count) => {
      void queryClient.invalidateQueries({ queryKey: ['platform-support-sessions'] });
      toast({
        tone: 'warning',
        title: isEn ? `Revoked ${count} active support session(s).` : `Đã thu hồi khẩn cấp ${count} phiên hỗ trợ đang mở.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const eventsTab = eventsQuery.isLoading ? (
    <Skeleton className="h-44 w-full" />
  ) : !eventsQuery.data?.length ? (
    <EmptyState icon={<ShieldCheck className="h-6 w-6" />} title={isEn ? 'No security events recorded' : 'Chưa có sự kiện bảo mật nào'} />
  ) : (
    <Card padding="none" className="overflow-x-auto">
      <table className="w-full min-w-[760px] text-left text-ds-xs">
        <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
          <tr>
            <th className="px-4 py-3">{isEn ? 'Time' : 'Thời gian'}</th>
            <th className="px-4 py-3">{isEn ? 'Event' : 'Sự kiện'}</th>
            <th className="px-4 py-3">{isEn ? 'Actor / IP' : 'Người thực hiện / IP'}</th>
            <th className="px-4 py-3">{isEn ? 'Status' : 'Trạng thái'}</th>
            <th className="px-4 py-3 text-right">{isEn ? 'Action' : 'Thao tác'}</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-border">
          {eventsQuery.data.map((ev) => (
            <tr key={ev.auditLogId} className="hover:bg-surface/60">
              <td className="px-4 py-2.5 text-fg-secondary whitespace-nowrap">{formatDateTime(ev.occurredAt, i18n.language)}</td>
              <td className="px-4 py-2.5"><Badge tone="warning">{ev.action}</Badge></td>
              <td className="px-4 py-2.5">
                <div>{ev.actorEmail || 'System'}</div>
                <div className="font-mono text-fg-secondary">{ev.ipAddress ?? '-'}</div>
              </td>
              <td className="px-4 py-2.5">
                {ev.isResolved ? (
                  <div>
                    <Badge tone="success">{isEn ? 'Resolved' : 'Đã xử lý'}</Badge>
                    <div className="text-[11px] text-fg-secondary mt-0.5">{ev.resolutionNote}</div>
                  </div>
                ) : (
                  <Badge tone="danger">{isEn ? 'Open' : 'Chưa xử lý'}</Badge>
                )}
              </td>
              <td className="px-4 py-2.5 text-right">
                {!ev.isResolved && (
                  <Button size="sm" variant="secondary" onClick={() => setResolveTarget(ev)}>
                    {isEn ? 'Resolve' : 'Đánh dấu xử lý'}
                  </Button>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );

  const supportTab = (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-ds-xs text-fg-secondary">
          {isEn
            ? 'All consented support impersonation sessions (ADR-040: read-only default, max 30m, dual-sided audit).'
            : 'Toàn bộ phiên hỗ trợ truy cập có đồng ý (ADR-040: chỉ đọc mặc định, tối đa 30 phút, ghi nhật ký hai phía).'}
        </p>
        <Button size="sm" variant="danger" leftIcon={<XCircle className="h-3.5 w-3.5" />} loading={revokeAllMutation.isPending} onClick={() => revokeAllMutation.mutate()}>
          {isEn ? 'Revoke All Active Sessions' : 'Thu hồi tất cả phiên hỗ trợ'}
        </Button>
      </div>
      {!sessionsQuery.data?.length ? (
        <EmptyState icon={<KeyRound className="h-6 w-6" />} title={isEn ? 'No support access sessions yet' : 'Chưa có phiên hỗ trợ truy cập nào'} />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full min-w-[780px] text-left text-ds-xs">
            <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3">Ticket / Tenant</th>
                <th className="px-4 py-3">{isEn ? 'Impersonator' : 'Nhân viên hỗ trợ'}</th>
                <th className="px-4 py-3">{isEn ? 'Mode & Reason' : 'Chế độ & Lý do'}</th>
                <th className="px-4 py-3">{isEn ? 'Expires / Status' : 'Hết hạn / Trạng thái'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Action' : 'Thao tác'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {sessionsQuery.data.map((s) => (
                <tr key={s.id}>
                  <td className="px-4 py-2.5 font-mono">
                    <div className="font-semibold text-fg">{s.ticketCode}</div>
                    <div className="text-fg-secondary">/t/{s.targetTenantSlug}</div>
                  </td>
                  <td className="px-4 py-2.5">{s.impersonatorEmail}</td>
                  <td className="px-4 py-2.5">
                    <Badge tone={s.isReadOnly ? 'info' : 'warning'}>{s.isReadOnly ? 'Read-Only' : 'Write Elevated'}</Badge>
                    <div className="text-fg-secondary mt-0.5">{s.reason}</div>
                  </td>
                  <td className="px-4 py-2.5 whitespace-nowrap">
                    <Badge tone={s.isActive ? 'success' : 'neutral'}>{s.isActive ? 'Active' : 'Ended'}</Badge>
                    <div className="text-fg-secondary mt-0.5">{formatDateTime(s.expiresAt, i18n.language)}</div>
                  </td>
                  <td className="px-4 py-2.5 text-right">
                    {s.isActive && s.isReadOnly && (
                      <Button size="sm" variant="secondary" className="mr-2" onClick={() => setElevateId(s.id)}>{t('center.platform.elevate')}</Button>
                    )}
                    {s.isActive && (
                      <Button size="sm" variant="danger" onClick={() => revokeSessionMutation.mutate(s.id)}>
                        {isEn ? 'Revoke' : 'Thu hồi'}
                      </Button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}
    </div>
  );

  const chainTab = (
    <div className="space-y-4">
      {verifyChainQuery.data && (
        <Card className={verifyChainQuery.data.isValid ? 'border-success/40 bg-success-bg/20' : 'border-danger/40 bg-danger/10'}>
          <div className="flex flex-wrap items-center justify-between gap-2 text-ds-xs">
            <div className="flex items-center gap-2 font-semibold text-fg">
              {verifyChainQuery.data.isValid ? (
                <CheckCircle2 className="h-4 w-4 text-success" aria-hidden="true" />
              ) : (
                <ShieldAlert className="h-4 w-4 text-danger" aria-hidden="true" />
              )}
              {verifyChainQuery.data.isValid
                ? isEn
                  ? `SHA-256 Append-Only Audit Chain Intact (${verifyChainQuery.data.totalEntriesChecked} entries verified)`
                  : `Chuỗi băm Nhật ký SHA-256 nguyên vẹn (${verifyChainQuery.data.totalEntriesChecked} bản ghi đã kiểm chứng)`
                : `TAMPER DETECTED at sequence #${verifyChainQuery.data.brokenAtSequence}`}
            </div>
            <Button size="sm" variant="secondary" leftIcon={<Link2 className="h-3.5 w-3.5" />} onClick={() => void verifyChainQuery.refetch()}>
              {isEn ? 'Re-verify Chain' : 'Kiểm chứng lại'}
            </Button>
          </div>
        </Card>
      )}

      {!chainQuery.data?.length ? (
        <EmptyState title={isEn ? 'No tamper-evident chain entries yet' : 'Chưa có bản ghi chuỗi băm nào'} />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full min-w-[760px] text-left text-ds-xs">
            <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3">#</th>
                <th className="px-4 py-3">{isEn ? 'Time' : 'Thời điểm'}</th>
                <th className="px-4 py-3">{isEn ? 'Action' : 'Hành động'}</th>
                <th className="px-4 py-3">{isEn ? 'Actor' : 'Người thực hiện'}</th>
                <th className="px-4 py-3">SHA-256 Hash</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {chainQuery.data.map((e) => (
                <tr key={e.sequenceNumber}>
                  <td className="px-4 py-2 font-mono">{e.sequenceNumber}</td>
                  <td className="px-4 py-2 text-fg-secondary whitespace-nowrap">{formatDateTime(e.occurredAt, i18n.language)}</td>
                  <td className="px-4 py-2"><Badge tone="neutral">{e.action}</Badge></td>
                  <td className="px-4 py-2">{e.actorEmail}</td>
                  <td className="px-4 py-2 font-mono text-[11px] text-fg-secondary">{e.entryHash.slice(0, 16)}…</td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}
    </div>
  );

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
          <ShieldAlert className="h-5 w-5 text-accent" aria-hidden="true" />
          {isEn ? 'Platform Security Center' : 'Trung tâm Bảo mật Nền tảng'}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {isEn
            ? 'Monitor high-risk security events, manage consented support access sessions, and verify the tamper-evident audit hash chain.'
            : 'Giám sát sự kiện bảo mật, quản lý phiên hỗ trợ truy cập và kiểm chứng toàn vẹn chuỗi băm nhật ký nền tảng.'}
        </p>
      </div>

      <Tabs
        defaultValue="events"
        items={[
          { value: 'events', label: isEn ? 'Security Events' : 'Sự kiện bảo mật', content: eventsTab },
          { value: 'support', label: isEn ? 'Support Access Sessions' : 'Phiên hỗ trợ truy cập', content: supportTab },
          { value: 'chain', label: isEn ? 'Audit Hash Chain (v2)' : 'Chuỗi băm Nhật ký (v2)', content: chainTab },
        ]}
      />

      <Dialog open={Boolean(resolveTarget)} onOpenChange={(v) => !v && setResolveTarget(null)} title={isEn ? 'Mark Security Event Resolved' : 'Đánh dấu sự kiện đã xử lý'}>
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            resolveMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={isEn ? 'Resolution note (required)' : 'Ghi chú xử lý (bắt buộc)'}
            required
            value={resolutionNote}
            onChange={(e) => setResolutionNote(e.target.value)}
            placeholder={isEn ? 'E.g. Verified with Center Admin, false positive' : 'VD: Đã xác minh với Admin trung tâm'}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setResolveTarget(null)}>{isEn ? 'Cancel' : 'Hủy'}</Button>
            <Button type="submit" loading={resolveMutation.isPending} disabled={resolutionNote.trim().length < 3}>{isEn ? 'Resolve' : 'Xác nhận'}</Button>
          </div>
        </form>
      </Dialog>
      {elevateId && (
        <ReasonDialog
          title={t('center.platform.elevate')}
          description={t('center.platform.elevateHint')}
          confirmLabel={t('center.platform.elevate')}
          isPending={elevate.isPending}
          onConfirm={(reason) => elevate.mutate(reason)}
          onClose={() => setElevateId(null)}
        />
      )}
    </div>
  );
}
