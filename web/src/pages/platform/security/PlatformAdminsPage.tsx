import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Lock, Plus, ShieldAlert, ShieldCheck, Unlock, UserCog } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Badge, Button, Card, Dialog, Input, Skeleton, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime } from '../shared/types';

interface PlatformAdminItem {
  id: string;
  email: string;
  fullName: string;
  isActive: boolean;
  twoFactorEnabled: boolean;
  lastLoginAt?: string | null;
  createdAt: string;
  activeSessionsCount: number;
}

export function PlatformAdminsPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { to } = useLocale();
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [createOpen, setCreateOpen] = useState(false);
  const [email, setEmail] = useState('');
  const [fullName, setFullName] = useState('');
  const [tempPassword, setTempPassword] = useState('');

  const query = useQuery({
    queryKey: ['platform-admins'],
    queryFn: async () => (await api.get<PlatformAdminItem[]>('/platform/security/admins')).data,
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      await api.post('/platform/security/admins', {
        email: email.trim(),
        fullName: fullName.trim(),
        temporaryPassword: tempPassword,
      });
    },
    onSuccess: () => {
      setCreateOpen(false);
      setEmail('');
      setFullName('');
      setTempPassword('');
      void queryClient.invalidateQueries({ queryKey: ['platform-admins'] });
      toast({ tone: 'success', title: isEn ? 'SuperAdmin account created.' : 'Đã tạo tài khoản SuperAdmin mới.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const statusMutation = useMutation({
    mutationFn: async ({ id, isActive }: { id: string; isActive: boolean }) => {
      await api.post(`/platform/security/admins/${id}/status`, {
        isActive,
        reason: isActive ? 'Reactivated by SuperAdmin' : 'Deactivated by SuperAdmin',
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-admins'] });
      toast({ tone: 'success', title: isEn ? 'Admin status updated.' : 'Đã cập nhật trạng thái tài khoản.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const revokeSessionsMutation = useMutation({
    mutationFn: async (userId: string) => {
      await api.post('/platform/security/revoke-user-sessions', {
        userId,
        reason: 'SuperAdmin manual session revocation',
      });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-admins'] });
      toast({ tone: 'info', title: isEn ? 'All active sessions revoked.' : 'Đã thu hồi toàn bộ phiên đăng nhập.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const admins = query.data ?? [];
  const missing2faCount = admins.filter((a) => a.isActive && !a.twoFactorEnabled).length;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
            <UserCog className="h-5 w-5 text-accent" aria-hidden="true" />
            {isEn ? 'Platform Admin Accounts (SuperAdmin)' : 'Tài khoản Quản trị Nền tảng (SuperAdmin)'}
          </h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">
            {isEn
              ? 'Manage platform operators, enforce mandatory 2FA TOTP, inspect active sessions, and protect the last active SuperAdmin.'
              : 'Quản lý đội ngũ SuperAdmin, bắt buộc bật 2FA TOTP, thu hồi phiên và bảo vệ không khóa SuperAdmin cuối cùng.'}
          </p>
        </div>
        <Button onClick={() => setCreateOpen(true)} leftIcon={<Plus className="h-4 w-4" />}>
          {isEn ? 'New SuperAdmin' : 'Thêm SuperAdmin'}
        </Button>
      </div>

      {missing2faCount > 0 && (
        <Card className="border-warning/50 bg-warning/10 flex flex-wrap items-center justify-between gap-3 text-ds-xs">
          <div className="flex items-start gap-2">
            <ShieldAlert className="h-4 w-4 text-warning shrink-0 mt-0.5" aria-hidden="true" />
            <div>
              <p className="font-semibold text-warning">
                {isEn
                  ? `${missing2faCount} active SuperAdmin account(s) do not have 2FA (TOTP) enabled.`
                  : `Có ${missing2faCount} tài khoản SuperAdmin đang hoạt động chưa bật 2FA (TOTP).`}
              </p>
              <p className="text-fg-secondary">
                {isEn
                  ? 'All SuperAdmin accounts must enable TOTP two-factor authentication in Profile Settings.'
                  : 'Mọi tài khoản SuperAdmin bắt buộc bật xác thực 2 lớp TOTP tại trang Hồ sơ cá nhân.'}
              </p>
            </div>
          </div>
          <Link to={to('/profile')}>
            <Button size="sm" variant="secondary">
              {isEn ? 'Configure My 2FA' : 'Bật 2FA ngay'}
            </Button>
          </Link>
        </Card>
      )}

      {query.isLoading ? (
        <Skeleton className="h-48 w-full" />
      ) : (
        <Card padding="none" className="overflow-x-auto">
          <table className="w-full min-w-[760px] text-left text-ds-xs">
            <thead className="border-b border-border bg-surface uppercase text-fg-secondary">
              <tr>
                <th className="px-4 py-3">{isEn ? 'Operator' : 'Quản trị viên'}</th>
                <th className="px-4 py-3">2FA (TOTP)</th>
                <th className="px-4 py-3">{isEn ? 'Status' : 'Trạng thái'}</th>
                <th className="px-4 py-3">{isEn ? 'Active Sessions' : 'Phiên hoạt động'}</th>
                <th className="px-4 py-3">{isEn ? 'Last Login' : 'Đăng nhập cuối'}</th>
                <th className="px-4 py-3 text-right">{isEn ? 'Actions' : 'Thao tác'}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {admins.map((a) => (
                <tr key={a.id} className="hover:bg-surface/60">
                  <td className="px-4 py-2.5">
                    <div className="font-semibold text-fg">{a.fullName}</div>
                    <div className="font-mono text-fg-secondary">{a.email}</div>
                  </td>
                  <td className="px-4 py-2.5">
                    <Badge tone={a.twoFactorEnabled ? 'success' : 'warning'}>
                      {a.twoFactorEnabled ? (isEn ? 'Enabled' : 'Đã bật') : isEn ? 'Required' : 'Chưa bật'}
                    </Badge>
                  </td>
                  <td className="px-4 py-2.5">
                    <Badge tone={a.isActive ? 'success' : 'danger'}>{a.isActive ? 'Active' : 'Disabled'}</Badge>
                  </td>
                  <td className="px-4 py-2.5 font-mono">{a.activeSessionsCount}</td>
                  <td className="px-4 py-2.5 text-fg-secondary whitespace-nowrap">
                    {formatDateTime(a.lastLoginAt, i18n.language)}
                  </td>
                  <td className="px-4 py-2.5 text-right whitespace-nowrap">
                    <div className="inline-flex items-center gap-1.5">
                      {a.activeSessionsCount > 0 && (
                        <Button size="sm" variant="secondary" onClick={() => revokeSessionsMutation.mutate(a.id)}>
                          {isEn ? 'Revoke Sessions' : 'Thu hồi phiên'}
                        </Button>
                      )}
                      <Button
                        size="sm"
                        variant={a.isActive ? 'danger' : 'primary'}
                        leftIcon={a.isActive ? <Lock className="h-3.5 w-3.5" /> : <Unlock className="h-3.5 w-3.5" />}
                        onClick={() => statusMutation.mutate({ id: a.id, isActive: !a.isActive })}
                      >
                        {a.isActive ? (isEn ? 'Deactivate' : 'Khóa') : isEn ? 'Activate' : 'Mở khóa'}
                      </Button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      )}

      <Dialog open={createOpen} onOpenChange={setCreateOpen} title={isEn ? 'Create Platform SuperAdmin' : 'Tạo tài khoản SuperAdmin'}>
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createMutation.mutate();
          }}
          className="space-y-4"
        >
          <Input label="Email" type="email" required value={email} onChange={(e) => setEmail(e.target.value)} placeholder="ops@vinaexam.vn" />
          <Input label={isEn ? 'Full Name' : 'Họ và tên'} required value={fullName} onChange={(e) => setFullName(e.target.value)} />
          <Input
            label={isEn ? 'Temporary Password (min 10 chars)' : 'Mật khẩu tạm (tối thiểu 10 ký tự)'}
            type="password"
            minLength={10}
            required
            value={tempPassword}
            onChange={(e) => setTempPassword(e.target.value)}
          />
          <div className="rounded-control bg-surface p-2.5 text-ds-xs text-fg-secondary flex items-center gap-2">
            <ShieldCheck className="h-4 w-4 text-accent shrink-0" aria-hidden="true" />
            <span>{isEn ? 'The new operator should enable TOTP 2FA immediately upon first sign-in.' : 'Quản trị viên mới cần bật 2FA TOTP ngay trong lần đăng nhập đầu tiên.'}</span>
          </div>
          <div className="flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={() => setCreateOpen(false)}>{isEn ? 'Cancel' : 'Hủy'}</Button>
            <Button type="submit" loading={createMutation.isPending}>{isEn ? 'Create SuperAdmin' : 'Tạo tài khoản'}</Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
