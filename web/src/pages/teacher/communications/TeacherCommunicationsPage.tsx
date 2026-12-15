import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  BookOpen,
  CalendarClock,
  Check,
  CheckCircle2,
  Eye,
  EyeOff,
  FileText,
  MessageSquarePlus,
  Paperclip,
  Send,
  X,
} from 'lucide-react';
import { useEffect, useState } from 'react';
import {
  Badge,
  Button,
  Card,
  CardHeader,
  CardSkeleton,
  Dialog,
  EmptyState,
  ErrorState,
  Select,
  Switch,
  Tabs,
  Textarea,
  useToast,
  type BadgeTone,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  ClassEnrollmentDetailDto,
  ClassGroupDto,
  ContactBookCategory,
  ContactBookEntryDto,
  StudentLeaveRequestDto,
  StudentRequestStatus,
} from '../../../lib/types';

type LeaveStatusFilter = 'All' | StudentRequestStatus;

const CONTACT_BOOK_CATEGORIES: ContactBookCategory[] = [
  'General',
  'Praise',
  'Warning',
  'Homework',
  'Attendance',
];

function statusTone(status: StudentRequestStatus): BadgeTone {
  if (status === 'Approved') return 'success';
  if (status === 'Rejected') return 'danger';
  return 'warning';
}

function categoryTone(category: ContactBookCategory): BadgeTone {
  switch (category) {
    case 'Praise':
      return 'success';
    case 'Warning':
      return 'warning';
    case 'Attendance':
      return 'danger';
    case 'Homework':
      return 'info';
    default:
      return 'neutral';
  }
}

export function TeacherCommunicationsPage() {
  const { locale } = useLocale();
  const isVi = locale === 'vi';
  const intlLocale = isVi ? 'vi-VN' : 'en-US';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  // --- Tab 1: Leave Requests Queue state ---
  const [statusFilter, setStatusFilter] = useState<LeaveStatusFilter>('Pending');
  const [resolveTarget, setResolveTarget] = useState<{
    request: StudentLeaveRequestDto;
    approve: boolean;
  } | null>(null);
  const [reviewNote, setReviewNote] = useState('');

  // --- Tab 2: Contact Book state ---
  const [selectedClassId, setSelectedClassId] = useState<string>('');
  const [selectedStudentId, setSelectedStudentId] = useState<string>('');
  const [category, setCategory] = useState<ContactBookCategory>('General');
  const [content, setContent] = useState('');
  const [visibleToParent, setVisibleToParent] = useState(true);

  const leaveRequestsQuery = useQuery({
    queryKey: ['teacher-leave-requests', statusFilter],
    queryFn: async () => {
      const params = statusFilter === 'All' ? undefined : { status: statusFilter };
      return (await api.get<StudentLeaveRequestDto[]>('/classes/leave-requests', { params })).data;
    },
  });

  const resolveLeaveMutation = useMutation({
    mutationFn: async ({
      id,
      approve,
      note,
    }: {
      id: string;
      approve: boolean;
      note: string;
    }) => {
      await api.post(`/classes/leave-requests/${id}/resolve`, {
        approve,
        reviewNote: note.trim() || null,
      });
    },
    onSuccess: (_, variables) => {
      toast({
        tone: 'success',
        title: variables.approve
          ? isVi
            ? 'Đã duyệt đơn xin nghỉ'
            : 'Leave request approved'
          : isVi
            ? 'Đã từ chối đơn xin nghỉ'
            : 'Leave request rejected',
      });
      setResolveTarget(null);
      setReviewNote('');
      void queryClient.invalidateQueries({ queryKey: ['teacher-leave-requests'] });
      void queryClient.invalidateQueries({ queryKey: ['teacher-nav-badges'] });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể xử lý đơn xin nghỉ' : 'Failed to resolve leave request',
        description: extractErrorMessage(err),
      });
    },
  });

  const classesQuery = useQuery({
    queryKey: ['teacher-comm-classes'],
    queryFn: async () => (await api.get<ClassGroupDto[]>('/classes')).data,
  });

  useEffect(() => {
    if (!selectedClassId && classesQuery.data && classesQuery.data.length > 0) {
      setSelectedClassId(classesQuery.data[0].id);
    }
  }, [classesQuery.data, selectedClassId]);

  const enrollmentsQuery = useQuery({
    queryKey: ['teacher-comm-enrollments', selectedClassId],
    queryFn: async () =>
      (await api.get<ClassEnrollmentDetailDto[]>(`/classes/${selectedClassId}/enrollments`)).data,
    enabled: Boolean(selectedClassId),
  });

  const contactBookQuery = useQuery({
    queryKey: ['teacher-comm-contact-book', selectedClassId],
    queryFn: async () =>
      (await api.get<ContactBookEntryDto[]>(`/classes/${selectedClassId}/contact-book`)).data,
    enabled: Boolean(selectedClassId),
  });

  useEffect(() => {
    setSelectedStudentId('');
  }, [selectedClassId]);

  const createContactEntryMutation = useMutation({
    mutationFn: async () => {
      if (!selectedClassId || !selectedStudentId || !content.trim()) return null;
      return (
        await api.post<ContactBookEntryDto>(`/classes/${selectedClassId}/contact-book`, {
          studentId: selectedStudentId,
          category,
          content: content.trim(),
          visibleToParent,
        })
      ).data;
    },
    onSuccess: () => {
      toast({
        tone: 'success',
        title: isVi ? 'Đã gửi ghi chú sổ liên lạc' : 'Contact book entry created',
      });
      setContent('');
      void queryClient.invalidateQueries({
        queryKey: ['teacher-comm-contact-book', selectedClassId],
      });
    },
    onError: (err) => {
      toast({
        tone: 'danger',
        title: isVi ? 'Không thể tạo ghi chú sổ liên lạc' : 'Failed to create contact book entry',
        description: extractErrorMessage(err),
      });
    },
  });

  function statusLabel(status: LeaveStatusFilter) {
    if (status === 'All') return isVi ? 'Tất cả' : 'All';
    if (status === 'Pending') return isVi ? 'Chờ duyệt' : 'Pending';
    if (status === 'Approved') return isVi ? 'Đã duyệt' : 'Approved';
    return isVi ? 'Từ chối' : 'Rejected';
  }

  function categoryLabel(cat: ContactBookCategory) {
    switch (cat) {
      case 'General':
        return isVi ? 'Chung' : 'General';
      case 'Praise':
        return isVi ? 'Khen ngợi' : 'Praise';
      case 'Warning':
        return isVi ? 'Nhắc nhở' : 'Warning';
      case 'Homework':
        return isVi ? 'Bài tập' : 'Homework';
      case 'Attendance':
        return isVi ? 'Chuyên cần' : 'Attendance';
    }
  }

  const leaveRequests = leaveRequestsQuery.data ?? [];
  const classes = classesQuery.data ?? [];
  const enrollments = enrollmentsQuery.data ?? [];
  const contactEntries = contactBookQuery.data ?? [];

  const rejectNoteMissing = Boolean(resolveTarget && !resolveTarget.approve && !reviewNote.trim());

  const leaveRequestsTab = (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2">
          {(['Pending', 'Approved', 'Rejected', 'All'] as LeaveStatusFilter[]).map((st) => (
            <Button
              key={st}
              size="sm"
              variant={statusFilter === st ? 'primary' : 'secondary'}
              onClick={() => setStatusFilter(st)}
            >
              {statusLabel(st)}
            </Button>
          ))}
        </div>
        <span className="text-ds-xs text-fg-secondary tabular-nums">
          {isVi ? `${leaveRequests.length} đơn` : `${leaveRequests.length} requests`}
        </span>
      </div>

      {leaveRequestsQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : leaveRequestsQuery.isError ? (
        <ErrorState
          title={isVi ? 'Không thể tải danh sách đơn xin nghỉ' : 'Failed to load leave requests'}
          description={extractErrorMessage(leaveRequestsQuery.error)}
          onRetry={() => void leaveRequestsQuery.refetch()}
          retryLabel={isVi ? 'Thử lại' : 'Retry'}
        />
      ) : leaveRequests.length === 0 ? (
        <EmptyState
          icon={<CalendarClock className="h-5 w-5" />}
          title={isVi ? 'Không có đơn xin nghỉ nào' : 'No leave requests found'}
          description={
            isVi
              ? 'Chưa có đơn xin nghỉ phù hợp với bộ lọc trạng thái hiện tại.'
              : 'There are no leave requests matching the selected status filter.'
          }
        />
      ) : (
        <div className="space-y-3">
          {leaveRequests.map((req) => (
            <Card key={req.id} padding="md" className="space-y-3">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="text-ds-sm font-semibold text-fg">{req.studentName}</span>
                    <Badge tone="info">{req.className}</Badge>
                    <Badge tone={statusTone(req.status)}>{statusLabel(req.status)}</Badge>
                  </div>
                  <p className="text-ds-xs text-fg-secondary">
                    {isVi ? 'Gửi lúc: ' : 'Submitted: '}
                    {new Date(req.createdAt).toLocaleString(intlLocale)}
                  </p>
                </div>

                {req.status === 'Pending' && (
                  <div className="flex items-center gap-2">
                    <Button
                      size="sm"
                      variant="primary"
                      leftIcon={<Check className="h-3.5 w-3.5" />}
                      onClick={() => {
                        setReviewNote('');
                        setResolveTarget({ request: req, approve: true });
                      }}
                    >
                      {isVi ? 'Duyệt' : 'Approve'}
                    </Button>
                    <Button
                      size="sm"
                      variant="danger"
                      leftIcon={<X className="h-3.5 w-3.5" />}
                      onClick={() => {
                        setReviewNote('');
                        setResolveTarget({ request: req, approve: false });
                      }}
                    >
                      {isVi ? 'Từ chối' : 'Reject'}
                    </Button>
                  </div>
                )}
              </div>

              <div className="space-y-2 text-ds-sm">
                <div>
                  <span className="text-ds-xs font-medium text-fg-secondary block mb-0.5">
                    {isVi ? 'Lý do xin nghỉ' : 'Reason'}
                  </span>
                  <p className="text-fg whitespace-pre-wrap break-words">{req.reason}</p>
                </div>

                {req.makeupPreference && (
                  <div>
                    <span className="text-ds-xs font-medium text-fg-secondary block mb-0.5">
                      {isVi ? 'Nguyện vọng học bù' : 'Makeup preference'}
                    </span>
                    <p className="text-fg-secondary">{req.makeupPreference}</p>
                  </div>
                )}

                {req.attachmentUrl && (
                  <div className="pt-0.5">
                    <a
                      href={req.attachmentUrl}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex items-center gap-1.5 text-ds-xs font-medium text-accent hover:underline"
                    >
                      <Paperclip className="h-3.5 w-3.5" />
                      {isVi ? 'Xem tệp đính kèm' : 'View attachment'}
                    </a>
                  </div>
                )}

                {req.reviewNote && (
                  <div className="rounded-control border border-border-subtle bg-surface px-3 py-2 text-ds-xs">
                    <span className="font-medium text-fg">
                      {isVi ? 'Ghi chú xử lý: ' : 'Review note: '}
                    </span>
                    <span className="text-fg-secondary">{req.reviewNote}</span>
                    {req.reviewedAt && (
                      <span className="text-fg-tertiary ml-2">
                        ({new Date(req.reviewedAt).toLocaleString(intlLocale)})
                      </span>
                    )}
                  </div>
                )}
              </div>
            </Card>
          ))}
        </div>
      )}
    </div>
  );

  const contactBookTab = (
    <div className="space-y-5">
      <Card padding="md" className="space-y-4">
        <div className="max-w-md">
          <Select
            label={isVi ? 'Chọn lớp học' : 'Select class'}
            value={selectedClassId}
            onValueChange={setSelectedClassId}
            placeholder={isVi ? 'Chọn một lớp...' : 'Choose a class...'}
            options={classes.map((c) => ({
              value: c.id,
              label: `${c.code} - ${c.name}`,
            }))}
          />
        </div>
      </Card>

      {classesQuery.isLoading ? (
        <CardSkeleton rows={3} />
      ) : classes.length === 0 ? (
        <EmptyState
          icon={<BookOpen className="h-5 w-5" />}
          title={isVi ? 'Chưa có lớp học nào' : 'No classes available'}
          description={
            isVi
              ? 'Bạn chưa được phân công lớp học nào để ghi sổ liên lạc.'
              : 'You have no classes assigned for contact book entries.'
          }
        />
      ) : (
        <div className="grid gap-5 lg:grid-cols-12">
          <Card padding="lg" className="lg:col-span-5 h-fit space-y-4">
            <CardHeader
              title={isVi ? 'Ghi sổ liên lạc mới' : 'New Contact Book Entry'}
              description={
                isVi
                  ? 'Gửi nhận xét học tập, chuyên cần hoặc khen ngợi đến học viên và phụ huynh.'
                  : 'Send academic, attendance, or praise notes to students and parents.'
              }
            />
            <form
              onSubmit={(e) => {
                e.preventDefault();
                if (selectedClassId && selectedStudentId && content.trim()) {
                  createContactEntryMutation.mutate();
                }
              }}
              className="space-y-4"
            >
              <Select
                label={isVi ? 'Học viên' : 'Student'}
                value={selectedStudentId}
                onValueChange={setSelectedStudentId}
                placeholder={
                  enrollmentsQuery.isLoading
                    ? isVi
                      ? 'Đang tải danh sách...'
                      : 'Loading roster...'
                    : isVi
                      ? 'Chọn học viên...'
                      : 'Select student...'
                }
                options={enrollments.map((enr) => ({
                  value: enr.studentId,
                  label: `${enr.studentName} (${enr.studentEmail})`,
                }))}
              />

              <Select
                label={isVi ? 'Phân loại' : 'Category'}
                value={category}
                onValueChange={(v) => setCategory(v as ContactBookCategory)}
                options={CONTACT_BOOK_CATEGORIES.map((cat) => ({
                  value: cat,
                  label: categoryLabel(cat),
                }))}
              />

              <Textarea
                label={isVi ? 'Nội dung nhận xét' : 'Message content'}
                required
                rows={4}
                value={content}
                onChange={(e) => setContent(e.target.value)}
                placeholder={
                  isVi
                    ? 'Nhập nhận xét về tình hình học tập, thái độ hoặc bài tập...'
                    : 'Write feedback on learning progress, behavior, or homework...'
                }
              />

              <Switch
                checked={visibleToParent}
                onCheckedChange={setVisibleToParent}
                label={isVi ? 'Hiển thị cho phụ huynh' : 'Visible to parent'}
                description={
                  isVi
                    ? 'Phụ huynh liên kết sẽ nhận được thông báo và có thể xác nhận đã đọc.'
                    : 'Linked parents will be notified and can acknowledge this note.'
                }
              />

              <div className="flex justify-end pt-1">
                <Button
                  type="submit"
                  variant="accent"
                  loading={createContactEntryMutation.isPending}
                  disabled={!selectedClassId || !selectedStudentId || !content.trim()}
                  leftIcon={<Send className="h-4 w-4" />}
                >
                  {isVi ? 'Gửi sổ liên lạc' : 'Post Entry'}
                </Button>
              </div>
            </form>
          </Card>

          <div className="lg:col-span-7 space-y-3">
            <div className="flex items-center justify-between">
              <h2 className="text-ds-base font-semibold text-fg">
                {isVi ? 'Lịch sử sổ liên lạc' : 'Contact Book History'}
              </h2>
              <span className="text-ds-xs text-fg-secondary tabular-nums">
                {isVi ? `${contactEntries.length} ghi chú` : `${contactEntries.length} entries`}
              </span>
            </div>

            {contactBookQuery.isLoading ? (
              <CardSkeleton rows={4} />
            ) : contactBookQuery.isError ? (
              <ErrorState
                title={isVi ? 'Không thể tải sổ liên lạc' : 'Failed to load contact book'}
                description={extractErrorMessage(contactBookQuery.error)}
                onRetry={() => void contactBookQuery.refetch()}
                retryLabel={isVi ? 'Thử lại' : 'Retry'}
              />
            ) : contactEntries.length === 0 ? (
              <EmptyState
                icon={<MessageSquarePlus className="h-5 w-5" />}
                title={isVi ? 'Chưa có ghi chú nào' : 'No contact book entries yet'}
                description={
                  isVi
                    ? 'Hãy tạo ghi chú đầu tiên cho học viên trong lớp này.'
                    : 'Compose the first contact book note for a student in this class.'
                }
              />
            ) : (
              <div className="space-y-3">
                {contactEntries.map((entry) => (
                  <Card key={entry.id} padding="md" className="space-y-2.5">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="text-ds-sm font-semibold text-fg">
                          {entry.studentName}
                        </span>
                        <Badge tone={categoryTone(entry.category)}>
                          {categoryLabel(entry.category)}
                        </Badge>
                        {entry.visibleToParent ? (
                          <Badge tone="info" icon={<Eye className="h-3 w-3" />}>
                            {isVi ? 'Phụ huynh xem được' : 'Parent visible'}
                          </Badge>
                        ) : (
                          <Badge tone="neutral" icon={<EyeOff className="h-3 w-3" />}>
                            {isVi ? 'Nội bộ' : 'Internal only'}
                          </Badge>
                        )}
                      </div>

                      {entry.parentAcknowledgedAt && (
                        <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                          {isVi ? 'PH đã xem: ' : 'Parent ack: '}
                          {new Date(entry.parentAcknowledgedAt).toLocaleString(intlLocale)}
                        </Badge>
                      )}
                    </div>

                    <p className="text-ds-sm text-fg whitespace-pre-wrap break-words">
                      {entry.content}
                    </p>

                    <p className="text-ds-xs text-fg-secondary">
                      {entry.authorName} · {new Date(entry.createdAt).toLocaleString(intlLocale)}
                    </p>
                  </Card>
                ))}
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-ds-2xl font-bold tracking-tight text-fg">
          {isVi ? 'Trao đổi & Sổ liên lạc' : 'Teacher Communications'}
        </h1>
        <p className="text-ds-sm text-fg-secondary">
          {isVi
            ? 'Xử lý đơn xin nghỉ phép của học viên và ghi nhận sổ liên lạc gửi phụ huynh.'
            : 'Review student leave requests and manage class contact book notes for parents.'}
        </p>
      </div>

      <Tabs
        items={[
          {
            value: 'leave-requests',
            label: isVi ? 'Đơn xin nghỉ' : 'Leave Requests',
            icon: <FileText className="h-4 w-4" />,
            content: leaveRequestsTab,
          },
          {
            value: 'contact-book',
            label: isVi ? 'Sổ liên lạc' : 'Contact Book',
            icon: <BookOpen className="h-4 w-4" />,
            content: contactBookTab,
          },
        ]}
      />

      <Dialog
        open={Boolean(resolveTarget)}
        onOpenChange={(open) => {
          if (!open) {
            setResolveTarget(null);
            setReviewNote('');
          }
        }}
        title={
          resolveTarget?.approve
            ? isVi
              ? 'Xác nhận duyệt đơn xin nghỉ'
              : 'Approve Leave Request'
            : isVi
              ? 'Xác nhận từ chối đơn xin nghỉ'
              : 'Reject Leave Request'
        }
        size="md"
      >
        {resolveTarget && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (rejectNoteMissing) return;
              resolveLeaveMutation.mutate({
                id: resolveTarget.request.id,
                approve: resolveTarget.approve,
                note: reviewNote,
              });
            }}
            className="space-y-4"
          >
            <div className="rounded-control border border-border-subtle bg-surface p-3 text-ds-xs space-y-1">
              <div className="font-semibold text-fg">
                {resolveTarget.request.studentName} · {resolveTarget.request.className}
              </div>
              <p className="text-fg-secondary whitespace-pre-wrap">
                {resolveTarget.request.reason}
              </p>
            </div>

            <Textarea
              label={
                resolveTarget.approve
                  ? isVi
                    ? 'Ghi chú phản hồi (không bắt buộc)'
                    : 'Review note (optional)'
                  : isVi
                    ? 'Lý do từ chối (bắt buộc)'
                    : 'Rejection reason (required)'
              }
              required={!resolveTarget.approve}
              rows={3}
              value={reviewNote}
              onChange={(e) => setReviewNote(e.target.value)}
              placeholder={
                resolveTarget.approve
                  ? isVi
                    ? 'Ví dụ: Đã ghi nhận, nhớ xem lại bài giảng buổi học bù...'
                    : 'e.g. Approved, please review the makeup session materials...'
                  : isVi
                    ? 'Nhập lý do từ chối đơn xin nghỉ...'
                    : 'Enter the reason for rejecting this leave request...'
              }
            />

            <div className="flex justify-end gap-2">
              <Button
                variant="secondary"
                onClick={() => {
                  setResolveTarget(null);
                  setReviewNote('');
                }}
              >
                {isVi ? 'Hủy' : 'Cancel'}
              </Button>
              <Button
                type="submit"
                variant={resolveTarget.approve ? 'primary' : 'danger'}
                loading={resolveLeaveMutation.isPending}
                disabled={rejectNoteMissing}
              >
                {resolveTarget.approve
                  ? isVi
                    ? 'Xác nhận duyệt'
                    : 'Confirm Approve'
                  : isVi
                    ? 'Xác nhận từ chối'
                    : 'Confirm Reject'}
              </Button>
            </div>
          </form>
        )}
      </Dialog>
    </div>
  );
}
