import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BellRing, Plus, Search, Trash2, UserCheck, UserPlus } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Breadcrumb,
  Button,
  Card,
  CardSkeleton,
  Chip,
  ConfirmDialog,
  Dialog,
  EmptyState,
  ErrorState,
  Input,
  Select,
  Textarea,
  useToast,
  type BadgeTone,
} from '../../../components/ui';
import { AdmissionPageSettings, LeadCareDrawer, LeadConversionReport } from '../../../features/center/LeadCare';
import { PlacementSettings } from '../../../features/center/LeadPlacement';
import { useAuth } from '../../../lib/auth';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type { ClassGroupDto, CourseDto } from '../../../lib/types';

type LeadStatus = 'New' | 'Contacted' | 'TrialScheduled' | 'TrialCompleted' | 'Converted' | 'Lost';

interface AdmissionLeadDto {
  id: string;
  fullName: string;
  email?: string | null;
  phone: string;
  source: string;
  status: LeadStatus;
  interestedCourseId?: string | null;
  interestedCourseName?: string | null;
  trialClassGroupId?: string | null;
  trialClassName?: string | null;
  trialScheduledAt?: string | null;
  branchId?: string | null;
  branchName?: string | null;
  nextFollowUpAt?: string | null;
  notes?: string | null;
  lostReason?: string | null;
  convertedStudentId?: string | null;
  createdAt: string;
}

interface BranchOption {
  id: string;
  code: string;
  name: string;
}

function leadTone(status: LeadStatus): BadgeTone {
  switch (status) {
    case 'Converted':
      return 'success';
    case 'TrialScheduled':
    case 'TrialCompleted':
      return 'info';
    case 'Contacted':
      return 'warning';
    case 'Lost':
      return 'danger';
    default:
      return 'neutral';
  }
}

export function AdminLeadsPage() {
  const { t } = useTranslation();
  const { locale, to } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const intlLocale = locale === 'vi' ? 'vi-VN' : 'en-US';

  const [statusFilter, setStatusFilter] = useState<string>('');
  const [dueOnly, setDueOnly] = useState(false);
  const [search, setSearch] = useState('');

  // Create lead
  const [createOpen, setCreateOpen] = useState(false);
  const [fullName, setFullName] = useState('');
  const [phone, setPhone] = useState('');
  const [email, setEmail] = useState('');
  const [source, setSource] = useState('Facebook');
  const [courseId, setCourseId] = useState('__none__');
  const [branchId, setBranchId] = useState('__none__');
  const [followUp, setFollowUp] = useState('');
  const [notes, setNotes] = useState('');

  // Edit pipeline
  const [editTarget, setEditTarget] = useState<AdmissionLeadDto | null>(null);
  const [editStatus, setEditStatus] = useState<LeadStatus>('Contacted');
  const [editTrialClassId, setEditTrialClassId] = useState('__none__');
  const [editTrialAt, setEditTrialAt] = useState('');
  const [editFollowUp, setEditFollowUp] = useState('');
  const [editNotes, setEditNotes] = useState('');
  const [editLostReason, setEditLostReason] = useState('');

  // Convert
  const [convertTarget, setConvertTarget] = useState<AdmissionLeadDto | null>(null);
  const [convertEmail, setConvertEmail] = useState('');
  const [convertClassId, setConvertClassId] = useState('__none__');

  const [deleteTarget, setDeleteTarget] = useState<AdmissionLeadDto | null>(null);

  const leadsQuery = useQuery({
    queryKey: ['admin-leads', statusFilter, dueOnly, search],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (statusFilter) params.set('status', statusFilter);
      if (dueOnly) params.set('dueFollowUpOnly', 'true');
      if (search.trim()) params.set('search', search.trim());
      const qs = params.toString();
      return (await api.get<AdmissionLeadDto[]>(qs ? `/leads?${qs}` : '/leads')).data;
    },
  });

  const coursesQuery = useQuery({
    queryKey: ['leads-courses'],
    queryFn: async () => (await api.get<CourseDto[]>('/courses')).data,
  });

  const classesQuery = useQuery({
    queryKey: ['leads-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  const branchesQuery = useQuery({
    queryKey: ['leads-branches'],
    queryFn: async () => (await api.get<BranchOption[]>('/branches')).data,
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      await api.post('/leads', {
        fullName: fullName.trim(),
        phone: phone.trim(),
        email: email.trim() || null,
        source: source.trim() || 'Direct',
        interestedCourseId: courseId === '__none__' ? null : courseId,
        branchId: branchId === '__none__' ? null : branchId,
        nextFollowUpAt: followUp ? new Date(followUp).toISOString() : null,
        notes: notes.trim() || null,
      });
    },
    onSuccess: () => {
      setCreateOpen(false);
      setFullName('');
      setPhone('');
      setEmail('');
      setNotes('');
      setFollowUp('');
      toast({ tone: 'success', title: t('phase3.leads.created') });
      void queryClient.invalidateQueries({ queryKey: ['admin-leads'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const updateMutation = useMutation({
    mutationFn: async () => {
      if (!editTarget) return;
      await api.put(`/leads/${editTarget.id}`, {
        status: editStatus,
        interestedCourseId: editTarget.interestedCourseId,
        trialClassGroupId: editTrialClassId === '__none__' ? null : editTrialClassId,
        trialScheduledAt: editTrialAt ? new Date(editTrialAt).toISOString() : null,
        branchId: editTarget.branchId,
        assignedStaffUserId: null,
        nextFollowUpAt: editFollowUp ? new Date(editFollowUp).toISOString() : null,
        notes: editNotes.trim() || null,
        lostReason: editStatus === 'Lost' ? editLostReason.trim() : null,
      });
    },
    onSuccess: () => {
      setEditTarget(null);
      toast({ tone: 'success', title: t('phase3.leads.updated') });
      void queryClient.invalidateQueries({ queryKey: ['admin-leads'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const convertMutation = useMutation({
    mutationFn: async () => {
      if (!convertTarget) return;
      return (
        await api.post<{ studentId: string; createdNewAccount: boolean; enrolledInClass: boolean }>(
          `/leads/${convertTarget.id}/convert`,
          {
            emailOverride: convertEmail.trim() || null,
            enrollClassGroupId: convertClassId === '__none__' ? null : convertClassId,
            resetBaseUrl: `${window.location.origin}/${locale}/reset-password`,
          }
        )
      ).data;
    },
    onSuccess: () => {
      setConvertTarget(null);
      toast({ tone: 'success', title: t('phase3.leads.convertedSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['admin-leads'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/leads/${id}`);
    },
    onSuccess: () => {
      setDeleteTarget(null);
      toast({ tone: 'info', title: t('phase3.leads.deleted') });
      void queryClient.invalidateQueries({ queryKey: ['admin-leads'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const isAdmin = useAuth().user?.role === 'Admin';
  const [view, setView] = useState<'list' | 'report' | 'placement' | 'admission'>('list');
  const [careTarget, setCareTarget] = useState<{ id: string; fullName: string } | null>(null);
  const leads = leadsQuery.data ?? [];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <Breadcrumb
            items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.leads') }]}
          />
          <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.leads')}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t('phase3.leads.subtitle')}</p>
        </div>

        <Button variant="accent" size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setCreateOpen(true)}>
          {t('phase3.leads.createLead')}
        </Button>
      </div>

      <div role="tablist" aria-label={t('nav.admin.leads')} className="flex flex-wrap gap-2">
        {(isAdmin ? (['list', 'report', 'placement', 'admission'] as const) : (['list', 'report', 'placement'] as const)).map((v) => (
          <Button key={v} role="tab" aria-selected={view === v} size="sm" variant={view === v ? 'primary' : 'secondary'} onClick={() => setView(v)}>
            {t(`center.leads.views.${v}`)}
          </Button>
        ))}
      </div>
      {careTarget && <LeadCareDrawer lead={careTarget} onClose={() => setCareTarget(null)} />}

      {view === 'report' ? <LeadConversionReport /> : view === 'placement' ? <PlacementSettings /> : view === 'admission' ? <AdmissionPageSettings /> : <>
      <div className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="w-full sm:max-w-xs">
            <Input
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder={t('common.search')}
              leftIcon={<Search className="h-4 w-4" />}
            />
          </div>
          <Button
            size="sm"
            variant={dueOnly ? 'primary' : 'secondary'}
            leftIcon={<BellRing className="h-3.5 w-3.5" />}
            onClick={() => setDueOnly((v) => !v)}
          >
            {t('phase3.leads.dueFollowUpOnly')}
          </Button>
        </div>
        <div className="flex flex-wrap gap-1.5">
          {(['', 'New', 'Contacted', 'TrialScheduled', 'TrialCompleted', 'Converted', 'Lost'] as const).map((st) => (
            <Chip
              key={st || 'all'}
              label={st ? t(`phase3.leads.status.${st}`) : t('common.all')}
              selected={statusFilter === st}
              onClick={() => setStatusFilter(st)}
            />
          ))}
        </div>
      </div>

      {leadsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(leadsQuery.error)}
          onRetry={() => void leadsQuery.refetch()}
          retryLabel={t('common.retry')}
        />
      ) : leadsQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : leads.length === 0 ? (
        <Card>
          <EmptyState icon={<UserPlus className="h-5 w-5" />} title={t('common.noData')} />
        </Card>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {leads.map((lead) => {
            const isOverdueFollowUp =
              lead.nextFollowUpAt &&
              lead.status !== 'Converted' &&
              lead.status !== 'Lost' &&
              new Date(lead.nextFollowUpAt).getTime() <= Date.now();
            return (
              <Card key={lead.id} padding="md" className="space-y-3">
                <div className="flex items-start justify-between gap-2">
                  <div className="min-w-0">
                    <div className="text-ds-base font-semibold text-fg truncate">{lead.fullName}</div>
                    <div className="text-ds-xs text-fg-secondary">
                      {lead.phone}
                      {lead.email ? ` · ${lead.email}` : ''} · {lead.source}
                    </div>
                  </div>
                  <Badge tone={leadTone(lead.status)}>{t(`phase3.leads.status.${lead.status}`)}</Badge>
                </div>

                <div className="space-y-1 text-ds-xs text-fg-secondary">
                  {lead.interestedCourseName && (
                    <div>
                      {t('lms.courseLabel')}: <strong className="text-fg">{lead.interestedCourseName}</strong>
                    </div>
                  )}
                  {lead.trialClassName && (
                    <div>
                      {t('phase3.leads.trialClass')}: <strong className="text-fg">{lead.trialClassName}</strong>
                      {lead.trialScheduledAt && ` (${new Date(lead.trialScheduledAt).toLocaleString(intlLocale)})`}
                    </div>
                  )}
                  {lead.nextFollowUpAt && (
                    <div className={isOverdueFollowUp ? 'text-danger font-medium' : ''}>
                      {t('phase3.leads.nextFollowUp')}: {new Date(lead.nextFollowUpAt).toLocaleString(intlLocale)}
                    </div>
                  )}
                  {lead.notes && <p className="text-fg">{lead.notes}</p>}
                </div>

                <div className="flex flex-wrap items-center gap-1.5 pt-2 border-t border-border-subtle">
                  {lead.status !== 'Converted' && (
                    <>
                      <Button
                        size="sm"
                        variant="secondary"
                        onClick={() => {
                          setEditTarget(lead);
                          setEditStatus(lead.status);
                          setEditTrialClassId(lead.trialClassGroupId ?? '__none__');
                          setEditTrialAt(lead.trialScheduledAt ? lead.trialScheduledAt.slice(0, 16) : '');
                          setEditFollowUp(lead.nextFollowUpAt ? lead.nextFollowUpAt.slice(0, 16) : '');
                          setEditNotes(lead.notes ?? '');
                          setEditLostReason(lead.lostReason ?? '');
                        }}
                      >
                        {t('phase3.leads.updatePipeline')}
                      </Button>
                      <Button
                        size="sm"
                        variant="primary"
                        leftIcon={<UserCheck className="h-3.5 w-3.5" />}
                        onClick={() => {
                          setConvertTarget(lead);
                          setConvertEmail(lead.email ?? '');
                          setConvertClassId(lead.trialClassGroupId ?? '__none__');
                        }}
                      >
                        {t('phase3.leads.convertBtn')}
                      </Button>
                    </>
                  )}
                  <Button size="sm" variant="secondary" onClick={() => setCareTarget(lead)}>{t('center.leads.log')}</Button>
                  <Button
                    size="sm"
                    variant="text"
                    className="ml-auto text-danger hover:bg-danger-bg"
                    leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                    onClick={() => setDeleteTarget(lead)}
                  >
                    {t('common.delete')}
                  </Button>
                </div>
              </Card>
            );
          })}
        </div>
      )}

      </>}

      {/* Create Lead Dialog */}
      <Dialog open={createOpen} onOpenChange={setCreateOpen} title={t('phase3.leads.createLead')} size="md">
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            createMutation.mutate();
          }}
          className="space-y-3"
        >
          <div className="grid gap-3 sm:grid-cols-2">
            <Input label={t('users.fullName')} required value={fullName} onChange={(e) => setFullName(e.target.value)} />
            <Input label={t('phase3.leads.phone')} required value={phone} onChange={(e) => setPhone(e.target.value)} />
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <Input label={t('auth.email')} type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
            <Input label={t('phase3.leads.source')} value={source} onChange={(e) => setSource(e.target.value)} />
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <Select
              label={t('lms.courseLabel')}
              value={courseId}
              onValueChange={setCourseId}
              options={[
                { value: '__none__', label: '-' },
                ...(coursesQuery.data ?? []).map((c) => ({ value: c.id, label: c.name })),
              ]}
            />
            <Select
              label={t('nav.admin.branches')}
              value={branchId}
              onValueChange={setBranchId}
              options={[
                { value: '__none__', label: '-' },
                ...(branchesQuery.data ?? []).map((b) => ({ value: b.id, label: `${b.code} - ${b.name}` })),
              ]}
            />
          </div>
          <Input
            label={t('phase3.leads.nextFollowUp')}
            type="datetime-local"
            value={followUp}
            onChange={(e) => setFollowUp(e.target.value)}
          />
          <Textarea label={t('lms.attendanceNote')} rows={2} value={notes} onChange={(e) => setNotes(e.target.value)} />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setCreateOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={createMutation.isPending}>
              {t('common.create')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Update Pipeline Dialog */}
      <Dialog
        open={Boolean(editTarget)}
        onOpenChange={(open) => !open && setEditTarget(null)}
        title={t('phase3.leads.updatePipeline')}
        size="md"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            updateMutation.mutate();
          }}
          className="space-y-3"
        >
          <Select
            label={t('common.status')}
            value={editStatus}
            onValueChange={(v) => setEditStatus(v as LeadStatus)}
            options={(['New', 'Contacted', 'TrialScheduled', 'TrialCompleted', 'Lost'] as const).map((s) => ({
              value: s,
              label: t(`phase3.leads.status.${s}`),
            }))}
          />
          <div className="grid gap-3 sm:grid-cols-2">
            <Select
              label={t('phase3.leads.trialClass')}
              value={editTrialClassId}
              onValueChange={setEditTrialClassId}
              options={[
                { value: '__none__', label: '-' },
                ...(classesQuery.data ?? []).map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` })),
              ]}
            />
            <Input
              label={t('phase3.leads.trialTime')}
              type="datetime-local"
              value={editTrialAt}
              onChange={(e) => setEditTrialAt(e.target.value)}
            />
          </div>
          <Input
            label={t('phase3.leads.nextFollowUp')}
            type="datetime-local"
            value={editFollowUp}
            onChange={(e) => setEditFollowUp(e.target.value)}
          />
          {editStatus === 'Lost' && (
            <Input
              label={t('lms.ops.reasonRequired')}
              required
              value={editLostReason}
              onChange={(e) => setEditLostReason(e.target.value)}
            />
          )}
          <Textarea label={t('lms.attendanceNote')} rows={2} value={editNotes} onChange={(e) => setEditNotes(e.target.value)} />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setEditTarget(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={updateMutation.isPending}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Convert to Student Dialog */}
      <Dialog
        open={Boolean(convertTarget)}
        onOpenChange={(open) => !open && setConvertTarget(null)}
        title={t('phase3.leads.convertTitle', { name: convertTarget?.fullName ?? '' })}
        size="sm"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            convertMutation.mutate();
          }}
          className="space-y-3"
        >
          <Input
            label={t('auth.email')}
            type="email"
            required
            value={convertEmail}
            onChange={(e) => setConvertEmail(e.target.value)}
          />
          <Select
            label={t('phase3.leads.enrollClassOptional')}
            value={convertClassId}
            onValueChange={setConvertClassId}
            options={[
              { value: '__none__', label: '-' },
              ...(classesQuery.data ?? []).map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` })),
            ]}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button variant="secondary" onClick={() => setConvertTarget(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" variant="primary" loading={convertMutation.isPending} disabled={!convertEmail.trim()}>
              {t('phase3.leads.convertBtn')}
            </Button>
          </div>
        </form>
      </Dialog>

      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onOpenChange={(open) => !open && setDeleteTarget(null)}
        title={t('common.delete')}
        description={deleteTarget?.fullName ?? ''}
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
