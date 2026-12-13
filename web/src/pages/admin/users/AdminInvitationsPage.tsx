import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Copy, KeyRound, Mail, Plus, RefreshCw, XCircle } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Select,
  Tabs,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassGroupDto, UserRole } from '../../../lib/types';

interface TenantInvitationDto {
  id: string;
  email: string;
  fullName?: string | null;
  role: UserRole;
  classGroupId?: string | null;
  expiresAt: string;
  acceptedAt?: string | null;
  revokedAt?: string | null;
  createdAt: string;
  inviteLink?: string | null;
}

interface ClassJoinCodeDto {
  id: string;
  classGroupId: string;
  code: string;
  expiresAt?: string | null;
  maxUses?: number | null;
  usedCount: number;
  isRevoked: boolean;
  createdAt: string;
}

export function AdminInvitationsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  // Invitations state
  const [inviteOpen, setInviteOpen] = useState(false);
  const [inviteEmail, setInviteEmail] = useState('');
  const [inviteName, setInviteName] = useState('');
  const [inviteRole, setInviteRole] = useState<UserRole>('Student');
  const [lastInviteLink, setLastInviteLink] = useState<string | null>(null);
  const [revokeInviteTarget, setRevokeInviteTarget] = useState<TenantInvitationDto | null>(null);

  // Join codes state
  const [selectedClassId, setSelectedClassId] = useState('');
  const [codeOpen, setCodeOpen] = useState(false);
  const [codeExpiryDays, setCodeExpiryDays] = useState(14);
  const [codeMaxUses, setCodeMaxUses] = useState('');
  const [revokeCodeTarget, setRevokeCodeTarget] = useState<ClassJoinCodeDto | null>(null);

  const invitationsQuery = useQuery({
    queryKey: ['admin-invitations'],
    queryFn: async () => (await api.get<TenantInvitationDto[]>('/onboarding/invitations')).data,
  });

  const classesQuery = useQuery({
    queryKey: ['admin-onboarding-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const classes = classesQuery.data ?? [];
  const activeClassId = selectedClassId || classes[0]?.id || '';

  const joinCodesQuery = useQuery({
    queryKey: ['admin-class-join-codes', activeClassId],
    queryFn: async () =>
      (await api.get<ClassJoinCodeDto[]>(`/onboarding/classes/${activeClassId}/join-codes`)).data,
    enabled: Boolean(activeClassId),
  });

  const createInviteMutation = useMutation({
    mutationFn: async (payload: { email: string; fullName?: string | null; role: UserRole }) =>
      (
        await api.post<TenantInvitationDto>('/onboarding/invitations', {
          email: payload.email,
          fullName: payload.fullName || null,
          role: payload.role,
          publicBaseUrl: window.location.origin,
        })
      ).data,
    onSuccess: (res) => {
      setInviteOpen(false);
      setInviteEmail('');
      setInviteName('');
      if (res.inviteLink) setLastInviteLink(res.inviteLink);
      toast({ tone: 'success', title: t('onboarding.inviteSent') });
      void queryClient.invalidateQueries({ queryKey: ['admin-invitations'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const revokeInviteMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/onboarding/invitations/${id}/revoke`);
    },
    onSuccess: () => {
      setRevokeInviteTarget(null);
      toast({ tone: 'info', title: t('onboarding.inviteRevoked') });
      void queryClient.invalidateQueries({ queryKey: ['admin-invitations'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const createJoinCodeMutation = useMutation({
    mutationFn: async () => {
      if (!activeClassId) throw new Error('Class is required.');
      return (
        await api.post<ClassJoinCodeDto>(`/onboarding/classes/${activeClassId}/join-codes`, {
          expiresInDays: codeExpiryDays,
          maxUses: codeMaxUses ? Number(codeMaxUses) : null,
        })
      ).data;
    },
    onSuccess: () => {
      setCodeOpen(false);
      setCodeMaxUses('');
      toast({ tone: 'success', title: t('onboarding.joinCodeCreated') });
      void queryClient.invalidateQueries({ queryKey: ['admin-class-join-codes', activeClassId] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const revokeJoinCodeMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.post(`/onboarding/join-codes/${id}/revoke`);
    },
    onSuccess: () => {
      setRevokeCodeTarget(null);
      toast({ tone: 'info', title: t('onboarding.joinCodeRevoked') });
      void queryClient.invalidateQueries({ queryKey: ['admin-class-join-codes', activeClassId] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  function copyValue(val: string) {
    void navigator.clipboard?.writeText(val);
    toast({ tone: 'info', title: t('common.copied'), description: val });
  }

  function inviteStatus(inv: TenantInvitationDto) {
    if (inv.acceptedAt) return { label: t('onboarding.statusAccepted'), tone: 'success' as const, active: false };
    if (inv.revokedAt) return { label: t('onboarding.statusRevoked'), tone: 'danger' as const, active: false };
    if (new Date(inv.expiresAt).getTime() < Date.now()) {
      return { label: t('onboarding.statusExpired'), tone: 'neutral' as const, active: false };
    }
    return { label: t('onboarding.statusPending'), tone: 'warning' as const, active: true };
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.invitations') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.invitations')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('onboarding.subtitle')}</p>
        </div>
      </div>

      {lastInviteLink && (
        <Card className="border-success/40 bg-success-bg/30 flex flex-wrap items-center justify-between gap-3">
          <div className="min-w-0">
            <p className="text-ds-xs font-semibold text-fg">{t('onboarding.lastInviteLink')}</p>
            <p className="text-ds-xs text-fg-secondary font-mono break-all">{lastInviteLink}</p>
          </div>
          <Button size="sm" variant="secondary" leftIcon={<Copy className="h-3.5 w-3.5" />} onClick={() => copyValue(lastInviteLink)}>
            {t('common.copy')}
          </Button>
        </Card>
      )}

      <Tabs
        items={[
          {
            value: 'invitations',
            label: `${t('onboarding.invitationsTab')} (${invitationsQuery.data?.length ?? 0})`,
            icon: <Mail className="h-4 w-4" />,
            content: (
              <div className="space-y-4">
                <div className="flex justify-end">
                  <Button size="sm" variant="accent" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setInviteOpen(true)}>
                    {t('onboarding.sendInvite')}
                  </Button>
                </div>

                {invitationsQuery.isError ? (
                  <ErrorState
                    title={t('common.somethingWentWrong')}
                    description={extractErrorMessage(invitationsQuery.error)}
                    onRetry={() => void invitationsQuery.refetch()}
                    retryLabel={t('common.retry')}
                  />
                ) : invitationsQuery.isLoading ? (
                  <CardSkeleton rows={4} />
                ) : (invitationsQuery.data?.length ?? 0) === 0 ? (
                  <Card>
                    <EmptyState icon={<Mail className="h-5 w-5" />} title={t('common.noData')} />
                  </Card>
                ) : (
                  <Card padding="none" className="overflow-x-auto">
                    <table className="w-full text-left text-ds-sm">
                      <thead className="border-b border-border bg-surface text-ds-xs font-semibold uppercase text-fg-secondary">
                        <tr>
                          <th className="px-4 py-3">{t('auth.email')}</th>
                          <th className="px-4 py-3">{t('users.role')}</th>
                          <th className="px-4 py-3">{t('onboarding.expiresAt')}</th>
                          <th className="px-4 py-3">{t('common.status')}</th>
                          <th className="px-4 py-3 text-right">{t('common.actions')}</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-border-subtle">
                        {invitationsQuery.data!.map((inv) => {
                          const st = inviteStatus(inv);
                          return (
                            <tr key={inv.id} className="hover:bg-surface-hover/50">
                              <td className="px-4 py-3">
                                <div className="font-medium text-fg">{inv.email}</div>
                                {inv.fullName && <div className="text-ds-xs text-fg-secondary">{inv.fullName}</div>}
                              </td>
                              <td className="px-4 py-3">
                                <Badge tone="info">{t(`roles.${inv.role}`)}</Badge>
                              </td>
                              <td className="px-4 py-3 text-ds-xs text-fg-secondary tabular-nums">
                                {new Date(inv.expiresAt).toLocaleString(intlLocale)}
                              </td>
                              <td className="px-4 py-3">
                                <Badge tone={st.tone}>{st.label}</Badge>
                              </td>
                              <td className="px-4 py-3 text-right space-x-1">
                                {!inv.acceptedAt && (
                                  <Button
                                    size="sm"
                                    variant="secondary"
                                    leftIcon={<RefreshCw className="h-3.5 w-3.5" />}
                                    loading={createInviteMutation.isPending}
                                    onClick={() =>
                                      createInviteMutation.mutate({
                                        email: inv.email,
                                        fullName: inv.fullName,
                                        role: inv.role,
                                      })
                                    }
                                  >
                                    {t('onboarding.resend')}
                                  </Button>
                                )}
                                {st.active && (
                                  <Button
                                    size="sm"
                                    variant="text"
                                    className="text-danger hover:bg-danger-bg"
                                    leftIcon={<XCircle className="h-3.5 w-3.5" />}
                                    onClick={() => setRevokeInviteTarget(inv)}
                                  >
                                    {t('onboarding.revoke')}
                                  </Button>
                                )}
                              </td>
                            </tr>
                          );
                        })}
                      </tbody>
                    </table>
                  </Card>
                )}
              </div>
            ),
          },
          {
            value: 'joinCodes',
            label: t('onboarding.joinCodesTab'),
            icon: <KeyRound className="h-4 w-4" />,
            content: (
              <div className="space-y-4">
                <Card padding="sm" className="flex flex-wrap items-end justify-between gap-3">
                  <div className="w-full sm:max-w-sm">
                    <Select
                      label={t('lms.classLabel')}
                      value={activeClassId}
                      onValueChange={setSelectedClassId}
                      options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
                    />
                  </div>
                  <Button
                    size="sm"
                    variant="primary"
                    leftIcon={<Plus className="h-4 w-4" />}
                    disabled={!activeClassId}
                    onClick={() => setCodeOpen(true)}
                  >
                    {t('onboarding.createJoinCode')}
                  </Button>
                </Card>

                {joinCodesQuery.isLoading ? (
                  <CardSkeleton rows={3} />
                ) : (joinCodesQuery.data?.length ?? 0) === 0 ? (
                  <Card>
                    <EmptyState icon={<KeyRound className="h-5 w-5" />} title={t('common.noData')} />
                  </Card>
                ) : (
                  <div className="grid gap-3 md:grid-cols-2">
                    {joinCodesQuery.data!.map((jc) => {
                      const expired = jc.expiresAt ? new Date(jc.expiresAt).getTime() < Date.now() : false;
                      const active = !jc.isRevoked && !expired;
                      return (
                        <Card key={jc.id} padding="md" className="space-y-2.5">
                          <div className="flex items-center justify-between gap-2">
                            <span className="font-mono text-ds-lg font-bold tracking-wider text-fg">{jc.code}</span>
                            <Badge tone={active ? 'success' : 'danger'}>
                              {jc.isRevoked
                                ? t('onboarding.statusRevoked')
                                : expired
                                  ? t('onboarding.statusExpired')
                                  : t('finance.active')}
                            </Badge>
                          </div>
                          <div className="flex flex-wrap gap-3 text-ds-xs text-fg-secondary tabular-nums">
                            <span>
                              {t('finance.redemptions')}: {jc.usedCount}
                              {jc.maxUses ? ` / ${jc.maxUses}` : ' / ∞'}
                            </span>
                            {jc.expiresAt && (
                              <span>
                                {t('onboarding.expiresAt')}: {new Date(jc.expiresAt).toLocaleDateString(intlLocale)}
                              </span>
                            )}
                          </div>
                          <div className="flex items-center gap-2 pt-2 border-t border-border-subtle">
                            <Button
                              size="sm"
                              variant="secondary"
                              leftIcon={<Copy className="h-3.5 w-3.5" />}
                              onClick={() => copyValue(jc.code)}
                            >
                              {t('common.copy')}
                            </Button>
                            {active && (
                              <Button
                                size="sm"
                                variant="text"
                                className="ml-auto text-danger hover:bg-danger-bg"
                                leftIcon={<XCircle className="h-3.5 w-3.5" />}
                                onClick={() => setRevokeCodeTarget(jc)}
                              >
                                {t('onboarding.revoke')}
                              </Button>
                            )}
                          </div>
                        </Card>
                      );
                    })}
                  </div>
                )}
              </div>
            ),
          },
        ]}
      />

      {/* Send Invitation Dialog */}
      <Dialog open={inviteOpen} onOpenChange={setInviteOpen} title={t('onboarding.sendInvite')} size="sm">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createInviteMutation.mutate({ email: inviteEmail.trim(), fullName: inviteName.trim(), role: inviteRole });
          }}
          className="space-y-3"
        >
          <Input label={t('auth.email')} type="email" required value={inviteEmail} onChange={(e) => setInviteEmail(e.target.value)} />
          <Input label={t('users.fullName')} value={inviteName} onChange={(e) => setInviteName(e.target.value)} />
          <Select
            label={t('users.role')}
            value={inviteRole}
            onValueChange={(v) => setInviteRole(v as UserRole)}
            options={[
              { value: 'Student', label: t('roles.Student') },
              { value: 'Teacher', label: t('roles.Teacher') },
              { value: 'Parent', label: t('roles.Parent') },
              { value: 'Admin', label: t('roles.Admin') },
            ]}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setInviteOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createInviteMutation.isPending}>
              {t('onboarding.sendInvite')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Create Join Code Dialog */}
      <Dialog open={codeOpen} onOpenChange={setCodeOpen} title={t('onboarding.createJoinCode')} size="sm">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createJoinCodeMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input
            label={t('onboarding.expiresInDays')}
            type="number"
            min={1}
            max={365}
            value={codeExpiryDays}
            onChange={(e) => setCodeExpiryDays(Number(e.target.value))}
          />
          <Input
            label={t('onboarding.maxUsesOptional')}
            type="number"
            min={1}
            value={codeMaxUses}
            onChange={(e) => setCodeMaxUses(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCodeOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createJoinCodeMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      <ConfirmDialog
        open={Boolean(revokeInviteTarget)}
        onOpenChange={(open) => !open && setRevokeInviteTarget(null)}
        title={t('onboarding.revokeInviteTitle')}
        description={t('onboarding.revokeInviteDesc', { email: revokeInviteTarget?.email ?? '' })}
        confirmLabel={t('onboarding.revoke')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={revokeInviteMutation.isPending}
        onConfirm={() => {
          if (revokeInviteTarget) revokeInviteMutation.mutate(revokeInviteTarget.id);
        }}
      />

      <ConfirmDialog
        open={Boolean(revokeCodeTarget)}
        onOpenChange={(open) => !open && setRevokeCodeTarget(null)}
        title={t('onboarding.revokeCodeTitle')}
        description={t('onboarding.revokeCodeDesc', { code: revokeCodeTarget?.code ?? '' })}
        confirmLabel={t('onboarding.revoke')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={revokeJoinCodeMutation.isPending}
        onConfirm={() => {
          if (revokeCodeTarget) revokeJoinCodeMutation.mutate(revokeCodeTarget.id);
        }}
      />
    </div>
  );
}
