import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Megaphone, Plus, PowerOff, Wrench } from 'lucide-react';
import { FormEvent, useState } from 'react';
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
  Tabs,
  Textarea,
  useToast,
} from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime, type PlatformTenantSummary } from '../shared/types';

interface AnnouncementItem {
  id: string;
  title: string;
  body: string;
  severity: 'Info' | 'Warning' | 'Critical';
  targetScope: 'All' | 'Plan' | 'Status' | 'Tag';
  targetValue?: string | null;
  sendEmail: boolean;
  isDismissible: boolean;
  startsAt: string;
  expiresAt?: string | null;
  isActive: boolean;
  recipientsNotifiedCount: number;
  createdByEmail: string;
  createdAt: string;
}

interface MaintenanceItem {
  id: string;
  scope: 'Global' | 'Tenant';
  tenantId?: string | null;
  tenantName?: string | null;
  message: string;
  startsAt: string;
  estimatedEndsAt?: string | null;
  isActive: boolean;
  createdByEmail: string;
  endedAt?: string | null;
}

export function PlatformAnnouncementsMaintenancePage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  // Announcement state
  const [annOpen, setAnnOpen] = useState(false);
  const [title, setTitle] = useState('');
  const [body, setBody] = useState('');
  const [severity, setSeverity] = useState<'Info' | 'Warning' | 'Critical'>('Info');
  const [targetScope, setTargetScope] = useState<'All' | 'Plan' | 'Status' | 'Tag'>('All');
  const [targetValue, setTargetValue] = useState('');
  const [sendEmail, setSendEmail] = useState(true);
  const [isDismissible, setIsDismissible] = useState(true);
  const [expiresAt, setExpiresAt] = useState('');

  // Maintenance state
  const [maintOpen, setMaintOpen] = useState(false);
  const [maintScope, setMaintScope] = useState<'Global' | 'Tenant'>('Global');
  const [maintTenantId, setMaintTenantId] = useState('');
  const [maintMessage, setMaintMessage] = useState('');
  const [maintEndsAt, setMaintEndsAt] = useState('');

  const annQuery = useQuery({
    queryKey: ['platform-announcements'],
    queryFn: async () => (await api.get<AnnouncementItem[]>('/platform/operations/announcements')).data,
  });

  const maintQuery = useQuery({
    queryKey: ['platform-maintenance'],
    queryFn: async () => (await api.get<MaintenanceItem[]>('/platform/operations/maintenance')).data,
  });

  const tenantsQuery = useQuery({
    queryKey: ['platform-tenants'],
    queryFn: async () => (await api.get<PlatformTenantSummary[]>('/platform/tenants')).data,
    staleTime: 60_000,
  });

  const createAnnMutation = useMutation({
    mutationFn: async () => {
      await api.post('/platform/operations/announcements', {
        title: title.trim(),
        body: body.trim(),
        severity,
        targetScope,
        targetValue: targetScope === 'All' ? null : targetValue.trim() || null,
        sendEmail,
        isDismissible,
        expiresAt: expiresAt ? new Date(`${expiresAt}T23:59:59Z`).toISOString() : null,
      });
    },
    onSuccess: () => {
      setAnnOpen(false);
      setTitle('');
      setBody('');
      void queryClient.invalidateQueries({ queryKey: ['platform-announcements'] });
      toast({ tone: 'success', title: isEn ? 'Announcement published.' : 'Đã phát hành thông báo toàn nền tảng.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const toggleAnnMutation = useMutation({
    mutationFn: async (a: AnnouncementItem) => {
      await api.post(`/platform/operations/announcements/${a.id}/active`, { isActive: !a.isActive });
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['platform-announcements'] }),
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const startMaintMutation = useMutation({
    mutationFn: async () => {
      await api.post('/platform/operations/maintenance', {
        scope: maintScope,
        tenantId: maintScope === 'Tenant' ? maintTenantId : null,
        message: maintMessage.trim(),
        estimatedEndsAt: maintEndsAt ? new Date(maintEndsAt).toISOString() : null,
      });
    },
    onSuccess: () => {
      setMaintOpen(false);
      setMaintMessage('');
      void queryClient.invalidateQueries({ queryKey: ['platform-maintenance'] });
      toast({ tone: 'warning', title: isEn ? 'Maintenance mode enabled.' : 'Đã bật chế độ bảo trì.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const endMaintMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/platform/operations/maintenance/${id}/end`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-maintenance'] });
      toast({ tone: 'success', title: isEn ? 'Maintenance mode ended.' : 'Đã kết thúc chế độ bảo trì.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const announcementsTab = (
    <div className="space-y-4">
      <div className="flex justify-end">
        <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setAnnOpen(true)}>
          {isEn ? 'New Announcement' : 'Tạo thông báo mới'}
        </Button>
      </div>
      {annQuery.isLoading ? (
        <Skeleton className="h-40 w-full" />
      ) : !annQuery.data?.length ? (
        <EmptyState icon={<Megaphone className="h-6 w-6" />} title={isEn ? 'No announcements yet' : 'Chưa có thông báo nào'} />
      ) : (
        <div className="space-y-3">
          {annQuery.data.map((a) => (
            <Card key={a.id} className="space-y-2">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div>
                  <div className="flex items-center gap-2 flex-wrap">
                    <h3 className="text-ds-base font-semibold text-fg">{a.title}</h3>
                    <Badge tone={a.severity === 'Critical' ? 'danger' : a.severity === 'Warning' ? 'warning' : 'info'}>
                      {a.severity}
                    </Badge>
                    <Badge tone={a.isActive ? 'success' : 'neutral'}>{a.isActive ? 'Active' : 'Inactive'}</Badge>
                  </div>
                  <p className="text-ds-xs text-fg-secondary mt-0.5">
                    {isEn ? 'Target:' : 'Đối tượng:'} {a.targetScope}{a.targetValue ? ` (${a.targetValue})` : ''} ·{' '}
                    {a.sendEmail ? `${a.recipientsNotifiedCount} email(s)` : isEn ? 'In-app only' : 'Chỉ trong app'} ·{' '}
                    {formatDateTime(a.createdAt, i18n.language)}
                  </p>
                </div>
                <Button size="sm" variant="secondary" onClick={() => toggleAnnMutation.mutate(a)}>
                  {a.isActive ? (isEn ? 'Deactivate' : 'Ẩn') : isEn ? 'Activate' : 'Hiện lại'}
                </Button>
              </div>
              <p className="text-ds-sm text-fg whitespace-pre-wrap">{a.body}</p>
            </Card>
          ))}
        </div>
      )}
    </div>
  );

  const maintenanceTab = (
    <div className="space-y-4">
      <Card className="border-warning/40 bg-warning/10 text-ds-xs text-fg space-y-1">
        <p className="font-semibold text-warning">{isEn ? 'Exam-Safe Maintenance Policy (ADR-038)' : 'Cơ chế Bảo trì An toàn cho Kỳ thi (ADR-038)'}</p>
        <p>
          {isEn
            ? 'During maintenance, SuperAdmin remains allowed, read-only requests stay available, and in-progress exam autosave/submission/heartbeat calls (/api/v1/attempts/*) are never blocked.'
            : 'Trong lúc bảo trì, SuperAdmin vẫn truy cập bình thường, thao tác đọc vẫn mở, và các bài thi đang diễn ra (autosave, nộp bài, heartbeat tại /api/v1/attempts/*) tuyệt đối không bị gián đoạn.'}
        </p>
      </Card>

      <div className="flex justify-end">
        <Button size="sm" variant="danger" leftIcon={<Wrench className="h-4 w-4" />} onClick={() => setMaintOpen(true)}>
          {isEn ? 'Start Maintenance Window' : 'Bật chế độ bảo trì'}
        </Button>
      </div>

      {maintQuery.isLoading ? (
        <Skeleton className="h-36 w-full" />
      ) : !maintQuery.data?.length ? (
        <EmptyState icon={<Wrench className="h-6 w-6" />} title={isEn ? 'No maintenance windows recorded' : 'Chưa có lịch sử bảo trì'} />
      ) : (
        <div className="space-y-3">
          {maintQuery.data.map((m) => (
            <Card key={m.id} className="flex flex-wrap items-start justify-between gap-3">
              <div className="space-y-1">
                <div className="flex items-center gap-2 flex-wrap">
                  <Badge tone={m.isActive ? 'danger' : 'neutral'}>{m.isActive ? 'ACTIVE' : 'ENDED'}</Badge>
                  <Badge tone="neutral">{m.scope === 'Global' ? (isEn ? 'Entire Platform' : 'Toàn nền tảng') : m.tenantName ?? m.tenantId}</Badge>
                </div>
                <p className="text-ds-sm font-medium text-fg">{m.message}</p>
                <p className="text-ds-xs text-fg-secondary">
                  {isEn ? 'Started:' : 'Bắt đầu:'} {formatDateTime(m.startsAt, i18n.language)}
                  {m.estimatedEndsAt ? ` · ETA: ${formatDateTime(m.estimatedEndsAt, i18n.language)}` : ''}
                  {m.endedAt ? ` · ${isEn ? 'Ended:' : 'Kết thúc:'} ${formatDateTime(m.endedAt, i18n.language)}` : ''}
                </p>
              </div>
              {m.isActive && (
                <Button size="sm" leftIcon={<PowerOff className="h-3.5 w-3.5" />} loading={endMaintMutation.isPending} onClick={() => endMaintMutation.mutate(m.id)}>
                  {isEn ? 'End Maintenance' : 'Kết thúc bảo trì'}
                </Button>
              )}
            </Card>
          ))}
        </div>
      )}
    </div>
  );

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-ds-xl font-semibold text-fg">{isEn ? 'Announcements & Maintenance' : 'Thông báo & Bảo trì Nền tảng'}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {isEn
            ? 'Broadcast operational notices to Center Admins and manage exam-safe maintenance windows.'
            : 'Gửi thông báo tới Admin trung tâm theo nhóm và điều khiển chế độ bảo trì an toàn.'}
        </p>
      </div>

      <Tabs
        defaultValue="announcements"
        items={[
          { value: 'announcements', label: isEn ? 'Broadcast Announcements' : 'Thông báo toàn nền tảng', content: announcementsTab },
          { value: 'maintenance', label: isEn ? 'Maintenance Windows' : 'Chế độ bảo trì', content: maintenanceTab },
        ]}
      />

      <Dialog open={annOpen} onOpenChange={setAnnOpen} title={isEn ? 'Create Platform Announcement' : 'Tạo thông báo toàn nền tảng'}>
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createAnnMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input label={isEn ? 'Title' : 'Tiêu đề'} required value={title} onChange={(e) => setTitle(e.target.value)} />
          <Textarea label={isEn ? 'Message' : 'Nội dung'} required rows={4} value={body} onChange={(e) => setBody(e.target.value)} />
          <div className="grid grid-cols-2 gap-3">
            <Select
              label={isEn ? 'Severity' : 'Mức độ'}
              value={severity}
              onValueChange={(v) => setSeverity(v as 'Info' | 'Warning' | 'Critical')}
              options={[
                { value: 'Info', label: 'Info' },
                { value: 'Warning', label: 'Warning' },
                { value: 'Critical', label: 'Critical' },
              ]}
            />
            <Select
              label={isEn ? 'Target Audience' : 'Nhóm đối tượng'}
              value={targetScope}
              onValueChange={(v) => setTargetScope(v as 'All' | 'Plan' | 'Status' | 'Tag')}
              options={[
                { value: 'All', label: isEn ? 'All Organizations' : 'Tất cả trung tâm' },
                { value: 'Plan', label: isEn ? 'By Plan Code' : 'Theo mã gói (pro/max)' },
                { value: 'Status', label: isEn ? 'By Status' : 'Theo trạng thái' },
                { value: 'Tag', label: isEn ? 'By Internal Tag' : 'Theo thẻ CRM' },
              ]}
            />
          </div>
          {targetScope !== 'All' && (
            <Input
              label={isEn ? 'Target Value' : 'Giá trị lọc (VD: pro, Active, vip)'}
              required
              value={targetValue}
              onChange={(e) => setTargetValue(e.target.value)}
            />
          )}
          <Input label={isEn ? 'Expires on (optional)' : 'Hạn hiển thị (tùy chọn)'} type="date" value={expiresAt} onChange={(e) => setExpiresAt(e.target.value)} />
          <div className="flex flex-wrap gap-4">
            <Checkbox checked={sendEmail} onCheckedChange={(v) => setSendEmail(Boolean(v))} label={isEn ? 'Also send email to Center Admins' : 'Gửi kèm email tới Admin trung tâm'} />
            <Checkbox checked={isDismissible} onCheckedChange={(v) => setIsDismissible(Boolean(v))} label={isEn ? 'Allow dismissing banner' : 'Cho phép đóng banner'} />
          </div>
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setAnnOpen(false)}>{isEn ? 'Cancel' : 'Hủy'}</Button>
            <Button type="submit" loading={createAnnMutation.isPending}>{isEn ? 'Publish' : 'Phát hành'}</Button>
          </div>
        </form>
      </Dialog>

      <Dialog open={maintOpen} onOpenChange={setMaintOpen} title={isEn ? 'Start Maintenance Mode' : 'Bật chế độ bảo trì'}>
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            startMaintMutation.mutate();
          }}
          className="space-y-4"
        >
          <Select
            label={isEn ? 'Scope' : 'Phạm vi bảo trì'}
            value={maintScope}
            onValueChange={(v) => setMaintScope(v as 'Global' | 'Tenant')}
            options={[
              { value: 'Global', label: isEn ? 'Entire Platform (Global)' : 'Toàn nền tảng (Global)' },
              { value: 'Tenant', label: isEn ? 'Single Organization' : 'Một trung tâm cụ thể' },
            ]}
          />
          {maintScope === 'Tenant' && (
            <Select
              label={isEn ? 'Organization' : 'Chọn trung tâm'}
              value={maintTenantId}
              onValueChange={setMaintTenantId}
              options={(tenantsQuery.data ?? []).map((t) => ({ value: t.id, label: `${t.name} (/t/${t.slug})` }))}
            />
          )}
          <Textarea
            label={isEn ? 'Maintenance Notice Message (shown in 503 response)' : 'Thông điệp bảo trì hiển thị cho người dùng'}
            required
            rows={3}
            value={maintMessage}
            onChange={(e) => setMaintMessage(e.target.value)}
            placeholder={isEn ? 'Scheduled database upgrade. Active exams continue unaffected.' : 'Hệ thống đang nâng cấp định kỳ. Các bài thi đang diễn ra vẫn hoạt động bình thường.'}
          />
          <Input label={isEn ? 'Estimated End (optional)' : 'Thời gian dự kiến xong (tùy chọn)'} type="datetime-local" value={maintEndsAt} onChange={(e) => setMaintEndsAt(e.target.value)} />
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setMaintOpen(false)}>{isEn ? 'Cancel' : 'Hủy'}</Button>
            <Button type="submit" variant="danger" loading={startMaintMutation.isPending} disabled={!maintMessage.trim() || (maintScope === 'Tenant' && !maintTenantId)}>
              {isEn ? 'Enable Maintenance' : 'Xác nhận bật bảo trì'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
