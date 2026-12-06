import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, MailWarning, RefreshCw, Save, UserCheck, X } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Dialog, EmptyState, Input, Tabs, useToast } from '../components/ui';
import { api, extractErrorMessage } from '../lib/api';

interface PendingUser {
  userId: string;
  email: string;
  fullName: string;
  role: string;
  registeredAt: string;
}

interface RegistrationSettings {
  allowSelfRegistration: boolean;
  requireApproval: boolean;
  allowedSelfRegRoles: string;
  allowedEmailDomains?: string | null;
}

interface FailedEmail {
  id: string;
  toEmail: string;
  subject: string;
  attempts: number;
  occurredAt: string;
  nextRetryAt?: string | null;
  lastError?: string | null;
}

export function AdminApprovalsPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [rejectOpen, setRejectOpen] = useState(false);
  const [rejectReason, setRejectReason] = useState('');

  const [allowSelfReg, setAllowSelfReg] = useState(false);
  const [requireApproval, setRequireApproval] = useState(true);
  const [allowedRoles, setAllowedRoles] = useState('Student,Parent');
  const [allowedDomains, setAllowedDomains] = useState('');

  const pendingQuery = useQuery({
    queryKey: ['admin-pending-approvals'],
    queryFn: async () =>
      (await api.get<{ pendingCount: number; items: PendingUser[] }>('/registration/pending')).data,
  });

  const settingsQuery = useQuery({
    queryKey: ['admin-registration-settings'],
    queryFn: async () => (await api.get<RegistrationSettings>('/registration/settings')).data,
  });

  const failedEmailsQuery = useQuery({
    queryKey: ['admin-failed-emails'],
    queryFn: async () => (await api.get<FailedEmail[]>('/registration/failed-emails')).data,
  });

  useEffect(() => {
    if (settingsQuery.data) {
      setAllowSelfReg(settingsQuery.data.allowSelfRegistration);
      setRequireApproval(settingsQuery.data.requireApproval);
      setAllowedRoles(settingsQuery.data.allowedSelfRegRoles);
      setAllowedDomains(settingsQuery.data.allowedEmailDomains ?? '');
    }
  }, [settingsQuery.data]);

  const approveMutation = useMutation({
    mutationFn: async (userIds: string[]) =>
      (await api.post<number>('/registration/approve', { userIds, publicBaseUrl: window.location.origin })).data,
    onSuccess: (count) => {
      setSelectedIds([]);
      void queryClient.invalidateQueries({ queryKey: ['admin-pending-approvals'] });
      toast({
        tone: 'success',
        title: isEn ? `Approved ${count} account(s).` : `Đã duyệt ${count} tài khoản.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const rejectMutation = useMutation({
    mutationFn: async () =>
      (await api.post<number>('/registration/reject', { userIds: selectedIds, reason: rejectReason.trim() })).data,
    onSuccess: (count) => {
      setSelectedIds([]);
      setRejectOpen(false);
      setRejectReason('');
      void queryClient.invalidateQueries({ queryKey: ['admin-pending-approvals'] });
      toast({
        tone: 'info',
        title: isEn ? `Declined ${count} registration(s).` : `Đã từ chối ${count} yêu cầu.`,
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const saveSettingsMutation = useMutation({
    mutationFn: async () =>
      (await api.put<RegistrationSettings>('/registration/settings', {
        allowSelfRegistration: allowSelfReg,
        requireApproval,
        allowedSelfRegRoles: allowedRoles,
        allowedEmailDomains: allowedDomains.trim() || null,
      })).data,
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['admin-registration-settings'] });
      toast({ tone: 'success', title: isEn ? 'Settings saved.' : 'Đã lưu cấu hình tự đăng ký.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const retryEmailMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/registration/failed-emails/${id}/retry`);
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['admin-failed-emails'] });
      toast({ tone: 'success', title: isEn ? 'Queued email for retry.' : 'Đã đưa email vào hàng đợi gửi lại.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  function toggleSelect(id: string) {
    setSelectedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  }

  function handleSaveSettings(e: FormEvent) {
    e.preventDefault();
    saveSettingsMutation.mutate();
  }

  const pendingItems = pendingQuery.data?.items ?? [];

  const pendingTab = (
    <div className="space-y-4">
      {selectedIds.length > 0 && (
        <Card padding="sm" className="flex flex-wrap items-center justify-between gap-2 bg-surface">
          <span className="text-ds-sm font-medium">
            {isEn ? `${selectedIds.length} selected` : `Đang chọn ${selectedIds.length} yêu cầu`}
          </span>
          <div className="flex items-center gap-2">
            <Button
              size="sm"
              leftIcon={<Check className="h-3.5 w-3.5" />}
              loading={approveMutation.isPending}
              onClick={() => approveMutation.mutate(selectedIds)}
            >
              {isEn ? 'Approve Selected' : 'Duyệt hàng loạt'}
            </Button>
            <Button
              size="sm"
              variant="danger"
              leftIcon={<X className="h-3.5 w-3.5" />}
              onClick={() => setRejectOpen(true)}
            >
              {isEn ? 'Decline' : 'Từ chối'}
            </Button>
          </div>
        </Card>
      )}

      {pendingItems.length === 0 ? (
        <EmptyState
          icon={<UserCheck className="h-6 w-6" />}
          title={isEn ? 'No pending approvals' : 'Không có yêu cầu chờ duyệt'}
        />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full text-left text-ds-sm">
            <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3 w-10">
                  <input
                    type="checkbox"
                    checked={selectedIds.length === pendingItems.length && pendingItems.length > 0}
                    onChange={(e) => setSelectedIds(e.target.checked ? pendingItems.map((x) => x.userId) : [])}
                  />
                </th>
                <th className="px-4 py-3">{isEn ? 'Applicant' : 'Người đăng ký'}</th>
                <th className="px-4 py-3">{isEn ? 'Role' : 'Vai trò'}</th>
                <th className="px-4 py-3">{isEn ? 'Registered' : 'Ngày đăng ký'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Actions' : 'Thao tác'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {pendingItems.map((item) => (
                <tr key={item.userId} className="hover:bg-surface/60">
                  <td className="px-4 py-3">
                    <input
                      type="checkbox"
                      checked={selectedIds.includes(item.userId)}
                      onChange={() => toggleSelect(item.userId)}
                    />
                  </td>
                  <td className="px-4 py-3">
                    <div className="font-medium text-fg">{item.fullName}</div>
                    <div className="text-ds-xs text-fg-secondary">{item.email}</div>
                  </td>
                  <td className="px-4 py-3">
                    <Badge tone="neutral">{item.role}</Badge>
                  </td>
                  <td className="px-4 py-3 text-ds-xs text-fg-secondary">
                    {new Date(item.registeredAt).toLocaleString()}
                  </td>
                  <td className="px-4 py-3 text-right space-x-1.5">
                    <Button
                      size="sm"
                      leftIcon={<Check className="h-3.5 w-3.5" />}
                      onClick={() => approveMutation.mutate([item.userId])}
                    >
                      {isEn ? 'Approve' : 'Duyệt'}
                    </Button>
                    <Button
                      size="sm"
                      variant="danger"
                      leftIcon={<X className="h-3.5 w-3.5" />}
                      onClick={() => {
                        setSelectedIds([item.userId]);
                        setRejectOpen(true);
                      }}
                    >
                      {isEn ? 'Reject' : 'Từ chối'}
                    </Button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}
    </div>
  );

  const settingsTab = (
    <Card className="max-w-xl">
      <form onSubmit={handleSaveSettings} className="space-y-4">
        <label className="flex items-center gap-2.5 text-ds-sm text-fg cursor-pointer">
          <input
            type="checkbox"
            checked={allowSelfReg}
            onChange={(e) => setAllowSelfReg(e.target.checked)}
          />
          <span>{isEn ? 'Allow public self-registration for this center' : 'Cho phép người dùng tự đăng ký tại trung tâm'}</span>
        </label>
        <label className="flex items-center gap-2.5 text-ds-sm text-fg cursor-pointer">
          <input
            type="checkbox"
            checked={requireApproval}
            onChange={(e) => setRequireApproval(e.target.checked)}
          />
          <span>{isEn ? 'Require administrator approval after email verification' : 'Yêu cầu quản trị viên duyệt sau khi xác thực email'}</span>
        </label>
        <Input
          label={isEn ? 'Allowed roles (comma-separated, never Admin)' : 'Vai trò cho phép (ngăn cách dấu phẩy, không bao gồm Admin)'}
          value={allowedRoles}
          onChange={(e) => setAllowedRoles(e.target.value)}
          placeholder="Student,Parent"
        />
        <Input
          label={isEn ? 'Allowed email domains (optional, e.g. school.edu.vn)' : 'Giới hạn tên miền email (tùy chọn, VD: school.edu.vn)'}
          value={allowedDomains}
          onChange={(e) => setAllowedDomains(e.target.value)}
          placeholder="example.edu.vn,gmail.com"
        />
        <Button type="submit" loading={saveSettingsMutation.isPending} leftIcon={<Save className="h-4 w-4" />}>
          {isEn ? 'Save Settings' : 'Lưu cấu hình'}
        </Button>
      </form>
    </Card>
  );

  const failedEmailsTab = !failedEmailsQuery.data?.length ? (
    <EmptyState
      icon={<MailWarning className="h-6 w-6" />}
      title={isEn ? 'No failed emails' : 'Không có email gửi lỗi'}
    />
  ) : (
    <Card padding="none" className="overflow-x-auto">
      <table className="w-full text-left text-ds-sm">
        <thead className="border-b border-border bg-surface text-ds-xs uppercase text-fg-secondary">
          <tr>
            <th className="px-4 py-3">{isEn ? 'Recipient' : 'Người nhận'}</th>
            <th className="px-4 py-3">{isEn ? 'Subject' : 'Tiêu đề'}</th>
            <th className="px-4 py-3">{isEn ? 'Attempts' : 'Số lần thử'}</th>
            <th className="px-4 py-3">{isEn ? 'Last Error' : 'Lỗi gần nhất'}</th>
            <th className="px-4 py-3 text-right">{isEn ? 'Retry' : 'Thử lại'}</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-border">
          {failedEmailsQuery.data.map((m) => (
            <tr key={m.id}>
              <td className="px-4 py-3 text-ds-xs">{m.toEmail}</td>
              <td className="px-4 py-3 text-ds-xs font-medium">{m.subject}</td>
              <td className="px-4 py-3 text-ds-xs">{m.attempts}</td>
              <td className="px-4 py-3 text-ds-xs text-danger max-w-xs truncate">{m.lastError}</td>
              <td className="px-4 py-3 text-right">
                <Button
                  size="sm"
                  variant="secondary"
                  leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
                  onClick={() => retryEmailMutation.mutate(m.id)}
                >
                  {isEn ? 'Retry' : 'Gửi lại'}
                </Button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-ds-xl font-semibold text-fg">
          {isEn ? 'Registrations & Approvals' : 'Duyệt đăng ký & Email trung tâm'}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {isEn
            ? 'Review self-registered accounts, configure registration policy, and monitor delivery failures.'
            : 'Duyệt/từ chối tài khoản tự đăng ký, cấu hình chính sách đăng ký và theo dõi email lỗi của trung tâm.'}
        </p>
      </div>

      <Tabs
        defaultValue="pending"
        items={[
          {
            value: 'pending',
            label: `${isEn ? 'Pending Approvals' : 'Chờ duyệt'} (${pendingItems.length})`,
            content: pendingTab,
          },
          {
            value: 'settings',
            label: isEn ? 'Registration Policy' : 'Cấu hình tự đăng ký',
            content: settingsTab,
          },
          {
            value: 'emails',
            label: `${isEn ? 'Failed Emails' : 'Email lỗi'} (${failedEmailsQuery.data?.length ?? 0})`,
            content: failedEmailsTab,
          },
        ]}
      />

      <Dialog
        open={rejectOpen}
        onOpenChange={setRejectOpen}
        title={isEn ? 'Decline Registration' : 'Từ chối yêu cầu đăng ký'}
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            rejectMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input
            label={isEn ? 'Reason (required)' : 'Lý do từ chối (bắt buộc)'}
            required
            value={rejectReason}
            onChange={(e) => setRejectReason(e.target.value)}
            placeholder={isEn ? 'E.g. Not on enrolled student list' : 'VD: Không thuộc danh sách học viên của trung tâm'}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setRejectOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" variant="danger" loading={rejectMutation.isPending}>
              {isEn ? 'Confirm Decline' : 'Xác nhận từ chối'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
