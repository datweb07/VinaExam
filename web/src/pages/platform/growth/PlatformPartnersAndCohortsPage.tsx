import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BarChart3, Download, Handshake, Plus } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  Dialog,
  EmptyState,
  Input,
  Select,
  Skeleton,
  Switch,
  Textarea,
  useToast,
} from '../../../components/ui';
import { useAction } from '../../../features/center/shared';
import { api, extractErrorMessage } from '../../../lib/api';
import { formatDateTime, formatVnd } from '../shared/types';

interface PlatformPartnerDto {
  id: string;
  code: string;
  name: string;
  contactEmail: string;
  commissionPercent: number;
  isActive: boolean;
  notes?: string | null;
  createdAt: string;
  referralCount: number;
  pendingCommissionVnd: number;
  approvedCommissionVnd: number;
  paidCommissionVnd: number;
}

interface PartnerCommissionDto {
  id: string;
  partnerId: string;
  partnerCode: string;
  partnerName: string;
  tenantId: string;
  tenantSlug: string;
  invoiceAmountVnd: number;
  commissionRatePercent: number;
  commissionAmountVnd: number;
  status: 'Pending' | 'Approved' | 'Paid' | 'Void';
  note?: string | null;
  createdAt: string;
  paidAt?: string | null;
}

interface RetentionCohortRowDto {
  cohortMonth: string;
  cohortSize: number;
  activeNowCount: number;
  paidConvertedCount: number;
  paidConversionRatePercent: number;
  totalPaidRevenueVnd: number;
  monthlyRetentionPercent: Array<number | null>;
}

interface PlatformRetentionCohortsDto {
  monthsAnalyzed: number;
  generatedAt: string;
  cohorts: RetentionCohortRowDto[];
}

function EditPartnerDialog({ partner, onClose }: { partner: PlatformPartnerDto; onClose: () => void }) {
  const { t } = useTranslation();
  const [form, setForm] = useState({ name: partner.name, contactEmail: partner.contactEmail, percent: String(partner.commissionPercent), isActive: partner.isActive, notes: partner.notes ?? '' });
  const save = useAction(
    () => api.put(`/platform/growth/partners/${partner.id}`, { name: form.name.trim(), contactEmail: form.contactEmail.trim(), commissionPercent: Number(form.percent), isActive: form.isActive, notes: form.notes.trim() || null }),
    { refresh: [['platform-partners']], success: t('center.saved'), onDone: onClose }
  );
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('center.platform.editPartner', { code: partner.code })}>
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
        <Input label={t('center.platform.partnerName')} required maxLength={200} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />
        <Input label="Email" type="email" value={form.contactEmail} onChange={(e) => setForm({ ...form, contactEmail: e.target.value })} />
        <Input label={t('center.platform.commission')} type="number" min={0} max={100} step={0.5} required value={form.percent} onChange={(e) => setForm({ ...form, percent: e.target.value })} />
        <Textarea label={t('center.platform.notes')} rows={2} value={form.notes} onChange={(e) => setForm({ ...form, notes: e.target.value })} />
        <Switch checked={form.isActive} onCheckedChange={(isActive) => setForm({ ...form, isActive })} label={t('center.platform.partnerActive')} />
        <div className="flex justify-end"><Button type="submit" loading={save.isPending}>{t('common.save')}</Button></div>
      </form>
    </Dialog>
  );
}

export function PlatformPartnersAndCohortsPage() {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [tab, setTab] = useState<'partners' | 'cohorts'>('partners');
  const [cohortMonths, setCohortMonths] = useState('6');
  const [createOpen, setCreateOpen] = useState(false);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [contactEmail, setContactEmail] = useState('');
  const [commissionPercent, setCommissionPercent] = useState('10');
  const [notes, setNotes] = useState('');

  const { t } = useTranslation();
  const [editing, setEditing] = useState<PlatformPartnerDto | null>(null);

  const partnersQuery = useQuery({
    queryKey: ['platform-partners'],
    queryFn: async () => (await api.get<PlatformPartnerDto[]>('/platform/growth/partners')).data,
  });

  const commissionsQuery = useQuery({
    queryKey: ['platform-commissions'],
    queryFn: async () => (await api.get<PartnerCommissionDto[]>('/platform/growth/commissions')).data,
  });

  const cohortsQuery = useQuery({
    queryKey: ['platform-cohorts', cohortMonths],
    queryFn: async () =>
      (await api.get<PlatformRetentionCohortsDto>(`/platform/growth/cohorts?months=${cohortMonths}`)).data,
  });

  const createPartnerMutation = useMutation({
    mutationFn: async () => {
      await api.post('/platform/growth/partners', {
        code: code.trim(),
        name: name.trim(),
        contactEmail: contactEmail.trim(),
        commissionPercent: Number(commissionPercent) || 0,
        notes: notes.trim() || null,
      });
    },
    onSuccess: () => {
      setCreateOpen(false);
      setCode('');
      setName('');
      setContactEmail('');
      setCommissionPercent('10');
      setNotes('');
      void queryClient.invalidateQueries({ queryKey: ['platform-partners'] });
      toast({ tone: 'success', title: isEn ? 'Partner created.' : 'Đã tạo đại lý / mã giới thiệu.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const updateCommissionStatusMutation = useMutation({
    mutationFn: async ({ id, status }: { id: string; status: 'Approved' | 'Paid' | 'Void' }) => {
      await api.post(`/platform/growth/commissions/${id}/status`, { status });
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['platform-commissions'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-partners'] });
      toast({ tone: 'success', title: isEn ? 'Commission status updated.' : 'Đã cập nhật trạng thái hoa hồng.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  function exportCohortsCsv() {
    const data = cohortsQuery.data;
    if (!data) return;
    const headers = [
      'CohortMonth',
      'CohortSize',
      'ActiveNow',
      'PaidConverted',
      'PaidConversionPct',
      'TotalPaidVnd',
      ...Array.from({ length: data.monthsAnalyzed }, (_, i) => `M${i}`),
    ];
    const lines = [
      headers.join(','),
      ...data.cohorts.map((c) =>
        [
          c.cohortMonth,
          c.cohortSize,
          c.activeNowCount,
          c.paidConvertedCount,
          c.paidConversionRatePercent,
          c.totalPaidRevenueVnd,
          ...c.monthlyRetentionPercent.map((v) => (v === null ? '' : `${v}%`)),
        ].join(',')
      ),
    ];
    const blob = new Blob([lines.join('\n')], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `vinaexam-cohorts-${data.monthsAnalyzed}m.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }

  function handleCreatePartner(e: FormEvent) {
    e.preventDefault();
    if (!code.trim() || !name.trim()) return;
    createPartnerMutation.mutate();
  }

  const partners = partnersQuery.data ?? [];
  const commissions = commissionsQuery.data ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-ds-xl font-semibold text-fg flex items-center gap-2">
            <Handshake className="h-5 w-5 text-accent" aria-hidden="true" />
            {isEn ? 'Partners, Referrals & Retention Cohorts' : 'Đại lý giới thiệu & Phân tích Cohort giữ chân'}
          </h1>
          <p className="text-ds-sm text-fg-secondary">
            {isEn
              ? 'Manage referral partner codes, commission payouts, and real monthly tenant retention cohorts.'
              : 'Quản lý mã giới thiệu đại lý, sổ hoa hồng và ma trận giữ chân trung tâm theo tháng đăng ký.'}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button
            variant={tab === 'partners' ? 'primary' : 'secondary'}
            size="sm"
            leftIcon={<Handshake className="h-4 w-4" />}
            onClick={() => setTab('partners')}
          >
            {isEn ? 'Partners & Commissions' : 'Đại lý & Hoa hồng'}
          </Button>
          <Button
            variant={tab === 'cohorts' ? 'primary' : 'secondary'}
            size="sm"
            leftIcon={<BarChart3 className="h-4 w-4" />}
            onClick={() => setTab('cohorts')}
          >
            {isEn ? 'Retention Cohorts' : 'Phân tích Cohort'}
          </Button>
        </div>
      </div>

      {tab === 'partners' ? (
        <div className="space-y-6">
          <Card className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-ds-base font-semibold text-fg">
                {isEn ? 'Referral Partners' : 'Danh sách Đại lý / Đối tác'}
              </h2>
              <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setCreateOpen(true)}>
                {isEn ? 'Add Partner' : 'Thêm đại lý'}
              </Button>
            </div>

            {partnersQuery.isLoading ? (
              <Skeleton className="h-24 w-full" />
            ) : partners.length === 0 ? (
              <EmptyState
                title={isEn ? 'No referral partners yet' : 'Chưa có đại lý giới thiệu nào'}
                description={
                  isEn
                    ? 'Create your first partner code to track tenant referrals and commissions.'
                    : 'Tạo mã đại lý đầu tiên để theo dõi lượt giới thiệu và hoa hồng.'
                }
              />
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-ds-sm">
                  <thead>
                    <tr className="border-b border-border text-ds-xs text-fg-secondary">
                      <th className="py-2 pr-3">{isEn ? 'Code' : 'Mã'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Partner' : 'Tên đại lý'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Rate' : 'Hoa hồng'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Referrals' : 'Số lượt'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Pending / Approved' : 'Chờ / Đã duyệt'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Paid' : 'Đã chi trả'}</th>
                      <th className="py-2">{isEn ? 'Status' : 'Trạng thái'}</th>
                      <th><span className="sr-only">{t('common.edit')}</span></th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {partners.map((p) => (
                      <tr key={p.id}>
                        <td className="py-2.5 pr-3 font-mono font-semibold text-fg">{p.code}</td>
                        <td className="py-2.5 pr-3">
                          <div className="font-medium text-fg">{p.name}</div>
                          <div className="text-ds-xs text-fg-secondary">{p.contactEmail}</div>
                        </td>
                        <td className="py-2.5 pr-3 text-fg">{p.commissionPercent}%</td>
                        <td className="py-2.5 pr-3 text-fg">{p.referralCount}</td>
                        <td className="py-2.5 pr-3 text-ds-xs text-fg-secondary">
                          {formatVnd(p.pendingCommissionVnd)} / {formatVnd(p.approvedCommissionVnd)}
                        </td>
                        <td className="py-2.5 pr-3 font-medium text-success">{formatVnd(p.paidCommissionVnd)}</td>
                        <td className="py-2.5">
                          <Badge tone={p.isActive ? 'success' : 'neutral'}>
                            {p.isActive ? (isEn ? 'Active' : 'Hoạt động') : isEn ? 'Inactive' : 'Tạm dừng'}
                          </Badge>
                        </td>
                        <td className="py-2.5 text-right">
                          <Button size="sm" variant="text" onClick={() => setEditing(p)}>{t('common.edit')}</Button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>

          <Card className="space-y-4">
            <h2 className="text-ds-base font-semibold text-fg">
              {isEn ? 'Commission Ledger' : 'Sổ ghi nhận hoa hồng'}
            </h2>
            {commissionsQuery.isLoading ? (
              <Skeleton className="h-24 w-full" />
            ) : commissions.length === 0 ? (
              <EmptyState
                title={isEn ? 'No commissions recorded yet' : 'Chưa có bút toán hoa hồng nào'}
                description={isEn ? 'Commission entries appear here once attributed.' : 'Bút toán hoa hồng sẽ hiển thị tại đây.'}
              />
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-ds-sm">
                  <thead>
                    <tr className="border-b border-border text-ds-xs text-fg-secondary">
                      <th className="py-2 pr-3">{isEn ? 'Partner' : 'Đại lý'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Tenant' : 'Trung tâm'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Invoice' : 'Giá trị HĐ'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Commission' : 'Hoa hồng'}</th>
                      <th className="py-2 pr-3">{isEn ? 'Status' : 'Trạng thái'}</th>
                      <th className="py-2 text-right">{isEn ? 'Actions' : 'Thao tác'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {commissions.map((c) => (
                      <tr key={c.id}>
                        <td className="py-2.5 pr-3 font-mono text-ds-xs text-fg">{c.partnerCode}</td>
                        <td className="py-2.5 pr-3 font-mono text-ds-xs text-fg-secondary">/t/{c.tenantSlug}</td>
                        <td className="py-2.5 pr-3 text-fg">{formatVnd(c.invoiceAmountVnd)}</td>
                        <td className="py-2.5 pr-3 font-semibold text-fg">
                          {formatVnd(c.commissionAmountVnd)} ({c.commissionRatePercent}%)
                        </td>
                        <td className="py-2.5 pr-3">
                          <Badge
                            tone={
                              c.status === 'Paid' ? 'success' : c.status === 'Approved' ? 'info' : c.status === 'Void' ? 'danger' : 'warning'
                            }
                          >
                            {c.status}
                          </Badge>
                        </td>
                        <td className="py-2.5 text-right space-x-1.5">
                          {c.status === 'Pending' && (
                            <Button
                              size="sm"
                              variant="secondary"
                              onClick={() => updateCommissionStatusMutation.mutate({ id: c.id, status: 'Approved' })}
                            >
                              {isEn ? 'Approve' : 'Duyệt'}
                            </Button>
                          )}
                          {(c.status === 'Pending' || c.status === 'Approved') && (
                            <Button
                              size="sm"
                              variant="secondary"
                              onClick={() => updateCommissionStatusMutation.mutate({ id: c.id, status: 'Paid' })}
                            >
                              {isEn ? 'Mark Paid' : 'Đã chi trả'}
                            </Button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>
        </div>
      ) : (
        <Card className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <h2 className="text-ds-base font-semibold text-fg">
                {isEn ? 'Monthly Tenant Retention Cohort Matrix' : 'Ma trận giữ chân trung tâm theo tháng (Cohort)'}
              </h2>
              <p className="text-ds-xs text-fg-secondary">
                {cohortsQuery.data
                  ? `${isEn ? 'Calculated from live tenant & paid invoice data at' : 'Tính từ dữ liệu thật lúc'} ${formatDateTime(cohortsQuery.data.generatedAt)}`
                  : ''}
              </p>
            </div>
            <div className="flex items-center gap-2">
              <div className="w-36">
                <Select
                  aria-label={isEn ? 'Cohort window' : 'Số tháng phân tích'}
                  value={cohortMonths}
                  onValueChange={setCohortMonths}
                  options={[
                    { value: '3', label: isEn ? 'Last 3 months' : '3 tháng gần nhất' },
                    { value: '6', label: isEn ? 'Last 6 months' : '6 tháng gần nhất' },
                    { value: '12', label: isEn ? 'Last 12 months' : '12 tháng gần nhất' },
                  ]}
                />
              </div>
              <Button size="sm" variant="secondary" leftIcon={<Download className="h-3.5 w-3.5" />} onClick={exportCohortsCsv}>
                CSV
              </Button>
            </div>
          </div>

          {cohortsQuery.isLoading ? (
            <Skeleton className="h-36 w-full" />
          ) : !cohortsQuery.data ? (
            <p className="text-ds-sm text-danger">{extractErrorMessage(cohortsQuery.error)}</p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-ds-xs">
                <thead>
                  <tr className="border-b border-border text-fg-secondary">
                    <th className="py-2 pr-3">{isEn ? 'Cohort' : 'Tháng ĐK'}</th>
                    <th className="py-2 pr-3">{isEn ? 'Signups' : 'Số TT'}</th>
                    <th className="py-2 pr-3">{isEn ? 'Paid %' : 'Chuyển trả phí'}</th>
                    <th className="py-2 pr-3">{isEn ? 'Revenue' : 'Doanh thu'}</th>
                    {Array.from({ length: cohortsQuery.data.monthsAnalyzed }, (_, i) => (
                      <th key={i} className="py-2 px-2 text-center">
                        M{i}
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody className="divide-y divide-border">
                  {cohortsQuery.data.cohorts.map((row) => (
                    <tr key={row.cohortMonth}>
                      <td className="py-2 pr-3 font-mono font-semibold text-fg">{row.cohortMonth}</td>
                      <td className="py-2 pr-3 text-fg">{row.cohortSize}</td>
                      <td className="py-2 pr-3 text-fg">
                        {row.paidConvertedCount} ({row.paidConversionRatePercent}%)
                      </td>
                      <td className="py-2 pr-3 text-fg-secondary whitespace-nowrap">{formatVnd(row.totalPaidRevenueVnd)}</td>
                      {row.monthlyRetentionPercent.map((val, idx) => (
                        <td key={idx} className="py-2 px-2 text-center">
                          {val === null ? (
                            <span className="text-fg-tertiary">-</span>
                          ) : (
                            <span
                              className={`inline-block rounded px-1.5 py-0.5 font-mono ${
                                val >= 80
                                  ? 'bg-success-bg/60 text-success font-semibold'
                                  : val >= 50
                                    ? 'bg-warning-bg/60 text-warning'
                                    : 'bg-surface-muted text-fg-secondary'
                              }`}
                            >
                              {val}%
                            </span>
                          )}
                        </td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </Card>
      )}

      <Dialog
        open={createOpen}
        onOpenChange={setCreateOpen}
        title={isEn ? 'Add Referral Partner' : 'Thêm Đại lý / Mã giới thiệu'}
      >
        <form onSubmit={handleCreatePartner} className="space-y-4">
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              label={isEn ? 'Referral Code' : 'Mã giới thiệu'}
              value={code}
              onChange={(e) => setCode(e.target.value)}
              required
              placeholder="EDUPARTNER01"
            />
            <Input
              label={isEn ? 'Commission (%)' : 'Tỷ lệ hoa hồng (%)'}
              type="number"
              min={0}
              max={50}
              step="0.5"
              value={commissionPercent}
              onChange={(e) => setCommissionPercent(e.target.value)}
              required
            />
          </div>
          <Input
            label={isEn ? 'Partner Name' : 'Tên đại lý / đối tác'}
            value={name}
            onChange={(e) => setName(e.target.value)}
            required
          />
          <Input
            label={isEn ? 'Contact Email' : 'Email liên hệ'}
            type="email"
            value={contactEmail}
            onChange={(e) => setContactEmail(e.target.value)}
            required
          />
          <Textarea
            label={isEn ? 'Notes (optional)' : 'Ghi chú (tùy chọn)'}
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            rows={2}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setCreateOpen(false)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={createPartnerMutation.isPending}>
              {isEn ? 'Create Partner' : 'Tạo đại lý'}
            </Button>
          </div>
        </form>
      </Dialog>
      {editing && <EditPartnerDialog partner={editing} onClose={() => setEditing(null)} />}
    </div>
  );
}
