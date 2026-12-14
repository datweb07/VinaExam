import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Building2, Check, Mail, Search, X } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Dialog, EmptyState, Input, Select, useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import type { TenantSignupItem } from '../shared/types';

interface PlatformSignupsSectionProps {
  onInviteGenerated?: (link: string) => void;
}

export function PlatformSignupsSection({ onInviteGenerated }: PlatformSignupsSectionProps) {
  const { i18n } = useTranslation();
  const isEn = i18n.language === 'en';
  const queryClient = useQueryClient();
  const { toast } = useToast();

  const [statusFilter, setStatusFilter] = useState('PendingApproval');
  const [search, setSearch] = useState('');
  const [approveTarget, setApproveTarget] = useState<TenantSignupItem | null>(null);
  const [approvePlan, setApprovePlan] = useState('Trial');
  const [approveTrialDays, setApproveTrialDays] = useState('7');
  const [approveMaxUsers, setApproveMaxUsers] = useState('200');
  const [rejectTarget, setRejectTarget] = useState<TenantSignupItem | null>(null);
  const [rejectReason, setRejectReason] = useState('');

  const signupsQuery = useQuery({
    queryKey: ['platform-signups', statusFilter, search],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (statusFilter && statusFilter !== 'ALL') params.set('status', statusFilter);
      if (search.trim()) params.set('search', search.trim());
      const qs = params.toString();
      return (await api.get<{ pendingCount: number; items: TenantSignupItem[] }>(`/platform/signups${qs ? `?${qs}` : ''}`)).data;
    },
  });

  const approveMutation = useMutation({
    mutationFn: async () => {
      if (!approveTarget) return null;
      return (
        await api.post<{ adminInviteLink: string }>(`/platform/signups/${approveTarget.id}/approve`, {
          planType: approvePlan,
          trialDays: approvePlan === 'Trial' ? Number(approveTrialDays) || 7 : null,
          maxUsers: Number(approveMaxUsers) || 200,
          maxStorageBytes: 1_073_741_824,
          publicBaseUrl: window.location.origin,
        })
      ).data;
    },
    onSuccess: (res) => {
      setApproveTarget(null);
      if (res?.adminInviteLink) onInviteGenerated?.(res.adminInviteLink);
      void queryClient.invalidateQueries({ queryKey: ['platform-signups'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-tenants'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({
        tone: 'success',
        title: isEn
          ? 'Tenant provisioned and admin invite sent!'
          : 'Đã duyệt, khởi tạo trung tâm & gửi thư mời Admin!',
      });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const rejectMutation = useMutation({
    mutationFn: async () => {
      if (!rejectTarget) return;
      await api.post(`/platform/signups/${rejectTarget.id}/reject`, {
        reason: rejectReason.trim(),
        publicBaseUrl: window.location.origin,
      });
    },
    onSuccess: () => {
      setRejectTarget(null);
      setRejectReason('');
      void queryClient.invalidateQueries({ queryKey: ['platform-signups'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-nav-badges'] });
      void queryClient.invalidateQueries({ queryKey: ['platform-audit-logs'] });
      toast({ tone: 'info', title: isEn ? 'Application declined.' : 'Đã từ chối yêu cầu đăng ký.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  const resendInviteMutation = useMutation({
    mutationFn: async (id: string) =>
      (
        await api.post<string>(
          `/platform/signups/${id}/resend-invite?publicBaseUrl=${encodeURIComponent(window.location.origin)}`
        )
      ).data,
    onSuccess: (link) => {
      onInviteGenerated?.(link);
      toast({ tone: 'success', title: isEn ? 'Resent admin invitation.' : 'Đã gửi lại thư mời Admin.' });
    },
    onError: (err) => toast({ tone: 'danger', title: extractErrorMessage(err) }),
  });

  return (
    <div className="space-y-4">
      <Card className="grid gap-3 sm:grid-cols-3">
        <div className="sm:col-span-2">
          <Input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder={isEn ? 'Search center name, slug, email, reference code...' : 'Tìm tên trung tâm, slug, email, mã hồ sơ...'}
            leftIcon={<Search className="h-4 w-4" />}
          />
        </div>
        <Select
          value={statusFilter}
          onValueChange={setStatusFilter}
          options={[
            { value: 'PendingApproval', label: isEn ? 'Pending Approval' : 'Chờ duyệt' },
            { value: 'PendingEmailVerification', label: isEn ? 'Pending Email Verification' : 'Chờ xác thực email' },
            { value: 'Approved', label: isEn ? 'Approved' : 'Đã duyệt' },
            { value: 'Rejected', label: isEn ? 'Rejected' : 'Đã từ chối' },
            { value: 'Expired', label: isEn ? 'Expired' : 'Hết hạn' },
            { value: 'ALL', label: isEn ? 'All statuses' : 'Tất cả trạng thái' },
          ]}
        />
      </Card>

      {!signupsQuery.data?.items.length ? (
        <EmptyState
          icon={<Building2 className="h-6 w-6" />}
          title={isEn ? 'No signup requests found' : 'Không có yêu cầu đăng ký nào'}
        />
      ) : (
        <div className="space-y-3">
          {signupsQuery.data.items.map((req) => (
            <Card key={req.id} className="space-y-3">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <div className="flex items-center gap-2 flex-wrap">
                    <h3 className="text-ds-base font-semibold text-fg">{req.centerName}</h3>
                    <Badge tone="neutral">{req.referenceCode}</Badge>
                    <Badge
                      tone={
                        req.status === 'Approved'
                          ? 'success'
                          : req.status === 'Rejected' || req.status === 'Expired'
                            ? 'danger'
                            : 'warning'
                      }
                    >
                      {req.status}
                    </Badge>
                  </div>
                  <p className="text-ds-xs text-fg-secondary mt-1">
                    Slug: <span className="font-mono">/t/{req.desiredSlug}</span> · {req.organizationType} ·{' '}
                    {req.expectedStudents} {isEn ? 'students' : 'học viên'} · {req.province}
                  </p>
                  <p className="text-ds-xs text-fg-secondary mt-0.5">
                    {isEn ? 'Representative' : 'Đại diện'}: <strong>{req.representativeName}</strong> (
                    {req.representativeEmail} · {req.representativePhone})
                  </p>
                  {req.notes && <p className="text-ds-xs text-fg mt-1">{req.notes}</p>}
                  {req.rejectionReason && (
                    <p className="text-ds-xs text-danger mt-1">
                      {isEn ? 'Rejection reason' : 'Lý do từ chối'}: {req.rejectionReason}
                    </p>
                  )}
                </div>
                <div className="flex items-center gap-2">
                  {req.status === 'PendingApproval' && (
                    <>
                      <Button
                        size="sm"
                        leftIcon={<Check className="h-3.5 w-3.5" />}
                        onClick={() => {
                          setApproveTarget(req);
                          setApproveMaxUsers(String(Math.max(100, req.expectedStudents)));
                        }}
                      >
                        {isEn ? 'Approve' : 'Duyệt'}
                      </Button>
                      <Button
                        size="sm"
                        variant="danger"
                        leftIcon={<X className="h-3.5 w-3.5" />}
                        onClick={() => setRejectTarget(req)}
                      >
                        {isEn ? 'Reject' : 'Từ chối'}
                      </Button>
                    </>
                  )}
                  {req.status === 'Approved' && (
                    <Button
                      size="sm"
                      variant="secondary"
                      leftIcon={<Mail className="h-3.5 w-3.5" />}
                      loading={resendInviteMutation.isPending}
                      onClick={() => resendInviteMutation.mutate(req.id)}
                    >
                      {isEn ? 'Resend Admin Invite' : 'Gửi lại thư mời'}
                    </Button>
                  )}
                </div>
              </div>

              {req.duplicateWarnings.length > 0 && (
                <div className="rounded-control border border-warning/40 bg-warning-bg/30 p-2.5 text-ds-xs text-warning flex items-start gap-2">
                  <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
                  <div>{req.duplicateWarnings.join(' · ')}</div>
                </div>
              )}
            </Card>
          ))}
        </div>
      )}

      <Dialog
        open={Boolean(approveTarget)}
        onOpenChange={(open) => !open && setApproveTarget(null)}
        title={isEn ? `Approve - ${approveTarget?.centerName ?? ''}` : `Duyệt trung tâm - ${approveTarget?.centerName ?? ''}`}
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            approveMutation.mutate();
          }}
          className="space-y-4"
        >
          <Select
            label={isEn ? 'Plan' : 'Gói dịch vụ'}
            value={approvePlan}
            onValueChange={setApprovePlan}
            options={[
              { value: 'Trial', label: 'Trial (Dùng thử)' },
              { value: 'Standard', label: 'Standard' },
              { value: 'Enterprise', label: 'Enterprise' },
            ]}
          />
          {approvePlan === 'Trial' && (
            <Input
              label={isEn ? 'Trial days' : 'Số ngày dùng thử'}
              type="number"
              min={1}
              max={90}
              value={approveTrialDays}
              onChange={(e) => setApproveTrialDays(e.target.value)}
            />
          )}
          <Input
            label={isEn ? 'Max users' : 'Giới hạn người dùng'}
            type="number"
            min={1}
            value={approveMaxUsers}
            onChange={(e) => setApproveMaxUsers(e.target.value)}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setApproveTarget(null)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" loading={approveMutation.isPending}>
              {isEn ? 'Approve & Provision' : 'Duyệt & Khởi tạo'}
            </Button>
          </div>
        </form>
      </Dialog>

      <Dialog
        open={Boolean(rejectTarget)}
        onOpenChange={(open) => !open && setRejectTarget(null)}
        title={isEn ? `Reject - ${rejectTarget?.centerName ?? ''}` : `Từ chối - ${rejectTarget?.centerName ?? ''}`}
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
            placeholder={isEn ? 'E.g. Incomplete organization details' : 'VD: Thông tin đơn vị chưa đầy đủ'}
          />
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="secondary" onClick={() => setRejectTarget(null)}>
              {isEn ? 'Cancel' : 'Hủy'}
            </Button>
            <Button type="submit" variant="danger" loading={rejectMutation.isPending} disabled={rejectReason.trim().length < 3}>
              {isEn ? 'Confirm Reject' : 'Xác nhận từ chối'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
