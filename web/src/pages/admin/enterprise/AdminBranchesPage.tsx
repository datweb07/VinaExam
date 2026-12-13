import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BarChart3, Building2, Download, Edit3, Plus, Trash2 } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Progress,
  Tabs,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';

interface BranchDto {
  id: string;
  code: string;
  name: string;
  address?: string | null;
  phone?: string | null;
  managerName?: string | null;
  isActive: boolean;
  classroomCount: number;
  activeClassCount: number;
}

interface BranchComparisonRow {
  branchId?: string | null;
  branchCode: string;
  branchName: string;
  classroomCount: number;
  activeClassCount: number;
  activeStudentCount: number;
  totalCapacity: number;
  fillRatePercent: number;
  collectedRevenueVnd: number;
  outstandingBalanceVnd: number;
}

export function AdminBranchesPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';
  const formatVnd = (n: number) => `${n.toLocaleString(intlLocale)} ₫`;

  const [dialogOpen, setDialogOpen] = useState(false);
  const [editTarget, setEditTarget] = useState<BranchDto | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<BranchDto | null>(null);

  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [address, setAddress] = useState('');
  const [phone, setPhone] = useState('');

  const branchesQuery = useQuery({
    queryKey: ['admin-branches'],
    queryFn: async () => (await api.get<BranchDto[]>('/branches')).data,
  });

  const comparisonQuery = useQuery({
    queryKey: ['admin-branches-comparison'],
    queryFn: async () => (await api.get<BranchComparisonRow[]>('/branches/comparison')).data,
  });

  const saveMutation = useMutation({
    mutationFn: async () => {
      if (editTarget) {
        await api.put(`/branches/${editTarget.id}`, {
          name: name.trim(),
          address: address.trim() || null,
          phone: phone.trim() || null,
          managerUserId: null,
          isActive: true,
        });
      } else {
        await api.post('/branches', {
          code: code.trim(),
          name: name.trim(),
          address: address.trim() || null,
          phone: phone.trim() || null,
        });
      }
    },
    onSuccess: () => {
      setDialogOpen(false);
      setEditTarget(null);
      toast({ tone: 'success', title: t('phase3.branches.saved') });
      void queryClient.invalidateQueries({ queryKey: ['admin-branches'] });
      void queryClient.invalidateQueries({ queryKey: ['admin-branches-comparison'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/branches/${id}`);
    },
    onSuccess: () => {
      setDeleteTarget(null);
      toast({ tone: 'info', title: t('phase3.branches.deleted') });
      void queryClient.invalidateQueries({ queryKey: ['admin-branches'] });
      void queryClient.invalidateQueries({ queryKey: ['admin-branches-comparison'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  function exportComparisonCsv() {
    const rows = comparisonQuery.data ?? [];
    if (rows.length === 0) return;
    const esc = (v: string | number) => `"${String(v).replace(/"/g, '""')}"`;
    const headers = ['Code', 'Branch', 'Rooms', 'ActiveClasses', 'ActiveStudents', 'Capacity', 'FillPercent', 'CollectedVND', 'OutstandingVND'];
    const csv =
      '\uFEFF' +
      [
        headers.join(','),
        ...rows.map((r) =>
          [r.branchCode, r.branchName, r.classroomCount, r.activeClassCount, r.activeStudentCount, r.totalCapacity, r.fillRatePercent, r.collectedRevenueVnd, r.outstandingBalanceVnd]
            .map(esc)
            .join(',')
        ),
      ].join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `vinaexam-branches-comparison-${new Date().toISOString().slice(0, 10)}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.branches') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.branches')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('phase3.branches.subtitle')}</p>
        </div>

        <Button
          variant="accent"
          size="sm"
          leftIcon={<Plus className="h-4 w-4" />}
          onClick={() => {
            setEditTarget(null);
            setCode('');
            setName('');
            setAddress('');
            setPhone('');
            setDialogOpen(true);
          }}
        >
          {t('phase3.branches.createBranch')}
        </Button>
      </div>

      <Tabs
        items={[
          {
            value: 'list',
            label: `${t('phase3.branches.listTab')} (${branchesQuery.data?.length ?? 0})`,
            icon: <Building2 className="h-4 w-4" />,
            content: branchesQuery.isError ? (
              <ErrorState
                title={t('common.somethingWentWrong')}
                description={extractErrorMessage(branchesQuery.error)}
                onRetry={() => void branchesQuery.refetch()}
                retryLabel={t('common.retry')}
              />
            ) : branchesQuery.isLoading ? (
              <CardSkeleton rows={4} />
            ) : (branchesQuery.data?.length ?? 0) === 0 ? (
              <Card>
                <EmptyState icon={<Building2 className="h-5 w-5" />} title={t('common.noData')} />
              </Card>
            ) : (
              <div className="grid gap-4 md:grid-cols-2">
                {branchesQuery.data!.map((b) => (
                  <Card key={b.id} padding="md" className="space-y-2.5">
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <span className="font-mono text-ds-xs text-fg-secondary">{b.code}</span>
                        <h3 className="text-ds-base font-semibold text-fg">{b.name}</h3>
                        {b.address && <p className="text-ds-xs text-fg-secondary">{b.address}</p>}
                        {b.phone && <p className="text-ds-xs text-fg-secondary">{b.phone}</p>}
                      </div>
                      <Badge tone={b.isActive ? 'success' : 'neutral'}>
                        {b.isActive ? t('finance.active') : t('finance.inactive')}
                      </Badge>
                    </div>
                    <div className="flex gap-4 text-ds-xs text-fg-secondary pt-2 border-t border-border-subtle">
                      <span>{t('lms.classroomLabel')}: <strong className="text-fg">{b.classroomCount}</strong></span>
                      <span>{t('adminDash.activeClasses')}: <strong className="text-fg">{b.activeClassCount}</strong></span>
                    </div>
                    <div className="flex items-center gap-2 pt-2 border-t border-border-subtle">
                      <Button
                        size="sm"
                        variant="secondary"
                        leftIcon={<Edit3 className="h-3.5 w-3.5" />}
                        onClick={() => {
                          setEditTarget(b);
                          setName(b.name);
                          setAddress(b.address ?? '');
                          setPhone(b.phone ?? '');
                          setDialogOpen(true);
                        }}
                      >
                        {t('common.edit')}
                      </Button>
                      <Button
                        size="sm"
                        variant="text"
                        className="ml-auto text-danger hover:bg-danger-bg"
                        leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                        onClick={() => setDeleteTarget(b)}
                      >
                        {t('common.delete')}
                      </Button>
                    </div>
                  </Card>
                ))}
              </div>
            ),
          },
          {
            value: 'comparison',
            label: t('phase3.branches.comparisonTab'),
            icon: <BarChart3 className="h-4 w-4" />,
            content: (
              <Card padding="none" className="overflow-x-auto">
                <CardHeader
                  title={t('phase3.branches.comparisonTitle')}
                  className="p-4 border-b border-border"
                  action={
                    <Button
                      size="sm"
                      variant="secondary"
                      leftIcon={<Download className="h-3.5 w-3.5" />}
                      onClick={exportComparisonCsv}
                      disabled={(comparisonQuery.data?.length ?? 0) === 0}
                    >
                      {t('finance.exportCsv')}
                    </Button>
                  }
                />
                {comparisonQuery.isLoading ? (
                  <div className="p-4"><CardSkeleton rows={3} /></div>
                ) : (comparisonQuery.data?.length ?? 0) === 0 ? (
                  <div className="p-6"><EmptyState icon={<BarChart3 className="h-5 w-5" />} title={t('common.noData')} /></div>
                ) : (
                  <table className="w-full text-left text-ds-sm">
                    <thead className="border-b border-border bg-surface text-ds-xs font-semibold uppercase text-fg-secondary">
                      <tr>
                        <th className="px-4 py-3">{t('nav.admin.branches')}</th>
                        <th className="px-4 py-3 text-right">{t('adminDash.activeClasses')}</th>
                        <th className="px-4 py-3">{t('reports.classFillRates')}</th>
                        <th className="px-4 py-3 text-right">{t('billing.paidAmount')}</th>
                        <th className="px-4 py-3 text-right">{t('billing.balanceDue')}</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-border-subtle tabular-nums">
                      {comparisonQuery.data!.map((r) => (
                        <tr key={r.branchCode}>
                          <td className="px-4 py-3">
                            <div className="font-medium text-fg">{r.branchName}</div>
                            <div className="font-mono text-ds-xs text-fg-secondary">{r.branchCode}</div>
                          </td>
                          <td className="px-4 py-3 text-right">{r.activeClassCount}</td>
                          <td className="px-4 py-3 min-w-[160px]">
                            <div className="text-ds-xs text-fg-secondary mb-1">
                              {r.activeStudentCount}/{r.totalCapacity} ({r.fillRatePercent}%)
                            </div>
                            <Progress value={Math.min(100, r.fillRatePercent)} />
                          </td>
                          <td className="px-4 py-3 text-right font-semibold text-success">{formatVnd(r.collectedRevenueVnd)}</td>
                          <td className="px-4 py-3 text-right text-danger">{formatVnd(r.outstandingBalanceVnd)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </Card>
            ),
          },
        ]}
      />

      <Dialog
        open={dialogOpen}
        onOpenChange={setDialogOpen}
        title={editTarget ? t('phase3.branches.editBranch') : t('phase3.branches.createBranch')}
        size="sm"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            saveMutation.mutate();
          }}
          className="space-y-3"
        >
          {!editTarget && (
            <Input label={t('lms.code')} required placeholder="CS1" value={code} onChange={(e) => setCode(e.target.value)} />
          )}
          <Input label={t('lms.name')} required value={name} onChange={(e) => setName(e.target.value)} />
          <Input label={t('phase3.branches.address')} value={address} onChange={(e) => setAddress(e.target.value)} />
          <Input label={t('phase3.leads.phone')} value={phone} onChange={(e) => setPhone(e.target.value)} />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setDialogOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={saveMutation.isPending}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onOpenChange={(open) => !open && setDeleteTarget(null)}
        title={t('common.delete')}
        description={deleteTarget?.name ?? ''}
        confirmLabel={t('common.delete')}
        cancelLabel={t('common.cancel')}
        destructive
        loading={deleteMutation.isPending}
        onConfirm={() => {
          if (deleteTarget) deleteMutation.mutate(deleteTarget.id);
        }}
      />
    </div>
  );
}
