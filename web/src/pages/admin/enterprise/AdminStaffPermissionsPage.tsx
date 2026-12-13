import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Edit3, Plus, ShieldCheck, Trash2, UserPlus, Users } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Checkbox,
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
import type { PagedResult, UserDto } from '../../../lib/types';

interface StaffPermissionSetDto {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  permissions: string[];
  isSystemPreset: boolean;
  assignedUserCount: number;
}

interface UserPermissionGrantDto {
  id: string;
  userId: string;
  userName: string;
  userEmail: string;
  userRole: string;
  permissionSetId: string;
  permissionSetName: string;
  branchId?: string | null;
  branchName?: string | null;
  createdAt: string;
}

interface StaffPermissionsOverviewDto {
  availablePermissions: string[];
  permissionSets: StaffPermissionSetDto[];
  grants: UserPermissionGrantDto[];
}

export function AdminStaffPermissionsPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [setDialogOpen, setSetDialogOpen] = useState(false);
  const [editSet, setEditSet] = useState<StaffPermissionSetDto | null>(null);
  const [setCode, setSetCode] = useState('');
  const [setName, setSetName] = useState('');
  const [setDesc, setSetDesc] = useState('');
  const [selectedPerms, setSelectedPerms] = useState<string[]>([]);

  const [grantUserId, setGrantUserId] = useState('');
  const [grantSetId, setGrantSetId] = useState('');
  const [grantBranchId, setGrantBranchId] = useState('__all__');

  const overviewQuery = useQuery({
    queryKey: ['admin-staff-permissions'],
    queryFn: async () => (await api.get<StaffPermissionsOverviewDto>('/staff-permissions')).data,
  });

  const usersQuery = useQuery({
    queryKey: ['admin-staff-users'],
    queryFn: async () => (await api.get<PagedResult<UserDto>>('/users?page=1&pageSize=100')).data,
  });

  const branchesQuery = useQuery({
    queryKey: ['admin-staff-branches'],
    queryFn: async () => (await api.get<Array<{ id: string; code: string; name: string }>>('/branches')).data,
  });

  const saveSetMutation = useMutation({
    mutationFn: async () => {
      if (editSet) {
        await api.put(`/staff-permissions/sets/${editSet.id}`, {
          name: setName.trim(),
          permissions: selectedPerms,
          description: setDesc.trim() || null,
        });
      } else {
        await api.post('/staff-permissions/sets', {
          code: setCode.trim(),
          name: setName.trim(),
          permissions: selectedPerms,
          description: setDesc.trim() || null,
        });
      }
    },
    onSuccess: () => {
      setSetDialogOpen(false);
      setEditSet(null);
      toast({ tone: 'success', title: t('phase3.permissions.setSaved') });
      void queryClient.invalidateQueries({ queryKey: ['admin-staff-permissions'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteSetMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/staff-permissions/sets/${id}`);
    },
    onSuccess: () => {
      toast({ tone: 'info', title: t('phase3.permissions.setDeleted') });
      void queryClient.invalidateQueries({ queryKey: ['admin-staff-permissions'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const assignGrantMutation = useMutation({
    mutationFn: async () => {
      const uid = grantUserId || staffUsers[0]?.id;
      const sid = grantSetId || overview?.permissionSets[0]?.id;
      if (!uid || !sid) return;
      await api.post('/staff-permissions/grants', {
        userId: uid,
        permissionSetId: sid,
        branchId: grantBranchId === '__all__' ? null : grantBranchId,
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('phase3.permissions.grantAssigned') });
      void queryClient.invalidateQueries({ queryKey: ['admin-staff-permissions'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const revokeGrantMutation = useMutation({
    mutationFn: async (grantId: string) => {
      await api.delete(`/staff-permissions/grants/${grantId}`);
    },
    onSuccess: () => {
      toast({ tone: 'info', title: t('phase3.permissions.grantRevoked') });
      void queryClient.invalidateQueries({ queryKey: ['admin-staff-permissions'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const overview = overviewQuery.data;
  const staffUsers = (usersQuery.data?.items ?? []).filter((u) => u.role === 'Teacher' || u.role === 'Admin');

  function togglePerm(key: string) {
    setSelectedPerms((prev) => (prev.includes(key) ? prev.filter((p) => p !== key) : [...prev, key]));
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.staffPermissions') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.staffPermissions')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('phase3.permissions.subtitle')}</p>
        </div>

        <Button
          variant="accent"
          size="sm"
          leftIcon={<Plus className="h-4 w-4" />}
          onClick={() => {
            setEditSet(null);
            setSetCode('');
            setSetName('');
            setSetDesc('');
            setSelectedPerms([]);
            setSetDialogOpen(true);
          }}
        >
          {t('phase3.permissions.createSet')}
        </Button>
      </div>

      {overviewQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(overviewQuery.error)}
          onRetry={() => void overviewQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : overviewQuery.isLoading || !overview ? (
        <CardSkeleton rows={4} />
      ) : (
        <Tabs
          items={[
            {
              value: 'sets',
              label: `${t('phase3.permissions.setsTab')} (${overview.permissionSets.length})`,
              icon: <ShieldCheck className="h-4 w-4" />,
              content: (
                <div className="grid gap-4 md:grid-cols-2">
                  {overview.permissionSets.map((s) => (
                    <Card key={s.id} padding="md" className="space-y-3">
                      <div className="flex items-start justify-between gap-2">
                        <div>
                          <div className="flex items-center gap-2">
                            <span className="text-ds-base font-semibold text-fg">{s.name}</span>
                            {s.isSystemPreset && <Badge tone="info">Preset</Badge>}
                          </div>
                          {s.description && <p className="text-ds-xs text-fg-secondary mt-0.5">{s.description}</p>}
                        </div>
                        <Badge tone="neutral">{s.assignedUserCount}</Badge>
                      </div>
                      <div className="flex flex-wrap gap-1.5">
                        {s.permissions.map((p) => (
                          <span
                            key={p}
                            className="rounded bg-surface border border-border-subtle px-2 py-0.5 font-mono text-[11px] text-fg-secondary"
                          >
                            {p}
                          </span>
                        ))}
                      </div>
                      <div className="flex items-center gap-2 pt-2 border-t border-border-subtle">
                        <Button
                          size="sm"
                          variant="secondary"
                          leftIcon={<Edit3 className="h-3.5 w-3.5" />}
                          onClick={() => {
                            setEditSet(s);
                            setSetName(s.name);
                            setSetDesc(s.description ?? '');
                            setSelectedPerms(s.permissions);
                            setSetDialogOpen(true);
                          }}
                        >
                          {t('common.edit')}
                        </Button>
                        {!s.isSystemPreset && (
                          <Button
                            size="sm"
                            variant="text"
                            className="ml-auto text-danger hover:bg-danger-bg"
                            leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                            onClick={() => deleteSetMutation.mutate(s.id)}
                          >
                            {t('common.delete')}
                          </Button>
                        )}
                      </div>
                    </Card>
                  ))}
                </div>
              ),
            },
            {
              value: 'grants',
              label: `${t('phase3.permissions.grantsTab')} (${overview.grants.length})`,
              icon: <Users className="h-4 w-4" />,
              content: (
                <div className="space-y-4">
                  <Card padding="md">
                    <CardHeader title={t('phase3.permissions.assignTitle')} />
                    <form
                      onSubmit={(e: FormEvent) => {
                        e.preventDefault();
                        assignGrantMutation.mutate();
                      }}
                      className="mt-4 grid gap-3 sm:grid-cols-4 items-end"
                    >
                      <Select
                        label={t('nav.adminUsers')}
                        value={grantUserId || staffUsers[0]?.id || ''}
                        onValueChange={setGrantUserId}
                        options={staffUsers.map((u) => ({ value: u.id, label: `${u.fullName} (${u.role})` }))}
                      />
                      <Select
                        label={t('phase3.permissions.setsTab')}
                        value={grantSetId || overview.permissionSets[0]?.id || ''}
                        onValueChange={setGrantSetId}
                        options={overview.permissionSets.map((s) => ({ value: s.id, label: s.name }))}
                      />
                      <Select
                        label={t('phase3.permissions.branchScope')}
                        value={grantBranchId}
                        onValueChange={setGrantBranchId}
                        options={[
                          { value: '__all__', label: t('phase3.permissions.allBranches') },
                          ...(branchesQuery.data ?? []).map((b) => ({ value: b.id, label: `${b.code} - ${b.name}` })),
                        ]}
                      />
                      <Button
                        type="submit"
                        leftIcon={<UserPlus className="h-4 w-4" />}
                        loading={assignGrantMutation.isPending}
                        disabled={staffUsers.length === 0}
                      >
                        {t('phase3.permissions.assignBtn')}
                      </Button>
                    </form>
                  </Card>

                  {overview.grants.length === 0 ? (
                    <Card>
                      <EmptyState icon={<Users className="h-5 w-5" />} title={t('common.noData')} />
                    </Card>
                  ) : (
                    <Card padding="none" className="overflow-x-auto">
                      <table className="w-full text-left text-ds-sm">
                        <thead className="border-b border-border bg-surface text-ds-xs font-semibold uppercase text-fg-secondary">
                          <tr>
                            <th className="px-4 py-3">{t('nav.adminUsers')}</th>
                            <th className="px-4 py-3">{t('phase3.permissions.setsTab')}</th>
                            <th className="px-4 py-3">{t('phase3.permissions.branchScope')}</th>
                            <th className="px-4 py-3 text-right">{t('common.actions')}</th>
                          </tr>
                        </thead>
                        <tbody className="divide-y divide-border-subtle">
                          {overview.grants.map((g) => (
                            <tr key={g.id}>
                              <td className="px-4 py-2.5">
                                <div className="font-medium text-fg">{g.userName}</div>
                                <div className="text-ds-xs text-fg-secondary">{g.userEmail}</div>
                              </td>
                              <td className="px-4 py-2.5 font-medium text-fg">{g.permissionSetName}</td>
                              <td className="px-4 py-2.5">
                                <Badge tone="neutral">{g.branchName || t('phase3.permissions.allBranches')}</Badge>
                              </td>
                              <td className="px-4 py-2.5 text-right">
                                <Button
                                  size="sm"
                                  variant="text"
                                  className="text-danger hover:bg-danger-bg"
                                  onClick={() => revokeGrantMutation.mutate(g.id)}
                                >
                                  {t('onboarding.revoke')}
                                </Button>
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </Card>
                  )}
                </div>
              ),
            },
          ]}
        />
      )}

      {/* Create / Edit Permission Set Dialog */}
      <Dialog
        open={setDialogOpen}
        onOpenChange={setSetDialogOpen}
        title={editSet ? t('phase3.permissions.editSet') : t('phase3.permissions.createSet')}
        size="md"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            saveSetMutation.mutate();
          }}
          className="space-y-3"
        >
          {!editSet && (
            <Input label={t('lms.code')} required placeholder="cashier" value={setCode} onChange={(e) => setSetCode(e.target.value)} />
          )}
          <Input label={t('lms.name')} required value={setName} onChange={(e) => setSetName(e.target.value)} />
          <Input label={t('billing.description')} value={setDesc} onChange={(e) => setSetDesc(e.target.value)} />
          <div className="space-y-2 pt-1">
            <div className="text-ds-xs font-semibold text-fg">{t('phase3.permissions.selectPermissions')}</div>
            <div className="grid gap-2 sm:grid-cols-2 max-h-56 overflow-y-auto rounded-control border border-border p-3">
              {(overview?.availablePermissions ?? []).map((perm) => (
                <Checkbox
                  key={perm}
                  checked={selectedPerms.includes(perm)}
                  onCheckedChange={() => togglePerm(perm)}
                  label={perm}
                />
              ))}
            </div>
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setSetDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={saveSetMutation.isPending} disabled={selectedPerms.length === 0}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
