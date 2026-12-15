import { useMutation, useQueryClient } from '@tanstack/react-query';
import { CalendarClock, Check, ClipboardCheck, X } from 'lucide-react';
import { FormEvent, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Dialog,
  EmptyState,
  Input,
  Select,
  Textarea,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  TeacherScheduleRequestDto,
  TeacherScheduleRequestStatus,
  UserDto,
} from '../../../lib/types';
import { toDateTimeLocalValue } from './useAdminClassesData';

interface TeacherScheduleRequestsPanelProps {
  requests: TeacherScheduleRequestDto[];
  isLoading: boolean;
  teachers: UserDto[];
}

export function TeacherScheduleRequestsPanel({
  requests,
  isLoading,
  teachers,
}: TeacherScheduleRequestsPanelProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';

  const [statusFilter, setStatusFilter] = useState<'__all__' | TeacherScheduleRequestStatus>('__all__');
  const [resolveTarget, setResolveTarget] = useState<TeacherScheduleRequestDto | null>(null);
  const [resolveApprove, setResolveApprove] = useState(true);
  const [adminNote, setAdminNote] = useState('');
  const [substituteTeacherId, setSubstituteTeacherId] = useState('__none__');
  const [makeupStartsAt, setMakeupStartsAt] = useState('');
  const [makeupEndsAt, setMakeupEndsAt] = useState('');

  const filteredRequests = useMemo(() => {
    if (statusFilter === '__all__') return requests;
    return requests.filter((r) => r.status === statusFilter);
  }, [requests, statusFilter]);

  const resolveMutation = useMutation({
    mutationFn: async () => {
      if (!resolveTarget) return;
      const body: {
        approve: boolean;
        adminNote: string | null;
        substituteTeacherId?: string | null;
        makeupStartsAt?: string | null;
        makeupEndsAt?: string | null;
      } = {
        approve: resolveApprove,
        adminNote: adminNote.trim() || null,
      };

      if (resolveApprove) {
        if (substituteTeacherId && substituteTeacherId !== '__none__') {
          body.substituteTeacherId = substituteTeacherId;
        }
        if (resolveTarget.requestType === 'Reschedule' && makeupStartsAt && makeupEndsAt) {
          body.makeupStartsAt = new Date(makeupStartsAt).toISOString();
          body.makeupEndsAt = new Date(makeupEndsAt).toISOString();
        }
      }

      await api.post(`/teachers/me/schedule-requests/${resolveTarget.id}/resolve`, body);
    },
    onSuccess: () => {
      toast({
        tone: resolveApprove ? 'success' : 'info',
        title: resolveApprove
          ? isVi
            ? 'Đã duyệt đề xuất của giáo viên'
            : 'Teacher request approved'
          : isVi
            ? 'Đã từ chối đề xuất của giáo viên'
            : 'Teacher request rejected',
      });
      setResolveTarget(null);
      void queryClient.invalidateQueries({ queryKey: ['admin-teacher-schedule-requests'] });
      void queryClient.invalidateQueries({ queryKey: ['sessions'] });
    },
    onError: (err) =>
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      }),
  });

  function openResolveDialog(req: TeacherScheduleRequestDto, approve: boolean) {
    setResolveTarget(req);
    setResolveApprove(approve);
    setAdminNote('');
    setSubstituteTeacherId(req.proposedSubstituteTeacherId ?? '__none__');
    setMakeupStartsAt(req.proposedMakeupStartsAt ? toDateTimeLocalValue(req.proposedMakeupStartsAt) : '');
    setMakeupEndsAt(req.proposedMakeupEndsAt ? toDateTimeLocalValue(req.proposedMakeupEndsAt) : '');
  }

  function statusLabel(status: TeacherScheduleRequestStatus): string {
    if (status === 'Pending') return isVi ? 'Chờ duyệt' : 'Pending';
    if (status === 'Approved') return isVi ? 'Đã duyệt' : 'Approved';
    return isVi ? 'Từ chối' : 'Rejected';
  }

  function typeLabel(type: TeacherScheduleRequestDto['requestType']): string {
    return type === 'Leave'
      ? isVi
        ? 'Xin nghỉ / Dạy thay'
        : 'Leave / Substitute'
      : isVi
        ? 'Đổi lịch / Dạy bù'
        : 'Reschedule / Makeup';
  }

  if (isLoading) {
    return <CardSkeleton rows={4} />;
  }

  return (
    <div className="space-y-4">
      <Card padding="sm" className="flex flex-wrap items-end justify-between gap-3">
        <div className="text-ds-xs text-fg-secondary">
          {isVi
            ? 'Duyệt yêu cầu xin nghỉ hoặc đổi lịch của giáo viên. Hệ thống tự động cập nhật dạy thay hoặc tạo buổi dạy bù khi duyệt.'
            : 'Review teacher leave and reschedule requests. Approving automatically assigns a substitute or schedules a makeup session.'}
        </div>
        <div className="w-full sm:w-52">
          <Select
            label={isVi ? 'Trạng thái' : 'Status'}
            value={statusFilter}
            onValueChange={(v) => setStatusFilter(v as '__all__' | TeacherScheduleRequestStatus)}
            options={[
              { value: '__all__', label: t('common.all') },
              { value: 'Pending', label: isVi ? 'Chờ duyệt' : 'Pending' },
              { value: 'Approved', label: isVi ? 'Đã duyệt' : 'Approved' },
              { value: 'Rejected', label: isVi ? 'Từ chối' : 'Rejected' },
            ]}
          />
        </div>
      </Card>

      {filteredRequests.length === 0 ? (
        <EmptyState
          icon={<ClipboardCheck className="h-5 w-5" />}
          title={isVi ? 'Không có đề xuất nào' : 'No teacher schedule requests'}
        />
      ) : (
        <div className="space-y-3">
          {filteredRequests.map((req) => {
            const statusTone =
              req.status === 'Approved' ? 'success' : req.status === 'Rejected' ? 'danger' : 'warning';
            const typeTone = req.requestType === 'Leave' ? 'neutral' : 'info';

            return (
              <Card key={req.id} padding="md" className="flex flex-wrap items-start justify-between gap-4">
                <div className="space-y-2">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="text-ds-base font-semibold text-fg">{req.teacherName}</span>
                    <Badge tone={typeTone}>{typeLabel(req.requestType)}</Badge>
                    <Badge tone={statusTone}>{statusLabel(req.status)}</Badge>
                  </div>

                  <div className="flex flex-wrap items-center gap-2 text-ds-xs text-fg-secondary">
                    <span className="font-medium text-fg">{req.className}</span>
                    <span>·</span>
                    <span className="inline-flex items-center gap-1 tabular-nums">
                      <CalendarClock className="h-3.5 w-3.5" aria-hidden="true" />
                      {new Date(req.sessionStartsAt).toLocaleString(intlLocale)} –{' '}
                      {new Date(req.sessionEndsAt).toLocaleTimeString(intlLocale, {
                        hour: '2-digit',
                        minute: '2-digit',
                      })}
                    </span>
                  </div>

                  <p className="text-ds-sm text-fg whitespace-pre-wrap">{req.reason}</p>

                  <div className="flex flex-wrap gap-x-4 gap-y-1 text-ds-xs text-fg-secondary">
                    {req.proposedSubstituteTeacherName && (
                      <span>
                        {isVi ? 'GV dạy thay đề xuất: ' : 'Proposed substitute: '}
                        <strong className="font-medium text-fg">{req.proposedSubstituteTeacherName}</strong>
                      </span>
                    )}
                    {req.proposedMakeupStartsAt && req.proposedMakeupEndsAt && (
                      <span className="tabular-nums">
                        {isVi ? 'Lịch dạy bù đề xuất: ' : 'Proposed makeup: '}
                        <strong className="font-medium text-fg">
                          {new Date(req.proposedMakeupStartsAt).toLocaleString(intlLocale)} –{' '}
                          {new Date(req.proposedMakeupEndsAt).toLocaleTimeString(intlLocale, {
                            hour: '2-digit',
                            minute: '2-digit',
                          })}
                        </strong>
                      </span>
                    )}
                    <span>
                      {isVi ? 'Gửi lúc: ' : 'Requested: '}
                      {new Date(req.createdAt).toLocaleString(intlLocale)}
                    </span>
                  </div>

                  {req.adminNote && (
                    <div className="rounded-ds-sm bg-bg-subtle px-3 py-2 text-ds-xs text-fg-secondary">
                      <span className="font-medium text-fg">{isVi ? 'Ghi chú Admin: ' : 'Admin note: '}</span>
                      {req.adminNote}
                      {req.reviewedAt && (
                        <span className="ml-2 opacity-75">
                          ({new Date(req.reviewedAt).toLocaleString(intlLocale)})
                        </span>
                      )}
                    </div>
                  )}
                </div>

                {req.status === 'Pending' && (
                  <div className="flex shrink-0 items-center gap-2">
                    <Button
                      size="sm"
                      variant="primary"
                      leftIcon={<Check className="h-3.5 w-3.5" />}
                      onClick={() => openResolveDialog(req, true)}
                    >
                      {isVi ? 'Duyệt' : 'Approve'}
                    </Button>
                    <Button
                      size="sm"
                      variant="danger"
                      leftIcon={<X className="h-3.5 w-3.5" />}
                      onClick={() => openResolveDialog(req, false)}
                    >
                      {isVi ? 'Từ chối' : 'Reject'}
                    </Button>
                  </div>
                )}
              </Card>
            );
          })}
        </div>
      )}

      {/* Approve / Reject Dialog */}
      <Dialog
        open={Boolean(resolveTarget)}
        onOpenChange={(open) => !open && setResolveTarget(null)}
        title={
          resolveApprove
            ? isVi
              ? 'Duyệt đề xuất của giáo viên'
              : 'Approve Teacher Request'
            : isVi
              ? 'Từ chối đề xuất của giáo viên'
              : 'Reject Teacher Request'
        }
        description={
          resolveTarget
            ? `${resolveTarget.teacherName} · ${resolveTarget.className} (${typeLabel(resolveTarget.requestType)})`
            : undefined
        }
        size="md"
      >
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            resolveMutation.mutate();
          }}
          className="space-y-4"
        >
          {resolveApprove && resolveTarget && (
            <>
              <Select
                label={isVi ? 'Giáo viên dạy thay (tùy chọn)' : 'Substitute teacher (optional)'}
                value={substituteTeacherId}
                onValueChange={setSubstituteTeacherId}
                options={[
                  { value: '__none__', label: isVi ? '-- Không phân công --' : '-- None --' },
                  ...teachers
                    .filter((tr) => tr.id !== resolveTarget.teacherId)
                    .map((tr) => ({ value: tr.id, label: tr.fullName })),
                ]}
              />

              {resolveTarget.requestType === 'Reschedule' && (
                <div className="grid gap-3 sm:grid-cols-2">
                  <Input
                    label={isVi ? 'Bắt đầu buổi dạy bù' : 'Makeup starts at'}
                    type="datetime-local"
                    value={makeupStartsAt}
                    onChange={(e) => setMakeupStartsAt(e.target.value)}
                  />
                  <Input
                    label={isVi ? 'Kết thúc buổi dạy bù' : 'Makeup ends at'}
                    type="datetime-local"
                    value={makeupEndsAt}
                    onChange={(e) => setMakeupEndsAt(e.target.value)}
                  />
                </div>
              )}
            </>
          )}

          <Textarea
            label={isVi ? 'Ghi chú của quản trị viên' : 'Admin note'}
            rows={3}
            placeholder={
              resolveApprove
                ? isVi
                  ? 'Ghi chú thêm cho giáo viên (tùy chọn)...'
                  : 'Optional note for the teacher...'
                : isVi
                  ? 'Nhập lý do từ chối...'
                  : 'Enter reason for rejection...'
            }
            value={adminNote}
            onChange={(e) => setAdminNote(e.target.value)}
          />

          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setResolveTarget(null)}>
              {t('common.cancel')}
            </Button>
            <Button
              type="submit"
              variant={resolveApprove ? 'primary' : 'danger'}
              loading={resolveMutation.isPending}
            >
              {resolveApprove ? (isVi ? 'Xác nhận duyệt' : 'Confirm Approval') : isVi ? 'Xác nhận từ chối' : 'Confirm Rejection'}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
