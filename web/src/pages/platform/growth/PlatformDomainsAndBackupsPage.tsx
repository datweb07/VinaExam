import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Activity, CheckCircle2, Globe, HardDrive, Plus, RefreshCw, ShieldCheck } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Card, Dialog, EmptyState, Input, Select, Skeleton, Textarea, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime, formatStorageBytes } from '../shared/types';

interface TenantCustomDomainDto {
  id: string;
  tenantId: string;
  tenantName: string;
  tenantSlug: string;
  hostname: string;
  verificationTxtHost: string;
  verificationToken: string;
  status: 'PendingVerification' | 'Verified' | 'Failed' | 'Revoked';
  tlsMode: string;
  lastCheckedAt?: string | null;
  verifiedAt?: string | null;
  failureReason?: string | null;
  createdAt: string;
}

interface PlatformBackupsOverviewDto {
  lastSuccessfulBackupAt?: string | null;
  hoursSinceLastSuccess?: number | null;
  successRate30DaysPercent: number;
  lastRestoreDrillAt?: string | null;
  lastRestoreDrillPassed?: boolean | null;
  backups: Array<{
    id: string;
    provider: string;
    environment: string;
    status: 'Success' | 'Warning' | 'Failed';
    sizeBytes: number;
    durationSeconds: number;
    storageLocation?: string | null;
    errorMessage?: string | null;
    recordedAt: string;
  }>;
  restoreDrills: Array<{
    id: string;
    performedByEmail: string;
    targetEnvironment: string;
    actualRtoSeconds: number;
    passed: boolean;
    notes: string;
    performedAt: string;
  }>;
}

interface PlatformStatusIncidentDto {
  id: string;
  title: string;
  component: string;
  severity: 'Minor' | 'Major' | 'Critical' | 'Maintenance';
  state: 'Investigating' | 'Identified' | 'Monitoring' | 'Resolved';
  message: string;
  isPublic: boolean;
  createdByEmail: string;
  createdAt: string;
  updatedAt: string;
  resolvedAt?: string | null;
}

export function PlatformDomainsAndBackupsPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [tab, setTab] = useState<'domains' | 'backups' | 'status'>('domains');

  // Drill dialog
  const [drillOpen, setDrillOpen] = useState(false);
  const [drillEnv, setDrillEnv] = useState('Staging');
  const [drillRto, setDrillRto] = useState('180');
  const [drillPassed, setDrillPassed] = useState(true);
  const [drillNotes, setDrillNotes] = useState('');

  // Incident dialog
  const [incidentOpen, setIncidentOpen] = useState(false);
  const [incTitle, setIncTitle] = useState('');
  const [incComponent, setIncComponent] = useState('Api');
  const [incSeverity, setIncSeverity] = useState<'Minor' | 'Major' | 'Critical' | 'Maintenance'>('Minor');
  const [incMessage, setIncMessage] = useState('');

  const domainsQuery = useQuery({
    queryKey: ['platform-custom-domains'],
    queryFn: async () => (await api.get<TenantCustomDomainDto[]>('/platform/growth/domains')).data,
  });

  const backupsQuery = useQuery({
    queryKey: ['platform-backups'],
    queryFn: async () => (await api.get<PlatformBackupsOverviewDto>('/platform/growth/backups')).data,
  });

  const incidentsQuery = useQuery({
    queryKey: ['platform-status-incidents'],
    queryFn: async () => (await api.get<PlatformStatusIncidentDto[]>('/platform/growth/status-incidents')).data,
  });

  const verifyDomainMutation = useMutation({
    mutationFn: async ({ id, force }: { id: string; force: boolean }) => {
      await api.post(`/platform/growth/domains/${id}/verify`, { forceManualVerify: force });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-custom-domains'] });
      toast({ tone: 'success', title: isEn ? 'Domain verification checked.' : 'Đã kiểm tra xác minh tên miền.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const revokeDomainMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/platform/growth/domains/${id}/revoke`, { reason: 'Revoked by SuperAdmin' });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-custom-domains'] });
      toast({ tone: 'info', title: isEn ? 'Custom domain revoked.' : 'Đã thu hồi tên miền riêng.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const recordDrillMutation = useMutation({
    mutationFn: async () => {
      await api.post('/platform/growth/backups/restore-drills', {
        targetEnvironment: drillEnv.trim(),
        actualRtoSeconds: Number(drillRto) || 0,
        passed: drillPassed,
        notes: drillNotes.trim(),
      });
    },
    onSuccess: () => {
      setDrillOpen(false);
      setDrillNotes('');
      void queryClient.invalidateQueries({ queryKey: ['platform-backups'] });
      toast({ tone: 'success', title: isEn ? 'Restore drill logged.' : 'Đã ghi nhật ký thử khôi phục.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const createIncidentMutation = useMutation({
    mutationFn: async () => {
      await api.post('/platform/growth/status-incidents', {
        title: incTitle.trim(),
        component: incComponent,
        severity: incSeverity,
        message: incMessage.trim(),
        isPublic: true,
      });
    },
    onSuccess: () => {
      setIncidentOpen(false);
      setIncTitle('');
      setIncMessage('');
      void queryClient.invalidateQueries({ queryKey: ['platform-status-incidents'] });
      toast({ tone: 'success', title: isEn ? 'Public status incident published.' : 'Đã đăng sự cố lên trang trạng thái công khai.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const resolveIncidentMutation = useMutation({
    mutationFn: async (inc: PlatformStatusIncidentDto) => {
      await api.put(`/platform/growth/status-incidents/${inc.id}`, {
        state: 'Resolved',
        message: `${inc.message} [Resolved]`,
        isPublic: inc.isPublic,
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-status-incidents'] });
      toast({ tone: 'success', title: isEn ? 'Incident marked resolved.' : 'Đã đánh dấu sự cố đã khắc phục.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  function handleRecordDrill(e: FormEvent) {
    e.preventDefault();
    if (!drillNotes.trim()) return;
    recordDrillMutation.mutate();
  }

  function handleCreateIncident(e: FormEvent) {
    e.preventDefault();
    if (!incTitle.trim() || !incMessage.trim()) return;
    createIncidentMutation.mutate();
  }

  const domains = domainsQuery.data ?? [];
  const backups = backupsQuery.data;
  const incidents = incidentsQuery.data ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
            <Globe className="h-5 w-5 text-accent" aria-hidden="true" />
            {isEn ? 'Custom Domains, Backups & Public Status' : 'Tên miền riêng, Sao lưu & Trang trạng thái'}
          </h1>
          <p className="text-ds-sm text-fg-secondary">
            {isEn
              ? 'Zero-cost production operations: Cloudflare for SaaS (100 free custom hostnames), GitHub Actions pg_dump telemetry, and self-hosted /status.'
              : 'Vận hành miễn phí trên production: tên miền riêng (Cloudflare for SaaS Free 100 hostnames / Caddy), nhật ký pg_dump & thử khôi phục, và trang /status tự host.'}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button
            size="sm"
            variant={tab === 'domains' ? 'primary' : 'secondary'}
            leftIcon={<Globe className="h-4 w-4" />}
            onClick={() => setTab('domains')}
          >
            {isEn ? 'Custom Domains' : 'Tên miền riêng'}
          </Button>
          <Button
            size="sm"
            variant={tab === 'backups' ? 'primary' : 'secondary'}
            leftIcon={<HardDrive className="h-4 w-4" />}
            onClick={() => setTab('backups')}
          >
            {isEn ? 'Backups & Drills' : 'Sao lưu & Khôi phục'}
          </Button>
          <Button
            size="sm"
            variant={tab === 'status' ? 'primary' : 'secondary'}
            leftIcon={<Activity className="h-4 w-4" />}
            onClick={() => setTab('status')}
          >
            {isEn ? 'Public Status Page' : 'Trang trạng thái'}
          </Button>
        </div>
      </div>

      {tab === 'domains' && (
        <Card className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h2 className="text-ds-base font-semibold text-fg">
                {isEn ? 'Tenant Custom Domains & DNS Verification' : 'Tên miền riêng của Trung tâm & Xác minh DNS'}
              </h2>
              <p className="text-ds-xs text-fg-secondary">
                {isEn
                  ? 'Free TLS on production via Cloudflare for SaaS (up to 100 free custom hostnames) or Caddy automatic Let’s Encrypt.'
                  : 'Cấp TLS miễn phí qua Cloudflare for SaaS (miễn phí tới 100 custom hostnames) hoặc Caddy Let’s Encrypt tự động.'}
              </p>
            </div>
            <Badge tone="neutral">{domains.length}</Badge>
          </div>

          {domainsQuery.isLoading ? (
            <Skeleton className="h-24 w-full" />
          ) : domains.length === 0 ? (
            <EmptyState
              title={isEn ? 'No custom domains registered' : 'Chưa có tên miền riêng nào'}
              description={
                isEn
                  ? 'Register a tenant custom domain via API or tenant onboarding to verify DNS and activate routing.'
                  : 'Các tên miền riêng của trung tâm sẽ hiển thị tại đây để kiểm tra DNS và kích hoạt định tuyến.'
              }
            />
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-ds-sm">
                <thead>
                  <tr className="border-b border-border text-ds-xs text-fg-secondary">
                    <th className="py-2 pr-3">{isEn ? 'Hostname' : 'Tên miền'}</th>
                    <th className="py-2 pr-3">{isEn ? 'Organization' : 'Trung tâm'}</th>
                    <th className="py-2 pr-3">{isEn ? 'DNS TXT Record' : 'Bản ghi TXT xác minh'}</th>
                    <th className="py-2 pr-3">{isEn ? 'Status / TLS' : 'Trạng thái / TLS'}</th>
                    <th className="py-2 text-right">{isEn ? 'Actions' : 'Thao tác'}</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border">
                  {domains.map((d) => (
                    <tr key={d.id}>
                      <td className="py-2.5 pr-3 font-mono font-semibold text-fg">{d.hostname}</td>
                      <td className="py-2.5 pr-3 text-ds-xs">
                        <Link to={to(`/platform/tenants/${d.tenantId}`)} className="text-accent hover:underline">
                          {d.tenantName}
                        </Link>
                      </td>
                      <td className="py-2.5 pr-3 font-mono text-ds-xs text-fg-secondary">
                        <div>{d.verificationTxtHost}</div>
                        <div className="truncate max-w-xs">{d.verificationToken}</div>
                      </td>
                      <td className="py-2.5 pr-3 space-y-1">
                        <div className="flex flex-wrap gap-1">
                          <Badge tone={d.status === 'Verified' ? 'success' : d.status === 'Failed' ? 'danger' : 'warning'}>
                            {d.status}
                          </Badge>
                          <Badge tone="neutral">{d.tlsMode}</Badge>
                        </div>
                        {d.failureReason && <p className="text-ds-xs text-danger">{d.failureReason}</p>}
                      </td>
                      <td className="py-2.5 text-right space-x-1.5">
                        {d.status !== 'Revoked' && (
                          <>
                            <Button
                              size="sm"
                              variant="secondary"
                              leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
                              onClick={() => verifyDomainMutation.mutate({ id: d.id, force: false })}
                            >
                              {isEn ? 'Check DNS' : 'Kiểm tra DNS'}
                            </Button>
                            {d.status !== 'Verified' && (
                              <Button
                                size="sm"
                                variant="secondary"
                                leftIcon={<CheckCircle2 className="h-3.5 w-3.5" />}
                                onClick={() => verifyDomainMutation.mutate({ id: d.id, force: true })}
                              >
                                {isEn ? 'Approve' : 'Duyệt tay'}
                              </Button>
                            )}
                            <Button
                              size="sm"
                              variant="danger"
                              onClick={() => revokeDomainMutation.mutate(d.id)}
                            >
                              {isEn ? 'Revoke' : 'Thu hồi'}
                            </Button>
                          </>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </Card>
      )}

      {tab === 'backups' && (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-3">
            <Card>
              <p className="text-ds-xs text-fg-secondary">{isEn ? 'Last Successful Backup' : 'Sao lưu thành công gần nhất'}</p>
              <p className="text-ds-lg font-semibold text-fg mt-1">
                {backups?.lastSuccessfulBackupAt ? formatDateTime(backups.lastSuccessfulBackupAt) : isEn ? 'None reported' : 'Chưa ghi nhận'}
              </p>
            </Card>
            <Card>
              <p className="text-ds-xs text-fg-secondary">{isEn ? '30-Day Success Rate' : 'Tỷ lệ thành công 30 ngày'}</p>
              <p className="text-ds-lg font-semibold text-fg mt-1">{backups?.successRate30DaysPercent ?? 0}%</p>
            </Card>
            <Card>
              <p className="text-ds-xs text-fg-secondary">{isEn ? 'Last Restore Drill' : 'Thử khôi phục gần nhất'}</p>
              <p className="text-ds-lg font-semibold text-fg mt-1">
                {backups?.lastRestoreDrillAt
                  ? `${backups.lastRestoreDrillPassed ? 'PASS' : 'FAIL'} · ${formatDateTime(backups.lastRestoreDrillAt)}`
                  : isEn ? 'Not recorded' : 'Chưa thử'}
              </p>
            </Card>
          </div>

          <Card className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div>
                <h2 className="text-ds-base font-semibold text-fg">
                  {isEn ? 'Restore Drill Verification Logs' : 'Nhật ký thử khôi phục (Restore Drill)'}
                </h2>
                <p className="text-ds-xs text-fg-secondary">
                  {isEn
                    ? 'Backup runs can be reported automatically for free via GitHub Actions pg_dump -> POST /api/v1/public/status/backup-report (X-Diagnostics-Key).'
                    : 'Bản sao lưu có thể tự báo cáo miễn phí từ GitHub Actions pg_dump → POST /api/v1/public/status/backup-report (X-Diagnostics-Key).'}
                </p>
              </div>
              <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setDrillOpen(true)}>
                {isEn ? 'Log Restore Drill' : 'Ghi nhật ký thử khôi phục'}
              </Button>
            </div>

            {backupsQuery.isLoading ? (
              <Skeleton className="h-24 w-full" />
            ) : !backups || backups.restoreDrills.length === 0 ? (
              <EmptyState
                title={isEn ? 'No restore drills recorded yet' : 'Chưa có nhật ký thử khôi phục'}
                description={isEn ? 'Log periodic restore drills to verify RTO compliance.' : 'Ghi nhận các đợt diễn tập khôi phục định kỳ để kiểm chứng RTO.'}
              />
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-ds-sm">
                  <thead>
                    <tr className="border-b border-border text-ds-xs text-fg-secondary">
                      <th className="py-2 pr-3">{isEn ? 'Performed At' : 'Thời điểm'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Environment' : 'Môi trường'}</th>
                      <th className="py-2 pr-3">RTO (s)</th>
                      <th className="py-2 pr-3">{isEn ? 'Result' : 'Kết quả'}</th>
                      <th className="py-2">{isEn ? 'Notes' : 'Ghi chú'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {backups.restoreDrills.map((d) => (
                      <tr key={d.id}>
                        <td className="py-2.5 pr-3 text-ds-xs text-fg-secondary">{formatDateTime(d.performedAt)}</td>
                        <td className="py-2.5 pr-3 text-fg">{d.targetEnvironment}</td>
                        <td className="py-2.5 pr-3 font-mono text-fg">{d.actualRtoSeconds}s</td>
                        <td className="py-2.5 pr-3">
                          <Badge tone={d.passed ? 'success' : 'danger'}>{d.passed ? 'PASS' : 'FAIL'}</Badge>
                        </td>
                        <td className="py-2.5 text-ds-xs text-fg-secondary">{d.notes}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>

          <Card className="space-y-3">
            <h2 className="text-ds-base font-semibold text-fg">
              {isEn ? 'Recent Backup Runs' : 'Lịch sử chạy sao lưu gần đây'}
            </h2>
            {!backups || backups.backups.length === 0 ? (
              <p className="text-ds-xs text-fg-secondary">
                {isEn ? 'No backup runs ingested yet.' : 'Chưa có bản ghi sao lưu nào được gửi về.'}
              </p>
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-ds-xs">
                  <thead>
                    <tr className="border-b border-border text-fg-secondary">
                      <th className="py-2 pr-3">{isEn ? 'Time' : 'Thời gian'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Provider' : 'Nguồn'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Status' : 'Trạng thái'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Size' : 'Dung lượng'}</th>
                      <th className="py-2">{isEn ? 'Duration' : 'Thời lượng'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {backups.backups.map((b) => (
                      <tr key={b.id}>
                        <td className="py-2 pr-3 text-fg-secondary">{formatDateTime(b.recordedAt)}</td>
                        <td className="py-2 pr-3 text-fg">{b.provider} ({b.environment})</td>
                        <td className="py-2 pr-3">
                          <Badge tone={b.status === 'Success' ? 'success' : b.status === 'Failed' ? 'danger' : 'warning'}>
                            {b.status}
                          </Badge>
                        </td>
                        <td className="py-2 pr-3">{formatStorageBytes(b.sizeBytes)}</td>
                        <td className="py-2">{b.durationSeconds}s</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>
        </div>
      )}

      {tab === 'status' && (
        <Card className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h2 className="text-ds-base font-semibold text-fg">
                {isEn ? 'Public Status Page Incidents' : 'Quản lý sự cố Trang trạng thái công khai'}
              </h2>
              <p className="text-ds-xs text-fg-secondary">
                {isEn ? 'Public view available at ' : 'Trang công khai không cần đăng nhập tại '}
                <Link to={to('/status')} className="text-accent font-mono hover:underline">
                  {to('/status')}
                </Link>
              </p>
            </div>
            <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setIncidentOpen(true)}>
              {isEn ? 'Publish Incident' : 'Đăng sự cố công khai'}
            </Button>
          </div>

          {incidentsQuery.isLoading ? (
            <Skeleton className="h-24 w-full" />
          ) : incidents.length === 0 ? (
            <EmptyState
              title={isEn ? 'No incidents published' : 'Chưa có sự cố nào được đăng'}
              description={isEn ? 'All systems are showing Operational on /status.' : 'Mọi thành phần đang hiển thị Hoạt động bình thường trên /status.'}
            />
          ) : (
            <div className="divide-y divide-border">
              {incidents.map((inc) => (
                <div key={inc.id} className="py-3 flex flex-wrap items-start justify-between gap-3">
                  <div className="space-y-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="font-semibold text-ds-sm text-fg">{inc.title}</span>
                      <Badge tone="neutral">{inc.component}</Badge>
                      <Badge tone={inc.state === 'Resolved' ? 'success' : inc.severity === 'Critical' ? 'danger' : 'warning'}>
                        {inc.severity} · {inc.state}
                      </Badge>
                    </div>
                    <p className="text-ds-xs text-fg-secondary">{inc.message}</p>
                    <p className="text-ds-xs text-fg-tertiary">{formatDateTime(inc.updatedAt)}</p>
                  </div>
                  {inc.state !== 'Resolved' && (
                    <Button
                      size="sm"
                      variant="secondary"
                      leftIcon={<ShieldCheck className="h-3.5 w-3.5" />}
                      onClick={() => resolveIncidentMutation.mutate(inc)}
                    >
                      {isEn ? 'Mark Resolved' : 'Đánh dấu đã khắc phục'}
                    </Button>
                  )}
                </div>
              ))}
            </div>
          )}
        </Card>
      )}

      {/* Restore Drill Dialog */}
      <Dialog open={drillOpen} onOpenChange={setDrillOpen} title={isEn ? 'Record Restore Drill' : 'Ghi nhật ký thử khôi phục'}>
        <form onSubmit={handleRecordDrill} className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={isEn ? 'Target Environment' : 'Môi trường thử'}
              value={drillEnv}
              onChange={(e) => setDrillEnv(e.target.value)}
              required
            />
            <Input
              label={isEn ? 'Actual RTO (seconds)' : 'RTO thực tế (giây)'}
              type="number"
              min={1}
              value={drillRto}
              onChange={(e) => setDrillRto(e.target.value)}
              required
            />
          </div>
          <label className="flex items-center gap-2 text-ds-sm text-fg cursor-pointer">
            <input
              type="checkbox"
              checked={drillPassed}
              onChange={(e) => setDrillPassed(e.target.checked)}
              className="h-4 w-4 rounded border-border"
            />
            <span>{isEn ? 'Drill passed verification checks' : 'Đạt tiêu chuẩn kiểm thử khôi phục'}</span>
          </label>
          <Textarea
            label={isEn ? 'Verification Notes' : 'Ghi chú kiểm chứng'}
            value={drillNotes}
            onChange={(e) => setDrillNotes(e.target.value)}
            required
            rows={3}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setDrillOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={recordDrillMutation.isPending}>
              {isEn ? 'Save Drill Log' : 'Lưu nhật ký'}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Publish Incident Dialog */}
      <Dialog open={incidentOpen} onOpenChange={setIncidentOpen} title={isEn ? 'Publish Public Status Incident' : 'Đăng sự cố công khai'}>
        <form onSubmit={handleCreateIncident} className="space-y-4">
          <Input
            label={isEn ? 'Incident Title' : 'Tiêu đề sự cố'}
            value={incTitle}
            onChange={(e) => setIncTitle(e.target.value)}
            required
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <Select
              label={isEn ? 'Component' : 'Thành phần'}
              value={incComponent}
              onValueChange={setIncComponent}
              options={['Api', 'Database', 'BackgroundWorkers', 'Email', 'Storage', 'AiAssistant'].map((c) => ({
                value: c,
                label: c,
              }))}
            />
            <Select
              label={isEn ? 'Severity' : 'Mức độ'}
              value={incSeverity}
              onValueChange={(v) => setIncSeverity(v as 'Minor' | 'Major' | 'Critical' | 'Maintenance')}
              options={['Minor', 'Major', 'Critical', 'Maintenance'].map((s) => ({ value: s, label: s }))}
            />
          </div>
          <Textarea
            label={isEn ? 'Public Update Message' : 'Thông báo công khai'}
            value={incMessage}
            onChange={(e) => setIncMessage(e.target.value)}
            required
            rows={3}
          />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setIncidentOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={createIncidentMutation.isPending}>
              {isEn ? 'Publish' : 'Đăng công khai'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
