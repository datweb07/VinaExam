import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CheckCircle2,
  Database,
  Download,
  FileCheck2,
  Scale,
  ShieldAlert,
  Trash2,
} from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Card, Dialog, EmptyState, Input, Skeleton, Textarea, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime, formatShortDate, formatStorageBytes } from '../shared/types';

interface PlatformDataQueueItemDto {
  tenantId: string;
  tenantName: string;
  tenantSlug: string;
  status: string;
  lockedAt?: string | null;
  estimatedPurgeAt?: string | null;
  prePurgeWarningSent: boolean;
  preventAutoPurge: boolean;
  legalHold: boolean;
  legalHoldReason?: string | null;
  legalHoldApprovedBy?: string | null;
  dataExportedBeforePurgeAt?: string | null;
  userCount: number;
  storageUsedBytes: number;
}

interface PlatformDataRightsStatusDto {
  auditLogId: string;
  tenantId?: string | null;
  action: string;
  occurredAt: string;
  status: string;
}

interface PlatformDataQueueResponseDto {
  purgeQueue: PlatformDataQueueItemDto[];
  dataRightsRequests: PlatformDataRightsStatusDto[];
}

export function PlatformDataQueuePage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [legalHoldTarget, setLegalHoldTarget] = useState<PlatformDataQueueItemDto | null>(null);
  const [holdEnabled, setHoldEnabled] = useState(true);
  const [holdReason, setHoldReason] = useState('');
  const [holdApprovedBy, setHoldApprovedBy] = useState('');

  const [purgeTarget, setPurgeTarget] = useState<PlatformDataQueueItemDto | null>(null);
  const [confirmSlug, setConfirmSlug] = useState('');
  const [purgeReason, setPurgeReason] = useState('');
  const [lastCertificate, setLastCertificate] = useState<string | null>(null);

  const queueQuery = useQuery({
    queryKey: ['platform-data-queue'],
    queryFn: async () => (await api.get<PlatformDataQueueResponseDto>('/platform/security/data-queue')).data,
  });

  function refresh() {
    void queryClient.invalidateQueries({ queryKey: ['platform-data-queue'] });
    void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
  }

  const legalHoldMutation = useMutation({
    mutationFn: async () => {
      if (!legalHoldTarget) return;
      await api.post(`/platform/security/data-queue/${legalHoldTarget.tenantId}/legal-hold`, {
        enabled: holdEnabled,
        reason: holdReason.trim() || null,
        approvedBy: holdApprovedBy.trim() || null,
      });
    },
    onSuccess: () => {
      setLegalHoldTarget(null);
      setHoldReason('');
      setHoldApprovedBy('');
      refresh();
      toast({
        tone: 'success',
        title: isEn ? 'Legal Hold status updated.' : 'Đã cập nhật trạng thái Giữ pháp lý (Legal Hold).',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const markExportedMutation = useMutation({
    mutationFn: async (tenantId: string) => {
      await api.post(`/platform/security/data-queue/${tenantId}/mark-exported`, {
        note: 'Verified pre-purge data export archive via Platform Data Queue',
      });
    },
    onSuccess: () => {
      refresh();
      toast({
        tone: 'success',
        title: isEn ? 'Pre-purge export verified.' : 'Đã xác nhận có bản xuất dữ liệu trước khi xóa.',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const executePurgeMutation = useMutation({
    mutationFn: async () => {
      if (!purgeTarget) return '';
      const res = await api.post<string>(`/platform/security/data-queue/${purgeTarget.tenantId}/execute-purge`, {
        confirmSlug: confirmSlug.trim(),
        reason: purgeReason.trim(),
      });
      return res.data;
    },
    onSuccess: (certificate) => {
      setPurgeTarget(null);
      setConfirmSlug('');
      setPurgeReason('');
      setLastCertificate(certificate);
      refresh();
      toast({
        tone: 'success',
        title: isEn ? `Offboarding purge executed (${certificate}).` : `Đã hoàn tất xóa dữ liệu (${certificate}).`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  function openLegalHoldDialog(item: PlatformDataQueueItemDto) {
    setLegalHoldTarget(item);
    setHoldEnabled(!item.legalHold);
    setHoldReason(item.legalHoldReason ?? '');
    setHoldApprovedBy(item.legalHoldApprovedBy ?? '');
  }

  function handleLegalHoldSubmit(e: FormEvent) {
    e.preventDefault();
    if (holdEnabled && !holdReason.trim()) return;
    legalHoldMutation.mutate();
  }

  function handlePurgeSubmit(e: FormEvent) {
    e.preventDefault();
    if (!purgeTarget) return;
    if (confirmSlug.trim().toLowerCase() !== purgeTarget.tenantSlug.toLowerCase()) return;
    if (!purgeReason.trim()) return;
    executePurgeMutation.mutate();
  }

  const queue = queueQuery.data?.purgeQueue ?? [];
  const dataRights = queueQuery.data?.dataRightsRequests ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
            <Database className="h-5 w-5 text-accent" aria-hidden="true" />
            {isEn ? 'Data Lifecycle Queue & Offboarding' : 'Hàng đợi dữ liệu & Offboarding'}
          </h1>
          <p className="text-ds-sm text-fg-secondary">
            {isEn
              ? 'Manage 30-day retention purge queues, Legal Hold approvals, pre-purge export verification, and Decree 13/2023 data rights status.'
              : 'Quản lý hàng đợi xóa sau 30 ngày, giữ pháp lý (Legal Hold), xác minh xuất dữ liệu trước xóa và trạng thái quyền dữ liệu Nghị định 13/2023/NĐ-CP.'}
          </p>
        </div>
      </div>

      {lastCertificate && (
        <Card className="border-success/40 bg-success-bg/30 flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-2">
            <FileCheck2 className="h-5 w-5 text-success shrink-0" aria-hidden="true" />
            <div>
              <p className="text-ds-sm font-semibold text-fg">
                {isEn ? 'Purge Completion Certificate Issued' : 'Đã cấp chứng từ hoàn tất xóa dữ liệu'}
              </p>
              <p className="text-ds-xs font-mono text-fg-secondary">{lastCertificate}</p>
            </div>
          </div>
          <Button size="sm" variant="secondary" onClick={() => setLastCertificate(null)}>
            {isEn ? 'Dismiss' : 'Đóng'}
          </Button>
        </Card>
      )}

      {/* Purge Queue */}
      <Card className="space-y-4">
        <div className="flex items-center justify-between gap-2">
          <div>
            <h2 className="text-ds-base font-semibold text-fg">
              {isEn ? 'Retention & Offboarding Queue' : 'Hàng đợi lưu giữ & xóa dữ liệu trung tâm'}
            </h2>
            <p className="text-ds-xs text-fg-secondary">
              {isEn
                ? 'Locked tenants, Legal Hold tenants, and Purge-Protected tenants. Offboarding purge requires pre-purge export verification and 2-step slug confirmation.'
                : 'Các trung tâm đang Locked, có Legal Hold hoặc bật chống xóa tự động. Thao tác xóa yêu cầu đã xác nhận xuất dữ liệu và xác nhận 2 bước.'}
            </p>
          </div>
          <Badge tone="neutral">{queue.length}</Badge>
        </div>

        {queueQuery.isLoading ? (
          <div className="space-y-2">
            <Skeleton className="h-12 w-full" />
            <Skeleton className="h-12 w-full" />
          </div>
        ) : queueQuery.isError ? (
          <p className="text-ds-sm text-danger">{extractErrorMessage(queueQuery.error)}</p>
        ) : queue.length === 0 ? (
          <EmptyState
            title={isEn ? 'No organizations in retention queue' : 'Không có trung tâm nào trong hàng đợi dữ liệu'}
            description={
              isEn
                ? 'Locked or Legal Hold organizations will appear here for retention and offboarding review.'
                : 'Các trung tâm bị khóa (Locked) hoặc đang giữ pháp lý sẽ xuất hiện tại đây.'
            }
          />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-ds-sm">
              <thead>
                <tr className="border-b border-border text-ds-xs text-fg-secondary">
                  <th className="py-2 pr-3">{isEn ? 'Organization' : 'Trung tâm'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Status & Dates' : 'Trạng thái & Mốc thời gian'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Protection' : 'Bảo vệ'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Pre-Purge Export' : 'Xuất dữ liệu'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Impact' : 'Tác động'}</th>
                  <th className="py-2 text-right">{isEn ? 'Actions' : 'Thao tác'}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {queue.map((item) => {
                  const canPurge = !item.legalHold && !item.preventAutoPurge && Boolean(item.dataExportedBeforePurgeAt);
                  return (
                    <tr key={item.tenantId} className="align-top">
                      <td className="py-3 pr-3">
                        <Link
                          to={to(`/platform/tenants/${item.tenantId}`)}
                          className="font-medium text-fg hover:text-accent hover:underline"
                        >
                          {item.tenantName}
                        </Link>
                        <div className="text-ds-xs font-mono text-fg-secondary">/t/{item.tenantSlug}</div>
                      </td>
                      <td className="py-3 pr-3 space-y-1">
                        <div className="flex flex-wrap items-center gap-1">
                          <Badge tone={item.status === 'Locked' ? 'warning' : 'neutral'}>{item.status}</Badge>
                          {item.prePurgeWarningSent && (
                            <Badge tone="info">{isEn ? '7d Warning Sent' : 'Đã gửi cảnh báo 7 ngày'}</Badge>
                          )}
                        </div>
                        <div className="text-ds-xs text-fg-secondary">
                          {isEn ? 'Locked:' : 'Khóa:'} {formatShortDate(item.lockedAt)}
                        </div>
                        <div className="text-ds-xs text-fg-secondary">
                          {isEn ? 'Est. Purge:' : 'Dự kiến xóa:'} {formatShortDate(item.estimatedPurgeAt)}
                        </div>
                      </td>
                      <td className="py-3 pr-3 space-y-1">
                        <div className="flex flex-wrap gap-1">
                          {item.legalHold && (
                            <Badge tone="danger">{isEn ? 'Legal Hold' : 'Giữ pháp lý'}</Badge>
                          )}
                          {item.preventAutoPurge && (
                            <Badge tone="info">{isEn ? 'PreventAutoPurge' : 'Chống xóa tự động'}</Badge>
                          )}
                          {!item.legalHold && !item.preventAutoPurge && (
                            <span className="text-ds-xs text-fg-secondary">-</span>
                          )}
                        </div>
                        {item.legalHold && item.legalHoldReason && (
                          <p className="text-ds-xs text-fg-secondary max-w-xs">
                            {item.legalHoldReason}
                            {item.legalHoldApprovedBy ? ` (${item.legalHoldApprovedBy})` : ''}
                          </p>
                        )}
                      </td>
                      <td className="py-3 pr-3">
                        {item.dataExportedBeforePurgeAt ? (
                          <div className="flex items-center gap-1 text-ds-xs text-success">
                            <CheckCircle2 className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                            <span>{formatDateTime(item.dataExportedBeforePurgeAt)}</span>
                          </div>
                        ) : (
                          <Badge tone="warning">{isEn ? 'Not verified' : 'Chưa xác nhận'}</Badge>
                        )}
                      </td>
                      <td className="py-3 pr-3 text-ds-xs text-fg-secondary whitespace-nowrap">
                        <div>
                          {item.userCount} {isEn ? 'users' : 'người dùng'}
                        </div>
                        <div>{formatStorageBytes(item.storageUsedBytes)}</div>
                      </td>
                      <td className="py-3 text-right">
                        <div className="flex flex-wrap justify-end gap-1.5">
                          <Button
                            size="sm"
                            variant="secondary"
                            leftIcon={<Scale className="h-3.5 w-3.5" />}
                            onClick={() => openLegalHoldDialog(item)}
                          >
                            {item.legalHold
                              ? isEn ? 'Release Hold' : 'Gỡ Legal Hold'
                              : isEn ? 'Legal Hold' : 'Giữ pháp lý'}
                          </Button>
                          {!item.dataExportedBeforePurgeAt && (
                            <Button
                              size="sm"
                              variant="secondary"
                              leftIcon={<Download className="h-3.5 w-3.5" />}
                              loading={markExportedMutation.isPending}
                              onClick={() => markExportedMutation.mutate(item.tenantId)}
                            >
                              {isEn ? 'Verify Export' : 'Xác nhận đã xuất'}
                            </Button>
                          )}
                          <Button
                            size="sm"
                            variant="danger"
                            leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                            disabled={!canPurge}
                            title={
                              canPurge
                                ? undefined
                                : isEn
                                  ? 'Requires verified export, no Legal Hold, and PreventAutoPurge off.'
                                  : 'Cần xác nhận đã xuất dữ liệu, không có Legal Hold và đã tắt chống xóa tự động.'
                            }
                            onClick={() => {
                              setPurgeTarget(item);
                              setConfirmSlug('');
                              setPurgeReason('');
                            }}
                          >
                            {isEn ? 'Execute Purge' : 'Xóa Offboarding'}
                          </Button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      {/* Decree 13/2023/NĐ-CP Data Rights Status */}
      <Card className="space-y-4">
        <div className="flex items-center justify-between gap-2">
          <div>
            <h2 className="text-ds-base font-semibold text-fg">
              {isEn ? 'Data Rights Requests (Decree 13/2023/ND-CP)' : 'Yêu cầu quyền dữ liệu (Nghị định 13/2023/NĐ-CP)'}
            </h2>
            <p className="text-ds-xs text-fg-secondary">
              {isEn
                ? 'Platform-level compliance status only (anonymization and data export executions). No personal data content is displayed.'
                : 'Chỉ hiển thị trạng thái thực thi ẩn danh hóa & xuất dữ liệu cấp nền tảng, không hiển thị nội dung cá nhân.'}
            </p>
          </div>
          <Badge tone="neutral">{dataRights.length}</Badge>
        </div>

        {dataRights.length === 0 ? (
          <EmptyState
            title={isEn ? 'No data rights events recorded yet' : 'Chưa có yêu cầu quyền dữ liệu nào'}
            description={
              isEn
                ? 'Tenant data exports and user privacy anonymizations will be tracked here.'
                : 'Các lượt xuất dữ liệu trung tâm và ẩn danh hóa người dùng sẽ được ghi nhận tại đây.'
            }
          />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-ds-sm">
              <thead>
                <tr className="border-b border-border text-ds-xs text-fg-secondary">
                  <th className="py-2 pr-3">{isEn ? 'Event Type' : 'Loại yêu cầu'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Tenant ID' : 'Mã trung tâm'}</th>
                  <th className="py-2 pr-3">{isEn ? 'Timestamp' : 'Thời gian'}</th>
                  <th className="py-2">{isEn ? 'Status' : 'Trạng thái'}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {dataRights.map((ev) => (
                  <tr key={ev.auditLogId}>
                    <td className="py-2.5 pr-3 font-medium text-fg">{ev.action}</td>
                    <td className="py-2.5 pr-3 font-mono text-ds-xs text-fg-secondary">
                      {ev.tenantId ? (
                        <Link to={to(`/platform/tenants/${ev.tenantId}`)} className="hover:text-accent hover:underline">
                          {ev.tenantId}
                        </Link>
                      ) : (
                        '-'
                      )}
                    </td>
                    <td className="py-2.5 pr-3 text-ds-xs text-fg-secondary">{formatDateTime(ev.occurredAt)}</td>
                    <td className="py-2.5">
                      <Badge tone="success">{ev.status}</Badge>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      {/* Legal Hold Dialog */}
      <Dialog
        open={Boolean(legalHoldTarget)}
        onOpenChange={(open) => {
          if (!open) setLegalHoldTarget(null);
        }}
        title={
          holdEnabled
            ? isEn ? 'Enable Legal Hold' : 'Bật giữ pháp lý (Legal Hold)'
            : isEn ? 'Release Legal Hold' : 'Gỡ giữ pháp lý (Legal Hold)'
        }
        description={legalHoldTarget ? `${legalHoldTarget.tenantName} (/t/${legalHoldTarget.tenantSlug})` : undefined}
      >
        <form onSubmit={handleLegalHoldSubmit} className="space-y-4">
          <Textarea
            label={isEn ? 'Reason / Legal Reference' : 'Lý do / Số hồ sơ pháp lý'}
            value={holdReason}
            onChange={(e) => setHoldReason(e.target.value)}
            required={holdEnabled}
            rows={3}
            placeholder={isEn ? 'e.g., Dispute #2026-014 — preserve data pending legal review' : 'VD: Tranh chấp #2026-014 — bảo lưu dữ liệu theo yêu cầu pháp chế'}
          />
          <Input
            label={isEn ? 'Approved By (optional)' : 'Người phê duyệt (tùy chọn)'}
            value={holdApprovedBy}
            onChange={(e) => setHoldApprovedBy(e.target.value)}
            placeholder={isEn ? 'Legal counsel / Compliance officer email' : 'Email pháp chế / người phê duyệt'}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setLegalHoldTarget(null)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={legalHoldMutation.isPending}>
              {isEn ? 'Confirm' : 'Xác nhận'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Two-step Offboarding Purge Dialog */}
      <Dialog
        open={Boolean(purgeTarget)}
        onOpenChange={(open) => {
          if (!open) setPurgeTarget(null);
        }}
        title={isEn ? 'Execute Two-Step Offboarding Purge' : 'Xác nhận 2 bước: Xóa Offboarding'}
        description={
          purgeTarget
            ? isEn
              ? `This action will suspend ${purgeTarget.tenantName}, revoke all active sessions, deactivate ${purgeTarget.userCount} user(s), and record an immutable purge certificate.`
              : `Hành động này sẽ đình chỉ ${purgeTarget.tenantName}, thu hồi toàn bộ phiên, vô hiệu hóa ${purgeTarget.userCount} tài khoản và ghi chứng từ xóa không thể sửa.`
            : undefined
        }
      >
        {purgeTarget && (
          <form onSubmit={handlePurgeSubmit} className="space-y-4">
            <div className="rounded-ds-md border border-danger/30 bg-danger-bg/30 p-3 text-ds-xs text-fg space-y-1">
              <div className="flex items-center gap-1.5 font-semibold text-danger">
                <ShieldAlert className="h-4 w-4" aria-hidden="true" />
                {isEn ? 'Impact Preview' : 'Xem trước tác động'}
              </div>
              <p>
                {isEn ? 'Organization:' : 'Trung tâm:'} <strong>{purgeTarget.tenantName}</strong> (<code>{purgeTarget.tenantSlug}</code>)
              </p>
              <p>
                {isEn ? 'Affected users:' : 'Số tài khoản bị tác động:'} <strong>{purgeTarget.userCount}</strong> ·{' '}
                {isEn ? 'Storage:' : 'Dung lượng:'} <strong>{formatStorageBytes(purgeTarget.storageUsedBytes)}</strong>
              </p>
              <p>
                {isEn ? 'Pre-purge export verified at:' : 'Bản xuất trước xóa xác nhận lúc:'}{' '}
                <strong>{formatDateTime(purgeTarget.dataExportedBeforePurgeAt)}</strong>
              </p>
            </div>

            <Input
              label={
                isEn
                  ? `Type "${purgeTarget.tenantSlug}" to confirm`
                  : `Nhập chính xác "${purgeTarget.tenantSlug}" để xác nhận`
              }
              value={confirmSlug}
              onChange={(e) => setConfirmSlug(e.target.value)}
              required
              autoComplete="off"
            />
            <Textarea
              label={isEn ? 'Mandatory Audit Reason' : 'Lý do thực hiện (bắt buộc)'}
              value={purgeReason}
              onChange={(e) => setPurgeReason(e.target.value)}
              required
              rows={3}
              placeholder={isEn ? 'e.g., 30-day retention expired; customer confirmed export receipt' : 'VD: Hết hạn lưu giữ 30 ngày; khách hàng đã xác nhận nhận bản xuất'}
            />

            <div className="flex justify-end gap-2 pt-2">
              <Button type="button" variant="secondary" onClick={() => setPurgeTarget(null)}>
                {isEn ? 'Cancel' : 'Hủy'}
              </Button>
              <Button
                type="submit"
                variant="danger"
                loading={executePurgeMutation.isPending}
                disabled={
                  confirmSlug.trim().toLowerCase() !== purgeTarget.tenantSlug.toLowerCase() || !purgeReason.trim()
                }
              >
                {isEn ? 'Execute Purge & Issue Certificate' : 'Xóa & Cấp chứng từ'}
              </Button>
            </div>
          </form>
        )}
      </Dialog>
    </div>
  );
}
