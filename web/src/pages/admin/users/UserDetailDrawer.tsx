import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  KeyRound,
  Lock,
  LogOut,
  IdCard,
  Monitor,
  Save,
  ShieldOff,
  Trash2,
  Unlock,
  UserCog,
} from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Avatar,
  Badge,
  Button,
  Card,
  CardSkeleton,
  ConfirmDialog,
  Dialog,
  Drawer,
  Input,
  Select,
  Tabs,
  Textarea,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import { StudentRecordForm } from './StudentRecordForm';
import type { UserActiveSessionDto, UserDto, UserRole } from '../../../lib/types';

interface UserDetailDrawerProps {
  userId: string | null;
  currentUserId?: string;
  onClose: () => void;
  onOpenStudentProfile: (studentId: string) => void;
  onRequestSuspend: (user: UserDto) => void;
  onRequestUnsuspend: (user: UserDto) => void;
}

export function UserDetailDrawer({
  userId,
  currentUserId,
  onClose,
  onOpenStudentProfile,
  onRequestSuspend,
  onRequestUnsuspend,
}: UserDetailDrawerProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [editName, setEditName] = useState('');
  const [roleDialogOpen, setRoleDialogOpen] = useState(false);
  const [newRole, setNewRole] = useState<UserRole>('Student');
  const [roleReason, setRoleReason] = useState('');

  const [disable2faOpen, setDisable2faOpen] = useState(false);
  const [disable2faReason, setDisable2faReason] = useState('');

  const [deleteOpen, setDeleteOpen] = useState(false);
  const [deleteReason, setDeleteReason] = useState('');

  const [forceLogoutConfirm, setForceLogoutConfirm] = useState(false);

  const userQuery = useQuery({
    queryKey: ['admin-user-detail', userId],
    queryFn: async () => (await api.get<UserDto>(`/users/${userId}`)).data,
    enabled: Boolean(userId),
  });

  const sessionsQuery = useQuery({
    queryKey: ['admin-user-sessions', userId],
    queryFn: async () => (await api.get<UserActiveSessionDto[]>(`/users/${userId}/sessions`)).data,
    enabled: Boolean(userId),
  });

  const u = userQuery.data;

  useEffect(() => {
    if (u) {
      setEditName(u.fullName);
      setNewRole(u.role);
    }
  }, [u]);

  function refreshUser() {
    void queryClient.invalidateQueries({ queryKey: ['admin-users'] });
    void queryClient.invalidateQueries({ queryKey: ['admin-user-detail', userId] });
    void queryClient.invalidateQueries({ queryKey: ['admin-user-sessions', userId] });
  }

  const updateNameMutation = useMutation({
    mutationFn: async () => {
      if (!u) return;
      await api.put(`/users/${u.id}`, { fullName: editName.trim() });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('users.ops.profileUpdated') });
      refreshUser();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const changeRoleMutation = useMutation({
    mutationFn: async () => {
      if (!u) return;
      await api.post(`/users/${u.id}/role`, { newRole, reason: roleReason.trim() });
    },
    onSuccess: () => {
      setRoleDialogOpen(false);
      setRoleReason('');
      toast({ tone: 'success', title: t('users.ops.roleChanged') });
      refreshUser();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const resetPasswordMutation = useMutation({
    mutationFn: async () => {
      if (!u) return;
      await api.post(`/users/${u.id}/reset-password`, {
        resetBaseUrl: `${window.location.origin}/${locale}/reset-password`,
      });
    },
    onSuccess: () => toast({ tone: 'success', title: t('users.ops.resetLinkSent') }),
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const forceLogoutMutation = useMutation({
    mutationFn: async () => {
      if (!u) return;
      return (await api.post<{ revokedSessions: number }>(`/users/${u.id}/force-logout`)).data;
    },
    onSuccess: (res) => {
      setForceLogoutConfirm(false);
      toast({
        tone: 'info',
        title: t('users.ops.forceLoggedOut', { count: res?.revokedSessions ?? 0 }),
      });
      refreshUser();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const disable2faMutation = useMutation({
    mutationFn: async () => {
      if (!u) return;
      await api.post(`/users/${u.id}/disable-2fa`, { reason: disable2faReason.trim() });
    },
    onSuccess: () => {
      setDisable2faOpen(false);
      setDisable2faReason('');
      toast({ tone: 'info', title: t('users.ops.twoFactorDisabled') });
      refreshUser();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const softDeleteMutation = useMutation({
    mutationFn: async () => {
      if (!u) return;
      await api.delete(`/users/${u.id}`, { data: { reason: deleteReason.trim() } });
    },
    onSuccess: () => {
      setDeleteOpen(false);
      setDeleteReason('');
      toast({ tone: 'info', title: t('users.ops.softDeleted') });
      void queryClient.invalidateQueries({ queryKey: ['admin-users'] });
      onClose();
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const revokeSessionMutation = useMutation({
    mutationFn: async (sessionId: string) => {
      if (!u) return;
      await api.delete(`/users/${u.id}/sessions/${sessionId}`);
    },
    onSuccess: () => {
      toast({ tone: 'info', title: t('users.ops.sessionRevoked') });
      void queryClient.invalidateQueries({ queryKey: ['admin-user-sessions', userId] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const isSelf = u?.id === currentUserId;

  return (
    <>
      <Drawer
        open={Boolean(userId)}
        onOpenChange={(open) => !open && onClose()}
        title={t('users.detailTitle')}
        side="right"
        className="w-full sm:w-[520px] sm:max-w-[92vw]"
      >
        {userQuery.isLoading ? (
          <CardSkeleton rows={4} />
        ) : u ? (
          <div className="space-y-4">
            <div className="flex items-center gap-3 rounded-control border border-border bg-surface/50 p-3.5">
              <Avatar name={u.fullName} size="md" />
              <div className="min-w-0 flex-1">
                <div className="text-ds-base font-semibold text-fg truncate">{u.fullName}</div>
                <div className="text-ds-xs text-fg-secondary truncate">{u.email}</div>
              </div>
              <Badge tone={u.isActive ? 'success' : 'danger'}>
                {u.isActive ? t('users.active') : t('users.inactive')}
              </Badge>
            </div>

            <Tabs
              items={[
                {
                  value: 'profile',
                  label: t('users.ops.profileTab'),
                  icon: <UserCog className="h-4 w-4" />,
                  content: (
                    <div className="space-y-4">
                      <form
                        onSubmit={(e: FormEvent) => {
                          e.preventDefault();
                          if (editName.trim()) updateNameMutation.mutate();
                        }}
                        className="flex items-end gap-2"
                      >
                        <div className="flex-1">
                          <Input
                            label={t('users.fullName')}
                            required
                            value={editName}
                            onChange={(e) => setEditName(e.target.value)}
                          />
                        </div>
                        <Button
                          type="submit"
                          size="sm"
                          leftIcon={<Save className="h-3.5 w-3.5" />}
                          loading={updateNameMutation.isPending}
                          disabled={!editName.trim() || editName.trim() === u.fullName}
                        >
                          {t('common.save')}
                        </Button>
                      </form>

                      <div className="divide-y divide-border-subtle text-ds-sm">
                        <div className="flex items-center justify-between py-2">
                          <span className="text-fg-secondary">{t('users.role')}</span>
                          <div className="flex items-center gap-2">
                            <Badge tone="info">{t(`roles.${u.role}`)}</Badge>
                            <Button
                              size="sm"
                              variant="secondary"
                              onClick={() => {
                                setNewRole(u.role);
                                setRoleReason('');
                                setRoleDialogOpen(true);
                              }}
                            >
                              {t('users.ops.changeRoleBtn')}
                            </Button>
                          </div>
                        </div>
                        <div className="flex items-center justify-between py-2">
                          <span className="text-fg-secondary">2FA (TOTP)</span>
                          <div className="flex items-center gap-2">
                            <Badge tone={u.twoFactorEnabled ? 'success' : 'neutral'}>
                              {u.twoFactorEnabled ? t('finance.active') : t('finance.inactive')}
                            </Badge>
                            {u.twoFactorEnabled && (
                              <Button
                                size="sm"
                                variant="text"
                                className="text-danger hover:bg-danger-bg"
                                leftIcon={<ShieldOff className="h-3.5 w-3.5" />}
                                onClick={() => {
                                  setDisable2faReason('');
                                  setDisable2faOpen(true);
                                }}
                              >
                                {t('users.ops.disable2faBtn')}
                              </Button>
                            )}
                          </div>
                        </div>
                        <div className="flex justify-between py-2">
                          <span className="text-fg-secondary">{t('users.lastLogin')}</span>
                          <span className="tabular-nums text-fg">
                            {u.lastLoginAt ? new Date(u.lastLoginAt).toLocaleString(intlLocale) : t('users.never')}
                          </span>
                        </div>
                        <div className="flex justify-between py-2">
                          <span className="text-fg-secondary">{t('users.createdAt')}</span>
                          <span className="tabular-nums text-fg">
                            {new Date(u.createdAt).toLocaleString(intlLocale)}
                          </span>
                        </div>
                      </div>

                      <div className="flex flex-wrap gap-2 pt-2 border-t border-border-subtle">
                        {u.role === 'Student' && (
                          <Button
                            size="sm"
                            variant="primary"
                            onClick={() => {
                              onClose();
                              onOpenStudentProfile(u.id);
                            }}
                          >
                            {t('lms.enrollment.viewProfile360')}
                          </Button>
                        )}
                        <Button
                          size="sm"
                          variant="secondary"
                          leftIcon={<KeyRound className="h-3.5 w-3.5" />}
                          loading={resetPasswordMutation.isPending}
                          onClick={() => resetPasswordMutation.mutate()}
                        >
                          {t('users.ops.sendResetLinkBtn')}
                        </Button>
                        <Button
                          size="sm"
                          variant="secondary"
                          leftIcon={<LogOut className="h-3.5 w-3.5" />}
                          onClick={() => setForceLogoutConfirm(true)}
                        >
                          {t('users.ops.forceLogoutBtn')}
                        </Button>
                        {!isSelf &&
                          (u.isActive ? (
                            <Button
                              size="sm"
                              variant="secondary"
                              className="text-danger"
                              leftIcon={<Lock className="h-3.5 w-3.5" />}
                              onClick={() => onRequestSuspend(u)}
                            >
                              {t('users.suspendBtn')}
                            </Button>
                          ) : (
                            <Button
                              size="sm"
                              variant="secondary"
                              leftIcon={<Unlock className="h-3.5 w-3.5" />}
                              onClick={() => onRequestUnsuspend(u)}
                            >
                              {t('users.unsuspendBtn')}
                            </Button>
                          ))}
                        {!isSelf && (
                          <Button
                            size="sm"
                            variant="danger"
                            leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                            onClick={() => {
                              setDeleteReason('');
                              setDeleteOpen(true);
                            }}
                          >
                            {t('users.ops.softDeleteBtn')}
                          </Button>
                        )}
                      </div>
                    </div>
                  ),
                },
                ...(u.role === 'Student'
                  ? [{ value: 'record', label: t('center.record.title'), icon: <IdCard className="h-4 w-4" />, content: <StudentRecordForm studentId={u.id} /> }]
                  : []),
                {
                  value: 'sessions',
                  label: `${t('users.ops.sessionsTab')} (${sessionsQuery.data?.length ?? 0})`,
                  icon: <Monitor className="h-4 w-4" />,
                  content: sessionsQuery.isLoading ? (
                    <CardSkeleton rows={2} />
                  ) : (sessionsQuery.data?.length ?? 0) === 0 ? (
                    <p className="text-ds-sm text-fg-secondary">{t('users.ops.noActiveSessions')}</p>
                  ) : (
                    <div className="space-y-2">
                      {sessionsQuery.data!.map((s) => (
                        <Card key={s.id} padding="sm" className="flex items-center justify-between gap-2">
                          <div className="text-ds-xs space-y-0.5">
                            <div className="font-mono font-medium text-fg">IP: {s.createdByIp || '-'}</div>
                            <div className="text-fg-secondary">
                              {new Date(s.createdAt).toLocaleString(intlLocale)} →{' '}
                              {new Date(s.expiresAt).toLocaleDateString(intlLocale)}
                            </div>
                          </div>
                          <Button
                            size="sm"
                            variant="text"
                            className="text-danger hover:bg-danger-bg"
                            loading={revokeSessionMutation.isPending}
                            onClick={() => revokeSessionMutation.mutate(s.id)}
                          >
                            {t('onboarding.revoke')}
                          </Button>
                        </Card>
                      ))}
                    </div>
                  ),
                },
              ]}
            />
          </div>
        ) : null}
      </Drawer>

      {/* Change Role Dialog */}
      <Dialog open={roleDialogOpen} onOpenChange={setRoleDialogOpen} title={t('users.ops.changeRoleTitle')} size="sm">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (roleReason.trim()) changeRoleMutation.mutate();
          }}
          className="space-y-3"
        >
          <Select
            label={t('users.role')}
            value={newRole}
            onValueChange={(v) => setNewRole(v as UserRole)}
            options={[
              { value: 'Student', label: t('roles.Student') },
              { value: 'Teacher', label: t('roles.Teacher') },
              { value: 'Parent', label: t('roles.Parent') },
              { value: 'Admin', label: t('roles.Admin') },
            ]}
          />
          {newRole === 'Admin' && (
            <div className="rounded-control border border-warning/40 bg-warning-bg px-3 py-2 text-ds-xs text-warning">
              {t('users.ops.promoteAdminGoogleNote')}
            </div>
          )}
          <Textarea
            label={t('lms.ops.reasonRequired')}
            required
            rows={2}
            value={roleReason}
            onChange={(e) => setRoleReason(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setRoleDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={changeRoleMutation.isPending} disabled={!roleReason.trim()}>
              {t('common.confirm')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Disable 2FA Dialog */}
      <Dialog open={disable2faOpen} onOpenChange={setDisable2faOpen} title={t('users.ops.disable2faTitle')} size="sm">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (disable2faReason.trim()) disable2faMutation.mutate();
          }}
          className="space-y-3"
        >
          <div className="rounded-control border border-warning/40 bg-warning-bg px-3 py-2 text-ds-xs text-warning">
            {t('users.ops.disable2faConsequence')}
          </div>
          <Textarea
            label={t('lms.ops.reasonRequired')}
            required
            rows={2}
            value={disable2faReason}
            onChange={(e) => setDisable2faReason(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setDisable2faOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" variant="danger" loading={disable2faMutation.isPending} disabled={!disable2faReason.trim()}>
              {t('users.ops.disable2faBtn')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Soft Delete Dialog */}
      <Dialog open={deleteOpen} onOpenChange={setDeleteOpen} title={t('users.ops.softDeleteTitle')} size="sm">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (deleteReason.trim()) softDeleteMutation.mutate();
          }}
          className="space-y-3"
        >
          <div className="rounded-control border border-danger/30 bg-danger-bg px-3 py-2 text-ds-xs text-danger">
            {t('users.ops.softDeleteConsequence')}
          </div>
          <Textarea
            label={t('lms.ops.reasonRequired')}
            required
            rows={2}
            value={deleteReason}
            onChange={(e) => setDeleteReason(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setDeleteOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" variant="danger" loading={softDeleteMutation.isPending} disabled={!deleteReason.trim()}>
              {t('users.ops.softDeleteBtn')}
            </Button>
          </div>
        </form>
      </Dialog>

      <ConfirmDialog
        open={forceLogoutConfirm}
        onOpenChange={setForceLogoutConfirm}
        title={t('users.ops.forceLogoutBtn')}
        description={t('users.ops.forceLogoutConfirm')}
        confirmLabel={t('common.confirm')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={forceLogoutMutation.isPending}
        onConfirm={() => forceLogoutMutation.mutate()}
      />
    </>
  );
}
